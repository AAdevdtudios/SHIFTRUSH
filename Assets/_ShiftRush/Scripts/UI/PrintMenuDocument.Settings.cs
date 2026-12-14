using System;
using System.Collections.Generic;
using ShiftRush.Core;
using ShiftRush.Race.Skills;
using ShiftRush.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace ShiftRush.UI
{
    public sealed partial class PrintMenuDocument
    {
        int settingsGroup;
        VisualElement settingsRows, operatorNote;
        InputActionRebindingExtensions.RebindingOperation rebindOperation;
        readonly string[] groupNames = { "Gameplay", "Display", "Audio", "Controls" };
        readonly string[] offOn = { "Off", "On" };
        int rebindEndFrame = -1;

        void DrawSettings()
        {
            var tabs = Clear(page, "settings-tabs");
            for (int i = 0; i < groupNames.Length; ++i)
            {
                int index = i;
                AddButton(tabs, groupNames[i], () => SelectSettingsGroup(index), "section-" + i, i == settingsGroup);
            }
            ShowSettingRows();
        }

        void SelectSettingsGroup(int index)
        {
            settingsGroup = index;
            DrawSettings();
            page.Q<ScrollView>("setting-rows").scrollOffset = Vector2.zero;
            FocusFirst(page, "section-" + index);
        }

        void ShowSettingRows()
        {
            settingsRows = ClearScroll(page, "setting-rows");
            operatorNote = page.Q("setting-note");
            Note(groupNames[settingsGroup], "Choose a setting to read what it does. Changes save as you go.");
            switch (settingsGroup)
            {
                case 0: AddGameplay(); break;
                case 1: AddDisplay(); break;
                case 2: AddAudio(); break;
                case 3: AddBindings(); break;
            }
        }

        void AddGameplay()
        {
            Switch("Tutorial", GameSettings.TutorialKey, true, "Show driving and combat lessons in the race.");
            Switch("Auto Accelerate", GameSettings.AutoAccelerateKey, false, "Hold the throttle while you steer. Brake as usual.");
            Selector("Speed Effects", GameSettings.SpeedFxKey, GameSettings.SpeedFxLabels, 2, "Adjust speed streaks and chase camera effects.");
            Switch("Camera Shake", GameSettings.CameraShakeKey, true, "Adds a light camera movement to speed and nitro.");
            Switch("Reduced Motion", GameSettings.ReducedMotionKey, false, "Reduce camera and menu motion.");
            Selector("Difficulty", Difficulty.Key, Difficulty.Labels, Difficulty.Default, "Sets rival pace and the size of the SHIFT timing window.");
            Selector("Speed Units", GameSettings.UnitsKey, new[] { "KM/H", "MPH" }, 0, "Sets the dashboard speed units.");
            Switch("Race HUD", GameSettings.RaceHudKey, true, "Show the driving HUD, race notices and rival plates.");
            Selector("Minimap", GameSettings.MinimapKey, GameSettings.MinimapLabels, 0, "Shows your local route, the whole circuit, or no map.");
            Selector("Menu Text", "SR_PrintTextSize", new[] { "Standard", "Large", "Extra large" }, 0,
                "Increase the size of menu labels and controls.", ApplyTextSize);
        }

        void AddDisplay()
        {
            Selector("Graphics Quality", QualityBoot.Key, QualitySettings.names, QualitySettings.GetQualityLevel(), "Sets the project's graphics preset.", i =>
            {
                QualitySettings.SetQualityLevel(i, true);
                DisplaySettings.Apply();
            });
            Selector("Garage Lighting", VFX.GarageLighting.Key, new[] { "Low", "Medium", "High" }, (int)VFX.GarageLighting.Current,
                "Bounce light and floor reflections in the garage. Lower it if the menu feels slow; races aren't affected.",
                _ => VFX.GarageLighting.Apply());
            Switch("Toon Look", GameSettings.ToonLookKey, true, "Applies the game's cel shading the next time a scene loads.");
            Selector("Window Mode", "WindowMode", new[] { "Borderless", "Fullscreen", "Windowed" }, 0, "Sets the game's window mode.", _ => DisplaySettings.Apply());
            Choice("Resolution", new[] { "Desktop", "1920 × 1080", "1280 × 720" }, PlayerPrefs.GetInt("SR_PrintResolution", 0),
                "Sets the game resolution in a standalone player.", ApplyResolution);
            Selector("Frame Rate", "FrameRate", new[] { "Unlimited", "30", "60", "144", "240" }, 0, "Sets the frame cap.", _ => DisplaySettings.Apply());
            Switch("VSync", "VSync", false, "Matches frames to the display.", DisplaySettings.Apply);
            Selector("Texture Quality", "TextureQuality", new[] { "Low", "Medium", "High", "Ultra" }, 3, "Sets texture detail.", _ => DisplaySettings.Apply());
            Selector("Anisotropic Filtering", "AnisotropicFiltering", new[] { "Low", "Medium", "High" }, 2, "Keeps surfaces sharp at an angle.", _ => DisplaySettings.Apply());
        }

        void AddAudio()
        {
            Volume("Master Volume", "Master", "MasterVolume", "All game audio.");
            Volume("Music Volume", "Music", "MusicVolume", "Music in menus and races.");
            Choice("Music", MusicLibrary.Labels, MusicLibrary.ChoiceIndex, "Shuffle, mute or repeat a track.", i => MusicLibrary.ChoiceIndex = i);
            Volume("Car & Effects", "SFX", "SFXVolume", "Engines, tyres and other sound effects.");
            Volume("Menu Sounds", "UI", "UIVolume", "Navigation and confirm sounds.");
            Selector("Scroll Sound", GameSettings.ScrollSoundKey, GameSettings.ScrollSoundLabels, 0, "The sound that plays as you move between menu items.");
        }

        void AddBindings()
        {
            KeyRow("Accelerate", "Throttle", "wasd", "positive", "Hold to apply throttle.");
            KeyRow("Brake / Reverse", "Brake", "wasd", "positive", "Brake and reverse when stopped.");
            KeyRow("Steer Left", "Steering", "wasd", "negative", "Steer left.");
            KeyRow("Steer Right", "Steering", "wasd", "positive", "Steer right.");
            KeyRow("Handbrake", "Handbrake", "keyboard", "positive", "Start a handbrake drift.");
            KeyRow("Nitro", "NOS", "keyboard", "positive", "Boost while the tank lasts.");
            KeyRow("Change Camera", "Change Camera", "", "", "Cycle through camera views.");
            KeyRow("Look Back", "Look Back", "", "", "Hold to see behind the car.");
            KeyRow("Fire Forward", SkillControls.FireForward, "", "", "Hold to charge and fire the selected skill.");
            KeyRow("Fire Back", SkillControls.FireBack, "", "", "Fire the selected skill behind the car.");
            KeyRow("Drop Skill", SkillControls.Drop, "", "", "Drop the selected skill.");
            var cycle = SettingRow("Switch Skill");
            AddLabel(cycle, "Mouse wheel / D-pad", "micro");
            var reset = SettingRow("Reset Controls");
            AttachNote(AddButton(reset, "Reset", () =>
            {
                ControlBindings.ResetToDefaults();
                SkillControls.ResetToDefaults();
                PlayerPrefs.Save();
                ShowSettingRows();
                FocusFirst(page, "reset-controls");
            }, "reset-controls"), "Reset Controls", "Restore keyboard and skill bindings to their defaults.");
        }

        void KeyRow(string title, string actionName, string composite, string part, string description)
        {
            bool skill = SkillControls.Owns(actionName);
            var asset = skill ? SkillControls.Asset : ControlBindings.Asset;
            var action = asset?.FindAction(actionName);
            int index = action == null ? -1 : skill ? SkillControls.PrimaryBinding(action) : ControlBindings.FindKeyboardBinding(action, composite, part);
            var row = SettingRow(title);
            string Text() => index < 0 ? "Unavailable" : action.GetBindingDisplayString(index).ToUpperInvariant();
            Button button = null;
            button = AddButton(row, Text(), () => BeginRebind(button, action, index, skill, Text), "key-" + title);
            button.SetEnabled(index >= 0);
            AttachNote(button, title, description + " Select the binding and press the new input. Escape cancels.");
        }

        void BeginRebind(Button button, InputAction action, int index, bool skill, Func<string> bindingText)
        {
            if (rebindOperation != null || index < 0) return;
            bool wasEnabled = action.enabled;
            action.Disable();
            void Finish(bool changed)
            {
                rebindOperation.Dispose();
                rebindOperation = null;
                rebindEndFrame = Time.frameCount + 1;
                if (wasEnabled) action.Enable();
                if (changed)
                {
                    if (skill) SkillControls.Save();
                    else ControlBindings.Save();
                    PlayerPrefs.Save();
                }
                button.text = bindingText();
            }
            var operation = action.PerformInteractiveRebinding(index)
                .WithControlsHavingToMatchPath("<Keyboard>")
                .WithCancelingThrough("<Keyboard>/escape")
                .OnMatchWaitForAnother(.08f);
            if (skill)
                operation.WithControlsHavingToMatchPath("<Mouse>").WithControlsExcluding("<Mouse>/delta")
                    .WithControlsExcluding("<Mouse>/position").WithControlsExcluding("<Mouse>/scroll");
            // A click opens listening after the pointer release has cleared the input queue.
            button.text = skill ? "Press a key or click" : "Press a key";
            rebindOperation = operation.OnComplete(_ => Finish(true)).OnCancel(_ => Finish(false));
            button.schedule.Execute(() => { if (rebindOperation == operation) operation.Start(); }).StartingIn(100);
        }

        void DisposeRebind() => rebindOperation?.Cancel();

        void Volume(string title, string mixer, string saveKey, string description)
        {
            string key = "Slider_" + saveKey;
            var row = SettingRow(title);
            var slider = new Slider(0f, 1f) { value = PlayerPrefs.GetFloat(key, 1f), name = key, focusable = true };
            row.Add(slider);
            AttachNote(slider, title, description);
            slider.RegisterValueChangedCallback(evt =>
            {
                PlayerPrefs.SetFloat(key, evt.newValue);
                AudioBoot.SetVolume(mixer, evt.newValue);
                PlayerPrefs.Save();
            });
        }

        void Switch(string title, string key, bool initial, string description, Action apply = null)
        {
            key = "Switch_" + key;
            int index = PlayerPrefs.GetString(key, initial ? "true" : "false") == "true" ? 1 : 0;
            Choice(title, offOn, index, description, i =>
            {
                PlayerPrefs.SetString(key, i == 1 ? "true" : "false");
                apply?.Invoke();
            });
        }

        void Selector(string title, string key, string[] values, int initial, string description, Action<int> apply = null)
        {
            key = "HorizontalSelector_" + key;
            Choice(title, values, PlayerPrefs.GetInt(key, initial), description, i =>
            {
                PlayerPrefs.SetInt(key, i);
                apply?.Invoke(i);
            });
        }

        void Choice(string title, string[] values, int index, string description, Action<int> apply)
        {
            if (values.Length == 0) return;
            var row = SettingRow(title);
            index = Mathf.Clamp(index, 0, values.Length - 1);
            Button button = null;
            string Caption() => values[index] + "   ›";
            button = AddButton(row, Caption(), () =>
            {
                index = (index + 1) % values.Length;
                apply(index);
                PlayerPrefs.Save();
                button.text = Caption();
                Note(title, description);
            }, "choice-" + title);
            AttachNote(button, title, description);
        }

        VisualElement SettingRow(string title)
        {
            var row = AddBox(settingsRows, "setting-row row between");
            AddLabel(row, title);
            return row;
        }

        void AttachNote(VisualElement element, string title, string text)
        {
            element.RegisterCallback<FocusInEvent>(_ => Note(title, text));
            element.RegisterCallback<PointerEnterEvent>(_ => Note(title, text));
        }

        void Note(string title, string text)
        {
            operatorNote.Clear();
            Heading(operatorNote, "Operator note", title, "note-heading");
            AddLabel(operatorNote, text);
        }

        void ApplyTextSize(int option)
        {
            desk.EnableInClassList("large-text", option == 1);
            desk.EnableInClassList("largest-text", option == 2);
        }

        internal static void ApplyResolution(int option)
        {
            PlayerPrefs.SetInt("SR_PrintResolution", option);
#if !UNITY_EDITOR
            int width = option == 0 ? Screen.currentResolution.width : option == 1 ? 1920 : 1280;
            int height = option == 0 ? Screen.currentResolution.height : option == 1 ? 1080 : 720;
            Screen.SetResolution(width, height, Screen.fullScreenMode);
#endif
        }
    }
}
