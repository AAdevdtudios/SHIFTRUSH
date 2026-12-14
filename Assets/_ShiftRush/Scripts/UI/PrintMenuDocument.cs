using System;
using System.Collections;
using System.Collections.Generic;
using ShiftRush.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace ShiftRush.UI
{
    [RequireComponent(typeof(UIDocument))]
    public sealed partial class PrintMenuDocument : MonoBehaviour
    {
        [SerializeField] Showroom showroom;
        [SerializeField] Font headlineFont;
        [SerializeField] Font monoFont;
        const string PaperKey = "GripPro.MenuPaper";
        const int NightPaper = 2;
        readonly Dictionary<string, VisualElement> pages = new();
        VisualElement desk, page, overlay, drawer, signOff, mast;
        Label hype, viewers, audience, paperLabel;
        Button paperButton;
        TheFeed feed;
        string screen, garageReturn = "home", openDialog;
        string previousFocus;
        int paper;
        Vector2 previousStick;
        Camera previewCamera, displayCamera;
        bool storyLaunching;
        bool initialized;

        void OnEnable()
        {
            initialized = false;
        }

        IEnumerator Start()
        {
            // Let the document and menu services initialize before connecting to their visual trees.
            yield return null;
            var document = GetComponent<UIDocument>();
            desk = document.rootVisualElement.Q("desk");
            if (desk == null)
            {
                Debug.LogError("Illegal Print UXML is missing from the menu document.", this);
                yield break;
            }
            foreach (var view in desk.Q("pages").Children())
            {
                pages.Add(view.name, view);
                view.style.display = DisplayStyle.None;
            }
            overlay = desk.Q("overlay");
            overlay.style.display = DisplayStyle.None;
            drawer = desk.Q("drawer");
            signOff = desk.Q("sign-off");
            mast = desk.Q("mast-actions");
            if (headlineFont != null) desk.Query(className: "headline").ForEach(TitleFont);
            if (headlineFont != null) desk.Query(className: "h2").ForEach(TitleFont);
            if (monoFont != null) desk.Query(className: "stamp").ForEach(MonoFont);
            if (monoFont != null) desk.Query(className: "micro").ForEach(MonoFont);
            TitleFont(pages["home"].Q("heading"));

            // The document owns controller navigation. UI Toolkit still handles pointer events and scrolling.
            desk.RegisterCallback<NavigationMoveEvent>(StopNavigation, TrickleDown.TrickleDown);
            desk.RegisterCallback<NavigationSubmitEvent>(StopSubmit, TrickleDown.TrickleDown);
            feed = GetComponent<TheFeed>();
            BindUi();
            SetPaper(PlayerPrefs.GetInt(PaperKey, NightPaper), false);
            ApplyTextSize(PlayerPrefs.GetInt("HorizontalSelector_SR_PrintTextSize", 0));
            if (PlayerPrefs.HasKey("SR_PrintResolution")) ApplyResolution(PlayerPrefs.GetInt("SR_PrintResolution"));
            CreatePreview();
            Vehicles.ControlBindings.Apply();
            initialized = true;
            PlayerProfile.Changed += SyncMast;
            if (feed != null) feed.PresentationChanged += SyncMast;
            Go(StoryProgress.TakeReturnToBoard() ? "board" : MenuRouter.TakeReturnToEventBoard() ? "tracks" : "home");
        }

        void BindUi()
        {
            var navigation = desk.Q("sf-main-nav");
            AddButton(navigation, "HOME", () => Go("home"), "link-home");
            AddButton(navigation, "EVENTS", () => Go("tracks"), "link-tracks");
            AddButton(navigation, "GARAGE", () => OpenGarage("home"), "link-car");
            hype = AddLabel(mast, "", "brand");
            viewers = AddLabel(mast, "", "micro");
            AddButton(mast, "THE FEED +", ToggleFeed, "feed");
            paperButton = AddButton(mast, "", () => SetPaper((paper + 1) % 3), "paper");
            AddButton(mast, "Credits", () => { if (openDialog == null) Go("credits"); }, "credits-link");
            audience = drawer.Q<Label>("audience");
            paperLabel = AddLabel(drawer, "", "micro");
            AddButton(drawer, "Change paper", () => SetPaper((paper + 1) % 3));
            Wire(drawer, "close-feed", CloseDialog);
            Wire(signOff, "stay", CloseDialog);
            Wire(signOff, "quit-confirm", Quit);

            var home = pages["home"];
            Wire(home, "open-story", () => Go("board"));
            Wire(home, "open-track", () => Go("tracks"));
            Wire(home, "open-garage", () => OpenGarage("home"));
            Wire(home, "open-settings", () => Go("settings"));
            Wire(home, "open-credits", () => Go("credits"));
            Wire(home, "open-quit", () => OpenDialog("quit"));
#if UNITY_WEBGL
            home.Q<Button>("open-quit").style.display = DisplayStyle.None;
#endif
            foreach (string name in new[] { "car", "driver" })
            {
                Wire(pages[name], "tab-car", () => Go("car"));
                Wire(pages[name], "tab-driver", () => Go("driver"));
            }
            Wire(pages["brief"], "go-live", LaunchStory);
            Wire(pages["brief"], "case-board", () => Go("board"));
            Wire(pages["brief"], "brief-garage", () => OpenGarage("brief"));
            var credits = pages["credits"];
            Wire(credits, "credits-back", () => Go("home"));
            Wire(credits, "pause-roll", ToggleCredits);
            Wire(credits, "earlier", () => SeekCredits(-300));
            Wire(credits, "later", () => SeekCredits(300));
            Wire(credits, "restart", () => creditScroll.scrollOffset = Vector2.zero);
        }

        void Go(string destination)
        {
            if (openDialog != null) CloseDialog();
            if (page != null) page.style.display = DisplayStyle.None;
            screen = destination;
            desk.EnableInClassList("event-board-live", screen == "tracks");
            page = pages[destination];
            page.style.display = DisplayStyle.Flex;
            foreach (string link in new[] { "home", "tracks", "car" })
                desk.Q("link-" + link).EnableInClassList("selected", screen == link || (link == "car" && screen == "driver"));
            // The garage projects the existing workshop directly behind its controls.
            bool live = screen is "car" or "driver" or "home"; // Home sits over the live workshop too
            desk.EnableInClassList("garage-live", live);
            // In the garage the empty screen belongs to the camera (drag to look around): only the cards take clicks.
            var through = live ? PickingMode.Ignore : PickingMode.Position;
            desk.pickingMode = through;
            desk.Q("pages").pickingMode = through;
            page.pickingMode = through;
            page.Query(className: "garage-head").ForEach(e => e.pickingMode = through);
            page.Query(className: "garage-mid").ForEach(e => e.pickingMode = through);
            page.Query(className: "garage-bottom").ForEach(e => e.pickingMode = through);
            if (previewCamera != null)
            {
                previewCamera.enabled = live;
            }
            if (screen != "driver") showroom?.HideDriver();
            if (screen != "car" && showroom?.ShownModel != null) VFX.DriftFxPreview.Show(showroom.ShownModel, null);
            switch (screen)
            {
                case "home": ShowHomeGarage(); break;
                case "car": DrawCar(); break;
                case "driver": DrawDriver(); break;
                case "tracks": eventOpen = false; DrawTracks(); break;
                case "board": DrawBoard(); break;
                case "brief": DrawBrief(); break;
                case "settings": DrawSettings(); break;
                case "credits": DrawCredits(); break;
            }
            if (!GameSettings.ReducedMotion)
            {
                page.style.opacity = .58f;
                var entering = page;
                entering.schedule.Execute(() => entering.style.opacity = 1f).StartingIn(18);
            }
            var hint = screen == "home" ? "ESC / B  SIGN OFF" : "ESC / B  BACK";
            var tabHint = screen is "car" or "settings" or "tracks" ? "     Q E / LB RB  CHANGE TAB" : "";
            desk.Q<Label>("hint").text = "ARROWS / D-PAD  MOVE     ENTER / A  SELECT     " + hint + tabHint + "     F / MENU  FEED";
            FocusFirst(page);
            SyncMast();
        }

        void OpenGarage(string from)
        {
            garageReturn = from;
            carIndex = RaceSession.CarIndex;
            fitTab = 0;
            part = null;
            driverSlot = DriverSlot.Torso;
            driverStyle = colour = 0;
            Go("car");
        }

        static void StopNavigation(NavigationMoveEvent evt)
        {
            if (evt.target is not Slider) evt.StopImmediatePropagation();
        }

        static void StopSubmit(NavigationSubmitEvent evt) => evt.StopImmediatePropagation();

        void Update()
        {
            if (!initialized) return;
            bool hidden = SceneLoader.IsLoading || ShiftRush.Comic.ComicIntro.Playing || PreRaceTalk.Running || StoryLiftOff.Running || storyLaunching;
            desk.style.visibility = hidden ? Visibility.Hidden : Visibility.Visible;
            if (hidden) return;
            if (screen == "credits") AdvanceCredits();
            if (rebindOperation != null || Time.frameCount <= rebindEndFrame) return;
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            if (keyboard?.escapeKey.wasPressedThisFrame == true || pad?.buttonEast.wasPressedThisFrame == true)
            {
                Back();
                return;
            }
            if (keyboard?.fKey.wasPressedThisFrame == true || pad?.startButton.wasPressedThisFrame == true)
            {
                ToggleFeed();
                return;
            }
            int tabStep = pad?.leftShoulder.wasPressedThisFrame == true || keyboard?.qKey.wasPressedThisFrame == true ? -1 :
                pad?.rightShoulder.wasPressedThisFrame == true || keyboard?.eKey.wasPressedThisFrame == true ? 1 : 0;
            if (openDialog == null && tabStep != 0 && StepScreenTab(tabStep)) return;
            var view = openDialog == null ? page : openDialog == "feed" ? drawer : signOff;
            var focused = desk.focusController?.focusedElement as VisualElement;
            if (MenuInput.Submit && focused is Button button && (view.Contains(button) || openDialog == null && desk.Q("mast").Contains(button)) && button.enabledInHierarchy)
            {
                (button.userData as Action)?.Invoke();
                return;
            }
            var stick = pad?.leftStick.ReadValue() ?? Vector2.zero;
            int x = MenuInput.Right || (stick.x > .55f && previousStick.x <= .55f) ? 1 :
                MenuInput.Left || (stick.x < -.55f && previousStick.x >= -.55f) ? -1 : 0;
            int y = MenuInput.Down || (stick.y < -.55f && previousStick.y >= -.55f) ? 1 :
                MenuInput.Up || (stick.y > .55f && previousStick.y <= .55f) ? -1 : 0;
            previousStick = stick;
            bool tab = keyboard?.tabKey.wasPressedThisFrame == true;
            if (x != 0 || y != 0 || tab)
            {
                var direction = new Vector2(x, y);
                if (focused is Slider slider && x != 0 && !tab)
                {
                    slider.value = Mathf.Clamp(slider.value + x * .05f, 0f, 1f);
                    return;
                }
                MoveFocus(view, focused, direction, tab, keyboard?.shiftKey.isPressed == true);
            }
        }

        bool StepScreenTab(int step)
        {
            switch (screen)
            {
                case "car":
                    SelectFitTab((fitTab + step + FitNames.Length) % FitNames.Length);
                    break;
                case "settings":
                    SelectSettingsGroup((settingsGroup + step + groupNames.Length) % groupNames.Length);
                    break;
                case "tracks":
                    if (!StepEventVenue(step)) return false;
                    break;
                default: return false;
            }
            MenuSounds.Tick();
            return true;
        }

        void Back()
        {
            MenuSounds.Back();
            if (openDialog != null) { CloseDialog(); return; }
            switch (screen)
            {
                case "home":
#if !UNITY_WEBGL
                    OpenDialog("quit");
#endif
                    break;
                case "driver": Go("car"); break;
                case "car":
                    if (fitTab == BodyMapTab) SelectFitTab(0);
                    else if (fitTab != 0) SelectFitTab(BodyMapTab);
                    else Go(garageReturn);
                    break;
                case "brief": Go("board"); break;
                case "tracks" when eventOpen: CloseEventDetail(); break;
                default: Go("home"); break;
            }
        }

        void OpenDialog(string dialog)
        {
            previousFocus = (desk.focusController?.focusedElement as VisualElement)?.name;
            openDialog = dialog;
            overlay.style.display = DisplayStyle.Flex;
            drawer.style.display = dialog == "feed" ? DisplayStyle.Flex : DisplayStyle.None;
            signOff.style.display = dialog == "quit" ? DisplayStyle.Flex : DisplayStyle.None;
            page.SetEnabled(false);
            SyncMast();
            FocusFirst(dialog == "feed" ? drawer : signOff);
        }

        void ToggleFeed()
        {
            if (openDialog == "feed") CloseDialog();
            else if (openDialog == null) OpenDialog("feed");
        }

        void CloseDialog()
        {
            openDialog = null;
            overlay.style.display = DisplayStyle.None;
            page?.SetEnabled(true);
            if (page == null) return;
            FocusFirst(page, previousFocus);
        }

        void SyncMast()
        {
            hype.text = Money(PlayerProfile.Hype);
            viewers.text = (feed != null ? feed.Viewers / 1000f : 0f).ToString("0.0") + "K WATCHING";
            if (openDialog != "feed") return;
            float gloss = Mathf.Round(StoryProgress.GlossShare * 100f);
            audience.text = Money(PlayerProfile.Hype) + "    /    " + viewers.text + "\nGLOSS " + gloss + "%    /    GRIT " + (100 - gloss) + "%";
            var posts = drawer.Q("posts");
            var lines = feed?.RecentPosts;
            if (lines == null || posts.childCount == lines.Count && posts.childCount > 0 && (posts[0] as Label)?.text == lines[lines.Count - 1]) return;
            posts.Clear();
            for (int i = lines.Count - 1; i >= 0; i--) AddLabel(posts, lines[i], "label post");
        }

        void SetPaper(int style, bool save = true)
        {
            paper = Mathf.Clamp(style, 0, NightPaper);
            desk.EnableInClassList("dim", paper == 0);
            desk.EnableInClassList("night", paper == NightPaper);
            string name = paper == 0 ? "Dim" : paper == 1 ? "Light" : "Night";
            paperButton.text = "Paper / " + name;
            paperLabel.text = name + " PAPER";
            if (save)
            {
                PlayerPrefs.SetInt(PaperKey, paper);
                PlayerPrefs.Save();
            }
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // Home shows the live workshop with the current car, framed wide behind the title and tiles.
        void ShowHomeGarage()
        {
            if (showroom == null) return;
            showroom.FrameGarage();
            showroom.PreviewLensScale = .98f;
            showroom.ScreenShift = Vector2.zero;
            showroom.CloseUpLift = 0f;
            var car = RaceSession.Car;
            if (car != null && showroom.ShownCar != car) showroom.Show(car);
        }

        void CreatePreview()
        {
            previewCamera = Camera.main;
            if (previewCamera == null || showroom == null) return;
            var output = new GameObject("Menu display camera");
            output.transform.SetParent(transform, false);
            displayCamera = output.AddComponent<Camera>();
            displayCamera.clearFlags = CameraClearFlags.SolidColor;
            displayCamera.backgroundColor = Color.black;
            displayCamera.cullingMask = 0;
            displayCamera.depth = previewCamera.depth - 1;
            var data = output.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            data.renderShadows = false;
            data.renderPostProcessing = false;
        }

        void SetPreview(VisualElement stage, string caption)
        {
            stage.Q<Label>("caption").text = caption;
        }

        void OnDestroy()
        {
            PlayerProfile.Changed -= SyncMast;
            if (feed != null) feed.PresentationChanged -= SyncMast;
            DisposeRebind();
            if (previewCamera != null)
            {
                previewCamera.enabled = true;
            }
            if (blurredPhoto != null) Destroy(blurredPhoto);
            if (blurMaterial != null) Destroy(blurMaterial);
            if (beamTexture != null) Destroy(beamTexture);
        }

        Button Wire(VisualElement host, string name, Action command)
        {
            var button = host.Q<Button>(name);
            SetAction(button, command);
            return button;
        }

        static void SetAction(Button button, Action command)
        {
            Action select = () => { MenuSounds.Select(); command(); };
            button.userData = select;
            button.clicked += select;
            button.RegisterCallback<PointerEnterEvent>(_ => MenuSounds.Hover());
        }

        Button AddButton(VisualElement host, string text, Action command, string id = "", bool selected = false, bool primary = false)
        {
            var button = new Button { name = id, text = text };
            button.AddToClassList("ticket");
            button.EnableInClassList("primary", primary);
            button.EnableInClassList("selected", selected);
            SetAction(button, command);
            host.Add(button);
            return button;
        }

        Label AddLabel(VisualElement host, string text, string classes = "label")
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            foreach (var cls in classes.Split(' ')) label.AddToClassList(cls);
            if (label.ClassListContains("stamp") || label.ClassListContains("micro")) MonoFont(label);
            host.Add(label);
            return label;
        }

        VisualElement AddBox(VisualElement host, string classes)
        {
            var node = new VisualElement();
            foreach (var cls in classes.Split(' ')) node.AddToClassList(cls);
            host.Add(node);
            return node;
        }

        void Heading(VisualElement host, string kicker, string title, string size = "h2")
        {
            AddLabel(host, kicker.ToUpperInvariant(), "stamp");
            TitleFont(AddLabel(host, title.ToUpperInvariant(), size));
        }

        void TitleFont(VisualElement element)
        {
            if (element != null && headlineFont != null) element.style.unityFont = headlineFont;
        }

        void MonoFont(VisualElement element)
        {
            if (monoFont != null) element.style.unityFont = monoFont;
        }

        void Meter(VisualElement host, string name, string reading, float fill)
        {
            var top = AddBox(host, "row between stat");
            AddLabel(top, name, "label");
            AddLabel(top, reading, "micro");
            var bar = AddBox(host, "meter");
            AddBox(bar, "meter-fill").style.width = Length.Percent(Mathf.Clamp01(fill) * 100f);
        }

        static void SetPicture(VisualElement element, Sprite sprite) =>
            element.style.backgroundImage = sprite != null ? new StyleBackground(sprite) : new StyleBackground(StyleKeyword.None);

        static string Money(int n) => n.ToString("N0") + " HYPE";

        static List<VisualElement> Focusables(VisualElement view)
        {
            return view.Query<VisualElement>().Where(e => e is Button or Slider && e.enabledInHierarchy &&
                e.resolvedStyle.display != DisplayStyle.None && e.worldBound.width > 0).ToList();
        }

        void FocusFirst(VisualElement view, string id = null)
        {
            view.schedule.Execute(() =>
            {
                if (view != (openDialog == null ? page : openDialog == "feed" ? drawer : signOff)) return;
                var target = id == null ? null : view.Q(id);
                if (target == null || !target.enabledInHierarchy) target = Focusables(view).Find(x => x is Button);
                target?.Focus();
                if (target != null) Reveal(target);
            }).StartingIn(35);
        }

        static void Reveal(VisualElement target)
        {
            var scroll = target.GetFirstAncestorOfType<ScrollView>();
            scroll?.ScrollTo(target);
        }

        void MoveFocus(VisualElement view, VisualElement current, Vector2 direction, bool tab, bool reverse)
        {
            var options = Focusables(openDialog == null ? desk : view);
            if (openDialog == null) options.RemoveAll(x => !view.Contains(x) && !desk.Q("mast").Contains(x));
            if (options.Count == 0) return;
            int index = options.IndexOf(current);
            VisualElement next = null;
            if (index < 0) next = options[0];
            else if (tab) next = options[(index + (reverse ? options.Count - 1 : 1)) % options.Count];
            else
            {
                float best = float.MaxValue;
                foreach (var candidate in options)
                {
                    if (candidate == current) continue;
                    var offset = candidate.worldBound.center - current.worldBound.center;
                    float distance = Vector2.Dot(offset, direction.normalized);
                    if (distance < 3f) continue;
                    float across = Mathf.Abs(offset.x * direction.y - offset.y * direction.x);
                    float score = distance + across * 2.8f;
                    if (score < best) { next = candidate; best = score; }
                }
            }
            if (next == null) return;
            next.Focus();
            Reveal(next);
            MenuSounds.Shift();
        }
    }
}
