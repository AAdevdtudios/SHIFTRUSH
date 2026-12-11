using System.Collections.Generic;
using ShiftRush.Race;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ShiftRush.EditorTools
{
    /// <summary>
    /// Street furniture with a reason to be there, all on the pavement BEHIND the concrete barriers, never on the
    /// racing surface: bus stops with a bin and nothing in front of them, café and market corners in the old town,
    /// vending machines and ad boards downtown, crates at the harbour, a country bus stop out on the highway.
    /// Set pieces are static scenery (no knockables), so nothing ever lands in the racing line.
    ///
    /// "SHIFT RUSH/Tracks/Clean Race Props (all tracks)" strips knockable clutter from every race track's road
    /// and refurnishes the city tracks without rebuilding them.
    /// </summary>
    public static partial class BoulevardTrackBuilder
    {
        const float Spacing = 26;          // road samples (5 m) between furniture sets: about 130 m
        static float PavementOffset { get { return TrackBuilder.BarrierOffset + 3.5f; } }

        static int StreetFurniture(List<Vector3> road)
        {
            var parent = new GameObject("Street Furniture").transform; parent.SetParent(root, false);
            int n = road.Count, sets = 0;
            for (int i = 0; i < n; i += (int)Spacing)
            {
                var c = road[i];
                if (c.y > 1.2f) continue; // flyover deck: no pavement up there
                var d = Flat(road[(i + 1) % n] - road[(i - 1 + n) % n]);
                var r = Vector3.Cross(Vector3.up, d);
                float side = (i / (int)Spacing) % 2 == 0 ? 1f : -1f;
                var kind = At(c);
                // The set's anchor on the pavement, its front facing the road.
                var a = new Vector3(c.x, 0f, c.z) + r * side * PavementOffset;
                float face = Mathf.Atan2(-r.x * side, -r.z * side) * Mathf.Rad2Deg;
                if (!float.IsNaN(plan.seaZ) && a.z < plan.seaZ + 8f) continue;
                if (Set(parent, kind, i / (int)Spacing, a, d, face)) sets++;
            }
            return sets;
        }

        /// <summary>One purposeful group. Returns false (and leaves nothing) if any piece would touch a road or a building.</summary>
        static bool Set(Transform parent, District kind, int k, Vector3 a, Vector3 along, float face)
        {
            var group = new GameObject(kind + " set").transform; group.SetParent(parent, false);
            void Put(string prefab, float alongM, float backM, float yawOff = 0f, float scale = S)
            {
                var back = Quaternion.Euler(0, face, 0) * Vector3.back; // away from the road
                Prop(prefab, group, a + along * alongM + back * backM, face + yawOff, scale);
            }
            switch (kind)
            {
                case District.Downtown:
                    if (k % 3 == 0) { Put("FloorProps/SM_FloorProps_BusStation_01", 0f, 0.5f); Put("Props/SM_Props_Trash_01", 4.5f, 0.2f); }
                    else if (k % 3 == 1) { Put("Props/SM_Props_VendingMachine_0" + (1 + rng.Next(3)), -1f, 2.2f, 0f); Put("Props/SM_Props_VendingMachine_0" + (1 + rng.Next(3)), 0.6f, 2.2f, 0f); Put("Props/SM_Props_Trash_02", 2.6f, 0.4f); }
                    else Put("Props/SM_Props_Ads_0" + (1 + rng.Next(8)), 0f, 1.5f);
                    break;
                case District.Midtown:
                    if (k % 2 == 0) { Put("FloorProps/SM_FloorProps_BusStation_01", 0f, 0.5f); Put("Props/SM_Props_Trash_01", 4.5f, 0.2f); }
                    else { Put("Props/SM_Props_Bench_01", -1.5f, 1.2f); Put("Props/SM_Props_Plant_0" + (1 + rng.Next(8)), 1.2f, 1.4f); Put("Props/SM_Props_Bench_01", 3.9f, 1.2f); }
                    break;
                case District.OldTown:
                    if (k % 3 == 0) { Put("FloorProps/SM_FloorProps_BusStation_01", 0f, 0.5f); Put("Props/SM_Props_Trash_03", 4.5f, 0.2f); }
                    else if (k % 3 == 1) { Put("Props/SM_Props_Market_0" + (1 + rng.Next(3)), 0f, 2.5f); Put("Props/SM_Props_Market_0" + (1 + rng.Next(3)), 4.5f, 2.5f); }
                    else { Put("Props/SM_Props_Bench_01", -1f, 1.2f); Put("Props/SM_Props_Plant_0" + (1 + rng.Next(8)), 1.6f, 1.4f); }
                    break;
                case District.Harbour:
                case District.Industrial:
                    if (k % 2 == 0) { Put("FloorProps/SM_FloorProps_BusStation_01", 0f, 0.5f); Put("Props/SM_Props_Trash_04", 4.5f, 0.2f); }
                    else { Put("Props/SM_Props_Box_0" + (1 + rng.Next(6)), -1f, 2f, rng.Next(20)); Put("Props/SM_Props_Box_0" + (1 + rng.Next(6)), 0.6f, 2.2f, rng.Next(20)); Put("Props/SM_Props_Garbage_0" + (1 + rng.Next(11)), 2.8f, 1.6f); }
                    break;
                default: // open highway: just a country bus stop now and then
                    if (k % 4 == 0) Put("FloorProps/SM_FloorProps_BusStation_01", 0f, 0.5f);
                    break;
            }
            if (group.childCount == 0) { Object.DestroyImmediate(group.gameObject); return false; }
            var fp = Footprint(group.gameObject);
            if (Blocked(fp, TrackBuilder.BarrierOffset + 0.5f) || Overlaps(fp)) { Object.DestroyImmediate(group.gameObject); return false; }
            // Scenery only: never a knockable, never a physics body.
            foreach (var bp in group.GetComponentsInChildren<BreakableProp>()) Object.DestroyImmediate(bp);
            foreach (var rb in group.GetComponentsInChildren<Rigidbody>()) Object.DestroyImmediate(rb);
            return true;
        }

        /// <summary>A sprint's finish: a chequered gantry with a Channel 13 neon strip over the last gate.</summary>
        static void FinishArch()
        {
            var line = Object.FindFirstObjectByType<RaceLine>();
            if (line == null || line.gates == null || line.gates.Length < 2) return;
            var gate = line.gates[line.gates.Length - 1];
            var rot = Quaternion.LookRotation(gate.forward, Vector3.up);
            var right = rot * Vector3.right;
            var arch = new GameObject("Finish Gantry").transform; arch.SetParent(root, false);
            var steel = CityTrackBuilder.Mat("Gantry", new Color(0.16f, 0.16f, 0.18f));
            var checker = AssetDatabase.LoadAssetAtPath<Material>("Assets/_ShiftRush/Art/Track/M_StartChecker.mat") ?? steel;
            float span = TrackBuilder.BarrierOffset + 1.2f;
            foreach (float side in new[] { -1f, 1f })
                Oriented(arch, "Post", gate.position + right * side * span + Vector3.up * 4.5f, rot, new Vector3(0.8f, 9f, 0.8f), steel);
            Oriented(arch, "Beam", gate.position + Vector3.up * 8.2f, rot, new Vector3(span * 2f + 0.8f, 1.6f, 0.6f), checker);
            Oriented(arch, "Neon", gate.position + Vector3.up * 7.25f + rot * Vector3.back * 0.32f, rot, new Vector3(span * 2f, 0.18f, 0.05f), NeonMat());
            // The chequer on the road, like the start line.
            Oriented(arch, "Finish Chequer", gate.position + Vector3.up * 0.03f, rot, new Vector3(TrackBuilder.WideSurfaceHalf * 2f, 0.02f, 2.4f), checker);
            foreach (var c in arch.GetComponentsInChildren<Collider>()) if (c.name != "Post") Object.DestroyImmediate(c);
        }

        // ------------------------------------------------------------------ cleaning built tracks in place

        static readonly (string scene, System.Func<Plan> plan)[] CityTracks =
        {
            ("Track_MeridianSix", Meridian), ("Track_HarbourToHeights", HarbourToHeights), ("Track_DryCreek", DryCreek),
        };

        [MenuItem("SHIFT RUSH/Tracks/Clean Race Props (all tracks)")]
        public static string CleanAll()
        {
            if (EditorApplication.isPlaying) return "Stop Play mode first";
            var report = new System.Text.StringBuilder();
            var cat = ShiftRush.Core.RaceCatalog.Instance;
            var scenes = new List<string>();
            if (cat != null) foreach (var t in cat.tracks) if (!string.IsNullOrEmpty(t.scene)) scenes.Add(t.scene);
            foreach (var sc in scenes)
            {
                string path = "Assets/_ShiftRush/Scenes/" + sc + ".unity";
                if (!System.IO.File.Exists(path)) { report.AppendLine(sc + ": scene not found"); continue; }
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var line = Object.FindFirstObjectByType<RaceLine>();
                int removed = 0;
                // Old knockable dressing (cones, barrels, bins, roadworks) goes entirely.
                foreach (var go in scene.GetRootGameObjects())
                    foreach (var t in go.GetComponentsInChildren<Transform>(true))
                        if (t != null && t.name == "Race Dressing") { removed += t.childCount; Object.DestroyImmediate(t.gameObject); break; }
                // Any other knockable still within the road (plus a metre) goes too.
                if (line != null)
                    foreach (var bp in Object.FindObjectsByType<BreakableProp>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    {
                        var p = bp.transform.position;
                        int i = line.Nearest(p);
                        if (Mathf.Abs(line.Lateral(p, i)) < line.halfWidth + 1f && Mathf.Abs(p.y - line.points[i].y) < 4f)
                        { Object.DestroyImmediate(bp.gameObject); removed++; }
                    }
                int sets = 0;
                foreach (var ct in CityTracks)
                    if (ct.scene == sc && line != null) sets = Refurnish(ct.plan(), line);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                report.AppendLine(sc + ": removed " + removed + " props from the road" + (sets > 0 ? ", added " + sets + " pavement sets" : ""));
            }
            Debug.Log("[CLEAN PROPS]\n" + report);
            return report.ToString();
        }

        static int Refurnish(Plan p, RaceLine line)
        {
            plan = p; rng = new System.Random(p.seed + 11);
            clear = new Dictionary<Vector2Int, List<Vector3>>(); placed = new List<Bounds>();
            GameObject top = null;
            foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()) if (go.name == p.name) top = go;
            if (top == null) return 0;
            root = top.transform;
            var old = root.Find("Street Furniture"); if (old != null) Object.DestroyImmediate(old.gameObject);
            // Keep-clear map from the race line (5 m steps), plus the flyover cross avenues and bridges as solids.
            var road = new List<Vector3>();
            for (float dist = 0f; dist < line.length; dist += 5f) road.Add(line.PointAt(dist));
            foreach (var q in road) Mark(q);
            foreach (var name in new[] { "Buildings", "Bridges", "Flyovers" })
            {
                var g = root.Find(name); if (g == null) continue;
                foreach (Transform ch in g) placed.Add(Footprint(ch.gameObject));
            }
            return StreetFurniture(road);
        }
    }
}
