using System.Collections.Generic;
using ShiftRush.Core;
using ShiftRush.Vehicles;
using UnityEditor;
using UnityEngine;

namespace ShiftRush.EditorTools
{
    /// <summary>
    /// Builds the garage's cars from the ARCADE pack: each one is the Zephyr's RCC Pro setup (engine, gearbox,
    /// axles, stability, nitro, the game's own scripts) with another model's body and wheels dropped in, then tuned
    /// to its role. Registers them in the RaceCatalog with stats, a nitro effect and a picture. Once a car has a
    /// nitro effect, rebuilding leaves its nitro alone (tune it in SHIFT RUSH → Cars → Nitro Bench).
    /// SHIFT RUSH → Cars → Build Car Ladder. Safe to run again: new cars are built, existing ones retuned in place
    /// (their damage, nitro points and parts are kept), catalog entries updated and put in garage order.
    /// </summary>
    public static class CarBuilder
    {
        const string Base = "Assets/_ShiftRush/Prefabs/Vehicles/Car_Zephyr.prefab";
        const string Out = "Assets/_ShiftRush/Prefabs/Vehicles/";
        const string Pack = "Assets/ARCADE - Ultimate Vehicles Pack/Prefabs (Meshes Only)/Land/";
        const string Thrusters = "Assets/GabrielAguiarProductions/UniqueSciFiVol_1/Prefabs/vfx_SciFiThruster";

        class Spec
        {
            public string id, name, model, tagline, thruster;
            [Tooltip("Kept for later: not built, and taken out of the catalog.")]
            public bool shelved;
            [Tooltip("Rear tyre grip, if different from the front (lower = slides more). 0 = same as grip.")]
            public float rearGrip;
            public Color accent;
            public CarTier tier = CarTier.Street;
            public int price;
            [Tooltip("Combat (CarCombat): damage taken times this, shove power, and resistance to being shoved.")]
            public float armour = 1f, shove = 1f, steadiness = 1f;
            public float mass, torque, maxKmh, steer, grip = 1f;
            public float nosMultiplier = 2.5f, nosSeconds = 3f, nitroScale = 0.3f;
            public float suspension = 0.2f, spring = 35000f, damper = 4500f;
            [Tooltip("Height of the centre of mass (car space; the ground is about -0.65). Lower = harder to roll.")]
            public float comY = -0.26f;
            public float antiroll = 500f;
            public float cameraDistance, cameraHeight; // 0 = the track's own
            [Tooltip("What kind of car it is. Sets its drift character.")]
            public CarType type = CarType.AllRounder;

        }

        // The garage ladder, in garage order. Three tiers of four: each tier has a grip, a speed, a drift and a
        // muscle-or-heavy car. A higher tier beats a lower one overall, cars in the same tier trade strengths
        // (the heavies trade top speed for armour and shove). Stat bars on the cards are worked out from these
        // physics numbers (see Stats), so a card never lies. Add a car: add a Spec here and run Build Car Ladder.
        static List<Spec> Specs()
        {
            return new List<Spec>
            {
                // ---------------- STREET
                new Spec { id = "zephyr", name = "Zephyr", model = "Racing/S Class/Zephyr", tier = CarTier.Street, price = 0,
                    tagline = "The all-rounder. No weak spot, no superpower.", accent = new Color32(255, 64, 216, 255),
                    mass = 1250f, torque = 420f, maxKmh = 185f, steer = 40f, grip = 1.0f, type = CarType.AllRounder },
                new Spec { id = "tetsuo", name = "Tetsuo", model = "Racing/R Class/Tetsuo", tier = CarTier.Street, price = 1500,
                    tagline = "Born sideways. Best drifter on the street, light in a fight.", accent = new Color32(255, 60, 80, 255),
                    mass = 1150f, torque = 430f, maxKmh = 180f, steer = 45f, grip = 1.05f, rearGrip = 0.82f, thruster = "07",
                    armour = 1.15f, shove = 0.85f, type = CarType.Tuner },
                new Spec { id = "blackout", name = "Blackout", model = "Racing/B Class/Blackout", tier = CarTier.Street, price = 3000,
                    tagline = "All muscle. Brutal launch, the longest nitro, hates corners.", accent = new Color32(40, 110, 255, 255),
                    mass = 1550f, torque = 600f, maxKmh = 195f, steer = 33f, grip = 0.88f,
                    nosMultiplier = 3.3f, nosSeconds = 4.5f, nitroScale = 0.36f, thruster = "03",
                    armour = 0.85f, shove = 1.25f, steadiness = 1.2f, type = CarType.Muscle },
                new Spec { id = "phobos", name = "Phobos", model = "Racing/X Class/Phobos", tier = CarTier.Street, price = 4000,
                    tagline = "Monster truck. Slow, but nothing stops it and it wins every shove.", accent = new Color32(150, 255, 60, 255),
                    mass = 2400f, torque = 780f, maxKmh = 165f, steer = 33f, grip = 1.0f, nitroScale = 0.42f,
                    suspension = 0.45f, spring = 70000f, damper = 7000f, comY = -0.7f, antiroll = 16000f,
                    cameraDistance = 7.2f, cameraHeight = 2.7f, thruster = "04",
                    armour = 0.6f, shove = 1.6f, steadiness = 1.8f, type = CarType.Heavy },

                // ---------------- PRO
                new Spec { id = "predator", name = "Predator", model = "Racing/R Class/Predator", tier = CarTier.Pro, price = 6000,
                    tagline = "A race car on a leash. Corners like it's on rails.", accent = new Color32(255, 150, 30, 255),
                    mass = 1250f, torque = 480f, maxKmh = 205f, steer = 42f, grip = 1.3f, thruster = "10", type = CarType.RaceCar },
                new Spec { id = "fireburst", name = "Fireburst", model = "Racing/R Class/Fireburst", tier = CarTier.Pro, price = 8000,
                    tagline = "Flat out or nothing. Fastest in Pro, twitchy and fragile.", accent = new Color32(56, 225, 255, 255),
                    mass = 1180f, torque = 540f, maxKmh = 225f, steer = 37f, grip = 0.95f, thruster = "02",
                    armour = 1.2f, shove = 0.9f, type = CarType.Supercar },
                new Spec { id = "kurumi", name = "Kurumi", model = "Racing/R Class/Kurumi", tier = CarTier.Pro, price = 9500,
                    tagline = "Drift royalty. Holds a slide forever, big drift boosts.", accent = new Color32(255, 120, 200, 255),
                    mass = 1150f, torque = 520f, maxKmh = 210f, steer = 47f, grip = 1.1f, rearGrip = 0.8f, thruster = "06",
                    armour = 1.15f, shove = 0.85f, type = CarType.Tuner },
                new Spec { id = "vindicator", name = "Vindicator", model = "Racing/B Class/Vindicator", tier = CarTier.Pro, price = 11000,
                    tagline = "A battering ram with a rocket. Huge nitro, huge shove.", accent = new Color32(255, 200, 40, 255),
                    mass = 1600f, torque = 700f, maxKmh = 220f, steer = 33f, grip = 0.9f,
                    nosMultiplier = 3.6f, nosSeconds = 5f, nitroScale = 0.38f, thruster = "05",
                    armour = 0.8f, shove = 1.35f, steadiness = 1.3f, type = CarType.Muscle },

                // ---------------- ELITE
                new Spec { id = "nemean", name = "Nemean", model = "Racing/R Class/Nemean", tier = CarTier.Elite, price = 14000,
                    tagline = "Glued to the road. The best grip in the game.", accent = new Color32(60, 255, 190, 255),
                    mass = 1220f, torque = 560f, maxKmh = 230f, steer = 42f, grip = 1.45f, thruster = "09", type = CarType.RaceCar },
                new Spec { id = "kratos", name = "Kratos", model = "Racing/X Class/Kratos", tier = CarTier.Elite, price = 16000,
                    tagline = "The tank. Takes half damage and flattens anything it touches.", accent = new Color32(180, 180, 200, 255),
                    mass = 2600f, torque = 950f, maxKmh = 195f, steer = 33f, grip = 1.05f, nitroScale = 0.42f,
                    suspension = 0.45f, spring = 75000f, damper = 7500f, comY = -0.7f, antiroll = 16000f,
                    cameraDistance = 7.2f, cameraHeight = 2.7f, thruster = "08",
                    armour = 0.5f, shove = 1.8f, steadiness = 2f, type = CarType.Heavy },
                new Spec { id = "saturn", name = "Saturn", model = "Racing/S Class/Saturn", tier = CarTier.Elite, price = 19000,
                    tagline = "The ultimate drifter. Fast, loose, made for style.", accent = new Color32(170, 90, 255, 255),
                    mass = 1150f, torque = 600f, maxKmh = 235f, steer = 48f, grip = 1.12f, rearGrip = 0.78f, thruster = "11",
                    armour = 1.15f, shove = 0.85f, type = CarType.Tuner },
                new Spec { id = "ragnarok", name = "Ragnarok", model = "Racing/R Class/Ragnarok", tier = CarTier.Elite, price = 25000,
                    tagline = "Hypercar. The fastest thing in the game, and the easiest to break.", accent = new Color32(255, 40, 40, 255),
                    mass = 1150f, torque = 680f, maxKmh = 255f, steer = 35f, grip = 0.95f, thruster = "01",
                    armour = 1.3f, shove = 0.8f, type = CarType.Supercar },
            };
        }

        /// <summary>The card's 0..10 bars from the real physics numbers.</summary>
        static void Stats(Spec s, out int top, out int accel, out int handling, out int boost)
        {
            top = Bar(s.maxKmh, 150f, 260f);
            accel = Bar(s.torque / s.mass, 0.28f, 0.6f);
            handling = Bar(Mathf.Lerp(s.grip, s.rearGrip > 0f ? s.rearGrip : s.grip, 0.5f) * (s.steer / 40f), 0.75f, 1.45f);
            boost = Bar(s.nosMultiplier * s.nosSeconds, 6f, 18f);
        }

        static int Bar(float v, float lo, float hi) { return Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(2f, 10f, Mathf.InverseLerp(lo, hi, v))), 1, 10); }

        [MenuItem("SHIFT RUSH/Cars/Build Car Ladder")]
        public static void BuildLadder()
        {
            var cat = AssetDatabase.LoadAssetAtPath<RaceCatalog>("Assets/_ShiftRush/Resources/RaceCatalog.asset");
            var basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Base);
            if (cat == null || basePrefab == null) { Debug.LogError("[SHIFT//RUSH] Catalog or Car_Zephyr missing."); return; }
            var specs = Specs();
            int built = 0, tuned = 0;
            foreach (var s in specs)
            {
                if (s.shelved) { cat.cars.RemoveAll(c => c.id == s.id); continue; }
                string path = Out + "Car_" + s.name + ".prefab";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                // Existing cars are retuned in place, so their damage, nitro points and part fitting are kept.
                if (prefab == null) { prefab = BuildCar(s, basePrefab); if (prefab == null) continue; built++; }
                else tuned++;
                Retune(path, s);
                Register(cat, s, prefab);
            }
            // Garage order: the ladder first, anything else after.
            var order = new List<string>(); foreach (var s in specs) order.Add(s.id);
            cat.cars.Sort((a, b) =>
            {
                int ia = order.IndexOf(a.id), ib = order.IndexOf(b.id);
                if (ia < 0) ia = 999; if (ib < 0) ib = 999;
                return ia.CompareTo(ib);
            });
            EditorUtility.SetDirty(cat);
            AssetDatabase.SaveAssets();
            Debug.Log("[SHIFT//RUSH] Car ladder: built " + built + " new, retuned " + tuned + ". Run Cars > Enable Car Damage, place new nitro points in Cars > Nitro Bench, then rebuild the main menu for pictures.");
        }

        /// <summary>Sets a car prefab's driving and combat numbers from its spec (engine, weight, tyres, steering, nitro, CarCombat).</summary>
        static void Retune(string path, Spec s)
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var rb = root.GetComponent<Rigidbody>(); if (rb != null) rb.mass = s.mass;
                var engine = root.GetComponentInChildren<RCCP_Engine>(true);
                if (engine != null) { engine.maximumTorqueAsNM = s.torque; engine.maximumSpeed = s.maxKmh; }
                foreach (var axle in root.GetComponentsInChildren<RCCP_Axle>(true)) if (axle.isSteer) axle.maxSteerAngle = s.steer;
                foreach (var wc in root.GetComponentsInChildren<RCCP_WheelCollider>(true))
                {
                    bool front = wc.transform.parent.name.Contains("Front");
                    wc.grip = !front && s.rearGrip > 0f ? s.rearGrip : s.grip;
                }
                var nos = root.GetComponentInChildren<RCCP_Nos>(true);
                if (nos != null) { nos.torqueMultiplier = s.nosMultiplier; nos.durationTime = s.nosSeconds; nos.timer = s.nosSeconds; }
                var combat = root.GetComponent<CarCombat>(); if (combat == null) combat = root.AddComponent<CarCombat>();
                combat.armour = s.armour; combat.shove = s.shove; combat.steadiness = s.steadiness;
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        [MenuItem("SHIFT RUSH/Build Cars")]
        public static void BuildAll() { BuildLadder(); }

        /// <summary>Old full rebuild: every prefab from scratch (loses damage setup and hand tuning). Kept for emergencies.</summary>
        public static void RebuildAllFromScratch()
        {
            var cat = AssetDatabase.LoadAssetAtPath<RaceCatalog>("Assets/_ShiftRush/Resources/RaceCatalog.asset");
            var basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Base);
            if (cat == null || basePrefab == null) { Debug.LogError("[SHIFT//RUSH] Catalog or Car_Zephyr missing."); return; }
            int built = 0;
            foreach (var s in Specs())
            {
                if (s.shelved) { cat.cars.RemoveAll(c => c.id == s.id); continue; }
                var prefab = BuildCar(s, basePrefab);
                if (prefab == null) continue;
                Register(cat, s, prefab);
                built++;
            }
            EditorUtility.SetDirty(cat);
            AssetDatabase.SaveAssets();
            Debug.Log("[SHIFT//RUSH] Built " + built + " cars. Rebuild the main menu for their pictures.");
        }

        static GameObject BuildCar(Spec s, GameObject basePrefab)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Pack + s.model + ".prefab");
            if (source == null) { Debug.LogWarning("[SHIFT//RUSH] No pack model " + s.model); return null; }

            var car = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);
            PrefabUtility.UnpackPrefabInstance(car, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            car.name = "Car_" + s.name;
            car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            try
            {
                // Swap the Zephyr's model for this one, its origin on the ground as before.
                var old = car.transform.Find("Zephyr");
                Vector3 offset = old.localPosition;
                Object.DestroyImmediate(old.gameObject);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(source);
                PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                model.transform.SetParent(car.transform, false);
                model.transform.localPosition = offset;
                model.name = s.name;

                // Wheels: each RCC wheel collider follows the model's wheel of the same corner.
                var wheels = new Dictionary<string, Transform>();
                foreach (var t in model.GetComponentsInChildren<Transform>(true)) wheels[t.name] = t;
                foreach (var wc in car.GetComponentsInChildren<RCCP_WheelCollider>(true))
                {
                    bool front = wc.transform.parent.name.Contains("Front");
                    bool left = wc.name.EndsWith("_L");
                    string key = (front ? "Front" : "Rear") + (left ? "Left" : "Right") + "Wheel";
                    Transform w;
                    if (!wheels.TryGetValue(key, out w)) { Debug.LogWarning("[SHIFT//RUSH] " + s.name + " has no " + key); continue; }
                    wc.wheelModel = w;
                    var mf = w.GetComponent<MeshFilter>();
                    float radius = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds.extents.y * w.lossyScale.y : 0.37f;
                    Vector3 centre = car.transform.InverseTransformPoint(mf != null && mf.sharedMesh != null ? w.TransformPoint(mf.sharedMesh.bounds.center) : w.position);
                    var col = wc.GetComponent<WheelCollider>();
                    col.radius = radius;
                    col.suspensionDistance = s.suspension;
                    var spring = col.suspensionSpring; spring.spring = s.spring; spring.damper = s.damper; col.suspensionSpring = spring;
                    // Rest the wheel about half way into its travel, like the Zephyr.
                    wc.transform.position = car.transform.TransformPoint(centre + Vector3.up * s.suspension * 0.49f);
                    wc.grip = !front && s.rearGrip > 0f ? s.rearGrip : s.grip;
                }

                // The body's collider: the cabin box, clear of the wheels underneath.
                var body = model.transform.Find("Body");
                if (body != null)
                {
                    var mf = body.GetComponent<MeshFilter>();
                    var b = mf.sharedMesh.bounds;
                    var box = body.gameObject.AddComponent<BoxCollider>();
                    float bottom = b.min.y + b.size.y * 0.32f, top = b.max.y - b.size.y * 0.08f;
                    box.center = new Vector3(b.center.x, (bottom + top) * 0.5f, b.center.z);
                    box.size = new Vector3(b.size.x, top - bottom, b.size.z * 0.98f);
                }

                // Tuning.
                car.GetComponent<Rigidbody>().mass = s.mass;
                var engine = car.GetComponentInChildren<RCCP_Engine>(true);
                engine.maximumTorqueAsNM = s.torque;
                engine.maximumSpeed = s.maxKmh;
                foreach (var axle in car.GetComponentsInChildren<RCCP_Axle>(true))
                {
                    if (axle.isSteer) axle.maxSteerAngle = s.steer;
                    axle.antirollForce = s.antiroll;
                }
                var com = car.transform.Find("RCCP_Modules/RCCP_Aero/COM");
                if (com != null) com.localPosition = new Vector3(0f, s.comY, 0f);
                var nos = car.GetComponentInChildren<RCCP_Nos>(true);
                if (nos != null) { nos.torqueMultiplier = s.nosMultiplier; nos.durationTime = s.nosSeconds; nos.timer = s.nosSeconds; }

                var prefab = PrefabUtility.SaveAsPrefabAsset(car, Out + "Car_" + s.name + ".prefab");
                // Every Grip Pro feature, with this car's drift character.
                Debug.Log("[SHIFT//RUSH] " + CarSetupWizard.Apply(prefab, new CarSetupWizard.Options { drift = CarTypes.Drift(s.type) }));
                return prefab;
            }
            finally { Object.DestroyImmediate(car); }
        }

        static void Register(RaceCatalog cat, Spec s, GameObject prefab)
        {
            var c = cat.cars.Find(x => x.id == s.id);
            bool fresh = c == null;
            if (fresh) { c = new RaceCatalog.Car(); cat.cars.Add(c); }
            c.id = s.id; c.displayName = s.name; c.tagline = s.tagline; c.prefab = prefab; c.type = s.type;
            Stats(s, out c.topSpeed, out c.acceleration, out c.handling, out c.boost);
            c.accent = s.accent; c.tier = s.tier; c.price = s.price;
            c.cameraDistance = s.cameraDistance; c.cameraHeight = s.cameraHeight;
            if (!fresh && c.nitroVfx != null) return;
            if (string.IsNullOrEmpty(s.thruster)) return; // keeps the base car's own nitro effect // nitro is tuned in the Nitro Bench after the first build: keep it
            c.nitroVfx = AssetDatabase.LoadAssetAtPath<GameObject>(Thrusters + s.thruster + ".prefab");
            c.nitroRotation = new Vector3(0f, -90f, 0f);
            c.nitroScale = s.nitroScale;
            if (c.nitroHide == null || c.nitroHide.Length == 0) c.nitroHide = new[] { "SpaceshipMesh" };
        }
    }
}
