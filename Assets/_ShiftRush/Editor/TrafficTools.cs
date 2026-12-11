using ShiftRush.Race;
using UnityEditor;
using UnityEngine;

namespace ShiftRush.EditorTools
{
    /// <summary>
    /// SHIFT RUSH → Traffic → Create Kit: makes (or refreshes) Resources/SR_Traffic with everyday ARCADE cars
    /// (hatches, saloons, estates, a van; no police, sports or hot rods) on County Line and Glacier Valley.
    /// Tune it there: add a track id to give a track traffic, change how many each way, speeds or models.
    /// "Use ARCADE Cars" swaps the model list back to the default set.
    /// </summary>
    public static class TrafficTools
    {
        const string KitPath = "Assets/_ShiftRush/Resources/SR_Traffic.asset";
        const string Models = "Assets/ARCADE - Ultimate Vehicles Pack/Prefabs (Meshes Only)"; // searched in its sub folders
        static readonly string[] Everyday = { "Echo", "Etelvinna", "Helene", "Brigid", "Mimas", "Glauke-288", "Ascella", "Ichor", "Yuzuki", "Minos", "Peleus", "Milan" };

        [MenuItem("SHIFT RUSH/Traffic/Create Kit")]
        public static void CreateKit()
        {
            var kit = AssetDatabase.LoadAssetAtPath<TrafficKit>(KitPath);
            if (kit == null) { kit = ScriptableObject.CreateInstance<TrafficKit>(); AssetDatabase.CreateAsset(kit, KitPath); }
            if (kit.cars.Count == 0) Fill(kit);
            Save(kit);
        }

        [MenuItem("SHIFT RUSH/Traffic/Use ARCADE Cars")]
        public static void UseArcade()
        {
            var kit = AssetDatabase.LoadAssetAtPath<TrafficKit>(KitPath);
            if (kit == null) { CreateKit(); return; }
            Fill(kit);
            Save(kit);
        }

        static void Fill(TrafficKit kit)
        {
            kit.cars.Clear();
            foreach (var n in Everyday)
            {
                GameObject p = null;
                foreach (var guid in AssetDatabase.FindAssets(n + " t:Prefab", new[] { Models }))
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    if (System.IO.Path.GetFileNameWithoutExtension(path) == n) { p = AssetDatabase.LoadAssetAtPath<GameObject>(path); break; }
                }
                if (p != null) kit.cars.Add(p); else Debug.LogWarning("[Traffic] Missing model " + n + " under " + Models);
            }
        }

        static void Save(TrafficKit kit)
        {
            EditorUtility.SetDirty(kit);
            AssetDatabase.SaveAssets();
            Selection.activeObject = kit;
            Debug.Log("[Traffic] Kit ready at " + KitPath + " with " + kit.cars.Count + " cars on " + string.Join(", ", kit.tracks) + ".");
        }
    }
}
