using System.Collections.Generic;
using ShiftRush.Race;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ShiftRush.EditorTools
{
    /// <summary>
    /// Builds 6-lane city tracks from a short <see cref="Plan"/>: the corners (with heights for flyovers), the lap
    /// fractions where an overpass crosses overhead, and which district each part of the map is (downtown towers,
    /// midtown, old town, harbour, industrial, open highway). Concrete barriers line both edges, so nobody leaves the
    /// road or reaches a bridge. Then Mega City buildings facing the street, street lights, trees and billboards on
    /// the highway, street furniture on the pavement behind the barriers (nothing on the road), and the Race Track Wizard's steps.
    ///
    /// To make a new track: copy one of the plan methods below, change the corners and zones, add a menu item.
    /// Rerun a menu item to rebuild that track; tune the plan here, not in the scene.
    /// </summary>
    public static partial class BoulevardTrackBuilder
    {
        public enum District { Downtown, Midtown, OldTown, Harbour, Industrial, Highway }

        public class Zone
        {
            public Rect area; public District kind;
            public Zone(float xMin, float zMin, float xMax, float zMax, District k) { area = Rect.MinMaxRect(xMin, zMin, xMax, zMax); kind = k; }
        }

        public class Plan
        {
            public string id, name, scene, description, kroma;
            /// <summary>Weather id the track uses on "Track default" (Weather Wizard). Empty = the Kroma look baked in.</summary>
            public string defaultWeather = "day";
            public string[] tips;
            public int laps = 2;
            /// <summary>x east, y height (flyovers), z north, in metres, in driving order. Points in a straight line make ramps.</summary>
            public Vector3[] corners;
            public float scale = 1f;
            public float cornerRadius = 45f;
            /// <summary>Lap fractions where an overpass crosses above the road (moved to the nearest straight).</summary>
            public float[] bridges = new float[0];
            public Zone[] zones = new Zone[0];
            public District fallback = District.Midtown;
            /// <summary>Sea south of this z (NaN = no sea).</summary>
            public float seaZ = float.NaN;
            public int dressEvery = 4; // knockable clutter every n road samples (5 m each)
            public int seed = 7;
            /// <summary>A sprint from the first corner to the last: open road, one run, start and finish at the ends.</summary>
            public bool sprint;
        }

        // ------------------------------------------------------------------ the tracks

        [MenuItem("SHIFT RUSH/Tracks/Build Meridian Six (6-lane city)")]
        public static string BuildMeridian() { return Build(Meridian()); }

        [MenuItem("SHIFT RUSH/Tracks/Build Downtown to Dry Creek (sprint, city to country)")]
        public static string BuildDryCreek() { return Build(DryCreek()); }

        /// <summary>
        /// A 7 km sprint, A to B: a standing start in the downtown towers, out through midtown and the old
        /// suburbs, onto the open interstate, over the Coyote viaduct, through farm country and into the main
        /// street of Dry Creek. No laps: one run.
        /// </summary>
        public static Plan DryCreek()
        {
            return new Plan
            {
                id = "drycreek", name = "Downtown to Dry Creek", scene = "Track_DryCreek", laps = 1, seed = 131, sprint = true,
                kroma = "Kroma_Profile_21_90sSummer", cornerRadius = 60f,
                description = "A sprint, not a circuit. Standing start under the downtown towers, out past the suburbs, up the interstate, over the Coyote viaduct and through farm country to the finish on Dry Creek's main street.",
                tips = new[]
                {
                    "One run, A to B. There is no next lap to fix a mistake.",
                    "Downtown is three tight 90s before the road opens up. Don't waste nitro in the towers.",
                    "The interstate is flat out. Draft, then pass before the viaduct.",
                    "The finish is in Dry Creek's main street. The last corner is the farm-town left, brake early.",
                },
                corners = new[]
                {
                    // Downtown: the grid and the first three 90s.
                    new Vector3(-150, 0, 0), new Vector3(700, 0, 0), new Vector3(700, 0, 450), new Vector3(1250, 0, 450),
                    // Midtown and the old suburbs.
                    new Vector3(1250, 0, 1050), new Vector3(1900, 0, 1300),
                    // Interstate and the Coyote viaduct.
                    new Vector3(2700, 0, 1300), new Vector3(2820, 0, 1350), new Vector3(2990, 11, 1420), new Vector3(3330, 11, 1560), new Vector3(3500, 0, 1630),
                    // Farm country.
                    new Vector3(4200, 0, 1500), new Vector3(4800, 0, 1950), new Vector3(5300, 0, 1950),
                    // Dry Creek: main street and the finish.
                    new Vector3(5600, 0, 2300), new Vector3(5600, 0, 3000),
                },
                bridges = new[] { 0.12f, 0.34f, 0.72f },
                zones = new[]
                {
                    new Zone(-500, -400, 1000, 300, District.Downtown),
                    new Zone(1000, -100, 1600, 800, District.Midtown),
                    new Zone(-500, 300, 1000, 900, District.Midtown),
                    new Zone(1000, 800, 2100, 1700, District.OldTown),
                    new Zone(5150, 2150, 6100, 3400, District.OldTown),
                },
                fallback = District.Highway,
            };
        }

        [MenuItem("SHIFT RUSH/Tracks/Build Harbour to Heights (city to city, 1 lap)")]
        public static string BuildHarbourToHeights() { return Build(HarbourToHeights()); }

        /// <summary>A 4.9 km street circuit on six-lane boulevards: towers, a flyover, four bridges overhead.</summary>
        public static Plan Meridian()
        {
            return new Plan
            {
                id = "meridian", name = "Meridian Six", scene = "Track_MeridianSix", laps = 2, seed = 61,
                kroma = "Kroma_Profile_31_GoldenHorizon",
                description = "Six lanes wide and lined with towers: the Meridian boulevard, the Foundry sweeper, the Kessler flyover and the old town run home.",
                tips = new[]
                {
                    "Six lanes means six lines. The inside of every 90 is wider than it looks.",
                    "The Kessler flyover drops you into the old town. Brake at the crest, not after it.",
                    "The barriers slide you along. Lean on them in a pinch, never head on.",
                    "Roadworks block half the boulevard. Pick your side early.",
                },
                corners = new[]
                {
                    new Vector3(-500, 0, 0), new Vector3(650, 0, 0), new Vector3(800, 0, -150), new Vector3(800, 0, -650),
                    new Vector3(450, 0, -650), new Vector3(450, 0, -450), new Vector3(100, 0, -450),
                    // The Kessler flyover: up 10 m, across the cross avenue, back down.
                    new Vector3(100, 0, -510), new Vector3(100, 10, -650), new Vector3(100, 10, -800), new Vector3(100, 0, -940),
                    new Vector3(100, 0, -1000), new Vector3(-350, 0, -1000), new Vector3(-650, 0, -700), new Vector3(-650, 0, -150),
                },
                bridges = new[] { 0.06f, 0.17f, 0.33f, 0.9f },
                zones = new[]
                {
                    new Zone(-750, -260, 950, 450, District.Downtown),
                    new Zone(600, -950, 1150, -260, District.Industrial),
                    new Zone(-900, -1350, 600, -720, District.OldTown),
                },
                fallback = District.Midtown,
            };
        }

        /// <summary>One long lap, about 10 km: Port Haldane, the interstate, the viaduct into the Heights, the coast road home.</summary>
        public static Plan HarbourToHeights()
        {
            return new Plan
            {
                id = "harbourheights", name = "Harbour to Heights", scene = "Track_HarbourToHeights", laps = 1, seed = 88,
                kroma = "Kroma_Profile_21_90sSummer", scale = 0.75f, cornerRadius = 55f, dressEvery = 6,
                description = "City to city in one lap: out of Port Haldane, up the interstate, over the viaduct into the Heights, and home along the coast road.",
                tips = new[]
                {
                    "One lap, no second chances. A clean start is worth more than a fast corner.",
                    "The interstate is flat out. Save nitro for the viaduct climb.",
                    "The Heights grid is four hard 90s in a row. Brake in a straight line.",
                    "The coast road is long and open. Draft whoever is ahead.",
                },
                corners = new[]
                {
                    new Vector3(-2400, 0, 200), new Vector3(-1700, 0, 200), new Vector3(-1200, 0, 500), new Vector3(-200, 0, 700),
                    new Vector3(700, 0, 600),
                    // The viaduct into the Heights.
                    new Vector3(820, 0, 555), new Vector3(980, 11, 495), new Vector3(1260, 11, 390), new Vector3(1404, 0, 336),
                    new Vector3(1500, 0, 300), new Vector3(2300, 0, 300), new Vector3(2300, 0, -200), new Vector3(1950, 0, -200),
                    new Vector3(1950, 0, -600), new Vector3(2400, 0, -600), new Vector3(2400, 0, -1000), new Vector3(1500, 0, -1100),
                    new Vector3(500, 0, -1300), new Vector3(-500, 0, -1200), new Vector3(-1500, 0, -1250), new Vector3(-2100, 0, -900),
                    new Vector3(-2100, 0, -400), new Vector3(-2700, 0, -400), new Vector3(-2700, 0, 200),
                },
                bridges = new[] { 0.035f, 0.4f, 0.47f, 0.95f },
                seaZ = -1060f,
                zones = new[]
                {
                    // Port Haldane (west): docks on the south side, old town to the north.
                    new Zone(-2250, -1000, -1250, -420, District.Harbour),
                    new Zone(-2250, -420, -1250, 420, District.OldTown),
                    // The Heights (east): towers to the north, midtown blocks to the south.
                    new Zone(1050, -480, 1950, 420, District.Downtown),
                    new Zone(1050, -900, 1950, -480, District.Midtown),
                },
                fallback = District.Highway,
            };
        }

        // ------------------------------------------------------------------ build

        const string Template = "Assets/_ShiftRush/Scenes/TestArena.unity";
        const string Pack = "Assets/JC_LP_MegaCity/Prefabs/";
        const float S = 1.6f; // scale on every city piece, as in Downtown Neon

        static Plan plan;
        static Transform root;
        static System.Random rng;
        static Dictionary<Vector2Int, List<Vector3>> clear;
        static List<Bounds> placed;

        public static string Build(Plan p)
        {
            if (EditorApplication.isPlaying) return "Stop Play mode first";
            plan = p; rng = new System.Random(p.seed); CityTrackBuilder.rng = new System.Random(p.seed + 1);
            clear = new Dictionary<Vector2Int, List<Vector3>>(); placed = new List<Bounds>();
            string scenePath = "Assets/_ShiftRush/Scenes/" + p.scene + ".unity";
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AssetDatabase.DeleteAsset(scenePath);
            AssetDatabase.CopyAsset(Template, scenePath);
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            foreach (var go in scene.GetRootGameObjects())
                if (go.name == "Plane" || go.GetComponent<RCCP_CarController>() != null) Object.DestroyImmediate(go);
            root = new GameObject(p.name).transform;

            var spline = TrackBuilder.BoulevardRoad(root, Rounded(), !p.sprint);
            var samples = TrackBuilder.SampleSpline(spline, 5f, p.sprint);
            foreach (var s in samples) Mark(s.pos);

            Flyovers(samples);
            int bridges = Bridges(samples);
            Ground(samples);
            int buildings = Roadside(samples);
            Lights(samples);

            var trackGo = new GameObject("Track");
            var info = trackGo.AddComponent<TrackInfo>();
            info.displayName = p.name; info.id = p.id; info.description = p.description; info.loadingTips = p.tips;
            info.laps = p.laps; info.halfWidth = TrackBuilder.WideHalf; info.checkpointSpacing = 160f;
            info.route = TrackInfo.RouteSource.RoadSpline; info.snapToGround = false;
            info.trackWalls = true; info.shiftRamps = false;
            info.pointToPoint = p.sprint;
            new GameObject("Route").transform.SetParent(trackGo.transform, false);

            // Nothing on the racing surface: street furniture lives on the pavement behind the barriers.
            var roadPts = new List<Vector3>(); foreach (var s in samples) roadPts.Add(s.pos);
            int knocks = StreetFurniture(roadPts);

            TrackBuilder.ApplyKroma(p.kroma);
            TrackBuilder.WideWallOffset = TrackBuilder.BarrierOffset + 1f;
            try
            {
                var wizard = EditorWindow.GetWindow<RaceTrackWizard>();
                typeof(RaceTrackWizard).GetMethod("RunAll", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(wizard, null);
            }
            finally { TrackBuilder.WideWallOffset = 0f; }
            CityTrackBuilder.CityRigCheck(scene);
            var cat = ShiftRush.Core.RaceCatalog.Instance;
            var entry = cat != null ? cat.tracks.Find(t => t.id == p.id) : null;
            if (entry != null) { entry.defaultWeather = p.defaultWeather; entry.sprint = p.sprint; EditorUtility.SetDirty(cat); AssetDatabase.SaveAssets(); }
            if (p.sprint) FinishArch();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            var line = Object.FindFirstObjectByType<RaceLine>();
            string report = p.name + ": " + (line != null ? line.length.ToString("0") : "?") + " m lap x" + p.laps + ", " + buildings + " buildings, " + bridges + " bridges, " + knocks + " street furniture sets";
            Debug.Log("[BOULEVARD] " + report);
            return report;
        }

        // ------------------------------------------------------------------ layout

        static Vector3 W(Vector3 c) { return new Vector3(c.x * plan.scale, c.y, c.z * plan.scale); }

        /// <summary>Corners rounded into arcs; points in a straight line stay sharp so a ramp keeps its full length.</summary>
        static List<Vector3> Rounded()
        {
            var cs = plan.corners; int n = cs.Length;
            var pts = new List<Vector3>();
            float Radius(int i)
            {
                Vector3 prev = W(cs[(i - 1 + n) % n]), c = W(cs[i]), next = W(cs[(i + 1) % n]);
                float turn = Vector3.Angle(Flat(c - prev), Flat(next - c));
                if (turn < 5f) return 0f;
                if (plan.sprint && (i == 0 || i == n - 1)) return 0f; // open ends
                return Mathf.Min(plan.cornerRadius, Vector3.Distance(prev, c) * 0.45f, Vector3.Distance(c, next) * 0.45f);
            }
            for (int i = 0; i < n; i++)
            {
                if (plan.sprint && i == n - 1) { pts.Add(W(cs[i])); break; } // the road ends here
                Vector3 prev = W(cs[(i - 1 + n) % n]), c = W(cs[i]), next = W(cs[(i + 1) % n]), next2 = W(cs[(i + 2) % n]);
                Vector3 din = Flat(c - prev), dout = Flat(next - c);
                float r = Radius(i);
                Vector3 a = c - din * r, b = c + dout * r;
                if (r <= 0f) pts.Add(c);
                else
                    for (int k = 0; k <= 4; k++)
                    {
                        float t = k / 4f;
                        pts.Add(Vector3.Lerp(Vector3.Lerp(a, c, t), Vector3.Lerp(c, b, t), t));
                    }
                float rNext = Radius((i + 1) % n);
                Vector3 s0 = b, s1 = next - Flat(next - c) * rNext;
                float len = Vector3.Distance(Flat2(s0), Flat2(s1));
                int steps = Mathf.Max(1, Mathf.RoundToInt(len / 12f));
                for (int k = 1; k < steps; k++)
                {
                    float t = k / (float)steps;
                    var q = Vector3.Lerp(s0, s1, t);
                    q.y = Mathf.Lerp(c.y, next.y, Mathf.SmoothStep(0f, 1f, t)); // eased ramps
                    pts.Add(q);
                }
            }
            return pts;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 0f ? v.normalized : Vector3.forward; }
        static Vector3 Flat2(Vector3 v) { v.y = 0f; return v; }

        static District At(Vector3 p)
        {
            var q = new Vector2(p.x, p.z);
            foreach (var z in plan.zones) if (z.area.Contains(q)) return z.kind;
            return plan.fallback;
        }

        // ------------------------------------------------------------------ keep-clear map (road and structures)

        const float Cell = 40f;
        static Vector2Int Key(Vector3 p) { return new Vector2Int(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell)); }

        static void Mark(Vector3 p)
        {
            var k = Key(p);
            if (!clear.TryGetValue(k, out var l)) clear[k] = l = new List<Vector3>();
            l.Add(p);
        }

        /// <summary>True if the box (XZ), grown by the clearance, touches the road or a marked structure.</summary>
        static bool Blocked(Bounds b, float clearance)
        {
            float x0 = b.min.x - clearance, x1 = b.max.x + clearance, z0 = b.min.z - clearance, z1 = b.max.z + clearance;
            for (int cx = Mathf.FloorToInt(x0 / Cell); cx <= Mathf.FloorToInt(x1 / Cell); cx++)
                for (int cz = Mathf.FloorToInt(z0 / Cell); cz <= Mathf.FloorToInt(z1 / Cell); cz++)
                    if (clear.TryGetValue(new Vector2Int(cx, cz), out var l))
                        foreach (var p in l) if (p.x > x0 && p.x < x1 && p.z > z0 && p.z < z1) return true;
            return false;
        }

        static bool Overlaps(Bounds b)
        {
            var s = b; s.Expand(new Vector3(-2f, 0f, -2f));
            foreach (var o in placed)
                if (s.min.x < o.max.x && s.max.x > o.min.x && s.min.z < o.max.z && s.max.z > o.min.z) return true;
            return false;
        }

        static Bounds Footprint(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one);
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        // ------------------------------------------------------------------ structures

        static void Flyovers(List<TrackBuilder.Sample> road)
        {
            var parent = new GameObject("Flyovers").transform; parent.SetParent(root, false);
            var concrete = CityTrackBuilder.Mat("Flyover", new Color(0.62f, 0.61f, 0.58f));
            int n = road.Count;
            int runStart = -1;
            for (int i = 0; i <= n; i++)
            {
                bool up = i < n && road[i].pos.y > 1.2f;
                if (up && runStart < 0) runStart = i;
                if (up)
                {
                    var s = road[i]; var r = Vector3.Cross(Vector3.up, Flat(s.dir));
                    // The deck under the asphalt, and piers every 20 m.
                    Oriented(parent, "Deck", s.pos + Vector3.down * 0.75f, Quaternion.LookRotation(s.dir), new Vector3(TrackBuilder.BarrierOffset * 2f + 1f, 1.4f, 5.4f), concrete);
                    if (i % 4 == 0 && s.pos.y > 3f)
                        foreach (float side in new[] { -1f, 1f })
                        {
                            float h = s.pos.y - 1.4f;
                            Oriented(parent, "Pier", s.pos + r * side * 7f + Vector3.down * (1.4f + h * 0.5f), Quaternion.LookRotation(Flat(s.dir)), new Vector3(2.6f, h, 2.6f), concrete);
                        }
                }
                if (!up && runStart >= 0)
                {
                    // The cross avenue under the highest point of the flyover.
                    int mid = (runStart + i - 1) / 2;
                    CrossAvenue(parent, road[mid]);
                    runStart = -1;
                }
            }
        }

        static void CrossAvenue(Transform parent, TrackBuilder.Sample s)
        {
            var piece = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_ShiftRush/Art/Track/Boulevard/P_BoulevardPiece.prefab");
            var r = Vector3.Cross(Vector3.up, Flat(s.dir));
            var ground = new Vector3(s.pos.x, 0.01f, s.pos.z);
            var rot = Quaternion.LookRotation(r);
            for (float d = -220f; d < 220f; d += 10f)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(piece, parent);
                go.name = "Cross Avenue";
                go.transform.SetPositionAndRotation(ground + r * d, rot);
                Mark(ground + r * (d + 5f));
                // Traffic stopped at the lights for the race.
                if (Mathf.Abs(d) > 40f && rng.NextDouble() < 0.35)
                {
                    var car = Prop("Vehicles/SM_Vehicles_" + (1 + rng.Next(15)).ToString("00") + "_V" + (1 + rng.Next(2)), parent,
                        ground + r * (d + 5f) + Flat(s.dir) * (rng.Next(2) == 0 ? -5.6f : 5.6f), Mathf.Atan2(r.x, r.z) * Mathf.Rad2Deg + (rng.Next(2) == 0 ? 0f : 180f));
                    if (car != null) Strip(car);
                }
            }
            foreach (float side in new[] { -1f, 1f })
                Prop("FloorProps/SM_FloorProps_TrafficLight_01", parent, ground + r * side * (TrackBuilder.BarrierOffset + 10f) + Flat(s.dir) * 14f, Mathf.Atan2(r.x * side, r.z * side) * Mathf.Rad2Deg);
        }

        /// <summary>Overpasses that cross above the road: deck, parapets, abutments, a neon Channel 13 banner, parked cars.</summary>
        static int Bridges(List<TrackBuilder.Sample> road)
        {
            var parent = new GameObject("Bridges").transform; parent.SetParent(root, false);
            var concrete = CityTrackBuilder.Mat("Bridge", new Color(0.58f, 0.57f, 0.55f));
            var dark = CityTrackBuilder.Mat("BridgeDark", new Color(0.14f, 0.14f, 0.16f));
            var neon = NeonMat();
            int n = road.Count, made = 0;
            foreach (float f in plan.bridges)
            {
                // Nearest straight, flat stretch to the asked-for spot.
                int best = -1;
                for (int k = 0; k < 60 && best < 0; k++)
                    foreach (int sgn in new[] { 1, -1 })
                    {
                        int i = ((Mathf.RoundToInt(f * n) + sgn * k) % n + n) % n;
                        float turn = Vector3.Angle(Flat(road[(i - 8 + n) % n].dir), Flat(road[(i + 8) % n].dir));
                        if (turn < 6f && Mathf.Abs(road[i].pos.y) < 0.3f) { best = i; break; }
                    }
                if (best < 0) continue;
                var s = road[best];
                var d = Flat(s.dir); var r = Vector3.Cross(Vector3.up, d);
                float h = 9.5f, span = TrackBuilder.BarrierOffset * 2f + 70f, width = 13f;
                var c = new Vector3(s.pos.x, h, s.pos.z);
                var rot = Quaternion.LookRotation(d);
                Oriented(parent, "Bridge Deck", c, rot, new Vector3(span, 1.4f, width), concrete);
                Oriented(parent, "Bridge Asphalt", c + Vector3.up * 0.72f, rot, new Vector3(span, 0.05f, width - 2f), dark);
                foreach (float e in new[] { -1f, 1f })
                {
                    Oriented(parent, "Parapet", c + d * e * (width * 0.5f - 0.3f) + Vector3.up * 1.3f, rot, new Vector3(span, 1.2f, 0.6f), concrete);
                    // Abutments where the bridge lands, well clear of the barriers.
                    var abut = c + r * e * (span * 0.5f - 6f) + Vector3.down * (h * 0.5f);
                    Oriented(parent, "Abutment", abut, rot, new Vector3(12f, h, width + 2f), concrete);
                    // Piers just outside the barriers, front and back.
                    foreach (float g in new[] { -1f, 1f })
                        Oriented(parent, "Bridge Pier", c + r * e * (TrackBuilder.BarrierOffset + 4f) + d * g * 4.5f + Vector3.down * (h * 0.5f + 0.35f), rot, new Vector3(1.8f, h - 0.7f, 1.8f), concrete);
                    // The banner over the lanes, facing each way.
                    Oriented(parent, "Ch13 Banner", c + d * e * (width * 0.5f + 0.1f) + Vector3.down * 1.5f, rot, new Vector3(TrackBuilder.WideHalf * 1.4f, 1.6f, 0.25f), neon);
                }
                for (float x = -span * 0.5f + 10f; x < span * 0.5f - 10f; x += 2f) Mark(new Vector3(c.x, 0f, c.z) + r * x);
                // Cars parked on the bridge to watch.
                for (int k = 0; k < 4; k++)
                {
                    float x = ((float)rng.NextDouble() - 0.5f) * (span - 30f);
                    var car = Prop("Vehicles/SM_Vehicles_" + (1 + rng.Next(15)).ToString("00") + "_V" + (1 + rng.Next(2)), parent,
                        c + Vector3.up * 0.75f + r * x + d * (k % 2 == 0 ? -2.5f : 2.5f), Mathf.Atan2(r.x, r.z) * Mathf.Rad2Deg + (k % 2) * 180f);
                    if (car != null) Strip(car);
                }
                made++;
            }
            return made;
        }

        static void Ground(List<TrackBuilder.Sample> road)
        {
            var b = new Bounds(road[0].pos, Vector3.zero); foreach (var s in road) b.Encapsulate(s.pos);
            float minX = b.min.x - 700f, maxX = b.max.x + 700f, maxZ = b.max.z + 700f;
            float minZ = float.IsNaN(plan.seaZ) ? b.min.z - 700f : plan.seaZ;
            var grass = CityTrackBuilder.Mat("Verge", new Color(0.36f, 0.5f, 0.27f));
            Slab(root, "Ground", minX, maxX, minZ, maxZ, -0.06f, grass, 2f);
            var pave = CityTrackBuilder.Mat("Pavement", new Color(0.5f, 0.49f, 0.47f));
            foreach (var z in plan.zones)
                if (z.kind != District.Highway) Slab(root, "Pavement " + z.kind, z.area.xMin, z.area.xMax, z.area.yMin, z.area.yMax, -0.025f, pave, 0.1f);
            if (plan.fallback != District.Highway)
                Slab(root, "Pavement", b.min.x - 260f, b.max.x + 260f, Mathf.Max(minZ, b.min.z - 260f), b.max.z + 260f, -0.03f, pave, 0.1f);
            if (!float.IsNaN(plan.seaZ))
            {
                var sea = GameObject.CreatePrimitive(PrimitiveType.Plane);
                sea.name = "Sea"; sea.transform.SetParent(root, false);
                sea.transform.position = new Vector3((minX + maxX) * 0.5f, -1.4f, plan.seaZ - 1200f);
                sea.transform.localScale = new Vector3((maxX - minX) / 10f + 200f, 1f, 240f);
                var wm = AssetDatabase.LoadAssetAtPath<Material>("Assets/JC_LP_MegaCity/Materials/M_MegaCity_Water.mat");
                if (wm != null) sea.GetComponent<Renderer>().sharedMaterial = wm;
                Object.DestroyImmediate(sea.GetComponent<Collider>());
                var wall = CityTrackBuilder.Mat("SeaWall", new Color(0.45f, 0.45f, 0.47f));
                Slab(root, "Sea Wall", minX, maxX, plan.seaZ - 1.5f, plan.seaZ, -0.06f, wall, 3f);
            }
        }

        static void Slab(Transform parent, string name, float x0, float x1, float z0, float z1, float top, Material m, float thick)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name; g.transform.SetParent(parent, false);
            g.transform.position = new Vector3((x0 + x1) * 0.5f, top - thick * 0.5f, (z0 + z1) * 0.5f);
            g.transform.localScale = new Vector3(x1 - x0, thick, z1 - z0);
            g.GetComponent<Renderer>().sharedMaterial = m;
            GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic);
        }

        // ------------------------------------------------------------------ roadside

        static readonly Dictionary<District, string[]> Kits = new()
        {
            { District.Downtown, new[] { "Skyscraper_01", "Skyscraper_02", "Skyscraper_03", "Skyscraper_04", "Skyscraper_05", "Skyscraper_06", "Office_02", "Office_03", "Office_08", "Office_09", "Hotel_01", "Hotel_02", "Hotel_03", "CityMall_01", "Bank" } },
            { District.Midtown, new[] { "Office_04", "Office_05", "Office_07", "Office_10", "Office_11", "Commercial_01", "Commercial_03", "Commercial_05", "Commercial_08", "Commercial_10", "Commercial_15", "Commercial_17", "Commercial_20", "Hospital_01", "Library_01", "Parking_01", "CityHall_01", "Police_01" } },
            { District.OldTown, new[] { "House_01_V1", "House_02_V2", "House_03_V3", "House_04_V1", "House_05_V2", "House_06_V3", "House_07_V1", "House_09_V1", "House_11_V1", "House_14_V1", "House_15_V2", "Commercial_02", "Commercial_07", "Commercial_12", "Church_01", "School_01", "FireStation_01" } },
            { District.Harbour, new[] { "Port_01", "Port_02", "Port_03", "Port_04", "Factory_04", "Factory_07", "Construction_01", "Car_Service", "Gas_Station_02" } },
            { District.Industrial, new[] { "Factory_01", "Factory_02", "Factory_03", "Factory_05", "Factory_06", "Construction_02", "Railway_01", "Parking_01", "Gas_Station_01", "Car_Service" } },
        };

        static int Roadside(List<TrackBuilder.Sample> road)
        {
            var blocks = new GameObject("Buildings").transform; blocks.SetParent(root, false);
            var nature = new GameObject("Highway Scenery").transform; nature.SetParent(root, false);
            int n = road.Count, count = 0;
            for (int i = 0; i < n; i++)
            {
                var s = road[i];
                var d = Flat(s.dir); var r = Vector3.Cross(Vector3.up, d);
                var kind = At(s.pos);
                foreach (float side in new[] { -1f, 1f })
                {
                    if (kind != District.Highway)
                    {
                        if (i % 7 != 0) continue;
                        var kit = Kits[kind];
                        if (Building(blocks, kit[rng.Next(kit.Length)], s.pos, r, side, TrackBuilder.BarrierOffset + 9f)) count++;
                        if (rng.NextDouble() < 0.75 && Building(blocks, kit[rng.Next(kit.Length)], s.pos, r, side, TrackBuilder.BarrierOffset + 75f)) count++;
                        if (rng.NextDouble() < 0.5 && Building(blocks, kit[rng.Next(kit.Length)], s.pos, r, side, TrackBuilder.BarrierOffset + 150f)) count++;
                    }
                    else
                    {
                        if (i % 3 == 0) Trees(nature, s.pos, d, r, side);
                        // A billboard every ~300 m, angled to the traffic.
                        if (i % 60 == (side > 0 ? 0 : 30))
                        {
                            var p = s.pos + r * side * (TrackBuilder.BarrierOffset + 10f); p.y = 0f;
                            var bb = Prop("Props/SM_Props_Ads_0" + (1 + rng.Next(8)), nature, p, Mathf.Atan2(-d.x, -d.z) * Mathf.Rad2Deg - side * 25f, 3.2f);
                            if (bb != null && Blocked(Footprint(bb), TrackBuilder.BarrierOffset - 1f)) Object.DestroyImmediate(bb);
                        }
                        // The odd gas station or farmhouse.
                        if (i % 170 == (side > 0 ? 40 : 125))
                        {
                            string pick = rng.Next(3) == 0 ? "Gas_Station_0" + (1 + rng.Next(3)) : "House_0" + (1 + rng.Next(9)) + "_V" + (1 + rng.Next(2));
                            if (Building(blocks, pick, s.pos, r, side, TrackBuilder.BarrierOffset + 14f)) count++;
                        }
                        // Hills far out for depth.
                        if (i % 45 == (side > 0 ? 10 : 32))
                        {
                            var p = s.pos + r * side * (330f + (float)rng.NextDouble() * 200f); p.y = -0.5f;
                            if (float.IsNaN(plan.seaZ) || p.z > plan.seaZ + 120f)
                            {
                                var hill = Prop("Nature/SM_Nature_Landscape_" + (1 + rng.Next(10)).ToString("00"), nature, p, rng.Next(360), 4f + (float)rng.NextDouble() * 3f);
                                if (hill != null && Blocked(Footprint(hill), 40f)) Object.DestroyImmediate(hill);
                            }
                        }
                    }
                }
            }
            return count;
        }

        /// <summary>A building facing the street, pushed back until it clears every road and its neighbours.</summary>
        static bool Building(Transform parent, string pick, Vector3 roadPoint, Vector3 right, float side, float setback)
        {
            var toRoad = -right * side;
            var b = Prop("Buildings/SM_Buildings_" + pick, parent, Vector3.zero, Mathf.Atan2(toRoad.x, toRoad.z) * Mathf.Rad2Deg);
            if (b == null) return false;
            var fp = Footprint(b);
            float half = Mathf.Max(fp.extents.x, fp.extents.z);
            var basePos = new Vector3(roadPoint.x, 0f, roadPoint.z);
            for (int k = 0; k < 6; k++)
            {
                b.transform.position = basePos + right * side * (setback + half + k * 8f);
                fp = Footprint(b);
                if (!float.IsNaN(plan.seaZ) && fp.min.z < plan.seaZ + 6f) break;
                if (Blocked(fp, TrackBuilder.BarrierOffset + 4f)) continue;
                if (Overlaps(fp)) break;
                placed.Add(fp);
                return true;
            }
            Object.DestroyImmediate(b);
            return false;
        }

        static void Trees(Transform parent, Vector3 p0, Vector3 d, Vector3 r, float side)
        {
            for (int k = 0; k < 2; k++)
            {
                float off = TrackBuilder.BarrierOffset + 7f + (float)(rng.NextDouble() * rng.NextDouble()) * 170f;
                var p = p0 + r * side * off + d * ((float)rng.NextDouble() * 14f - 7f); p.y = 0f;
                if (!float.IsNaN(plan.seaZ) && p.z < plan.seaZ + 5f) continue;
                if (Blocked(new Bounds(p, Vector3.one * 2f), TrackBuilder.BarrierOffset + 3f)) continue;
                Prop("Nature/SM_Nature_Tree_" + (1 + rng.Next(12)).ToString("00"), parent, p, rng.Next(360), S * (0.8f + (float)rng.NextDouble() * 0.7f));
            }
        }

        static void Lights(List<TrackBuilder.Sample> road)
        {
            var parent = new GameObject("Street Lights").transform; parent.SetParent(root, false);
            for (int i = 0; i < road.Count; i += 9)
            {
                var s = road[i];
                if (s.pos.y > 1.2f) continue;
                var r = Vector3.Cross(Vector3.up, Flat(s.dir));
                float side = (i / 9) % 2 == 0 ? 1f : -1f;
                var p = s.pos + r * side * (TrackBuilder.BarrierOffset + 1.4f); p.y = 0f;
                Prop("FloorProps/SM_FloorProps_Light_01", parent, p, Mathf.Atan2(-r.x * side, -r.z * side) * Mathf.Rad2Deg);
            }
        }

        // ------------------------------------------------------------------ helpers

        static GameObject Prop(string prefab, Transform parent, Vector3 pos, float yaw, float scale = S)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(Pack + prefab + ".prefab");
            if (src == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src, parent);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            go.transform.localScale = Vector3.one * scale;
            return go;
        }

        /// <summary>Parked set-dressing cars: no colliders, so they never fight the physics.</summary>
        static void Strip(GameObject go) { foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c); }

        static void Oriented(Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 size, Material m)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            b.name = name; b.transform.SetParent(parent, false);
            b.transform.SetPositionAndRotation(pos, rot); b.transform.localScale = size;
            b.GetComponent<Renderer>().sharedMaterial = m;
            GameObjectUtility.SetStaticEditorFlags(b, StaticEditorFlags.BatchingStatic);
        }

        static Material NeonMat()
        {
            const string path = "Assets/_ShiftRush/Art/Track/Boulevard/M_Ch13Neon.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            var pink = new Color(1f, 0.25f, 0.85f);
            m.SetColor("_BaseColor", pink * 0.6f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", pink * 2.2f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
