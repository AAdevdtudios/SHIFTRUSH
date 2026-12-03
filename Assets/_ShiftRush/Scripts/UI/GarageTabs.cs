using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ShiftRush.UI
{
    /// <summary>
    /// CAR and DRIVER tabs in the garage. C (pad View / Select) or a click switches. Each tab has its own controls and
    /// panel; the stage shows the car or the driver to match. The garage always opens on CAR.
    /// L (pad right stick click) or the LIGHT chip cycles the set's time of day: night, dusk, day.
    /// </summary>
    public class GarageTabs : MonoBehaviour
    {
        [SerializeField] CanvasGroup visibleGroup;
        [SerializeField] Showroom showroom;
        [SerializeField] GameObject carRoot;
        [SerializeField] GameObject driverRoot;
        [SerializeField] CarSelectPanel carPanel;
        [SerializeField] DriverPanel driverPanel;
        [SerializeField] Button[] tabButtons = new Button[2];
        [SerializeField] Image[] tabBacks = new Image[2];
        [SerializeField] TMP_Text[] tabLabels = new TMP_Text[2];
        [SerializeField] Button lightButton;
        [SerializeField] TMP_Text lightLabel;
        [SerializeField] Color onFill = new Color32(255, 46, 154, 255);
        [SerializeField] Color onText = new Color32(11, 10, 18, 255);
        [SerializeField] Color offFill = new Color32(26, 22, 40, 255);
        [SerializeField] Color offText = new Color32(189, 183, 209, 255);

        bool driver;
        bool wasVisible;

        public void SetPrintTheme(Color selected, Color selectedText, Color resting, Color restingText)
        {
            onFill = selected;
            onText = selectedText;
            offFill = resting;
            offText = restingText;
            DrawTabs();
            if (lightButton != null && lightButton.targetGraphic != null) lightButton.targetGraphic.color = offFill;
        }

        void Awake()
        {
            for (int i = 0; i < tabButtons.Length; i++) { bool d = i == 1; if (tabButtons[i]) tabButtons[i].onClick.AddListener(() => { if (Accepting) SetDriver(d); }); }
            if (lightButton) lightButton.gameObject.SetActive(false); // no light switch any more
            SetDriver(false, true);
        }

        void OnEnable() { VFX.ShowroomTime.Changed += ShowLight; ShowLight(); }
        void OnDisable() { VFX.ShowroomTime.Changed -= ShowLight; }

        void CycleLight()
        {
            var time = VFX.ShowroomTime.Instance;
            if (time == null) { MenuSounds.Tick(); return; }
            time.Cycle();
            MenuSounds.Shift();
            if (showroom) showroom.Kick(0.5f);
        }

        void ShowLight()
        {
            var time = VFX.ShowroomTime.Instance;
            if (lightLabel)
            {
                lightLabel.color = offText;
                lightLabel.text = "L  /  LIGHT  " + (time != null ? time.Current : "NIGHT");
            }
        }

        bool Accepting { get { return visibleGroup == null || (visibleGroup.alpha > 0.95f && visibleGroup.interactable); } }

        void Update()
        {
            bool visible = visibleGroup == null || visibleGroup.alpha > 0.05f;
            if (!visible && wasVisible && driver) SetDriver(false); // leaving the garage: back to the car
            wasVisible = visible;
            if (!Accepting) return;
            var kb = Keyboard.current; var pad = Gamepad.current;
            if ((kb != null && kb.cKey.wasPressedThisFrame) || (pad != null && pad.selectButton.wasPressedThisFrame)) SetDriver(!driver);
            // L / right stick click no longer changes the light (owner, 3 Dec 2026: one fixed garage light).
        }

        public void SetDriver(bool on, bool silent = false)
        {
            if (on == driver && !silent) return;
            driver = on;
            if (carRoot) carRoot.SetActive(!on);
            if (driverRoot) driverRoot.SetActive(on);
            if (carPanel) carPanel.enabled = !on;
            if (driverPanel) driverPanel.enabled = on;
            if (!on && showroom != null) showroom.HideDriver();
            DrawTabs();
            if (!silent) MenuSounds.Shift();
        }

        void DrawTabs()
        {
            for (int i = 0; i < 2; i++)
            {
                bool lit = (i == 1) == driver;
                if (tabBacks[i]) tabBacks[i].color = lit ? onFill : offFill;
                if (tabLabels[i]) tabLabels[i].color = lit ? onText : offText;
            }
        }
    }
}
