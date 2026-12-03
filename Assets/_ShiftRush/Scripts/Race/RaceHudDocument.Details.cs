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
                    plate = (node, AddLabel(node, user.Racer.name.ToUpperInvariant(), "stamp"), new Battery(Element(node, "battery")));
                    rivals.Add(user, plate);
                }
                if (show)
                {
                    var size = plate.root.layout.size;
                    float width = size.x > 0f ? size.x * scale : 195f * scale;
                    float height = size.y > 0f ? size.y * scale : 39f * scale;
                    var box = new Rect(anchor.x - width * .5f, anchor.y - height, width, height);
                    show = !OverlapsCluster(box, "score") && !OverlapsCluster(box, "feed") &&
                        !OverlapsCluster(box, "console") && !OverlapsCluster(box, "map");
                }
                Display(plate.root, show);
                if (!show) continue;
                plate.root.style.left = anchor.x;
                plate.root.style.top = anchor.y;
                plate.root.style.scale = new Scale(Vector3.one * scale);
                Set(plate.label, user.Racer.name.ToUpperInvariant());
                plate.battery.Set(1f - user.Damage01);
            }
        }

        bool OverlapsCluster(Rect projected, string key)
        {
            var cluster = views[key];
            return cluster.resolvedStyle.display != DisplayStyle.None && projected.Overlaps(cluster.layout);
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
            bool story = !string.IsNullOrEmpty(StoryProgress.Active);
            again.text = story ? "RESTART" : "RACE AGAIN";
            leave.text = story ? "RETURN TO STORY" : "MAIN MENU";
            Text("report-rank", race.PositionOf(player).ToString("00") + " / " + race.Racers.Count.ToString("00"));
            Text("report-venue", venue + " / " + Difficulty.Label);
            Text("report-time", "TOTAL " + RaceManager.FormatTime(player.finishTime) + "    BEST " + RaceManager.FormatTime(race.BestLap));
            var laps = new List<string>();
            for (int i = 0; i < player.lapTimes.Count; i++) laps.Add("LAP " + (i + 1) + "    " + RaceManager.FormatTime(player.lapTimes[i]));
            Text("report-laps", string.Join("\n", laps));
            if (stream != null)
            {
                Text("report-peak", "PEAK " + (stream.PeakViewers / 1000f).ToString("0.0") + "K WATCHING");
                Text("report-total", "+" + stream.RunHype.ToString("N0") + " HYPE");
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

        static void ResultLine(VisualElement parent, string title, string value)
        {
            var row = Element(parent, "line spread report-line");
            AddLabel(row, title, "report-item");
            AddLabel(row, value, "report-item");
        }

        void SelectResult(int index)
        {
            resultChoice = index;
            again.EnableInClassList("selected", index == 0);
            leave.EnableInClassList("selected", index == 1);
            (index == 0 ? again : leave).Focus();
        }

        void HandleResultsInput()
        {
            if (!resultsDrawn) return;
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            if (MenuInput.Left || MenuInput.Right || MenuInput.Up || MenuInput.Down || keyboard?.tabKey.wasPressedThisFrame == true)
            {
                SelectResult(1 - resultChoice);
                MenuSounds.Tick();
                return;
            }
            if (MenuInput.Submit)
            {
                if (resultChoice == 0) RaceHUD.RaceAgain();
                else RaceHUD.LeaveRace();
            }
            else if (keyboard?.mKey.wasPressedThisFrame == true || pad?.buttonNorth.wasPressedThisFrame == true)
                RaceHUD.LeaveRace();
        }
    }
}
