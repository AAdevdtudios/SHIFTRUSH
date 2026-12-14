using System.Collections.Generic;
using UnityEngine;

namespace ShiftRush.Core
{
    /// <summary>
    /// The three cars a Relay runs, in lap order. Picked on the event board and remembered. Anything missing or no
    /// longer owned is filled with the player's best other cars (by tier, then price).
    /// </summary>
    public static class RelayGarage
    {
        public const int Legs = 3;
        const string Key = "SR_RelayCars";

        /// <summary>The player owns enough cars to run a Relay.</summary>
        public static bool CanRun => Owned().Count >= Legs;

        /// <summary>Cars picked on the board, in order (may be fewer than three).</summary>
        public static List<RaceCatalog.Car> Picked()
        {
            var list = new List<RaceCatalog.Car>();
            var cat = RaceCatalog.Instance;
            if (cat == null) return list;
            foreach (var id in PlayerPrefs.GetString(Key, "").Split(','))
            {
                var car = cat.cars.Find(c => c.id == id);
                if (car != null && car.prefab != null && PlayerProfile.OwnsCar(car) && !list.Contains(car)) list.Add(car);
                if (list.Count == Legs) break;
            }
            return list;
        }

        /// <summary>The full lineup: the picks, topped up with the best owned cars.</summary>
        public static List<RaceCatalog.Car> Lineup()
        {
            var list = Picked();
            foreach (var car in Owned())
            {
                if (list.Count >= Legs) break;
                if (!list.Contains(car)) list.Add(car);
            }
            return list;
        }

        public static RaceCatalog.Car Leg(int index)
        {
            var list = Lineup();
            return list.Count == 0 ? null : list[Mathf.Clamp(index, 0, list.Count - 1)];
        }

        /// <summary>Adds a car to the end of the lineup, or takes it out if it's already in.</summary>
        public static void Toggle(RaceCatalog.Car car)
        {
            var list = Picked();
            if (!list.Remove(car))
            {
                if (list.Count >= Legs) list.RemoveAt(list.Count - 1);
                list.Add(car);
            }
            PlayerPrefs.SetString(Key, string.Join(",", list.ConvertAll(c => c.id)));
            PlayerPrefs.Save();
        }

        /// <summary>Owned, drivable cars, best first.</summary>
        public static List<RaceCatalog.Car> Owned()
        {
            var list = new List<RaceCatalog.Car>();
            var cat = RaceCatalog.Instance;
            if (cat == null) return list;
            foreach (var car in cat.cars) if (car.prefab != null && PlayerProfile.OwnsCar(car)) list.Add(car);
            list.Sort((a, b) => a.tier != b.tier ? b.tier.CompareTo(a.tier) : b.price.CompareTo(a.price));
            return list;
        }

        /// <summary>The top tier in the lineup: the tier rivals match on the harder levels.</summary>
        public static CarTier TopTier()
        {
            var tier = CarTier.Street;
            foreach (var car in Lineup()) if (car.tier > tier) tier = car.tier;
            return tier;
        }
    }
}
