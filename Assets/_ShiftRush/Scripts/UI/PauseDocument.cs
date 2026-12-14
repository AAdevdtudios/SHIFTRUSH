using System;
using System.Collections.Generic;
using ShiftRush.Core;
using ShiftRush.Race;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace ShiftRush.UI
{
    /// <summary>The Illegal Print pause view. PauseMenu owns the clock, audio and scene changes.</summary>
    public sealed class PauseDocument : MonoBehaviour
    {
        enum Page { Actions, Options, Restart, Leave }

        PauseMenu menu;
        VisualElement root, actions, settings, confirm, active;
        ScrollView list;
        Button resume, options, restart, leave, stay, confirmAction, optionsBack;
        readonly List<VisualElement> optionsControls = new();
        readonly Dictionary<VisualElement, Action<int>> adjust = new();
        readonly Dictionary<Button, Action> commands = new();
        readonly List<Action> refreshOptions = new();
        List<VisualElement> controls;
        Texture2D shade;
        Page page;
        Vector2 previousStick;

        internal static PauseDocument Attach(PauseMenu owner, OptionRow[] rows)
        {
            var tree = Resources.Load<VisualTreeAsset>("IllegalPrint/Pause");
            var panel = Resources.Load<PanelSettings>("IllegalPrint/PanelSettings");
            if (tree == null || panel == null) return null;
            var host = new GameObject("Illegal Print Pause Menu");
            host.SetActive(false);
            host.transform.SetParent(owner.transform, false);
            var doc = host.AddComponent<UIDocument>();
            doc.panelSettings = panel;
            doc.visualTreeAsset = tree;
            doc.sortingOrder = 50;
            var view = host.AddComponent<PauseDocument>();
            host.SetActive(true);
            if (view.Bind(owner, doc.rootVisualElement, rows)) return view;
            Destroy(host);
            return null;
        }

        bool Bind(PauseMenu owner, VisualElement document, OptionRow[] rows)
        {
            root = document.Q("pause-screen");
            if (root == null) return false;
            menu = owner;
            document.pickingMode = PickingMode.Ignore;
            root.style.display = DisplayStyle.None;
            actions = root.Q("actions");
            settings = root.Q("settings");
            confirm = root.Q("confirm");
            list = root.Q<ScrollView>("settings-list");
            resume = Wire("resume", menu.Resume);
            restart = Wire("restart", () => Display(Page.Restart));
            options = Wire("options", () => Display(Page.Options));
            leave = Wire("leave", () => Display(Page.Leave));
            optionsBack = Wire("options-back", Back);
            stay = Wire("stay", Back);
            confirmAction = Wire("confirm-action", () =>
            {
                if (page == Page.Restart) menu.Restart();
                else if (page == Page.Leave) menu.BackToMenu();
            });

            AddChoice(OptionLabel("Race HUD"), "Race HUD", () => GameSettings.RaceHudVisible ? "ON" : "OFF",
                _ => GameSettings.SetRaceHudVisible(!GameSettings.RaceHudVisible));
            foreach (var row in rows) AddOption(row);
            optionsControls.Add(optionsBack);
            root.RegisterCallback<NavigationMoveEvent>(e => e.StopImmediatePropagation(), TrickleDown.TrickleDown);
            root.RegisterCallback<NavigationSubmitEvent>(e => e.StopImmediatePropagation(), TrickleDown.TrickleDown);
            root.RegisterCallback<KeyDownEvent>(SuppressDefaultStep, TrickleDown.TrickleDown);
            CreateShade();
            return true;
        }

        void CreateShade()
        {
            const int width = 16;
            shade = new Texture2D(width, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[width];
            for (int i = 0; i < width; i++)
            {
                float t = i / (float)(width - 1);
                pixels[i] = new Color(.038f, .034f, .055f, Mathf.Lerp(.79f, .43f, t));
            }
            shade.SetPixels(pixels);
            shade.Apply(false, true);
            var overlay = root.Q("shade");
            overlay.style.backgroundImage = new StyleBackground(shade);
            overlay.style.backgroundColor = Color.clear;
        }

        void OnDestroy()
        {
            if (shade != null) Destroy(shade);
        }

        internal void Open()
        {
            int paper = PlayerPrefs.GetInt("GripPro.MenuPaper", 2);
            root.EnableInClassList("dim", paper == 0);
            root.EnableInClassList("night", paper == 2);
            root.style.display = DisplayStyle.Flex;
            CaptureRaceSlip();
            Display(Page.Actions);
        }

        internal void Hide()
        {
            (root.focusController?.focusedElement as VisualElement)?.Blur();
            root.style.display = DisplayStyle.None;
        }

        internal void Back()
        {
            if (page == Page.Actions)
            {
                menu.Resume();
                return;
            }
            Button returnFocus = page == Page.Options ? options : page == Page.Restart ? restart : leave;
            Display(Page.Actions, returnFocus);
            MenuSounds.Back();
        }

        void Display(Page next, Button returnFocus = null)
        {
            page = next;
            bool isActions = page == Page.Actions, isOptions = page == Page.Options;
            actions.style.display = isActions ? DisplayStyle.Flex : DisplayStyle.None;
            settings.style.display = isOptions ? DisplayStyle.Flex : DisplayStyle.None;
            confirm.style.display = !isActions && !isOptions ? DisplayStyle.Flex : DisplayStyle.None;
            active = isActions ? actions : isOptions ? settings : confirm;
            root.EnableInClassList("options-open", isOptions);
            root.EnableInClassList("confirm-open", !isActions && !isOptions);

            if (isOptions)
            {
                foreach (var refresh in refreshOptions) refresh();
                list.scrollOffset = Vector2.zero;
                controls = optionsControls;
            }
            else if (isActions) controls = new List<VisualElement> { resume, restart, options, leave };
            else
            {
                bool restarting = page == Page.Restart;
                Text("confirm-title", restarting ? "RESTART RACE?" : "LEAVE RACE?");
                bool circuit = RaceManager.Current != null;
                bool finished = RaceManager.Current?.Player?.finished == true;
                string destination = restarting ? (circuit ? "Return to the starting grid." : "Restart this session.") : "Return to the main menu.";
                Text("confirm-copy", destination + (circuit && !finished ? " Hype earned in this run will be lost." : ""));
                confirmAction.text = restarting ? "RESTART RACE" : "LEAVE RACE";
                controls = new List<VisualElement> { stay, confirmAction };
            }

            Text("hint", isOptions
                ? "UP / DOWN MOVE   ·   LEFT / RIGHT ADJUST   ·   ESC / B BACK"
                : "ARROWS / D-PAD MOVE   ·   ENTER / A SELECT   ·   ESC / B " + (isActions ? "RESUME" : "BACK"));
            var shown = active;
            var focus = returnFocus != null ? returnFocus : controls[0];
            active.schedule.Execute(() =>
            {
                if (active == shown && PauseMenu.IsPaused) Focus(focus);
            });
        }

        void CaptureRaceSlip()
        {
            var race = RaceManager.Current;
            var player = race?.Player;
            var story = StoryProgress.ActiveEpisode;
            string scene = gameObject.scene.name;
            var catalogue = RaceCatalog.Instance;
            var track = catalogue?.tracks.Find(t => t.scene == scene);
            var info = FindFirstObjectByType<TrackInfo>();
            string venue = track?.displayName ?? (info != null ? info.displayName : scene == "MovesLab" ? "The Yard" : ObjectNames(scene));
            Text("venue", venue.ToUpperInvariant());
            Text("mode", story != null && race != null ? "STORY / " + story.eventType.ToUpperInvariant()
                : race != null ? "QUICK RACE / CIRCUIT" : "FREE ROAM");
            root.Q("lap-row").style.display = player != null ? DisplayStyle.Flex : DisplayStyle.None;
            root.Q("time-row").style.display = player != null ? DisplayStyle.Flex : DisplayStyle.None;
            var feed = FindFirstObjectByType<StreamHud>();
            root.Q("hype-row").style.display = player != null && feed != null ? DisplayStyle.Flex : DisplayStyle.None;
            Text("position-label", player != null ? "Position" : "Session");
            Text("position", player != null ? race.PositionOf(player) + " / " + race.Racers.Count : "PRACTICE");
            if (player != null)
            {
                Text("lap", Mathf.Clamp(player.lap, 1, race.TotalLaps) + " / " + race.TotalLaps);
                Text("race-time", RaceManager.FormatTime(race.RaceTime));
                if (feed != null) Text("run-hype", "+" + feed.RunHype.ToString("N0"));
            }
            var car = player?.vehicle?.Transform != null && catalogue != null
                ? catalogue.FindCar(player.vehicle.Transform.gameObject) ?? RaceSession.Car : RaceSession.Car;
            var carText = car != null ? car.displayName.ToUpperInvariant() : "";
            Text("car", race != null ? carText + (carText.Length > 0 ? " / " : "") + Difficulty.Label + " HEAT" : carText);
        }

        static string ObjectNames(string scene) => scene.Replace('_', ' ');

        VisualElement OptionLabel(string caption)
        {
            var row = new VisualElement();
            row.AddToClassList("setting-row");
            row.Add(new Label(caption) { pickingMode = PickingMode.Ignore, name = "option-label" });
            row[0].AddToClassList("setting-name");
            list.Add(row);
            return row;
        }

        void AddOption(OptionRow option)
        {
            var row = OptionLabel(option.Caption);
            if (option.IsVolume)
            {
                var group = new VisualElement();
                group.AddToClassList("setting-volume");
                row.Add(group);
                var slider = new Slider(0f, 1f) { focusable = true, tooltip = option.Caption };
                var value = new Label();
                value.AddToClassList("volume-value");
                group.Add(slider);
                group.Add(value);
                slider.RegisterValueChangedCallback(evt =>
                {
                    option.SetVolume(evt.newValue);
                    value.text = Mathf.RoundToInt(evt.newValue * 100f) + "%";
                    PlayerPrefs.Save();
                });
                refreshOptions.Add(() =>
                {
                    slider.SetValueWithoutNotify(option.Volume01);
                    value.text = Mathf.RoundToInt(slider.value * 100f) + "%";
                });
                adjust[slider] = direction => slider.value = Mathf.Clamp01(slider.value + direction * .1f);
                optionsControls.Add(slider);
                return;
            }

            AddChoice(row, option.Caption, () => option.ChoiceLabel, option.Step);
        }

        void AddChoice(VisualElement row, string caption, Func<string> read, Action<int> step)
        {
            var choice = new Button { tooltip = caption };
            choice.AddToClassList("ticket");
            choice.AddToClassList("setting-choice");
            row.Add(choice);
            void RefreshChoice() => choice.text = "‹  " + read() + "  ›";
            void AdjustChoice(int direction)
            {
                step(direction);
                PlayerPrefs.Save();
                RefreshChoice();
            }
            adjust[choice] = AdjustChoice;
            Click(choice, () => AdjustChoice(1));
            refreshOptions.Add(RefreshChoice);
            optionsControls.Add(choice);
        }

        Button Wire(string key, Action action)
        {
            var button = root.Q<Button>(key);
            button.Query<Label>().ForEach(label => label.pickingMode = PickingMode.Ignore);
            Click(button, action);
            return button;
        }

        void Click(Button button, Action action)
        {
            commands[button] = action;
            button.clicked += action;
            button.RegisterCallback<PointerEnterEvent>(_ => MenuSounds.Hover());
        }

        internal void ReadInput()
        {
            if (controls == null || controls.Count == 0) return;
            var keyboard = Keyboard.current;
            var stick = Gamepad.current?.leftStick.ReadValue() ?? Vector2.zero;
            bool up = MenuInput.Up || stick.y > .55f && previousStick.y <= .55f;
            bool down = MenuInput.Down || stick.y < -.55f && previousStick.y >= -.55f;
            bool left = MenuInput.Left || stick.x < -.55f && previousStick.x >= -.55f;
            bool right = MenuInput.Right || stick.x > .55f && previousStick.x <= .55f;
            previousStick = stick;

            var focused = root.focusController?.focusedElement as VisualElement;
            while (focused != null && focused != active && !controls.Contains(focused)) focused = focused.parent;
            int index = controls.IndexOf(focused);
            bool tab = keyboard?.tabKey.wasPressedThisFrame == true;
            if (up || down || tab || page != Page.Options && (left || right))
            {
                bool reverse = up || left && !down || tab && keyboard.shiftKey.isPressed;
                if (index < 0) index = reverse ? 0 : -1;
                int next = (index + (reverse ? -1 : 1) + controls.Count) % controls.Count;
                Focus(controls[next]);
                MenuSounds.Tick();
                return;
            }

            if ((left || right) && focused != null && adjust.TryGetValue(focused, out var step))
                step(left ? -1 : 1);
            else if (MenuInput.Submit && focused is Button button && commands.TryGetValue(button, out var action))
                action();
        }

        static void SuppressDefaultStep(KeyDownEvent evt)
        {
            if (evt.keyCode == KeyCode.LeftArrow || evt.keyCode == KeyCode.RightArrow ||
                evt.keyCode == KeyCode.UpArrow || evt.keyCode == KeyCode.DownArrow || evt.keyCode == KeyCode.Tab)
                evt.StopImmediatePropagation();
        }

        void Focus(VisualElement choice)
        {
            choice.Focus();
            if (list.Contains(choice)) list.ScrollTo(choice);
        }

        void Text(string key, string text) => root.Q<Label>(key).text = text;
    }
}
