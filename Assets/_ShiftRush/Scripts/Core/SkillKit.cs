using System.Collections.Generic;
using UnityEngine;

namespace ShiftRush.Core
{
    /// <summary>
    /// Everything the power-ups (skills) draw and sound like (Resources/SR_Skills): a painted icon per skill and, per
    /// effect slot, the effect prefab, its size and its sound, as picked in the VFX picker (Scenes/VfxPicker, copied
    /// over from Lab/SR_VfxPicks). Slot names: "bolt.shot", "bolt.hit", "shunt.orb", "shunt.blast", "mine.bomb",
    /// "mine.blast", "barge.wave", "shock.tornado", "shock.hit", "shield.bubble", "shield.hit", "repair.aura",
    /// "pickup.any", "pickup.bolt"..., "pickup.grab", "hold.sound", "screen.hit", "screen.shock", "screen.repair".
    /// References the store packs (Anime VFX, Master Stylized FX and Projectiles, Synty, Gabriel, Hovl), which stay
    /// out of the repo. A missing entry just means that piece doesn't show or sound.
    /// </summary>
    [CreateAssetMenu(menuName = "SHIFT RUSH/Skill Kit", fileName = "SR_Skills")]
    public class SkillKit : ScriptableObject
    {
        [System.Serializable]
        public class Entry
        {
            public string slot;
            public GameObject prefab;
            public float scale = 1f;   // spawn scale (the slot's base size times the size picked)
            public float size = 1f;    // just the size picked (PixPlays effects take it as a radius)
            public AudioClip sound;
            public bool loop;          // the sound loops on the effect while it's there
        }

        [Header("Icons, in skill order: Shield, Bolt, Shunt, Mine, Barge, Shock, Repair, Nitro")]
        public Texture2D[] icons = new Texture2D[8];

        [Header("Shield shape: change these in Play mode and every shield on the track follows")]
        [Tooltip("Round: the same size every way, a bubble over the car. Off: stretched to each car's own length, width and height.")]
        public bool shieldRound = false;
        [Tooltip("Side to side, times the car's width.")]
        [Range(0.3f, 3f)] public float shieldWidth = 1f;
        [Tooltip("Up and down, times the car's height.")]
        [Range(0.3f, 3f)] public float shieldHeight = 1f;
        [Tooltip("Front to back, times the car's length.")]
        [Range(0.3f, 3f)] public float shieldLength = 1f;
        [Tooltip("Nudge in metres: x right, y up, z forward. The shield starts sat on the road under the car.")]
        public Vector3 shieldOffset = Vector3.zero;
        [Tooltip("How much of the glow sits on the edge. Higher = clearer middle, the car shows through more.")]
        [Range(0.3f, 6f)] public float shieldRim = 2.2f;

        public List<Entry> entries = new List<Entry>();

        Dictionary<string, Entry> map;

        public Entry Get(string slot)
        {
            if (map == null || map.Count != entries.Count)
            {
                map = new Dictionary<string, Entry>();
                foreach (var e in entries) if (!string.IsNullOrEmpty(e.slot)) map[e.slot] = e;
            }
            map.TryGetValue(slot, out var hit);
            return hit;
        }

        public GameObject Prefab(string slot) { var e = Get(slot); return e != null ? e.prefab : null; }
        public float Scale(string slot) { var e = Get(slot); return e != null && e.scale > 0f ? e.scale : 1f; }
        public AudioClip Sound(string slot) { var e = Get(slot); return e != null ? e.sound : null; }
        public float Size(string slot) { var e = Get(slot); return e != null && e.size > 0f ? e.size : 1f; }

        static SkillKit instance;
        public static SkillKit Instance { get { if (instance == null) instance = Resources.Load<SkillKit>("SR_Skills"); return instance; } }
    }
}
