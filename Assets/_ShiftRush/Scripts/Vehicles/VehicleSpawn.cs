using UnityEngine;

namespace ShiftRush.Vehicles
{
    /// <summary>
    /// Spawns cars (the player's chosen car, rivals) through whichever vehicle package is installed. The RCC Pro adapter registers
    /// its own spawner so a rival never steals the player's camera or controls; the fallback is a plain Instantiate.
    /// </summary>
    public static class VehicleSpawn
    {
        public static System.Func<GameObject, Vector3, Quaternion, IVehicle> Rival = (prefab, pos, rot) =>
        {
            var go = Object.Instantiate(prefab, pos, rot);
            return go.GetComponent<IVehicle>();
        };

        /// <summary>Makes a car stronger (or weaker): engine torque, top speed and tyre grip, × the factor.</summary>
        /// <summary>Strips body dents from a car (set by the vehicle backend).</summary>
        public static System.Action<GameObject> NoDents = car => { };
        public static System.Action<GameObject, float> Boost = (car, factor) => { };

        /// <summary>A car's real performance from its physics: top speed (km/h), pull (engine torque per tonne)
        /// and average tyre grip. Zero when the controller can't say.</summary>
        public static System.Func<GameObject, Vector3> Performance = car => Vector3.zero;

        /// <summary>Scales a car's top speed, pull and grip separately (performance matching).</summary>
        public static System.Action<GameObject, float, float, float> Tune = (car, speed, pull, grip) => { };

        /// <summary>Spawns the player's car: it takes the camera, dashboard and controls.</summary>
        public static System.Func<GameObject, Vector3, Quaternion, IVehicle> Player = (prefab, pos, rot) =>
        {
            var go = Object.Instantiate(prefab, pos, rot);
            return go.GetComponent<IVehicle>();
        };
    }
}
