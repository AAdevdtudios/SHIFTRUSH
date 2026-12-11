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
            var copy = RaceEventPresentation.For(evt);
            var venues = page.Q<ScrollView>("venues");
            var roster = page.Q<ScrollView>("event-roster");
            if (!venuesReady)
            {
                for (int i = 0; i < catalog.tracks.Count; i++)
                {
                    int index = i;
                    var venue = catalog.tracks[i];
                    AddButton(venues.contentContainer, venue.displayName, () =>
                    {
                        RaceSession.TrackIndex = index;
                        DrawTracks();
                    }, "venue-" + index);
                }
                WireVenueRail(venues);
                foreach (RaceEventType type in Enum.GetValues(typeof(RaceEventType)))
                {
                    var entry = AddButton(roster.contentContainer, "", () =>
                    {
                        QuickRaceRules.QuickEvent = type;
                        DrawTracks();
                    }, "event-" + (int)type);
                    AddLabel(entry, ((int)type + 1).ToString("00"), "event-roster-number");
                    AddLabel(entry, EventBoardName(type), "event-roster-name");
                }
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
            foreach (RaceEventType type in Enum.GetValues(typeof(RaceEventType)))
                roster.Q("event-" + (int)type).EnableInClassList("selected", type == evt);

            page.Q<Label>("event-car").text = "SETUP FOR " + (RaceSession.Car?.displayName ?? "").ToUpperInvariant();
            page.Q<Label>("venue-count").text = (RaceSession.TrackIndex + 1).ToString("00") + " / " + catalog.tracks.Count.ToString("00");
            var stage = page.Q("map-stage");
            SetBlurredPhoto(stage.Q("picture"), track.thumbnail);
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
                TrackChoice(settings, "LAPS", quickLaps == 0 ? "Track default" : quickLaps.ToString(), "laps", () => quickLaps = (quickLaps + 1) % 6);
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
            AddLabel(plate, copy.kind.ToUpperInvariant(), "stamp");
            AddLabel(plate, EventBoardName(evt), "event-ticket-title");
            AddLabel(detail, copy.goal, "event-goal");
            AddLabel(detail, rules.blurb, "event-detail");
            EventSpec(detail, "TRAFFIC", rules.traffic ? "On" : "Off");
            EventSpec(detail, "PICKUPS", rules.pickups ? "On" : "Off");
            AddLabel(detail, copy.reward, "event-detail");
            var action = Clear(page, "track-action");
            AddButton(action, rules.rivals == 0 ? "START RUN" : "START RACE", () => MenuRouter.StartQuickRace(quickLaps, quickRivals), "start-race", primary: true);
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
            bool locked = evt == RaceEventType.PowerCut;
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
                if (position % 2 == 0) row = AddBox(photos, "row photo-row");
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
                Heading(dossier, "EP " + episode.number.ToString("00") + " / " + catalog.chapters[chapter], redacted ? "Redacted" : episode.title);
                AddLabel(dossier, redacted ? "Close earlier episodes to unlock this file." : episode.synopsis);
                if (!redacted)
                {
                    AddLabel(dossier, episode.kowalNote);
                    CaseLine(dossier, "Main goal", CaseBoardPanel.Goal(episode));
                    CaseLine(dossier, "Where", FindTrack(episode.trackId)?.displayName ?? episode.trackId);
                    CaseLine(dossier, "Pay", status == StoryProgress.State.Closed ? "PAID" : Money(episode.payout));
                    var prize = RaceCatalog.Instance?.cars.Find(c => c.id == episode.prizeCar);
                    if (prize != null) CaseLine(dossier, "Prize car", PlayerProfile.OwnsCar(prize) ? prize.displayName + " (WON)" : prize.displayName + " / win it");
                }
                AddButton(dossier, sealedEpisode ? "Episode sealed" : status == StoryProgress.State.Closed ? "Replay episode" : "Open episode",
                    () => Go("brief"), "open-episode", primary: true).SetEnabled(status is StoryProgress.State.Open or StoryProgress.State.Closed);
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
            SetPicture(page.Q("credits-art"), FindTrack("downtown")?.thumbnail);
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
