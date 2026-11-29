using UnityEngine;

namespace ShiftRush.Race.Skills
{
    public enum SkillType { None = -1, Shield, Bolt, Shunt, Mine, Barge, Shock, Repair, Nitro }
    public enum SkillKind { Defence, Attack, Boost }

    /// <summary>
    /// The power-ups, as skills. Tap to fire the straight version, hold to charge the buffed one. Left mouse fires
    /// forward, right mouse backward (rebindable). The table here is the tuning sheet: names, charge times, damage.
    /// </summary>
    public static class Skills
    {
        public const int Count = 8;
        public const int Slots = 3;

        public static readonly Color Cyan = new Color32(46, 242, 255, 255);
        public static readonly Color Magenta = new Color32(255, 46, 154, 255);
        public static readonly Color Gold = new Color32(255, 196, 46, 255);
        public static readonly Color Ink = new Color32(8, 5, 16, 255);
        public static readonly Color Paper = new Color32(250, 247, 240, 255);

        static readonly string[] Names = { "SHIELD", "BOLT", "SHUNT", "MINE", "BARGE", "SHOCK", "REPAIR", "NITRO" };
        static readonly string[] Keys = { "shield", "bolt", "shunt", "mine", "barge", "shock", "repair", "nitro" };
        static readonly SkillKind[] Kinds = { SkillKind.Defence, SkillKind.Attack, SkillKind.Attack, SkillKind.Attack, SkillKind.Defence, SkillKind.Attack, SkillKind.Boost, SkillKind.Boost };
        // Seconds of holding to reach the buffed version.
        static readonly float[] Charge = { 0.9f, 0.9f, 1.2f, 1.0f, 1.0f, 1.3f, 0.8f, 0.8f };
        // Does the direction matter? (Shield, Barge, Repair and Nitro work the same whichever button.)
        static readonly bool[] Aimed = { false, true, true, true, false, true, false, false };

        /// <summary>Damage each hit does (the damage bar is 100). Buffed hits do more (see each skill).</summary>
        public static readonly float BoltDamage = 7f, ShuntDamage = 30f, MineDamage = 25f, BargeDamage = 12f, ShockDamage = 8f;

        static readonly string[] Straight =
        {
            "Bubble for 6 s. Eats one hit.",
            "Three shots, one per click. Light damage.",
            "Orb that follows the car ahead (or behind) round corners. Heavy hit.",
            "Bomb that bounces down the road. Goes off on the first car it touches.",
            "Blast round your car: knocks everyone close away and wipes out shots and bombs near you.",
            "Tornado sent down the road. Any car that drives into it gets spun and hurt.",
            "Patches the car up.",
            "Half a tank of nitro, straight in. Never takes a slot.",
        };
        static readonly string[] Buffed =
        {
            "9 s, and hits bounce back at whoever sent them.",
            "A heavier, faster shot that hits harder.",
            "Locks on hard and rolls them.",
            "Three bombs across the road.",
            "Bigger blast, rolls the cars it hits.",
            "Bigger tornado that lasts longer.",
            "Fixes all of it, and 2 s where nothing can hurt you.",
            "A full tank.",
        };

        public static string Name(SkillType s) { return s == SkillType.None ? "EMPTY" : Names[(int)s]; }
        /// <summary>Lower-case key, as the kit's pickup slots use it ("pickup.bolt").</summary>
        public static string Key(SkillType s) { return s == SkillType.None ? "" : Keys[(int)s]; }
        public static SkillKind Kind(SkillType s) { return Kinds[(int)s]; }
        public static float ChargeTime(SkillType s) { return Charge[(int)s]; }
        /// <summary>How many uses one pickup gives: Bolt is three shots, the rest one.</summary>
        public static int Uses(SkillType s) { return s == SkillType.Bolt ? 3 : 1; }
        /// <summary>Does it hurt other cars? (Fire flashes the screen red for these, green for the rest.)</summary>
        public static bool Hurts(SkillType s) { return s != SkillType.None && (Kind(s) == SkillKind.Attack || s == SkillType.Barge); }
        public static bool IsAimed(SkillType s) { return s != SkillType.None && Aimed[(int)s]; }
        public static string StraightText(SkillType s) { return Straight[(int)s]; }
        public static string BuffedText(SkillType s) { return Buffed[(int)s]; }

        public static Color KindColor(SkillType s)
        {
            if (s == SkillType.None) return new Color(1f, 1f, 1f, 0.25f);
            switch (Kind(s)) { case SkillKind.Defence: return Cyan; case SkillKind.Attack: return Magenta; default: return Gold; }
        }

        /// <summary>
        /// What a fan drop holds, by race position (0 = leading, 1 = last). Leaders mostly get defence (Shield,
        /// Barge, Mine to drop behind), the back of the field the big attacks and the nitro. Repair shows up more
        /// for a car that's badly damaged.
        /// </summary>
        public static SkillType Roll(float place01, float damage01)
        {
            //                Shield Bolt Shunt Mine Barge Shock Repair Nitro
            float[] front = { 22f, 14f, 4f, 24f, 16f, 6f, 6f, 8f };
            float[] back = { 8f, 16f, 20f, 6f, 8f, 16f, 8f, 18f };
            var w = new float[Count];
            float total = 0f;
            for (int i = 0; i < Count; i++) { w[i] = Mathf.Lerp(front[i], back[i], place01); total += w[i]; }
            float extraRepair = damage01 * 30f;
            w[(int)SkillType.Repair] += extraRepair; total += extraRepair;
            float r = Random.value * total;
            for (int i = 0; i < Count; i++) { r -= w[i]; if (r <= 0f) return (SkillType)i; }
            return SkillType.Bolt;
        }
    }
}
