using UnityEngine;
using UnityEngine.InputSystem;

namespace ShiftRush.Race.Skills
{
    /// <summary>
    /// The skill buttons, as their own small input asset (RCC Pro's asset is never edited):
    ///  - Fire Forward: left mouse (pad Y). Hold to charge.
    ///  - Fire Back: right mouse (pad Y while holding Look Back, X).
    ///  - Next / previous skill: mouse wheel (pad d-pad right / left).
    ///  - Drop Skill: middle mouse (pad d-pad down).
    /// Fire Forward, Fire Back and Drop can be rebound in Settings (keyboard or mouse buttons), saved in SR_SkillBindings.
    /// </summary>
    public static class SkillControls
    {
        public const string FireForward = "Fire Forward", FireBack = "Fire Back", Drop = "Drop Skill", Cycle = "Next Skill";
        const string SaveKey = "SR_SkillBindings";

        static InputActionAsset asset;
        static InputAction fwd, back, drop, cycle, padLookBack;

        public static InputActionAsset Asset { get { Ensure(); return asset; } }

        static void Ensure()
        {
            if (asset != null) return;
            asset = ScriptableObject.CreateInstance<InputActionAsset>();
            asset.name = "SR Skills";
            var map = asset.AddActionMap("Skills");
            fwd = map.AddAction(FireForward, InputActionType.Button);
            fwd.AddBinding("<Mouse>/leftButton");
            fwd.AddBinding("<Gamepad>/buttonNorth");
            back = map.AddAction(FireBack, InputActionType.Button);
            back.AddBinding("<Mouse>/rightButton");
            drop = map.AddAction(Drop, InputActionType.Button);
            drop.AddBinding("<Mouse>/middleButton");
            drop.AddBinding("<Gamepad>/dpad/down");
            cycle = map.AddAction(Cycle, InputActionType.Value);
            cycle.expectedControlType = "Axis";
            cycle.AddBinding("<Mouse>/scroll/y");
            cycle.AddCompositeBinding("1DAxis").With("Negative", "<Gamepad>/dpad/left").With("Positive", "<Gamepad>/dpad/right");
            padLookBack = map.AddAction("Pad Look Back", InputActionType.Button);
            padLookBack.AddBinding("<Gamepad>/buttonWest");
            string saved = PlayerPrefs.GetString(SaveKey, "");
            if (!string.IsNullOrEmpty(saved)) asset.LoadBindingOverridesFromJson(saved, false);
            asset.Enable();
        }

        public static void Save() { if (asset != null) PlayerPrefs.SetString(SaveKey, asset.SaveBindingOverridesAsJson()); }

        public static void ResetToDefaults()
        {
            PlayerPrefs.DeleteKey(SaveKey);
            if (asset != null) asset.RemoveAllBindingOverrides();
        }

        public static bool Owns(string actionName) { return actionName == FireForward || actionName == FireBack || actionName == Drop; }

        /// <summary>The fire button held this frame: +1 forward, -1 back, 0 none. On a pad, Y fires back while Look Back is held.</summary>
        public static int FireHeld
        {
            get
            {
                Ensure();
                bool padBack = padLookBack.IsPressed();
                if (back.IsPressed()) return -1;
                if (fwd.IsPressed()) return padBack && LastFireFromPad ? -1 : 1;
                return 0;
            }
        }

        static bool LastFireFromPad { get { var c = fwd.activeControl; return c != null && c.device is Gamepad; } }

        public static bool DropPressed { get { Ensure(); return drop.WasPressedThisFrame(); } }

        /// <summary>+1 next, -1 previous, 0 nothing, once per wheel notch or d-pad press.</summary>
        public static int CyclePressed
        {
            get
            {
                Ensure();
                float v = cycle.ReadValue<float>();
                if (Mathf.Abs(v) < 0.1f) { cycleLatch = false; return 0; }
                // The wheel reports a burst per notch, the d-pad holds: only count the first frame.
                if (cycleLatch) return 0;
                cycleLatch = true;
                return v > 0f ? -1 : 1; // wheel up = previous slot (the bar reads left to right)
            }
        }
        static bool cycleLatch;

        /// <summary>The bound key or button, short, for the HUD ("LMB", "F").</summary>
        public static string Label(string actionName)
        {
            Ensure();
            var a = asset.FindAction(actionName);
            if (a == null) return "";
            int i = PrimaryBinding(a);
            if (i < 0) return "";
            string path = a.bindings[i].effectivePath;
            if (path == "<Mouse>/leftButton") return "LMB";
            if (path == "<Mouse>/rightButton") return "RMB";
            if (path == "<Mouse>/middleButton") return "MMB";
            return a.GetBindingDisplayString(i, InputBinding.DisplayStringOptions.DontIncludeInteractions).ToUpperInvariant();
        }

        /// <summary>The keyboard-or-mouse binding Settings shows and rebinds.</summary>
        public static int PrimaryBinding(InputAction a)
        {
            if (a == null) return -1;
            for (int i = 0; i < a.bindings.Count; i++)
            {
                var p = a.bindings[i].path;
                if (p.StartsWith("<Mouse>") || p.StartsWith("<Keyboard>")) return i;
            }
            return -1;
        }
    }
}
