using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace ShiftRush.EditorTools
{
    /// <summary>
    /// SHIFT RUSH → Story Intro → Build City Backdrop. Run it with StoryIntroDemo open.
    /// Rings the Haldane yard with a fake city in layers: docks and factories close, offices behind,
    /// a skyline far off, and towers behind the warehouse for the door shot. No colliders, far rows cast
    /// no shadows, everything static so it batches. The fog does the depth.
    /// Safe to rerun: it replaces only the "City backdrop" object. Move or delete buildings freely after.
    /// </summary>
    public static class StoryIntroBackdropBuilder
    {
        const string RootName = "City backdrop";
        const string Kit = "Assets/JC_LP_MegaCity/Prefabs/Buildings/SM_Buildings_";

        static readonly string[] Industrial =
            { "Factory_01", "Factory_02", "Factory_03", "Factory_04", "Factory_05", "Factory_06", "Factory_07",
              "Warehouse_01", "Warehouse_02", "Port_01", "Port_02", "Port_03", "Port_04" };
        static readonly string[] Midtown =
            { "Office_01", "Office_02", "Office_03", "Office_04", "Office_05", "Office_06", "Office_07", "Office_08",
              "Office_09", "Office_10", "Office_11", "Commercial_03", "Commercial_07", "Commercial_11", "Commercial_15",
              "Hotel_01", "Hotel_02", "Hotel_03", "Parking_01" };
        static readonly string[] Skyline =
            { "Skyscraper_01", "Skyscraper_02", "Skyscraper_03", "Skyscraper_04", "Skyscraper_05", "Skyscraper_06",
              "Office_02", "Office_05", "Office_09", "Hotel_02" };

        static System.Random rng;

        [MenuItem("SHIFT RUSH/Story Intro/Build City Backdrop")]
        public static void Build()
        {
            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject(RootName).transform;
            rng = new System.Random(13);

            // In front of the door, across the yard. Facing back at the yard (yaw 180).
            Row(root, "Docks and factories", new Vector3(-150f, 0f, 128f), Vector3.right, 300f, 180f, Industrial, new Vector2(1f, 1.15f), new Vector2(3f, 10f), 8f, true);
            Row(root, "Midtown", new Vector3(-220f, 0f, 200f), Vector3.right, 440f, 180f, Midtown, new Vector2(1f, 1.35f), new Vector2(4f, 14f), 16f, false);
            Row(root, "Skyline", new Vector3(-300f, 0f, 310f), Vector3.right, 600f, 180f, Skyline, new Vector2(1.4f, 2f), new Vector2(8f, 26f), 30f, false);

            // Flanks of the yard, so a pan never finds the edge of the world.
            Row(root, "West wharf", new Vector3(-92f, 0f, 10f), Vector3.forward, 110f, 90f, Industrial, new Vector2(1f, 1.1f), new Vector2(3f, 8f), 6f, true);
            Row(root, "East wharf", new Vector3(92f, 0f, 10f), Vector3.forward, 110f, -90f, Industrial, new Vector2(1f, 1.1f), new Vector2(3f, 8f), 6f, true);

            // Behind the warehouse: towers that rise over the roof line in the door shot.
            Row(root, "Behind the warehouse", new Vector3(-240f, 0f, -150f), Vector3.right, 480f, 0f, Skyline, new Vector2(1.3f, 1.9f), new Vector2(6f, 22f), 40f, false);

            // A dark ground under it all, just below the yard floor, so no gap shows at the horizon.
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Backdrop ground";
            Object.DestroyImmediate(ground.GetComponent<Collider>());
            ground.transform.SetParent(root, false);
            ground.transform.localPosition = new Vector3(0f, -.08f, 60f);
            ground.transform.localScale = new Vector3(140f, 1f, 140f);
            var gr = ground.GetComponent<MeshRenderer>();
            var groundMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_ShiftRush/Art/StoryIntro/Backdrop ground.mat");
            if (groundMat == null)
            {
                groundMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Backdrop ground" };
                groundMat.SetColor("_BaseColor", new Color(.16f, .15f, .15f));
                groundMat.SetFloat("_Smoothness", .2f);
                AssetDatabase.CreateAsset(groundMat, "Assets/_ShiftRush/Art/StoryIntro/Backdrop ground.mat");
            }
            gr.sharedMaterial = groundMat;
            gr.shadowCastingMode = ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(ground, StaticEditorFlags.BatchingStatic);

            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
            Selection.activeGameObject = root.gameObject;
            Debug.Log("[Story Intro] City backdrop built: " + root.GetComponentsInChildren<Renderer>().Length + " renderers, no colliders.");
        }

        static void Row(Transform root, string name, Vector3 start, Vector3 along, float length, float yaw, string[] kit,
            Vector2 scale, Vector2 gap, float depthJitter, bool shadows)
        {
            var row = new GameObject(name).transform;
            row.SetParent(root, false);
            var depth = Vector3.Cross(Vector3.up, along).normalized; // sideways from the row line
            float cursor = 0f;
            int guard = 0;
            while (cursor < length && guard++ < 200)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Kit + kit[rng.Next(kit.Length)] + ".prefab");
                if (prefab == null) continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, row);
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                float s = Mathf.Lerp(scale.x, scale.y, (float)rng.NextDouble());
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, yaw + (rng.Next(4) == 0 ? 180f : 0f), 0f));
                go.transform.localScale *= s;

                var rs = go.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) { Object.DestroyImmediate(go); continue; }
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                float width = Mathf.Abs(Vector3.Dot(b.size, along));
                var want = start + along * (cursor + width * .5f) + depth * ((float)rng.NextDouble() * 2f - 1f) * depthJitter;
                go.transform.position += new Vector3(want.x - b.center.x, -b.min.y - .05f, want.z - b.center.z);

                foreach (var r in rs)
                {
                    r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    r.receiveShadows = shadows;
                }
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
                cursor += width + Mathf.Lerp(gap.x, gap.y, (float)rng.NextDouble());
            }
        }
    }
}
