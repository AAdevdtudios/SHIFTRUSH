using System.Collections.Generic;
using ShiftRush.Core;
using ShiftRush.Race.Skills;
using ShiftRush.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace ShiftRush.Race
{
    public sealed partial class RaceHudDocument
    {
        readonly Dictionary<SkillUser, (VisualElement root, Label label, Battery battery)> rivals = new();
        readonly List<SkillUser> staleRivals = new();
        readonly Dictionary<RaceManager.Racer, VisualElement> mapDots = new();
        readonly (VisualElement root, VisualElement icon, Label name, Label detail, VisualElement fill)[] cards = new (VisualElement, VisualElement, Label, Label, VisualElement)[3];
        RaceLine lastLine;
        const float StatusHold = 2f;
        const float FadeIn = .18f;
        const float FadeOut = .28f;
        const float PositionSettle = .45f;
        bool eventRace, regularRace, statusStarted, finalStretchShown, finishStatusShown;
        RaceEventType eventType;
        RaceEventBase activeEvent;
        TimeTrial trial;
        int settledPlace, pendingPlace, lastLap, statusNotice;
        float pendingSince, statusUntil, goalUntil, statusOpacity;
        string outcomeTitle, outcomeDetail, modTitle, modDetail;
        int eventBonus, modBonus;

        bool HoldFinishPosition => eventRace && finishStatusShown && GameSettings.RaceHudVisible
            && (Time.unscaledTime < statusUntil || statusOpacity > 0f);

        internal static bool HasEventCard => Active && current.eventRace;

        /// <summary>The event's result for the report. Modifiers add their line and bonus on top of the core event's.</summary>
        internal static void EventResult(string title, string detail, int bonus = 0, bool modifier = false)
        {
            if (!HasEventCard) return;
            if (!modifier)
            {
                current.outcomeTitle = title;
                current.outcomeDetail = detail;
                current.eventBonus = bonus;
                return;
            }
            current.modTitle ??= title;
            if (!string.IsNullOrEmpty(detail))
                current.modDetail = string.IsNullOrEmpty(current.modDetail) ? detail : current.modDetail + "  ·  " + detail;
            current.modBonus += bonus;
        }

        void DrawRaceStatus(RaceManager.Racer player)
        {
            bool sprint = race.Line.pointToPoint;
            float remaining = sprint && !player.finished ? Mathf.Max(0f, race.SprintFinishDistance - player.progress) : 0f;
            float raceTime = race.RaceTime;

            float now = Time.unscaledTime;
            int place = race.PositionOf(player);
            if (place != pendingPlace)
            {
                pendingPlace = place;
                pendingSince = now;
            }

            bool racing = race.CurrentState == RaceManager.State.Racing;
            if (!statusStarted && racing)
            {
                statusStarted = true;
                settledPlace = place;
                lastLap = player.lap;
                finalStretchShown = !sprint && race.TotalLaps == 1;
                activeEvent = GameObject.Find("Race Event")?.GetComponent<RaceEventBase>() ?? FindFirstObjectByType<RaceEventBase>();
                trial = eventType == RaceEventType.TimeTrial ? FindFirstObjectByType<TimeTrial>() : null;
                RevealRaceStatus(now, true);
            }
            else if (player.finished && !finishStatusShown)
            {
                finishStatusShown = true;
                settledPlace = place;
                RevealRaceStatus(now, false);
            }
            else if (racing)
            {
                bool finalStretch = !finalStretchShown && (sprint
                    ? remaining <= Mathf.Min(500f, (race.SprintFinishDistance - race.Line.startDistance) * .125f)
                    : player.lap >= race.TotalLaps);
                bool newLap = lastLap != player.lap;
                bool newPlace = (regularRace || eventType == RaceEventType.Analog) &&
                    place != settledPlace && now - pendingSince >= PositionSettle;
                bool newNotice = !regularRace && statusNotice != eventNotice.revision && now < eventNoticeUntil;
                finalStretchShown |= finalStretch;
                lastLap = player.lap;
                if (newPlace) settledPlace = place;
                if (finalStretch || newLap || newPlace || newNotice) RevealRaceStatus(now, false);
            }
            statusNotice = eventNotice.revision;

            var reading = eventType == RaceEventType.HeatRun ? HeatReading(raceTime)
                : trial != null ? trial.Hud : activeEvent != null ? activeEvent.Hud : default;
            bool readoutNeeded = racing && reading.sticky;
            bool shouldShow = statusStarted && (now < statusUntil || readoutNeeded);
            float goalOpacity = shouldShow ? 1f : 0f;
            statusOpacity = GameSettings.ReducedMotion ? goalOpacity
                : Mathf.MoveTowards(statusOpacity, goalOpacity, Time.unscaledDeltaTime / (shouldShow ? FadeIn : FadeOut));
            Show("race-status", statusOpacity > 0f);
            if (statusOpacity <= 0f) return;
            var copy = RaceEventPresentation.For(eventType);
            Text("race-format", sprint ? " / SPRINT" : " / CIRCUIT");
            Text("race-title", eventType == RaceEventType.TimeTrial ? "TIME TRIAL"
                : QuickRaceRules.TitleWithModifiers(QuickRaceRules.EventLabel(eventType).ToUpperInvariant(), QuickRaceRules.ModifiersNow));
            Text("road-label", copy.metric.ToUpperInvariant());
            Text("progress-label", sprint ? "TO FINISH" : "LAP");
            Text("race-progress", sprint ? (remaining / 1000f).ToString("0.0") + " KM"
                : Mathf.Min(player.lap, race.TotalLaps) + " / " + race.TotalLaps);
            Text("race-clock", raceTime > 0f ? RaceManager.FormatTime(raceTime) : "00:00.000");
            views["race-status"].style.opacity = statusOpacity;
            views["race-status"].EnableInClassList("status-urgent", reading.urgent);
            Text("road-rank", reading.value ?? (regularRace || eventType == RaceEventType.Analog
                ? settledPlace.ToString("00") + " / " + race.Racers.Count.ToString("00") : "—"));
            Text("race-goal", copy.goal);
            Show("race-goal", now < goalUntil);
            Text("race-status-detail", reading.detail);
            Show("race-status-detail", !string.IsNullOrEmpty(reading.detail));
            Show("race-status-meter", reading.fraction.HasValue);
            if (reading.fraction.HasValue) Fill("race-status-fill", reading.fraction.Value);
        }

        static RaceEventBase.Reading HeatReading(float raceTime)
        {
            var chase = PoliceChase.Current;
            if (chase == null || !chase.PursuitActive)
                return new RaceEventBase.Reading(PoliceChase.SecondsUntilPursuit(raceTime) + " S", "Cops incoming", sticky: true);
            float bust = chase.Bust;
            return new RaceEventBase.Reading(bust > .01f ? "BUST RISK" : "COPS ON YOU",
                "Finish before the meter fills.", bust, sticky: true, urgent: bust > .55f);
        }

        void RevealRaceStatus(float now, bool showGoal)
        {
            statusUntil = now + StatusHold + (GameSettings.ReducedMotion ? 0f : FadeIn);
            goalUntil = showGoal ? statusUntil + (GameSettings.ReducedMotion ? 0f : FadeOut) : 0f;
        }

        void DrawRivals(bool visible)
        {
            Show("rivals", visible);
            var camera = Camera.main;
            if (!visible || camera == null || playerSkill == null) return;
            foreach (var entry in rivals)
            {
                if (entry.Key != null && entry.Key.Vehicle != null) continue;
                entry.Value.root.RemoveFromHierarchy();
                staleRivals.Add(entry.Key);
            }
            foreach (var user in staleRivals) rivals.Remove(user);
            staleRivals.Clear();

            var bounds = root.contentRect;
            foreach (var user in SkillUser.All)
            {
                if (user == null || user.IsPlayer || user.Vehicle == null || user.Vehicle.Transform == null) continue;
                var transform = user.Vehicle.Transform;
                Vector3 head = transform.position + Vector3.up * 2.35f;
                Vector3 position = camera.WorldToViewportPoint(head);
                Vector2 anchor = new Vector2(position.x * bounds.width, (1f - position.y) * bounds.height);
                float scale = Mathf.Lerp(1f, .58f, position.z / 95f);
                bool show = position.z > .5f && position.z < 95f && position.x > .07f && position.x < .93f &&
                    position.y > .16f && position.y < .85f && user.Racer != null && !user.Racer.finished && !user.Racer.suspended;
                if (!rivals.TryGetValue(user, out var plate))
                {
                    if (!show) continue;
                    var node = Element(views["rivals"], "cluster rival-plate");
                    bool namesMatter = !eventRace || eventType is RaceEventType.Bounty or RaceEventType.ShadowDuel;
                    plate = (node, namesMatter ? AddLabel(node, user.Racer.name.ToUpperInvariant(), "stamp") : null,
                        new Battery(Element(node, "battery")));
                    rivals.Add(user, plate);
                }
                if (show)
                {
                    var size = plate.root.layout.size;
                    float width = size.x > 0f ? size.x * scale : 195f * scale;
                    float height = size.y > 0f ? size.y * scale : 39f * scale;
                    var box = new Rect(anchor.x - width * .5f, anchor.y - height, width, height);
                    show = !OverlapsCluster(box, "standings-stack") && !OverlapsCluster(box, "feed") &&
                        !OverlapsCluster(box, "console") && !OverlapsCluster(box, "map");
                }
                Display(plate.root, show);
                if (!show) continue;
                plate.root.style.left = anchor.x;
                plate.root.style.top = anchor.y;
                plate.root.style.scale = new Scale(Vector3.one * scale);
                if (plate.label != null) Set(plate.label, user.Racer.name.ToUpperInvariant());
                plate.battery.Set(1f - user.Damage01);
            }
        }

        bool OverlapsCluster(Rect projected, string key)
        {
            var cluster = views[key];
            if (cluster.resolvedStyle.display == DisplayStyle.None) return false;
            var bounds = cluster.worldBound;
            bounds.position = root.WorldToLocal(bounds.position);
            return projected.Overlaps(bounds);
        }

        void DrawMap(RaceManager.Racer player)
        {
            var line = race.Line;
            int mode = GameSettings.Minimap;
            bool visible = mode != 2 && line != null && line.mapSprite != null && player.vehicle != null && !player.suspended;
            Show("map", visible);
            if (!visible) return;
            var viewport = views["map-window"].contentRect;
            if (viewport.width <= 0f || viewport.height <= 0f) return;
            var image = views["map-image"];
            if (lastLine != line)
            {
                lastLine = line;
                image.style.backgroundImage = new StyleBackground(line.mapSprite);
            }
            Vector2 middle = viewport.size * .5f;
            var transform = player.vehicle.Transform;
            Vector2 uv = MapPoint(line, transform.position);
            bool local = mode == 0;
            Vector2 origin = local ? uv : Vector2.one * .5f;
            float span = local ? Mathf.Max(1f, line.mapBounds.width) / 480f * viewport.width : Mathf.Min(viewport.width, viewport.height) * .91f;
            float heading = local ? -transform.eulerAngles.y : 0f;
            image.style.width = image.style.height = span;
            image.style.left = middle.x - origin.x * span;
            image.style.top = middle.y - origin.y * span;
            image.style.transformOrigin = new TransformOrigin(Length.Percent(origin.x * 100f), Length.Percent(origin.y * 100f), 0f);
            image.style.rotate = new Rotate(new Angle(heading));

            var arrow = views["map-player"];
            PlaceMap(arrow, local ? middle : middle + (uv - origin) * span);
            arrow.style.rotate = new Rotate(new Angle(local ? 0f : transform.eulerAngles.y));
            float angle = heading * Mathf.Deg2Rad;
            float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
            foreach (var racer in race.Racers)
            {
                if (racer.isPlayer || racer.vehicle == null || racer.vehicle.Transform == null) continue;
                if (!mapDots.TryGetValue(racer, out var dot))
                {
                    dot = Element(views["map-dots"], "map-dot");
                    dot.style.backgroundColor = racer.color;
                    mapDots.Add(racer, dot);
                }
                Display(dot, !racer.suspended);
                Vector2 p = (MapPoint(line, racer.vehicle.Transform.position) - origin) * span;
                PlaceMap(dot, middle + new Vector2(c * p.x - s * p.y, s * p.x + c * p.y));
            }
        }

        static Vector2 MapPoint(RaceLine line, Vector3 position)
        {
            Vector2 uv = line.MapUV(position);
            return new Vector2(uv.x, 1f - uv.y);
        }

        static void PlaceMap(VisualElement marker, Vector2 point)
        {
            marker.style.left = point.x;
            marker.style.top = point.y;
        }

        void BuildCards()
        {
            for (int i = 0; i < cards.Length; i++)
            {
                var card = Element(views["skill-cards"], "cluster skill-card");
                var top = Element(card, "line");
                var icon = Element(top, "skill-icon");
                var name = AddLabel(top, "Empty", "skill-name");
                var detail = AddLabel(card, "SLOT " + (i + 1), "skill-detail");
                var bar = Element(card, "meter");
                cards[i] = (card, icon, name, detail, Element(bar, "fill coral"));
            }
        }

        void DrawSkillCards()
        {
            Show("skills", playerSkill != null);
            if (playerSkill == null) return;
            var kit = SkillKit.Instance;
            for (int i = 0; i < cards.Length; i++)
            {
                var card = cards[i];
                SkillType skill = playerSkill.slots[i];
                bool occupied = skill != SkillType.None;
                bool selected = occupied && i == playerSkill.Selected;
                card.root.EnableInClassList("selected", selected);
                Set(card.name, occupied ? Skills.Skills.Name(skill) : "Empty");
                var icons = kit != null ? kit.icons : null;
                var texture = occupied && icons != null && (int)skill < icons.Length ? icons[(int)skill] : null;
                Display(card.icon, texture != null);
                card.icon.style.backgroundImage = texture != null ? new StyleBackground(texture) : new StyleBackground(StyleKeyword.None);

                float progress = 0f;
                string detail = "SLOT " + (i + 1);
                if (occupied)
                {
                    detail = selected ? "SELECTED" : "READY";
                    if (Skills.Skills.Uses(skill) > 1) detail += " / ×" + playerSkill.ammo[i];
                    if (selected && playerSkill.Charging)
                    {
                        detail = "CHARGING";
                        progress = playerSkill.Charge01;
                    }
                    else if (selected && !playerSkill.Ready)
                    {
                        detail = "COOLDOWN";
                        progress = 1f - playerSkill.CooldownLeft01;
                    }
                }
                Set(card.detail, detail);
                Display(card.fill.parent, progress > 0f);
                card.fill.style.width = Length.Percent(progress * 100f);
            }

            SkillType active = playerSkill.Current;
            string hint = playerSkill.Shielded ? "SHIELD ACTIVE" : active == SkillType.None ? "" :
                SkillControls.Label(SkillControls.FireForward) + " / " + SkillControls.Label(SkillControls.FireBack) + "  HOLD TO CHARGE";
            Show("skill-hint", hint.Length > 0);
            Text("skill-hint", hint);
        }

        void DrawResults()
        {
            var player = race.Player;
            if (player == null) return;
            resultsDrawn = true;
            var model = player.vehicle?.Transform;
            var car = model != null ? RaceCatalog.Instance?.FindCar(model.gameObject) ?? RaceSession.Car : RaceSession.Car;
            if (car?.thumbnail != null) views["report-car"].style.backgroundImage = new StyleBackground(car.thumbnail);
            int place = race.PositionOf(player);
            Text("report-rank", place.ToString("00"));
            Text("report-field", "/ " + race.Racers.Count.ToString("00"));
            Text("report-stat-track", venue);
            Text("report-time", RaceManager.FormatTime(player.finishTime));
            Text("report-stat-best", race.BestLap > 0f ? RaceManager.FormatTime(race.BestLap) : "--");
            if (stream != null) Text("report-peak-live", "CH 13 / PEAK " + (stream.PeakViewers / 1000f).ToString("0.0") + "K WATCHING");
            views["report-rank"].EnableInClassList("sf-off-podium", place > 3 || player.eliminated);
            PlayResultsIntro();
            if (eventRace)
            {
                DrawEventReport(player);
                SelectResult(0);
                return;
            }
            bool story = !string.IsNullOrEmpty(StoryProgress.Active);
            again.text = story ? "RESTART" : "RACE AGAIN";
            leave.text = story ? "RETURN TO STORY" : "MAIN MENU";
            Text("report-kicker", "CH 13 / STORY / " + Difficulty.Label.ToUpperInvariant());
            Text("report-title", place == 1 ? "RACE WON" : place <= 3 ? "PODIUM" : "RACE COMPLETE");
            Text("report-venue", venue + " / " + Difficulty.Label);
            var laps = new List<string>();
            for (int i = 0; i < player.lapTimes.Count; i++) laps.Add("LAP " + (i + 1) + "    " + RaceManager.FormatTime(player.lapTimes[i]));
            Text("report-laps", string.Join("\n", laps));
            if (stream != null)
            {
                Text("report-peak", "PEAK " + (stream.PeakViewers / 1000f).ToString("0.0") + "K WATCHING");
                Text("report-total", "+" + stream.RunHype.ToString("N0"));
                Text("report-balance", "BALANCE " + PlayerProfile.Hype.ToString("N0") + " HYPE");
                foreach (var payout in stream.Payout)
                    ResultLine(views["report-payout"], payout.label, "+" + payout.amount.ToString("N0"));
            }
            var leader = race.Racers.Count > 0 ? race.Racers[0] : null;
            for (int i = 0; i < race.Racers.Count && i < 3; i++)
            {
                var racer = race.Racers[i];
                string time = i == 0 && racer.finished ? RaceManager.FormatTime(racer.finishTime) :
                    racer.finished ? source.Gap(racer, leader) : "RACING";
                ResultLine(views["report-standings"], (i + 1).ToString("00") + " " + (racer.isPlayer ? "YOU" : racer.name.ToUpperInvariant()), time);
            }
            SelectResult(0);
        }

        void DrawEventReport(RaceManager.Racer player)
        {
            var copy = RaceEventPresentation.For(eventType);
            bool sprint = race.Line.pointToPoint;
            var route = QuickRaceRules.Route(race.gameObject.scene.name);
            int place = race.PositionOf(player);
            views["race-report-card"].AddToClassList("event-report");
            Text("report-kicker", "CH 13 / " + QuickRaceRules.TitleWithModifiers(QuickRaceRules.EventLabel(eventType).ToUpperInvariant(), QuickRaceRules.ModifiersNow));
            Text("report-title", outcomeTitle ?? (place == 1 ? "RACE WON" : modTitle ?? "RACE COMPLETE"));
            Text("report-venue", copy.goal);
            Text("report-table-label", "OFFICIAL RUN DETAILS");
            // Score events (Time Trial, Smoke Show) have no finishing order: the title carries the screen instead.
            bool ranked = eventType != RaceEventType.TimeTrial && eventType != RaceEventType.SmokeShow;
            Show("res-place", ranked);
            if (ranked && player.eliminated) Text("report-rank", "OUT");
            Show("report-field", ranked && !player.eliminated);
            Show("report-laps", false);
            Show("report-peak", false);
            Show("report-payout-heading", false);
            Show("report-payout", false);
            Show("report-balance", false);
            if (stream != null) Text("report-total", "+" + stream.RunHype.ToString("N0"));
            // Modifier lines and bonuses join the core event's.
            string detailLine = string.IsNullOrEmpty(modDetail) ? outcomeDetail
                : string.IsNullOrEmpty(outcomeDetail) ? modDetail : outcomeDetail + "  ·  " + modDetail;
            int bonusTotal = eventBonus + modBonus;
            Show("report-event-detail", !string.IsNullOrEmpty(detailLine));
            Text("report-event-detail", detailLine);
            Show("report-event-bonus", bonusTotal > 0);
            Text("report-event-bonus", "+" + bonusTotal.ToString("N0") + " EVENT BONUS");

            var rows = views["report-standings"];
            ResultLine(rows, "TRACK", venue);
            ResultLine(rows, "ROUTE", QuickRaceRules.RouteLabel(route, sprint));
            ResultLine(rows, "FORMAT", sprint ? "Sprint" : race.TotalLaps + (race.TotalLaps == 1 ? " lap" : " laps"));
            ResultLine(rows, "TIME", RaceManager.FormatTime(player.finishTime));
            if (eventType != RaceEventType.TimeTrial && eventType != RaceEventType.SmokeShow)
                ResultLine(rows, eventType == RaceEventType.RatingsWar ? "RATINGS RANK" : "FINISH POSITION", player.eliminated ? "Out" : place.ToString("00") + " / " + race.Racers.Count.ToString("00"));
            again.text = "RUN AGAIN";
            leave.text = "EVENT BOARD";
        }

        void LeaveReport()
        {
            if (eventRace) MenuRouter.OpenEventBoard();
            else RaceHUD.LeaveRace();
        }

        /// <summary>
        /// The results sting: wash, stripes sweep in, the position stamps down, title slides, tiles and buttons rise in turn.
        /// Each part starts in its "sf-in" pose (StreetFrequencyRace.uss) and the USS transitions carry it home.
        /// </summary>
        void PlayResultsIntro()
        {
            (string view, int delay)[] beats =
            {
                ("res-stripe", 0), ("res-stripe-pink", 70), ("report-car", 120), ("res-place", 260), ("report-title", 380),
                ("report-kicker", 440), ("report-venue", 500), ("res-stats", 600), ("res-dock", 600), ("res-bug", 700)
            };
            bool calm = GameSettings.ReducedMotion;
            foreach (var (view, delay) in beats)
            {
                var element = views[view];
                if (calm) { element.RemoveFromClassList("sf-in"); continue; }
                element.AddToClassList("sf-in");
                element.schedule.Execute(() => element.RemoveFromClassList("sf-in")).ExecuteLater(60 + delay);
            }
            var tiles = views["res-stats"].Children();
            int i = 0;
            foreach (var tile in tiles)
            {
                if (calm) break;
                tile.AddToClassList("sf-in");
                tile.schedule.Execute(() => tile.RemoveFromClassList("sf-in")).ExecuteLater(680 + 90 * i++);
            }
        }

        static void ResultLine(VisualElement parent, string title, string value)
        {
            var row = Element(parent, "line spread report-line");
            AddLabel(row, title, "report-item report-key");
            AddLabel(row, value, "report-item report-reading");
        }

        void SelectResult(int index)
        {
            resultChoice = (index + 3) % 3;
            var details = (Button)views["details-toggle"];
            again.EnableInClassList("selected", resultChoice == 0);
            leave.EnableInClassList("selected", resultChoice == 1);
            details.EnableInClassList("selected", resultChoice == 2);
            (resultChoice == 0 ? again : resultChoice == 1 ? leave : details).Focus();
        }

        void ToggleReportDetails()
        {
            var scroll = (ScrollView)views["report-detail-scroll"];
            bool opening = scroll.resolvedStyle.display == DisplayStyle.None;
            Show("report-detail-scroll", opening);
            if (opening) scroll.scrollOffset = Vector2.zero;
            ((Button)views["details-toggle"]).text = opening ? "CLOSE DETAILS / Y" : "DETAILS / Y";
            MenuSounds.Tick();
        }

        void HandleResultsInput()
        {
            if (!resultsDrawn) return;
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            if (pad?.buttonNorth.wasPressedThisFrame == true || keyboard?.yKey.wasPressedThisFrame == true)
            {
                ToggleReportDetails();
                return;
            }
            // Details open: Up / Down (arrows, W S, D-pad or either stick) scroll the drawer.
            bool drawerOpen = views["report-detail-scroll"] is ScrollView details && details.resolvedStyle.display != DisplayStyle.None;
            if (drawerOpen)
            {
                var drawer = (ScrollView)views["report-detail-scroll"];
                float vertical = 0f;
                if (keyboard != null)
                {
                    if (keyboard.upArrowKey.isPressed || keyboard.wKey.isPressed) vertical += 1f;
                    if (keyboard.downArrowKey.isPressed || keyboard.sKey.isPressed) vertical -= 1f;
                }
                if (pad != null)
                {
                    vertical += pad.dpad.y.ReadValue();
                    float stick = Mathf.Abs(pad.rightStick.y.ReadValue()) > Mathf.Abs(pad.leftStick.y.ReadValue()) ? pad.rightStick.y.ReadValue() : pad.leftStick.y.ReadValue();
                    if (Mathf.Abs(stick) > .2f) vertical += stick;
                }
                vertical = Mathf.Clamp(vertical, -1f, 1f);
                if (Mathf.Abs(vertical) > .01f)
                    drawer.scrollOffset = new Vector2(0f, Mathf.Clamp(drawer.scrollOffset.y - vertical * 520f * Time.unscaledDeltaTime, 0f,
                        Mathf.Max(0f, drawer.contentContainer.layout.height - drawer.contentViewport.layout.height)));
            }
            int step = MenuInput.Left ? -1 : MenuInput.Right || keyboard?.tabKey.wasPressedThisFrame == true ? 1 :
                drawerOpen ? 0 : MenuInput.Up ? -1 : MenuInput.Down ? 1 : 0;
            if (step != 0)
            {
                SelectResult(resultChoice + step);
                MenuSounds.Tick();
                return;
            }
            if (MenuInput.Submit)
            {
                if (resultChoice == 0) RaceHUD.RaceAgain();
                else if (resultChoice == 1) LeaveReport();
                else ToggleReportDetails();
            }
            else if (keyboard?.mKey.wasPressedThisFrame == true || pad?.buttonNorth.wasPressedThisFrame == true)
                LeaveReport();
        }
    }
}
