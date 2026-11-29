using System.Collections.Generic;
using UnityEngine;

namespace ShiftRush.Lab
{
    /// <summary>
    /// The effects chosen in the VFX picker for the next power-up set (Bolt, Shunt, Mine, Barge, Shock, Shield,
    /// Repair, Nitro, pickups) and the sound picked for each. Not read by the game yet: once the set is settled these go into the skill kit.
    /// </summary>
    [CreateAssetMenu(menuName = "SHIFT RUSH/VFX Picks", fileName = "SR_VfxPicks")]
    public class VfxPicks : ScriptableObject
    {
        [System.Serializable]
        public class Pick
        {
            public string slot;
            public GameObject prefab;
            [Range(0.1f, 10f)] public float scale = 1f;
            public AudioClip sound;
        }

        public List<Pick> picks = new List<Pick>();

        public Pick Get(string slot)
        {
            foreach (var p in picks) if (p.slot == slot) return p;
            return null;
        }

        public void Set(string slot, GameObject prefab, float scale, AudioClip sound)
        {
            var p = Get(slot);
            if (p == null) { p = new Pick { slot = slot }; picks.Add(p); }
            p.prefab = prefab;
            p.scale = scale;
            p.sound = sound;
        }
    }
}
