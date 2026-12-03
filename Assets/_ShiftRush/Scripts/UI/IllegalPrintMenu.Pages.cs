using Michsky.UI.Heat;
using ShiftRush.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ShiftRush.UI
{
    public partial class IllegalPrintMenu
    {
        ScrollRect creditsRoll;
        RectTransform creditsBeam;
        Texture2D creditsBeamTexture;
        TMP_Text creditsToggle;
        bool creditsPaused;
        float creditsSeconds;

        void DressSplash()
        {
            var content = main.parent.Find("Splash Screen/Content");
            if (content == null) return;
            var logo = content.Find("Logo Holder");
            if (logo != null)
            {
                InkText(logo.Find("Grip Pro Title"), () => Ivory);
                InkText(logo.Find("Title Echo"), () => Red);
                Band(logo, "Print registration rule", 675, -155, 570, 42, () => Rust);
                Label(logo, "Channel stamp", "CHANNEL 13  /  NIGHT EDITION", 650, -455, 620, 280, 24,
                    monoFont, () => Ivory, TextAlignmentOptions.Center);
            }
            var prompt = content.Find("PAK Label/Content");
            InkText(prompt?.Find("Start Text"), () => Ivory);
            InkText(prompt?.Find("End Text"), () => Ivory);
            InkText(prompt?.Find("Key Text/Key Text"), () => Rust);
        }

        void DressExistingScreens()
        {
            var story = Content(MenuRouter.Story);
            if (story != null)
            {
                ReserveMast(story);
                story.localScale = Vector3.one * .89f;
                CompactCaseRows(story);
                InkImage(story.Find("Board"), () => Sheet);
                InkImage(story.Find("Open File"), () => Card);
                foreach (var name in new[] { "Subject", "Act", "Chapter 1", "Chapter 2", "Chapter 3" }) InkText(story.Find(name), () => Ink);
                InkImage(story.Find("Stamp"), () => Accent);
                InkText(story.Find("Stamp/Label"), () => AccentInk);
                var file = story.Find("Open File");
                if (file != null)
                    foreach (var t in file.GetComponentsInChildren<TMP_Text>(true))
                        if (t.GetComponentInParent<Button>() == null) SetInk(t, () => Ink);
                InkText(story.Find("Open File/Kowal Note/Title"), () => DarkInk);
                InkText(story.Find("Open File/Kowal Note/Text"), () => DarkInk);
                Hide(story, "Hotkeys");
            }
            var briefing = Content(MenuRouter.Briefing);
            if (briefing != null)
            {
                ReserveMast(briefing);
                briefing.localScale = Vector3.one * .91f;
                Hide(briefing, "Hotkeys");
                InkImage(briefing.Find("Background"), () => Sheet);
                InkImage(briefing.Find("Slab"), () => Card);
                Hide(briefing, "Title Echo");
                foreach (var name in new[] { "Tonight", "Episode", "Title", "Slim Name", "Slim Line", "Run Title", "Run Note" })
                    InkText(briefing.Find(name), () => Ink);
                InkImage(briefing.Find("Go Live"), () => Accent);
                InkImage(briefing.Find("Go Shadow"), () => DarkInk);
                InkText(briefing.Find("Go Live/Label"), () => AccentInk);
            }
            var settings = Content(MenuRouter.Settings);
            if (settings != null)
            {
                ReserveMast(settings);
                Hide(settings, "Header Echo");
                var sheet = Band(settings, "Printed settings background", 0, 0, 1920, 1080, () => Sheet);
                sheet.transform.SetAsFirstSibling();
                InkText(settings.Find("Header"), () => Ink);
                InkText(settings.Find("Channel Tag"), () => Accent);
                var window = settings.Find("Panel Content");
                if (window != null)
                {
                    foreach (var image in window.GetComponentsInChildren<Image>(true))
                    {
                        if (image.color.a < .45f || image.sprite != null || image.GetComponentInParent<Slider>() != null) continue;
                        if (image.color.maxColorComponent < .28f) SetInk(image, () => Night);
                    }
                }
            }
            var driver = Content(MenuRouter.Garage)?.Find("Driver Mode");
            if (driver != null)
            {
                var backing = Layer(driver, "Printed wardrobe");
                backing.SetAsFirstSibling();
                PaperBox(backing, "Wardrobe heading", 48, 111, 642, 77, () => Sheet);
                Label(backing, "Wardrobe title", "GRIP PRO  /  DRIVER FIT", 75, 111, 598, 77, 54, titleFont, () => Ink);
                Band(backing, "Wardrobe rail", 42, 211, 502, 741, () => Night);
                Band(backing, "Fit read backing", 1333, 211, 539, 741, () => Night);
                Band(backing, "Wardrobe rule", 48, 967, 1824, 3, () => Accent);
                Band(backing, "Footer paper", 48, 1003, 1824, 53, () => Sheet);
                Hide(driver, "Hint");
                Label(backing, "Wardrobe controls", "TAB / X  GROUP    ARROWS / D-PAD  BROWSE    Q E / LT RT  COLOUR    ENTER / A  WEAR    C / VIEW  CAR    ESC / B  BACK",
                    59, 1006, 1800, 45, 17, monoFont, () => Ink);
            }
        }

        static void ReserveMast(RectTransform content)
        {
            var max = content.anchorMax;
            content.anchorMax = new Vector2(max.x, Mathf.Min(max.y, .91f));
        }

        static void CompactCaseRows(RectTransform story)
        {
            const float spacing = .88f;
            const float top = -120f;
            foreach (Transform child in story)
            {
                if (!(child is RectTransform row) || (!row.name.StartsWith("Episode ") && !row.name.StartsWith("Chapter "))) continue;
                var pos = row.anchoredPosition;
                row.anchoredPosition = new Vector2(pos.x, top + (pos.y - top) * spacing);
            }
            if (!(story.Find("Red String") is RectTransform strands)) return;
            strands.pivot = new Vector2(.5f, 1f);
            strands.offsetMin = strands.offsetMax = new Vector2(0f, top * (1f - spacing));
            strands.localScale = new Vector3(1f, spacing, 1f);
        }

        void SetInk(Graphic graphic, System.Func<Color> paint)
        {
            if (graphic == null) return;
            palette[graphic] = paint;
            graphic.color = paint();
        }

        void InkImage(Transform obj, System.Func<Color> paint) => SetInk(obj?.GetComponent<Image>(), paint);
        void InkText(Transform obj, System.Func<Color> paint) => SetInk(obj?.GetComponent<TMP_Text>(), paint);

        public void OpenQuit()
        {
            StartPopup("Quit confirmation");
            PaperBox(popup, "Sign off card", 510, 315, 900, 407, () => Card);
            Label(popup, "Station stamp", "CH 13   /   SIGN OFF", 567, 359, 780, 51, 23, monoFont, () => Accent);
            Label(popup, "Quit title", "LEAVE THE GARAGE?", 565, 416, 780, 97, 76, titleFont, () => Ink);
            Label(popup, "Quit copy", "Return to the desktop. Your settings are saved.", 568, 517, 780, 67, 32, bodyFont, () => Ink);
            var stay = Action(popup, "STAY", 568, 620, 270, 60, () => ClosePopup(), true);
            Action(popup, "QUIT", 857, 620, 270, 60, router.Quit);
            UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(stay.gameObject);
        }

        public void OpenCredits()
        {
            StartPopup("Illegal Print Credits");
            creditsPaused = false;
            creditsSeconds = 0f;
            var backdrop = Band(popup, "End of transmission", 48, 108, 1824, 877, () => Night).rectTransform;
            backdrop.gameObject.AddComponent<RectMask2D>();
            var camera = Layer(backdrop, "Night city plate").gameObject.AddComponent<RawImage>();
            camera.raycastTarget = false;
            var catalogue = RaceCatalog.Instance;
            SetTrackPhoto(camera, catalogue?.tracks.Find(x => x.id == "downtown")?.thumbnail, 1816f / 869f);
            Band(backdrop, "Credits night wash", 0, 0, 1920, 1080, () => new Color(.1f, .035f, .09f, .68f));
            var beam = At(backdrop, "Headlight sweep", -230, -180, 430, 1440).gameObject.AddComponent<RawImage>();
            beam.raycastTarget = false;
            beam.texture = HeadlightGradient();
            beam.color = new Color(1f, .73f, .44f, .35f);
            creditsBeam = beam.rectTransform;
            creditsBeam.localRotation = Quaternion.Euler(0, 0, -18);
            Band(popup, "Roll ink", 82, 145, 1013, 792, () => new Color(.11f, .07f, .09f, .92f));
            PaperBox(popup, "Crew flyer", 1159, 373, 646, 321, () => Card);
            Label(popup, "Roll stamp", "CHANNEL 13  /  END OF BROADCAST", 1201, 411, 572, 49, 21, monoFont, () => Accent);
            Label(popup, "Credits heading", "THE CREW", 1200, 469, 569, 110, 90, titleFont, () => Ink);
            var close = Action(popup, "BACK TO MENU", 1202, 603, 306, 57, () => ClosePopup(), true);
            creditsToggle = Action(popup, "PAUSE ROLL", 106, 164, 206, 53, ToggleCredits).GetComponentInChildren<TMP_Text>();
            Action(popup, "EARLIER", 331, 164, 147, 53, () => SeekCredits(-.18f));
            Action(popup, "LATER", 498, 164, 147, 53, () => SeekCredits(.18f));
            Action(popup, "RESTART", 666, 164, 154, 53, () => SeekCredits(0f));
            creditsRoll = Rail(popup, "Credit roll", 108, 244, 965, 667, false);
            var data = Resources.Load<CreditsPreset>("SR_Credits");
            float cursor = 34;
            if (data != null)
            {
                foreach (var section in data.credits)
                {
                    CreditLine(section.headerTitle.ToUpperInvariant(), ref cursor, 49, 37, () => Rust, titleFont);
                    foreach (var item in section.items) CreditLine(item, ref cursor, 39, 29, () => Ivory, bodyFont);
                    cursor += 30;
                }
                foreach (var mention in data.mentions) CreditLine(mention.description, ref cursor, 60, 27, () => Ivory, bodyFont);
            }
            creditsRoll.content.sizeDelta = new Vector2(0, cursor + 240);
            Canvas.ForceUpdateCanvases();
            creditsRoll.verticalNormalizedPosition = 1f;
            UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(close.gameObject);
            BottomHint(popup, "MOUSE  SCROLL CREDITS");
        }

        Texture2D HeadlightGradient()
        {
            if (creditsBeamTexture != null) return creditsBeamTexture;
            const int width = 64;
            creditsBeamTexture = new Texture2D(width, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < width; x++)
            {
                float centre = 1f - Mathf.Abs(2f * x / (width - 1) - 1f);
                creditsBeamTexture.SetPixel(x, 0, new Color(1, 1, 1, centre * centre));
            }
            creditsBeamTexture.Apply(false, true);
            return creditsBeamTexture;
        }

        void CreditLine(string copy, ref float position, float height, float textSize, System.Func<Color> ink, TMP_FontAsset font)
        {
            var text = Label(creditsRoll.content, "Credit line", copy, 0, 0, 1920, 1080, textSize, font, ink);
            var rt = text.rectTransform;
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0, 1);
            rt.sizeDelta = new Vector2(-55, height);
            rt.anchoredPosition = new Vector2(22, -position);
            position += height;
        }

        void ToggleCredits()
        {
            if (creditsRoll == null) return;
            if (creditsPaused && creditsRoll.verticalNormalizedPosition < .002f) SeekCredits(0f);
            creditsPaused = !creditsPaused;
            creditsToggle.text = creditsPaused ? "RESUME ROLL" : "PAUSE ROLL";
        }

        void SeekCredits(float delta)
        {
            creditsRoll.StopMovement();
            creditsRoll.verticalNormalizedPosition = delta == 0 ? 1f : Mathf.Clamp01(creditsRoll.verticalNormalizedPosition - delta);
        }

        void UpdateCredits()
        {
            if (creditsRoll == null || creditsPaused || GameSettings.ReducedMotion) return;
            creditsSeconds += Time.unscaledDeltaTime;
            if (creditsBeam != null) creditsBeam.anchoredPosition = new Vector2(
                Mathf.SmoothStep(0f, creditsBeam.parent.GetComponent<RectTransform>().rect.width * 1.1f,
                    .5f + .5f * Mathf.Sin(creditsSeconds * .42f - 1.57f)), 0f);
            var content = creditsRoll.content;
            float range = content.rect.height - creditsRoll.viewport.rect.height;
            if (range > 0 && Mathf.Abs(creditsRoll.velocity.y) < 2f)
            {
                creditsRoll.verticalNormalizedPosition = Mathf.Max(0, creditsRoll.verticalNormalizedPosition - Time.unscaledDeltaTime * 43f / range);
                if (creditsRoll.verticalNormalizedPosition <= 0) ToggleCredits();
            }
        }
    }
}
