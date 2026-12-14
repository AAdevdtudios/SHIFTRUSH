using System;
using System.Collections.Generic;
using Michsky.UI.Heat;
using ShiftRush.Core;
using ShiftRush.Race;
using ShiftRush.Weather;
using UnityEngine;
using UnityEngine.UIElements;

namespace ShiftRush.UI
{
    public sealed partial class PrintMenuDocument
    {
        StoryCatalog.Episode episode;
        int chapter;
        Texture previousPhoto;
        RenderTexture blurredPhoto;
        Material blurMaterial;
        ScrollView creditScroll;
        Texture2D beamTexture;
        bool creditsPaused;
        float creditTime;
        bool venuesReady;
        EventRoutePreview eventRoutePreview;
        EventWeatherIcon eventWeatherIcon;
        Label eventWeatherName;
        int quickLaps, quickRivals;

        void DrawTracks()
        {
            var catalog = RaceCatalog.Instance;
            var track = RaceSession.Track;
            if (catalog == null || track == null) return;
            var evt = QuickRaceRules.QuickEvent;
            var rules = QuickRaceRules.Rules(evt);
            var mods = QuickRaceRules.ModifiersFor(evt);
            if ((mods & RaceModifier.Analog) != 0) rules.pickups = false;
            var copy = RaceEventPresentation.For(evt);
            var venues = page.Q<ScrollView>("venues");
            var roster = page.Q<ScrollView>("event-roster");
            if (!venuesReady)
            {
                for (int i = 0; i < catalog.tracks.Count; i++)
                {
                    int index = i;
                    var venue = catalog.tracks[i];
                    var card = AddButton(venues.contentContainer, "", () => SelectEventVenue(index), "venue-" + index);
                    card.AddToClassList("sf-track-card");
                    SetPicture(card, venue.thumbnail);
                    var label = AddLabel(card, venue.displayName, "event-roster-name");
                    label.pickingMode = PickingMode.Ignore;
                }
                WireVenueRail(venues);
                BuildEventGrid(roster);
                var weather = page.Q<Button>("weather");
                eventWeatherIcon = new EventWeatherIcon();
                weather.Add(eventWeatherIcon);
                eventWeatherName = AddLabel(weather, "", "weather-name");
                SetAction(weather, () =>
                {
                    WeatherChoice.CycleQuick();
                    DrawEventWeather(RaceSession.Track, QuickRaceRules.QuickEvent);
                });
                venuesReady = true;
            }
            for (int i = 0; i < catalog.tracks.Count; i++)
                venues.Q("venue-" + i).EnableInClassList("selected", i == RaceSession.TrackIndex);
            foreach (var type in QuickRaceRules.BoardEvents)
                roster.Q("event-" + (int)type).EnableInClassList("selected", type == evt);
            var eventDesk = page.Q(className: "sf-event-desk");
            eventDesk.EnableInClassList("sf-event-grid", !eventOpen);
            eventDesk.EnableInClassList("sf-event-open", eventOpen);
            page.Q<Label>("event-pick-name").text = EventBoardName(evt);

            page.Q<Label>("event-car").text = "SETUP FOR " + (RaceSession.Car?.displayName ?? "").ToUpperInvariant();
            page.Q<Label>("venue-count").text = (RaceSession.TrackIndex + 1).ToString("00") + " / " + catalog.tracks.Count.ToString("00");
            var stage = page.Q("map-stage");
            SetBlurredPhoto(stage.Q("picture"), track.thumbnail);
            var backdrop = desk.Q("event-backdrop");
            if (backdrop != null) SetBlurredPhoto(backdrop, track.thumbnail);
            if (eventRoutePreview == null)
            {
                eventRoutePreview = new EventRoutePreview();
                stage.Q("route").Add(eventRoutePreview);
            }
            SetPicture(stage.Q("route"), eventRoutePreview.SetTrack(track) ? null : track.map);
            stage.Q<Label>("event-format").text = (track.sprint ? "SPRINT" : "CIRCUIT") + "   ·   " + track.LengthLabel;
            stage.Q<Label>("event-venue-name").text = track.displayName.ToUpperInvariant();
            stage.Q<Label>("caption").text = "Route drawn on launch";
            DrawEventWeather(track, evt);

            var settings = Clear(page, "event-settings");
            if (!track.sprint)
                TrackChoice(settings, "LAPS", evt == RaceEventType.Relay && quickLaps < RelayGarage.Legs ? RelayGarage.Legs + " · one per car"
                    : quickLaps == 0 ? "Track default" : quickLaps.ToString(), "laps", () => quickLaps = (quickLaps + 1) % 6);
            int rivals = RivalField.Load()?.rivals.Count ?? 0;
            if (rivals > 0 && rules.rivals < 0)
            {
                if (quickRivals < 1 || quickRivals > rivals) quickRivals = rivals;
                TrackChoice(settings, "RIVALS", quickRivals.ToString(), "rivals", () => quickRivals = quickRivals % rivals + 1);
            }
            else
            {
                var field = AddBox(settings, "event-setting row between");
                AddLabel(field, "RIVALS", "stamp");
                AddLabel(field, rules.rivals == 1 ? "1 · Duel" : "None", "stamp");
            }
            int heat = Mathf.Clamp(Difficulty.Chosen, 0, Difficulty.Labels.Length - 1);
            TrackChoice(settings, "DIFFICULTY", Difficulty.Labels[heat], "heat", () => Difficulty.Chosen = (heat + 1) % Difficulty.Labels.Length);

            var detail = page.Q<ScrollView>("track-details").contentContainer;
            detail.Clear();
            var plate = AddBox(detail, "event-nameplate");
            var plateTop = AddBox(plate, "row between sf-event-plate-top");
            AddLabel(plateTop, copy.kind.ToUpperInvariant(), "stamp");
            AddButton(plateTop, "‹  ALL EVENTS", CloseEventDetail, "event-close").AddToClassList("sf-event-close");
            AddLabel(plate, EventBoardName(evt), "event-ticket-title");
            AddLabel(detail, copy.goal, "event-goal");
            AddLabel(detail, rules.blurb, "event-detail");
            EventSpec(detail, "TRAFFIC", rules.traffic ? "On" : "Off");
            EventSpec(detail, "PICKUPS", rules.pickups ? "On" : "Off");
            AddLabel(detail, copy.reward, "event-detail");
            if (evt == RaceEventType.Relay) DrawRelayCars(detail);
            DrawModifiers(detail, evt, mods);
            var action = Clear(page, "track-action");
            AddButton(action, rules.rivals == 0 ? "START RUN" : "START RACE", () => MenuRouter.StartQuickRace(quickLaps, quickRivals), "start-race", primary: true)
                .SetEnabled(evt != RaceEventType.Relay || RelayGarage.CanRun);
        }

        // Event Board grid: square icon tiles, three rows, scrolling sideways.
        // First pick selects the event and shows its name. Picking the same tile again opens its detail card.
        const int EventGridRows = 3;
        const float EventGridGap = 6f;
        bool eventOpen;

        void BuildEventGrid(ScrollView roster)
        {
            var types = QuickRaceRules.BoardEvents;
            int columns = Mathf.CeilToInt(types.Length / (float)EventGridRows);
            var rows = new VisualElement[EventGridRows];
            for (int r = 0; r < EventGridRows; r++) rows[r] = AddBox(roster.contentContainer, "row sf-event-grid-row");
            for (int i = 0; i < types.Length; i++)
            {
                var type = types[i];
                var tile = AddButton(rows[i / columns], "", () => PickEvent(type), "event-" + (int)type);
                tile.AddToClassList("sf-event-tile");
                AddLabel(tile, (i + 1).ToString("00"), "stamp sf-event-tile-number");
                tile.Add(new EventTypeIcon(type));
                AddLabel(tile, EventBoardName(type), "sf-event-tile-name");
            }
            roster.contentViewport.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                float height = roster.contentViewport.layout.height;
                if (height <= 0f) return;
                float size = Mathf.Floor((height - EventGridGap * (EventGridRows - 1)) / EventGridRows);
                foreach (var tile in roster.Query(className: "sf-event-tile").ToList())
                {
                    tile.style.width = size;
                    tile.style.height = size;
                }
            });
            roster.RegisterCallback<WheelEvent>(wheel =>
            {
                float max = Mathf.Max(0f, roster.contentContainer.layout.width - roster.contentViewport.layout.width);
                if (max <= 1f) return;
                float delta = Mathf.Abs(wheel.delta.x) > Mathf.Abs(wheel.delta.y) ? wheel.delta.x : wheel.delta.y;
                roster.scrollOffset = new Vector2(Mathf.Clamp(roster.scrollOffset.x + delta * 24f, 0f, max), 0f);
                wheel.StopImmediatePropagation();
            }, TrickleDown.TrickleDown);
        }

        void PickEvent(RaceEventType type)
        {
            if (QuickRaceRules.QuickEvent == type)
            {
                eventOpen = true;
                DrawTracks();
                FocusFirst(page, "start-race");
                return;
            }
            QuickRaceRules.QuickEvent = type;
            DrawTracks();
            FocusFirst(page, "event-" + (int)type);
        }

        void CloseEventDetail()
        {
            eventOpen = false;
            DrawTracks();
            FocusFirst(page, "event-" + (int)QuickRaceRules.QuickEvent);
        }

        bool StepEventVenue(int step)
        {
            int count = RaceCatalog.Instance?.tracks.Count ?? 0;
            if (count == 0) return false;
            SelectEventVenue((RaceSession.TrackIndex + step + count) % count);
            return true;
        }

        void SelectEventVenue(int index)
        {
            RaceSession.TrackIndex = index;
            DrawTracks();
            FocusFirst(page, "venue-" + index);
        }

        static string EventBoardName(RaceEventType type) =>
            type == RaceEventType.TimeTrial ? "TIME TRIAL" : QuickRaceRules.EventLabel(type).ToUpperInvariant();

        void WireVenueRail(ScrollView venues)
        {
            var arrows = page.Q("venue-arrows");
            var back = page.Q<Button>("venue-back");
            var next = page.Q<Button>("venue-next");
            float MaxScroll() => Mathf.Max(0f, venues.contentContainer.layout.width - venues.contentViewport.layout.width);
            void UpdateArrows()
            {
                float limit = MaxScroll();
                arrows.style.display = limit > 1f ? DisplayStyle.Flex : DisplayStyle.None;
            }
            void Scroll(float pixels)
            {
                venues.scrollOffset = new Vector2(Mathf.Clamp(venues.scrollOffset.x + pixels, 0f, MaxScroll()), 0f);
            }

            SetAction(back, () => Scroll(-venues.contentViewport.layout.width * .75f));
            SetAction(next, () => Scroll(venues.contentViewport.layout.width * .75f));
            venues.contentViewport.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                float width = venues.contentViewport.layout.width;
                foreach (var card in venues.contentContainer.Children())
                    card.style.width = Mathf.Max(137f, Mathf.Floor(width / 5f) - 6f);
                UpdateArrows();
            });
            venues.contentContainer.RegisterCallback<GeometryChangedEvent>(_ => UpdateArrows());
            venues.RegisterCallback<WheelEvent>(evt =>
            {
                if (MaxScroll() <= 1f) return;
                Scroll((Mathf.Abs(evt.delta.x) > Mathf.Abs(evt.delta.y) ? evt.delta.x : evt.delta.y) * 24f);
                evt.StopImmediatePropagation();
            }, TrickleDown.TrickleDown);
        }

        void DrawEventWeather(RaceCatalog.Track track, RaceEventType evt)
        {
            bool locked = evt == RaceEventType.PowerCut || (QuickRaceRules.ModifiersFor(evt) & RaceModifier.PowerCut) != 0;
            var catalog = WeatherCatalog.Instance;
            var preset = catalog?.Find(locked ? "night" : WeatherChoice.Quick);
            var effective = preset ?? catalog?.Find(track?.defaultWeather);
            var button = page.Q<Button>("weather");
            string label = locked ? "Night · Locked" : preset?.displayName ?? "Track default";
            eventWeatherName.text = label;
            eventWeatherIcon.SetWeather(effective);
            button.tooltip = locked ? "Power Cut runs at night" : label + ". Select to cycle weather presets.";
            button.SetEnabled(!locked);
        }

        // Modifier chips on the detail card: each one stacks on the event. Solo events only take Power Cut.
        void DrawModifiers(VisualElement detail, RaceEventType evt, RaceModifier on)
        {
            AddLabel(detail, "MODIFIERS", "stamp sf-mod-head");
            var row = AddBox(detail, "row sf-mod-row");
            foreach (var m in QuickRaceRules.AllModifiers)
            {
                if (!QuickRaceRules.ModifierFits(evt, m)) continue;
                var mod = m;
                var chip = AddButton(row, QuickRaceRules.ModifierLabel(m).ToUpperInvariant(), () =>
                {
                    QuickRaceRules.ToggleQuickModifier(mod);
                    DrawTracks();
                    FocusFirst(page, "mod-" + (int)mod);
                }, "mod-" + (int)m);
                chip.AddToClassList("sf-mod-chip");
                chip.EnableInClassList("selected", (on & m) != 0);
                chip.tooltip = QuickRaceRules.ModifierBlurb(m);
            }
            foreach (var m in QuickRaceRules.AllModifiers)
                if ((on & m) != 0) AddLabel(detail, QuickRaceRules.ModifierLabel(m) + ": " + QuickRaceRules.ModifierBlurb(m), "event-detail sf-mod-note");
        }

        // Relay lineup: tap owned cars in lap order. Fewer than three picked are topped up with your best cars.
        void DrawRelayCars(VisualElement detail)
        {
            AddLabel(detail, "RELAY CARS", "stamp sf-mod-head");
            var owned = RelayGarage.Owned();
            if (owned.Count < RelayGarage.Legs)
            {
                AddLabel(detail, "Own " + RelayGarage.Legs + " cars to run a Relay. You have " + owned.Count + ".", "event-detail sf-mod-note");
                return;
            }
            var lineup = RelayGarage.Lineup();
            var picked = RelayGarage.Picked();
            var row = AddBox(detail, "row sf-mod-row sf-relay-row");
            foreach (var car in owned)
            {
                var pick = car;
                int at = lineup.IndexOf(car);
                var chip = AddButton(row, (at >= 0 ? (at + 1) + "  " : "") + car.displayName.ToUpperInvariant(), () =>
                {
                    RelayGarage.Toggle(pick);
                    DrawTracks();
                    FocusFirst(page, "relay-" + pick.id);
                }, "relay-" + car.id);
                chip.AddToClassList("sf-mod-chip");
                chip.EnableInClassList("selected", at >= 0);
                chip.EnableInClassList("sf-relay-auto", at >= 0 && !picked.Contains(car));
                chip.tooltip = car.tier + " · lap " + (at >= 0 ? (at + 1).ToString() : "-");
            }
            AddLabel(detail, "Lap order: " + string.Join("  ›  ", lineup.ConvertAll(c => c.displayName)) + ". Tap a car to add or drop it.", "event-detail sf-mod-note");
        }

        void EventSpec(VisualElement detail, string title, string value)
        {
            var row = AddBox(detail, "event-spec row between");
            AddLabel(row, title, "stamp");
            AddLabel(row, value, "stamp");
        }

        void TrackChoice(VisualElement detail, string title, string value, string id, Action change)
        {
            var row = AddBox(detail, "event-setting row between");
            AddLabel(row, title, "stamp");
            AddButton(row, value + "   ›", () =>
            {
                change();
                DrawTracks();
                FocusFirst(page, id);
            }, id);
        }

        void SetBlurredPhoto(VisualElement node, Sprite sprite)
        {
            if (sprite == null) { SetPicture(node, null); return; }
            if (blurMaterial == null)
            {
                var shader = Resources.Load<Shader>("IllegalPrint/TrackPhotoBlur");
                if (shader != null) blurMaterial = new Material(shader);
            }
            if (blurMaterial == null) { SetPicture(node, sprite); return; }
            if (sprite.texture != previousPhoto)
            {
                var source = sprite.texture;
                if (blurredPhoto != null) Destroy(blurredPhoto);
                float scale = Mathf.Min(1f, 768f / source.width);
                blurredPhoto = new RenderTexture(Mathf.Max(1, Mathf.RoundToInt(source.width * scale)),
                    Mathf.Max(1, Mathf.RoundToInt(source.height * scale)), 0);
                Graphics.Blit(source, blurredPhoto, blurMaterial);
                previousPhoto = source;
            }
            node.style.backgroundImage = Background.FromRenderTexture(blurredPhoto);
        }

        void DrawBoard()
        {
            var catalog = StoryCatalog.Instance;
            if (catalog == null || catalog.episodes.Count == 0) return;
            if (episode == null)
            {
                episode = StoryProgress.Current ?? catalog.episodes[0];
                chapter = episode.chapter;
            }
            var tabs = Clear(page, "chapters");
            for (int i = 0; i < catalog.chapters.Length; i++)
            {
                int index = i;
                AddButton(tabs, catalog.chapters[i], () =>
                {
                    chapter = index;
                    episode = catalog.episodes.Find(e => e.chapter == chapter);
                    DrawBoard();
                    FocusFirst(page, "chapter-" + index);
                }, "chapter-" + i, i == chapter);
            }
            var photos = Clear(page, "photos");
            var strand = AddBox(photos, "thread");
            strand.pickingMode = PickingMode.Ignore;
            var pins = new List<VisualElement>();
            strand.generateVisualContent += context => DrawString(strand, pins, context);
            VisualElement row = null;
            int position = 0;
            foreach (var entry in catalog.episodes)
            {
                if (entry.chapter != chapter) continue;
                if (position % 4 == 0) row = AddBox(photos, "row photo-row");
                var state = StoryProgress.StateOf(entry);
                bool redacted = state == StoryProgress.State.Sealed && entry.redacted;
                var ticket = AddButton(row, "", () =>
                {
                    episode = entry;
                    DrawBoard();
                    FocusFirst(page, entry.id);
                }, entry.id, entry == episode);
                ticket.AddToClassList("photo");
                ticket.tooltip = redacted ? "Redacted" : entry.title;
                ticket.style.rotate = new Rotate(new Angle(position % 2 == 0 ? -2f : 2f));
                var thumb = AddBox(ticket, "snapshot");
                if (!redacted) SetPicture(thumb, FindTrack(entry.trackId)?.thumbnail);
                var pin = AddBox(ticket, "pin");
                AddLabel(ticket, "EP " + entry.number.ToString("00") + " / " + state.ToString().ToUpperInvariant(), "micro");
                AddLabel(ticket, redacted ? "REDACTED" : entry.title, "photo-title");
                pins.Add(pin);
                ticket.RegisterCallback<GeometryChangedEvent>(_ => strand.MarkDirtyRepaint());
                position++;
            }
            var dossier = Clear(page, "case-file");
            if (episode != null)
            {
                var status = StoryProgress.StateOf(episode);
                bool sealedEpisode = status == StoryProgress.State.Sealed;
                bool redacted = sealedEpisode && episode.redacted;
                var storySummary = AddBox(dossier, "sf-story-summary");
                Heading(storySummary, "EP " + episode.number.ToString("00") + " / " + catalog.chapters[chapter], redacted ? "Redacted" : episode.title);
                AddLabel(storySummary, redacted ? "Close earlier episodes to unlock this file." : episode.synopsis);
                if (!redacted)
                {
                    var report = AddBox(dossier, "sf-case-values");
                    CaseLine(report, "Main goal", CaseBoardPanel.Goal(episode));
                    CaseLine(report, "Where", FindTrack(episode.trackId)?.displayName ?? episode.trackId);
                    CaseLine(report, "Pay", status == StoryProgress.State.Closed ? "PAID" : Money(episode.payout));
                    var prize = RaceCatalog.Instance?.cars.Find(c => c.id == episode.prizeCar);
                    if (prize != null) CaseLine(report, "Prize car", PlayerProfile.OwnsCar(prize) ? prize.displayName + " (WON)" : prize.displayName + " / win it");
                }
                var open = AddButton(dossier, sealedEpisode ? "Episode sealed" : status == StoryProgress.State.Closed ? "Replay episode" : "Open episode",
                    () => Go("brief"), "open-episode", primary: true);
                open.SetEnabled(status is StoryProgress.State.Open or StoryProgress.State.Closed);
                open.tooltip = redacted ? null : episode.kowalNote;
            }
            int gloss = Mathf.RoundToInt(StoryProgress.GlossShare * 100f);
            Meter(Clear(page, "feed-lean"), "Feed lean", "GLOSS " + gloss + "% / GRIT " + (100 - gloss) + "%", gloss / 100f);
            Meter(Clear(page, "case-strength"), "Case strength", StoryProgress.ClosedCount + " / " + catalog.episodes.Count + " CLOSED",
                (float)StoryProgress.ClosedCount / catalog.episodes.Count);
        }

        static void DrawString(VisualElement surface, List<VisualElement> pins, MeshGenerationContext context)
        {
            if (pins.Count < 2) return;
            var pen = context.painter2D;
            pen.lineWidth = 4f;
            pen.strokeColor = new Color32(155, 34, 22, 255);
            pen.BeginPath();
            pen.MoveTo(surface.WorldToLocal(pins[0].worldBound.center));
            for (int i = 1; i < pins.Count; i++) pen.LineTo(surface.WorldToLocal(pins[i].worldBound.center));
            pen.Stroke();
        }

        void DrawBrief()
        {
            if (episode == null) return;
            var track = FindTrack(episode.trackId);
            var stage = page.Q("brief-art");
            SetPicture(stage.Q("picture"), track?.thumbnail);
            stage.Q<Label>("caption").text = track?.displayName + " / " + track?.LengthLabel + " / " + episode.eventType;
            var top = Clear(page, "brief-head");
            Heading(top, "Tonight on Channel 13 / EP " + episode.number.ToString("00"), episode.title, "headline");
            AddLabel(top, "SLIM / “" + episode.slimLine + "”", "lede");
            var missions = Clear(page, "missions");
            var goal = AddBox(missions, "sheet");
            AddLabel(goal, "MAIN GOAL", "stamp");
            CaseLine(goal, CaseBoardPanel.Goal(episode), StoryProgress.IsClosed(episode.id) ? "PAID" : Money(episode.payout));
            var bonuses = AddBox(missions, "sheet");
            AddLabel(bonuses, "FEED BONUSES", "stamp");
            CaseLine(bonuses, "GLOSS", episode.glossBonus);
            CaseLine(bonuses, "GRIT", episode.gritBonus);
            var rival = AddBox(missions, "sheet");
            AddLabel(rival, "RIVAL / " + episode.Matchup, "stamp");
            var cast = RivalCast.Instance;
            var names = new List<string>();
            if (episode.opponents != null && cast != null)
                foreach (var id in episode.opponents)
                {
                    var who = cast.Find(id);
                    if (who != null) names.Add(who.name);
                }
            AddLabel(rival, names.Count > 0 ? string.Join(" / ", names) : episode.rival);
            if (!string.IsNullOrEmpty(episode.rivalLine)) AddLabel(rival, episode.rivalLine);
            var car = Clear(page, "brief-car");
            AddLabel(car, "YOUR CAR", "stamp");
            AddLabel(car, RaceSession.Car?.displayName ?? "", "amount");
        }

        void LaunchStory()
        {
            var entry = episode;
            if (entry == null || storyLaunching || StoryProgress.StateOf(entry) is not (StoryProgress.State.Open or StoryProgress.State.Closed)) return;
            storyLaunching = true;
            MenuSounds.Confirm();
            bool StartRace()
            {
                bool loading = StoryProgress.Play(entry);
                storyLaunching = loading;
                return loading;
            }
            void Ride()
            {
                if (previewCamera != null)
                {
                    previewCamera.targetTexture = null;
                    previewCamera.enabled = true;
                }
                if (!StoryLiftOff.Run(entry, StartRace)) StartRace();
            }
            if (!PreRaceTalk.Run(entry, Ride)) Ride();
        }

        static RaceCatalog.Track FindTrack(string id) => RaceCatalog.Instance?.tracks.Find(x => x.id == id);

        void CaseLine(VisualElement host, string left, string right)
        {
            var line = AddBox(host, "row between case-line");
            AddLabel(line, left);
            AddLabel(line, right, "amount");
        }

        void DrawCredits()
        {
            creditsPaused = GameSettings.ReducedMotion;
            creditTime = 0;
            page.Q<Button>("pause-roll").text = creditsPaused ? "Resume roll" : "Pause roll";
            var preset = Resources.Load<CreditsPreset>("SR_Credits");
            creditScroll = page.Q<ScrollView>("credit-rows");
            creditScroll.Clear();
            creditScroll.scrollOffset = Vector2.zero;
            if (beamTexture == null)
            {
                const int size = 64;
                beamTexture = new Texture2D(size, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var colours = new Color[size];
                for (int i = 0; i < size; i++)
                {
                    float mid = 1f - Mathf.Abs(2f * i / (size - 1) - 1f);
                    colours[i] = new Color(1f, .73f, .47f, mid * mid * .46f);
                }
                beamTexture.SetPixels(colours);
                beamTexture.Apply(false, true);
            }
            page.Q("beam").style.backgroundImage = new StyleBackground(beamTexture);
            if (preset == null) return;
            foreach (var section in preset.credits)
            {
                AddLabel(creditScroll, section.headerTitle, "credit-title");
                foreach (var item in section.items) AddLabel(creditScroll, item);
            }
            foreach (var mention in preset.mentions) AddLabel(creditScroll, mention.description);
            AddBox(creditScroll, "credit-tail");
        }

        void ToggleCredits()
        {
            creditsPaused = !creditsPaused;
            page.Q<Button>("pause-roll").text = creditsPaused ? "Resume roll" : "Pause roll";
        }

        void SeekCredits(float amount)
        {
            float limit = Mathf.Max(0, creditScroll.verticalScroller.highValue);
            creditScroll.scrollOffset = new Vector2(0f, Mathf.Clamp(creditScroll.scrollOffset.y + amount, 0f, limit));
        }

        void AdvanceCredits()
        {
            if (creditScroll == null || creditsPaused || openDialog != null) return;
            creditTime += Time.unscaledDeltaTime;
            if (!GameSettings.ReducedMotion)
                page.Q("beam").style.left = Length.Percent(Mathf.Lerp(-32, 80, .5f - .5f * Mathf.Cos(creditTime * .43f)));
            SeekCredits(Time.unscaledDeltaTime * 42f);
        }
    }
}
