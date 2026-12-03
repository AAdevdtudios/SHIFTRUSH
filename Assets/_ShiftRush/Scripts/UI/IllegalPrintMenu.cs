using System;
using System.Collections.Generic;
using ShiftRush.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ShiftRush.UI
{
    /// <summary>Mounts the Illegal Print menu on the existing scene and keeps its screens connected to the game.</summary>
    public partial class IllegalPrintMenu : MonoBehaviour
    {
        const string PaperKey = "GripPro.MenuPaper";
        static readonly Color DarkInk = new Color32(31, 22, 23, 255);
        static readonly Color Red = new Color32(146, 35, 32, 255);
        static readonly Color Night = new Color32(29, 23, 27, 255);
        static readonly Color Ivory = new Color32(245, 230, 205, 255);
        static readonly Color Rust = new Color32(239, 141, 111, 255);
        readonly Dictionary<Graphic, Func<Color>> palette = new Dictionary<Graphic, Func<Color>>();
        readonly List<PrintMenuButton> buttons = new List<PrintMenuButton>();
        MenuRouter router;
        Transform main;
        RectTransform mast, popupLayer, popup, activeView;
        TMP_FontAsset titleFont, bodyFont, monoFont;
        TMP_Text hype, watching, posts, lean, paperText, feedPaperText;
        TheFeed feed;
        CanvasGroup modalBackground;
        GameObject previousFocus;
        bool backgroundWasInteractive;
        bool feedOpen, popupBackHeld;
        int paper, lastBackFrame = -1;
        float feedTick;
        Vector2 pastStick;
        string mountedPanel;

        Color Sheet => paper == 2 ? Night : paper == 1 ? Ivory : new Color32(207, 188, 154, 255);
        Color Card => paper == 2 ? new Color32(55, 42, 42, 255) : paper == 1 ? new Color32(251, 240, 218, 255) : new Color32(225, 209, 179, 255);
        Color Ink => paper == 2 ? Ivory : DarkInk;
        Color Accent => paper == 2 ? Rust : Red;
        Color AccentInk => paper == 2 ? Night : Ivory;

        public static IllegalPrintMenu Attach(MenuRouter owner)
        {
            var canvas = owner.GetComponentInParent<Canvas>();
            var content = canvas != null ? canvas.transform.Find("Main Content") : null;
            if (content == null || content.Find("Home Panel/Content") == null) return null;
            var menu = owner.gameObject.AddComponent<IllegalPrintMenu>();
            menu.Mount(owner, content);
            return menu;
        }

        void Mount(MenuRouter owner, Transform content)
        {
            router = owner;
            main = content;
            paper = Mathf.Clamp(PlayerPrefs.GetInt(PaperKey, 0), 0, 2);
            var texts = content.GetComponentsInChildren<TMP_Text>(true);
            titleFont = FindFont(texts, "BigShouldersDisplay-Black");
            bodyFont = FindFont(texts, "BarlowCondensed-SemiBold");
            monoFont = FindFont(texts, "JetBrainsMono-Medium");
            feed = content.Find("Home Panel").GetComponentInChildren<TheFeed>(true);
            DressSplash();
            BuildHome();
            BuildGarage();
            BuildTracks();
            DressExistingScreens();
            mast = Layer(main, "Illegal Print Masthead");
            DrawMast();
            popupLayer = Layer(main, "Illegal Print Dialogs");
            ScreenChanged(MenuRouter.Home);
        }

        static TMP_FontAsset FindFont(TMP_Text[] texts, string prefix)
        {
            foreach (var label in texts)
                if (label.font != null && label.font.name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return label.font;
            return TMP_Settings.defaultFontAsset;
        }

        void DrawMast()
        {
            PaperBox(mast, "Mast strip", 48, 27, 1824, 62, () => Sheet);
            Band(mast, "Rule", 48, 90, 1824, 3, () => Ink);
            Label(mast, "Channel stamp", "CH 13   /   RAZORBILL PRINT", 72, 28, 625, 62, 24, monoFont, () => Accent);
            hype = Label(mast, "Hype balance", "", 1081, 28, 218, 62, 23, monoFont, () => Ink, TextAlignmentOptions.MidlineRight);
            watching = Label(mast, "Viewers", "", 1316, 28, 203, 62, 18, monoFont, () => Ink, TextAlignmentOptions.Center);
            Action(mast, "F / MENU   FEED +", 1534, 35, 161, 46, OpenFeed);
            var theme = Action(mast, PaperName(), 1708, 35, 147, 46, CyclePaper);
            paperText = theme.GetComponentInChildren<TMP_Text>();
        }

        string PaperName() => paper == 2 ? "PAPER / NIGHT" : paper == 1 ? "PAPER / LIGHT" : "PAPER / DIM";

        void CyclePaper()
        {
            paper = (paper + 1) % 3;
            PlayerPrefs.SetInt(PaperKey, paper);
            PlayerPrefs.Save();
            paperText.text = PaperName();
            if (feedPaperText != null) feedPaperText.text = PaperName();
            foreach (var pair in palette) if (pair.Key != null) pair.Key.color = pair.Value();
            foreach (var button in buttons) if (button != null) button.RefreshInk(Ink, Accent);
            UpdateGarageTabs();
            MenuSounds.Shift();
        }

        RectTransform Content(string panel)
        {
            return main.Find(panel + "/Content") as RectTransform;
        }

        public void ScreenChanged(string screen)
        {
            ClosePopup();
            mountedPanel = screen;
            activeView = null;
            if (screen == MenuRouter.Garage) { activeView = garage; OpenGarageView(); }
            if (screen == MenuRouter.Tracks) { activeView = tracks; RefreshTracks(); }
            SyncFeed();
            EventSystem.current?.SetSelectedGameObject(null);
        }

        void SyncFeed()
        {
            if (hype != null) hype.text = PlayerProfile.Hype.ToString("N0") + " HYPE";
            if (watching != null && feed != null) watching.text = (feed.Viewers / 1000f).ToString("0.0") + "K WATCHING";
            if (!feedOpen || posts == null) return;
            var messages = feed != null ? feed.RecentPosts : null;
            posts.text = messages != null && messages.Count > 0 ? string.Join("\n\n", messages) : "Waiting for the next transmission.";
            int gloss = Mathf.RoundToInt(StoryProgress.GlossShare * 100f);
            lean.text = $"GLOSS  {gloss}%      GRIT  {100 - gloss}%";
        }

        void OpenFeed()
        {
            if (feedOpen) { ClosePopup(); return; }
            StartPopup("The Feed");
            feedOpen = true;
            PaperBox(popup, "Feed printout", 1244, 107, 628, 648, () => Card);
            Label(popup, "Feed title", "THE FEED", 1272, 130, 415, 72, 63, titleFont, () => Ink);
            lean = Label(popup, "Fan lean", "", 1275, 205, 565, 42, 22, monoFont, () => Accent);
            Band(popup, "Feed rule", 1273, 251, 567, 3, () => Ink);
            posts = Label(popup, "Recent live posts", "", 1275, 270, 555, 458, 25, bodyFont, () => Ink, TextAlignmentOptions.TopLeft);
            Action(popup, "CLOSE", 1726, 144, 116, 46, () => ClosePopup());
            feedPaperText = Action(popup, PaperName(), 1559, 203, 283, 43, CyclePaper).GetComponentInChildren<TMP_Text>();
            SyncFeed();
        }

        void StartPopup(string title)
        {
            ClosePopup();
            previousFocus = EventSystem.current?.currentSelectedGameObject;
            modalBackground = Content(mountedPanel == MenuRouter.Home ? "Home Panel" : mountedPanel)?.GetComponentInParent<CanvasGroup>();
            if (modalBackground != null)
            {
                backgroundWasInteractive = modalBackground.interactable;
                modalBackground.interactable = false;
            }
            popup = Layer(popupLayer, title);
            var shade = Band(popup, "Screen shade", 0, 96, 1920, 984, () => new Color(0.06f, 0.03f, 0.04f, 0.6f));
            shade.raycastTarget = true;
            EventSystem.current?.SetSelectedGameObject(null);
        }

        bool ClosePopup()
        {
            if (popup == null) return false;
            feedOpen = false;
            popup.gameObject.SetActive(false);
            RemoveInk(popup);
            Destroy(popup.gameObject);
            popup = null;
            posts = lean = feedPaperText = null;
            creditsRoll = null;
            creditsBeam = null;
            if (modalBackground != null) modalBackground.interactable = backgroundWasInteractive;
            modalBackground = null;
            EventSystem.current?.SetSelectedGameObject(previousFocus != null && previousFocus.activeInHierarchy ? previousFocus : null);
            previousFocus = null;
            return true;
        }

        public bool HandleBack()
        {
            if (popupBackHeld || lastBackFrame == Time.frameCount) return true;
            lastBackFrame = Time.frameCount;
            popupBackHeld = ClosePopup();
            return popupBackHeld;
        }

        void Update()
        {
            feedTick -= Time.unscaledDeltaTime;
            if (feedTick < 0f) { feedTick = 0.35f; SyncFeed(); }
            UpdateCredits();
            UpdateGarageView();
            if (SceneLoader.IsLoading || BindingRow.IsListening || ShiftRush.Comic.ComicIntro.Playing || PreRaceTalk.Running) return;
            var kb = Keyboard.current;
            var gp = Gamepad.current;
            bool backDown = (kb != null && kb.escapeKey.isPressed) || (gp != null && gp.buttonEast.isPressed);
            if (!backDown && Time.frameCount > lastBackFrame + 1) popupBackHeld = false;
            bool back = (kb != null && kb.escapeKey.wasPressedThisFrame) || (gp != null && gp.buttonEast.wasPressedThisFrame);
            if (popup != null && back) { HandleBack(); return; }
            bool feedShortcut = (kb != null && kb.fKey.wasPressedThisFrame) || (gp != null && gp.startButton.wasPressedThisFrame);
            if (feedShortcut && (popup == null || feedOpen) && mast.gameObject.activeInHierarchy)
            {
                OpenFeed();
                return;
            }
            if (popup == null && mountedPanel == MenuRouter.Home && mast.gameObject.activeInHierarchy &&
                ((kb != null && kb.tKey.wasPressedThisFrame) || (gp != null && gp.buttonWest.wasPressedThisFrame)))
            {
                router.OpenTracks();
                return;
            }
            if (back && mast.gameObject.activeInHierarchy && ((mountedPanel == MenuRouter.Garage && driverWasActive) ||
                mountedPanel == MenuRouter.Story || mountedPanel == MenuRouter.Briefing))
            {
                router.Back();
                return;
            }
            var active = popup != null ? popup : activeView;
            if (active == null || !active.gameObject.activeInHierarchy) return;
            if (back) { router.Back(); return; }
            var group = active.GetComponentInParent<CanvasGroup>();
            if (popup == null && group != null && (!group.interactable || group.alpha < 0.9f)) return;
            var stick = gp != null ? gp.leftStick.ReadValue() : Vector2.zero;
            var delta = new Vector2(MenuInput.Right || (stick.x > .55f && pastStick.x <= .55f) ? 1 : MenuInput.Left || (stick.x < -.55f && pastStick.x >= -.55f) ? -1 : 0,
                MenuInput.Up || (stick.y > .55f && pastStick.y <= .55f) ? 1 : MenuInput.Down || (stick.y < -.55f && pastStick.y >= -.55f) ? -1 : 0);
            pastStick = stick;
            Navigate(active, delta, MenuInput.Submit, kb != null && kb.tabKey.wasPressedThisFrame);
        }

        void Navigate(RectTransform view, Vector2 delta, bool submit, bool tab)
        {
            var es = EventSystem.current;
            if (es == null) return;
            var current = es.currentSelectedGameObject != null ? es.currentSelectedGameObject.GetComponent<PrintMenuButton>() : null;
            bool Allowed(PrintMenuButton b) => b != null && b.isActiveAndEnabled && b.interactable &&
                (b.transform.IsChildOf(view) || (popup == null && b.transform.IsChildOf(mast)));
            if (!Allowed(current))
            {
                int index = RaceSession.TrackIndex;
                current = view == tracks && trackTickets != null && index >= 0 && index < trackTickets.Length
                    ? trackTickets[index] : buttons.Find(b => Allowed(b) && b.transform.IsChildOf(view));
                if (current != null) es.SetSelectedGameObject(current.gameObject);
                return;
            }
            if (submit) { current.onClick.Invoke(); return; }
            if (delta == Vector2.zero && !tab) return;
            var origin = Centre(current);
            PrintMenuButton next = null;
            if (tab)
            {
                int index = buttons.IndexOf(current);
                for (int i = 1; i < buttons.Count; i++)
                {
                    var candidate = buttons[(index + i) % buttons.Count];
                    if (Allowed(candidate)) { next = candidate; break; }
                }
            }
            else
            {
                delta.Normalize();
                float best = float.PositiveInfinity;
                foreach (var candidate in buttons)
                {
                    if (candidate == current || !Allowed(candidate)) continue;
                    var v = Centre(candidate) - origin;
                    float along = Vector2.Dot(v, delta);
                    if (along < 2f) continue;
                    float side = Mathf.Abs(v.x * delta.y - v.y * delta.x);
                    float score = along + side * 3f;
                    if (score < best) { next = candidate; best = score; }
                }
            }
            if (next == null) return;
            es.SetSelectedGameObject(next.gameObject);
            Reveal(next);
            MenuSounds.Tick();
        }

        static Vector2 Centre(Button button)
        {
            var rect = (RectTransform)button.transform;
            return rect.TransformPoint(rect.rect.center);
        }

        void RemoveInk(Transform parent)
        {
            foreach (var graphic in parent.GetComponentsInChildren<Graphic>(true)) palette.Remove(graphic);
            buttons.RemoveAll(b => b == null || b.transform.IsChildOf(parent));
        }

        static RectTransform Layer(Transform parent, string name)
        {
            return At(parent, name, 0, 0, 1920, 1080);
        }

        static RectTransform At(Transform parent, string name, float x, float y, float width, float height)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(x / 1920f, 1f - (y + height) / 1080f);
            rt.anchorMax = new Vector2((x + width) / 1920f, 1f - y / 1080f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        Image Band(Transform parent, string name, float x, float y, float w, float h, Func<Color> paint)
        {
            var image = At(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            palette[image] = paint;
            image.color = paint();
            return image;
        }

        Image PaperBox(Transform parent, string name, float x, float y, float w, float h, Func<Color> paint)
        {
            Band(parent, name + " offset ink", x + 6, y + 6, w, h, () => DarkInk);
            Band(parent, name + " rule", x, y, w, h, () => DarkInk);
            return Band(parent, name, x + 3, y + 3, w - 6, h - 6, paint);
        }

        TMP_Text Label(Transform parent, string name, string copy, float x, float y, float w, float h,
            float size, TMP_FontAsset font, Func<Color> paint, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
        {
            var text = At(parent, name, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) text.font = font;
            text.text = copy;
            text.fontSize = size;
            text.fontSizeMin = size * .67f;
            text.fontSizeMax = size;
            text.enableAutoSizing = true;
            text.alignment = align;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
            palette[text] = paint;
            text.color = paint();
            return text;
        }

        PrintMenuButton Action(Transform parent, string copy, float x, float y, float w, float h, UnityEngine.Events.UnityAction run, bool primary = false)
        {
            var img = Band(parent, copy, x, y, w, h, primary ? () => Accent : () => Card);
            img.raycastTarget = true;
            var button = img.gameObject.AddComponent<PrintMenuButton>();
            button.targetGraphic = img;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.RefreshInk(Ink, Accent);
            button.onClick.AddListener(run);
            Label(img.transform, "Label", copy, 75, 0, 1770, 1080, 26, bodyFont, primary ? () => AccentInk : () => Ink, TextAlignmentOptions.Center);
            buttons.Add(button);
            return button;
        }

        void BottomHint(Transform host, string specific)
        {
            Band(host, "Footer rule", 48, 1003, 1824, 3, () => Ink);
            Label(host, "Control hints", "ARROWS / D-PAD  MOVE      ENTER / A  SELECT      ESC / B  BACK      " + specific,
                58, 1011, 1804, 42, 18, monoFont, () => Ink);
        }

        static void Hide(Transform parent, string name)
        {
            var child = parent.Find(name);
            if (child != null) child.gameObject.SetActive(false);
        }

        static void Reveal(PrintMenuButton button)
        {
            var rail = button.GetComponentInParent<ScrollRect>();
            if (rail == null || rail.viewport == null || rail.content == null) return;
            Canvas.ForceUpdateCanvases();
            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(rail.viewport, (RectTransform)button.transform);
            var rect = rail.viewport.rect;
            var position = rail.content.anchoredPosition;
            if (rail.horizontal && bounds.max.x > rect.xMax) position.x -= bounds.max.x - rect.xMax;
            else if (rail.horizontal && bounds.min.x < rect.xMin) position.x += rect.xMin - bounds.min.x;
            if (rail.vertical && bounds.max.y > rect.yMax) position.y -= bounds.max.y - rect.yMax;
            else if (rail.vertical && bounds.min.y < rect.yMin) position.y += rect.yMin - bounds.min.y;
            rail.content.anchoredPosition = position;
        }
    }
}
