using UnityEngine;

namespace ShiftRush.Vehicles
{
    /// <summary>
    /// Optional: a car whose body can be dented can also be repaired. The Repair skill and the wreck reset call this so
    /// the panels spring back. The vehicle package implements it (the RCC Pro adapter uses RCC's own dent repair).
    /// </summary>
    public interface IVehicleRepair
    {
        /// <summary>Restores the body shape (dents, broken lights, loose parts).</summary>
        void RepairBody();
    }
}
