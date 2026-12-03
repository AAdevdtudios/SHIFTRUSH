using System;
using System.Collections.Generic;
using Michsky.UI.Heat;
using ShiftRush.Core;
using ShiftRush.Race;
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
        int quickLaps, quickRivals;

        void DrawTracks()
        {
            var catalog = RaceCatalog.Instance;
            var track = RaceSession.Track;
            if (catalog == null || track == null) return;
            var scroll = page.Q<ScrollView>("venues");
            if (!venuesReady)
            {
                for (int i = 0; i < catalog.tracks.Count; i++)
                {
                    int index = i;
                    var entry = catalog.tracks[i];
                    AddButton(scroll.contentContainer, TicketText(entry.displayName, entry.LengthLabel), () =>
                    {
                        RaceSession.TrackIndex = index;
                        DrawTracks();
                    }, "venue-" + i);
                }
                venuesReady = true;
            }
            for (int i = 0; i < catalog.tracks.Count; i++)
                scroll.Q("venue-" + i).EnableInClassList("selected", i == RaceSession.TrackIndex);
            var id = (RaceSession.TrackIndex + 1).ToString("00") + " / " + catalog.tracks.Count.ToString("00");
            page.Q<Label>("venue-count").text = id;
            var stage = page.Q("map-stage");
            SetBlurredPhoto(stage.Q("picture"), track.thumbnail);
            SetPicture(stage.Q("route"), track.map);
            stage.Q<Label>("caption").text = (track.map != null ? "Route trace / " : "Venue / ") + track.LengthLabel;

            var detail = Clear(page, "track-details");
            Heading(detail, "Venue " + id, track.displayName);
            AddLabel(detail, track.description);
            var rule = AddBox(detail, "setting-row row between");
            AddLabel(rule, "FORMAT", "stamp");
            AddLabel(rule, "Circuit", "label");
            TrackChoice(detail, "LAPS", quickLaps == 0 ? "Track default" : quickLaps.ToString(), "laps", () => quickLaps = (quickLaps + 1) % 6);
            var rivals = RivalField.Load();
            int field = rivals?.rivals.Count ?? 0;
            if (field > 0)
            {
                if (quickRivals == 0) quickRivals = field;
                TrackChoice(detail, "RIVALS", quickRivals.ToString(), "rivals", () => quickRivals = quickRivals % field + 1);
            }
            var heat = Mathf.Clamp(Difficulty.Chosen, 0, Difficulty.Labels.Length - 1);
            var heatRow = AddBox(detail, "row between setting-row");
            AddLabel(heatRow, "HEAT", "stamp");
            AddButton(heatRow, Difficulty.Labels[heat], () =>
            {
                Difficulty.Chosen = (heat + 1) % Difficulty.Labels.Length;
                DrawTracks();
                FocusFirst(page, "heat");
            }, "heat");
            if (field > 0)
            {
                var names = new List<string>();
                for (int i = 0; i < quickRivals && i < field; i++) names.Add(rivals.rivals[i].name.ToUpperInvariant());
                AddLabel(detail, string.Join(" / ", names), "micro");
            }
            var action = AddBox(Clear(page, "track-action"), "row between");
            AddLabel(action, RaceSession.Car?.displayName ?? "", "amount");
            AddButton(action, "Start Race", () => MenuRouter.StartQuickRace(quickLaps, quickRivals), "start-race", primary: true);
        }

        void TrackChoice(VisualElement detail, string title, string value, string id, Action change)
        {
            var row = AddBox(detail, "setting-row row between");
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
