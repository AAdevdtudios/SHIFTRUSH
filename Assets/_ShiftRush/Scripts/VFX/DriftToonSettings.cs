using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace ShiftRush.VFX
{
    /// <summary>
    /// Every number and word for the toon drift look in one asset, Resources/SR_DriftToon, so it can be tuned without
    /// code. Two parts: the cartoon spin swirls on the rear tyres (<see cref="DriftTyreSpin"/>) and the drift words
    /// painted on the road in the left lane (<see cref="DriftRoadText"/>). Both follow the drift tier, 1 to 3.
    /// </summary>
    [CreateAssetMenu(menuName = "SHIFT RUSH/Drift Toon Settings", fileName = "SR_DriftToon")]
    public class DriftToonSettings : ScriptableObject
    {
        [System.Serializable]
        public class TierLook
        {
            [Header("Road text")]
            public string topWord = "NICE";
            public string bottomWord = "DRIFT!";
            public Color topColour = Color.white;
            public Color bottomColour = Color.white;
            [Tooltip("The offset drop shadow under both words.")]
            public Color shadowColour = new Color32(90, 110, 150, 255);
            [Tooltip("Soft glow around the words. Alpha 0 = no glow.")]
            public Color glowColour = new Color(0.18f, 0.9f, 0.94f, 0.5f);
        }

        [Tooltip("Looks for drift tiers 1, 2 and 3.")]
        public TierLook[] tiers = new TierLook[3];

        [Header("Sharp at speed")]
        [Tooltip("Draw the tyre effects and drift words on top of the speed motion blur so they stay crisp. Untick to let them blur with the scenery.")]
        public bool sharpAtSpeed = true;

        [Header("Tyre ring")]
        public bool spinEnabled = true;
        [Tooltip("Also on rival cars (the road text is always player only).")]
        public bool spinOnRivals = true;
        [Tooltip("How fast the ring turns, degrees per second (faster as the slide deepens).")]
        public float spinDegreesPerSecond = 540f;
        public enum Axis { X, Y, Z }
        [Tooltip("Which of the ring's own axes it spins around. Z = turns flat in place like a hubcap (the ring's face is its Z). Can be changed while playing.")]
        public Axis spinAxis = Axis.Z;
        [Tooltip("Extra tilt of the ring, degrees. (0,0,0) = flat against the side of the tyre. Set on the left tyre, the right one is mirrored. Can be changed while playing.")]
        public Vector3 ringAngle = Vector3.zero;
        [Tooltip("Ticked: the ring turns the same way the tyre rolls. Unticked: the opposite way. Can be changed while playing.")]
        public bool spinSameWayAsTyre = true;
        [Tooltip("Seconds to grow in or shrink away.")]
        public float popTime = 0.15f;
        [System.Serializable]
        public class TyreStyle
        {
            [Tooltip("Save id. Never change it once players can pick this style, or their pick is lost.")]
            public string id = "ring";
            [Tooltip("Name on the garage ticket.")]
            public string displayName = "HUD RING";
            [Tooltip("One line under the name in the garage.")]
            public string line = "";
            [Tooltip("The effect put on each rear tyre. Empty = no tyre effect (an OFF choice).")]
            public GameObject prefab;
            public float scale = 0.3f;
            [Tooltip("Metres the effect sits out from the tyre, along the axle.")]
            public float outFromTyre = 0.15f;
            [Tooltip("How far into the effect (seconds) the held parts are frozen: pick the moment it looks fully formed.")]
            public float formedAfter = 0.6f;
            [Tooltip("Parts that stay on for the whole drift. The rest pop at the start and on each tier-up.")]
            public string[] holdParts = new string[0];
            [Tooltip("Part that plays only once, when the drift starts (may be empty).")]
            public string onceOnlyPart = "";
            [Tooltip("Parts switched off completely.")]
            public string[] hiddenParts = new string[0];
            [Tooltip("Parts that take the tier colour. Everything else keeps its own colour.")]
            public string[] tintedParts = new string[0];
        }

        [Tooltip("Tyre effects players can pick in the garage (DRIFT FX tab), all free. The first one is the default, and rivals always use it.")]
        public List<TyreStyle> tyreStyles = new List<TyreStyle>();

        const string StyleKey = "GripPro.DriftTyreFx";

        /// <summary>The style the player picked in the garage (or the default).</summary>
        public TyreStyle ChosenStyle => Style(PlayerPrefs.GetString(StyleKey, ""));
        public TyreStyle DefaultStyle => tyreStyles.Count > 0 ? tyreStyles[0] : null;

        public TyreStyle Style(string id)
        {
            foreach (var t in tyreStyles) if (t.id == id) return t;
            return DefaultStyle;
        }

        public static void Choose(TyreStyle style)
        {
            if (style == null) return;
            PlayerPrefs.SetString(StyleKey, style.id);
            PlayerPrefs.Save();
        }

        [Tooltip("Tint for drift tiers 1, 2 and 3.")]
        public Color[] tierTints = { Color.white, new Color32(255, 214, 0, 255), new Color32(255, 120, 20, 255) };

        public Color RingTint(int tier)
        {
            if (tierTints == null || tierTints.Length == 0) return Color.white;
            return tierTints[Mathf.Clamp(tier, 1, tierTints.Length) - 1];
        }

        [Header("Road text")]
        public bool textEnabled = true;
        [Tooltip("Font for the words. Empty = BigShouldersDisplay Black.")]
        public TMP_FontAsset font;
        [Tooltip("Height of the top word, metres on the road.")]
        public float topSize = 1.3f;
        [Tooltip("Height of the bottom word, metres on the road.")]
        public float bottomSize = 1.6f;
        [Tooltip("Gap between the two words, metres.")]
        public float lineGap = -0.15f;
        [Tooltip("Metres to the side of the car's line (left lane by default).")]
        public float sideOffset = 3.6f;
        [Tooltip("Switch to the right of the car when there isn't enough road on the left.")]
        public bool flipWhenNoRoom = true;
        [Tooltip("Metres ahead of the car (negative = behind it, nearer the camera).")]
        public float aheadOffset = 4f;
        [Tooltip("Stretch along the road, like real road markings, so the words read from a low chase camera.")]
        public float alongRoadStretch = 2.4f;
        [Tooltip("Degrees the far edge of the words lifts toward the camera (0 = flat on the road).")]
        [Range(0f, 60f)] public float tilt = 0f;
        [Tooltip("Metres above the road surface.")]
        public float lift = 0.12f;
        [Tooltip("Speed slant of the letters, degrees.")]
        public float slant = 14f;
        [Tooltip("Edge crispness of the words, -1 (soft) to 1 (sharp).")]
        [Range(-1f, 1f)] public float textSharpness = 0.4f;
        [Range(0f, 1f)] public float outlineWidth = 0.22f;
        [Tooltip("Drop shadow offset, in font units (x right, y down the road toward the camera).")]
        public Vector2 shadowOffset = new Vector2(0.55f, -0.55f);
        [Range(0f, 1f)] public float shadowDilate = 0.4f;

        [Header("Road text timing (seconds)")]
        [Tooltip("Delay between letters rising in.")]
        public float letterStagger = 0.045f;
        [Tooltip("Time for one letter to rise and fade in.")]
        public float letterRise = 0.16f;
        [Tooltip("Metres a letter rises from (from the camera side).")]
        public float riseDistance = 0.9f;
        [Tooltip("Delay before the bottom word starts.")]
        public float bottomDelay = 0.12f;
        public float hold = 0.5f;
        public float fadeOut = 0.18f;

        [Header("Road text shake")]
        [Tooltip("Metres of the one-off jolt when the words land.")]
        public float landPunch = 0.22f;
        [Tooltip("Seconds the jolt lasts.")]
        public float punchTime = 0.12f;
        [Tooltip("Metres of the light buzz while the words hold.")]
        public float jitter = 0.04f;
        [Tooltip("Extra punch and buzz per tier above 1 (0.5 = tier 3 is twice tier 1).")]
        public float perTierExtra = 0.5f;
        [Tooltip("Degrees of twist in the jolt.")]
        public float punchTwist = 2.5f;

        public TierLook Tier(int tier)
        {
            if (tiers == null || tiers.Length == 0) return null;
            return tiers[Mathf.Clamp(tier, 1, tiers.Length) - 1];
        }

        static DriftToonSettings instance;
        public static DriftToonSettings Instance
        {
            get
            {
                if (instance == null) instance = Resources.Load<DriftToonSettings>("SR_DriftToon");
                return instance;
            }
        }
    }
}
