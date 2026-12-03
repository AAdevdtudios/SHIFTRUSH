using System;
using ShiftRush.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ShiftRush.UI
{
    public partial class IllegalPrintMenu
    {
        RectTransform tracks;
        TMP_Text trackTitle, trackInfo, trackDetails, heat, ride;
        RawImage trackPhoto;
        Image route;
        Material photoBlur;
        ScrollRect trackRail;
        PrintMenuButton[] trackTickets;

        void BuildHome()
        {
            var old = Content("Home Panel");
            if (old == null) return;
            Hide(old, "Logo");
            var home = Layer(old, "Illegal Print Home");
            PaperBox(home, "Race flyer", 48, 116, 577, 536, () => Sheet);
            Band(home, "Red registration rule", 73, 149, 524, 9, () => Accent);
            Label(home, "Broadcast run", "NIGHT EDITION    /    LIVE", 76, 174, 515, 45, 24, monoFont, () => Accent);
            Label(home, "Title", "GRIP PRO", 72, 219, 524, 117, 118, titleFont, () => Ink);
            Label(home, "Channel", "CHANNEL 13", 74, 331, 525, 97, 91, titleFont, () => Ink);
            Label(home, "Flyer caption", "The underground league is live.", 80, 434, 501, 52, 32, bodyFont, () => Ink);
            Action(home, "BROWSE TRACKS    /    T  OR  X", 80, 517, 511, 65, router.OpenTracks, true);
            Band(home, "Cut line", 80, 602, 511, 3, () => Accent);
            Label(home, "Home hints", "ARROWS / D-PAD  MOVE     ENTER / A  SELECT", 82, 610, 510, 34, 17, monoFont, () => Ink);
        }

        void BuildTracks()
        {
            var old = Content(MenuRouter.Tracks);
            if (old == null) return;
            foreach (Transform child in old) child.gameObject.SetActive(false);
            var legacy = old.parent.GetComponent<TrackSelectPanel>();
            if (legacy != null) legacy.enabled = false;
            tracks = Layer(old, "Illegal Print Tracks");
            Band(tracks, "Paper sheet", 0, 0, 1920, 1080, () => Sheet);
            PaperBox(tracks, "Route window", 48, 114, 1228, 623, () => Night);

            var imageRect = At(tracks, "Track photograph", 52, 118, 1220, 615);
            trackPhoto = imageRect.gameObject.AddComponent<RawImage>();
            trackPhoto.raycastTarget = false;
            var shader = Resources.Load<Shader>("SR_PrintPhotoBlur");
            if (shader != null)
            {
                photoBlur = new Material(shader);
                trackPhoto.material = photoBlur;
            }
            Band(tracks, "Photograph ink wash", 52, 118, 1220, 615, () => new Color(.11f, .07f, .10f, .42f));
            route = Band(tracks, "Sharp course route", 96, 149, 1132, 522, () => new Color32(255, 243, 218, 255));
            route.preserveAspect = true;
            var outline = route.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color32(24, 15, 21, 255);
            outline.effectDistance = new Vector2(2f, -2f);
            Band(tracks, "Route caption paper", 74, 671, 340, 42, () => Card);
            trackInfo = Label(tracks, "Route caption", "", 88, 671, 316, 42, 19, monoFont, () => Ink);

            PaperBox(tracks, "Race entry", 1304, 114, 568, 861, () => Card);
            Label(tracks, "Race entry stamp", "QUICK RACE  /  VENUE", 1333, 139, 490, 42, 22, monoFont, () => Accent);
            trackTitle = Label(tracks, "Venue name", "", 1332, 183, 506, 160, 75, titleFont, () => Ink, TextAlignmentOptions.TopLeft);
            Band(tracks, "Track rule", 1333, 351, 507, 3, () => Ink);
            trackDetails = Label(tracks, "Track notes", "", 1333, 370, 504, 153, 30, bodyFont, () => Ink, TextAlignmentOptions.TopLeft);
            Label(tracks, "Heat label", "HEAT", 1333, 555, 490, 35, 21, monoFont, () => Accent);
            Action(tracks, "<", 1333, 604, 62, 54, () => SetHeat(-1));
            Action(tracks, ">", 1776, 604, 64, 54, () => SetHeat(1));
            heat = Label(tracks, "Heat level", "", 1403, 599, 365, 65, 40, titleFont, () => Ink, TextAlignmentOptions.Center);
            ride = Label(tracks, "Grid car", "", 1334, 709, 501, 57, 25, bodyFont, () => Ink);
            Action(tracks, "START RACE", 1334, 790, 504, 76, router.QuickRace, true);
            Action(tracks, "BACK", 1334, 890, 159, 49, router.Back);

            PaperBox(tracks, "Track catalogue", 48, 759, 1228, 216, () => Card);
            Label(tracks, "Catalogue header", "VENUES    /    SCROLL TO BROWSE", 74, 780, 755, 32, 20, monoFont, () => Accent);
            Action(tracks, "<", 1136, 777, 47, 37, () => ScrollTrackRail(-1));
            Action(tracks, ">", 1195, 777, 47, 37, () => ScrollTrackRail(1));
            trackRail = Rail(tracks, "Venue scroll", 73, 828, 1176, 119, true);
            var catalogue = RaceCatalog.Instance;
            int count = catalogue != null ? catalogue.tracks.Count : 0;
            trackTickets = new PrintMenuButton[count];
            const float stride = 237f;
            trackRail.content.sizeDelta = new Vector2(count * stride, 0);
            for (int i = 0; i < count; i++)
            {
                int index = i;
                var track = catalogue.tracks[i];
                string caption = track.displayName.ToUpperInvariant() + "\n" + track.LengthLabel;
                trackTickets[i] = RailAction(trackRail, caption, i * stride + 5f, 224f, () => PickTrack(index));
            }
            BottomHint(tracks, "MOUSE  CLICK / SCROLL");
            RefreshTracks();
        }

        void PickTrack(int index)
        {
            RaceSession.TrackIndex = index;
            RefreshTracks();
            MenuSounds.Shift();
        }

        void SetHeat(int step)
        {
            Difficulty.Chosen = Mathf.Clamp(Difficulty.Chosen + step, 0, Difficulty.Labels.Length - 1);
            RefreshTracks();
            MenuSounds.Tick();
        }

        void ScrollTrackRail(int step)
        {
            if (trackRail == null) return;
            float width = Mathf.Max(0, trackRail.content.rect.width - trackRail.viewport.rect.width);
            var pos = trackRail.content.anchoredPosition;
            pos.x = Mathf.Clamp(pos.x - step * 237f, -width, 0);
            trackRail.StopMovement();
            trackRail.content.anchoredPosition = pos;
        }

        void RefreshTracks()
        {
            var track = RaceSession.Track;
            if (track == null || trackTitle == null) return;
            trackTitle.text = track.displayName.ToUpperInvariant();
            trackInfo.text = "ROUTE TRACE    /    " + track.LengthLabel;
            trackDetails.text = track.description;
            heat.text = Difficulty.Labels[Difficulty.Chosen];
            ride.text = "GRID CAR   /   " + (RaceSession.Car?.displayName.ToUpperInvariant() ?? "ZEPHYR");
            route.sprite = track.map;
            route.enabled = track.map != null;
            SetTrackPhoto(trackPhoto, track.thumbnail, 1220f / 615f);
            for (int i = 0; i < trackTickets.Length; i++)
            {
                var ticket = trackTickets[i];
                SetTicket(ticket, i == RaceSession.TrackIndex);
            }
            if (RaceSession.TrackIndex < trackTickets.Length) Reveal(trackTickets[RaceSession.TrackIndex]);
        }

        void SetTicket(PrintMenuButton ticket, bool selected)
        {
            var image = (Image)ticket.targetGraphic;
            var label = ticket.GetComponentInChildren<TMP_Text>();
            Func<Color> background = selected ? () => Accent : () => Card;
            Func<Color> type = selected ? () => AccentInk : () => Ink;
            palette[image] = background;
            palette[label] = type;
            image.color = background();
            label.color = type();
        }

        static void SetTrackPhoto(RawImage img, Sprite photo, float aspect)
        {
            img.enabled = photo != null;
            if (photo == null) return;
            img.texture = photo.texture;
            var source = photo.textureRect;
            float cropX = Mathf.Min(1f, aspect / (source.width / source.height));
            float cropY = Mathf.Min(1f, (source.width / source.height) / aspect);
            img.uvRect = new Rect(
                (source.x + source.width * (1f - cropX) * .5f) / photo.texture.width,
                (source.y + source.height * (1f - cropY) * .5f) / photo.texture.height,
                source.width * cropX / photo.texture.width, source.height * cropY / photo.texture.height);
        }

        ScrollRect Rail(Transform parent, string name, float x, float y, float w, float h, bool horizontal)
        {
            var frame = At(parent, name, x, y, w, h);
            var image = frame.gameObject.AddComponent<Image>();
            image.color = Color.clear;
            var scroll = frame.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = frame;
            frame.gameObject.AddComponent<RectMask2D>();
            scroll.content = At(frame, "Tickets", 0, 0, horizontal ? 0 : 1920, horizontal ? 1080 : 0);
            scroll.content.pivot = new Vector2(0, 1);
            scroll.horizontal = horizontal;
            scroll.vertical = !horizontal;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 75f;
            return scroll;
        }

        PrintMenuButton RailAction(ScrollRect rail, string copy, float offset, float span, UnityEngine.Events.UnityAction run)
        {
            var b = Action(rail.content, copy, 0, 0, 1920, 1080, run);
            var rect = (RectTransform)b.transform;
            bool row = rail.horizontal;
            rect.anchorMin = new Vector2(0, row ? 0 : 1);
            rect.anchorMax = new Vector2(row ? 0 : 1, 1);
            rect.pivot = new Vector2(0, 1);
            rect.sizeDelta = row ? new Vector2(span, -12) : new Vector2(-12, span);
            rect.anchoredPosition = row ? new Vector2(offset, -6) : new Vector2(6, -offset);
            return b;
        }

        void OnDestroy()
        {
            if (photoBlur != null) Destroy(photoBlur);
            if (creditsBeamTexture != null) Destroy(creditsBeamTexture);
        }
    }
}
