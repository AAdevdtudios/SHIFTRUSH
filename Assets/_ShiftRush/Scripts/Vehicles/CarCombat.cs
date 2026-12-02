using UnityEngine;

namespace ShiftRush.Vehicles
{
    /// <summary>
    /// How a car fights, so the car you pick matters in a brawl and not just on the road. Heavy and muscle cars soak up
    /// hits and shove hard, light speed cars break easier and push less. Set per car by SHIFT RUSH → Cars → Build Car
    /// Ladder (Editor/CarBuilder.cs), or by hand on the car prefab. A car without one fights at 1 / 1 / 1.
    /// Read by SkillUser.AddDamage (armour) and KnockTumble.Hit (shove and steadiness).
    /// </summary>
    public class CarCombat : MonoBehaviour
    {
        [Tooltip("Damage taken, times this. 0.5 = takes half (tank), 1.3 = takes 30% more (glass cannon).")]
        [Range(0.3f, 2f)] public float armour = 1f;
        [Tooltip("How hard this car's shoves, barges and rams push others, times this.")]
        [Range(0.5f, 2f)] public float shove = 1f;
        [Tooltip("How well this car stands up to being shoved. 2 = pushed half as far.")]
        [Range(0.5f, 2.5f)] public float steadiness = 1f;

        public static float Armour(Component c) { var k = Find(c); return k != null ? k.armour : 1f; }
        public static float Shove(Component c) { var k = Find(c); return k != null ? k.shove : 1f; }
        public static float Steadiness(Component c) { var k = Find(c); return k != null ? k.steadiness : 1f; }

        static CarCombat Find(Component c) { return c != null ? c.GetComponentInParent<CarCombat>() : null; }
    }
}
