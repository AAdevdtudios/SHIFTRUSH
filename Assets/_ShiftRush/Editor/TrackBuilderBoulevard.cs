using System.Collections.Generic;
using System.IO;
using SplineArchitect;
using SplineArchitect.Utility;
using UnityEditor;
using UnityEngine;

namespace ShiftRush.EditorTools
{
    /// <summary>
    /// The 6-lane city road: 3 lanes each way with dashed lane lines, a double yellow centre and a concrete gutter,
    /// laid as a Spline Architect road like every other track, with concrete barriers on both edges that follow it
    /// up flyovers and round every corner. Used by <see cref="BoulevardTrackBuilder"/>.
    /// </summary>
    public static partial class TrackBuilder
    {
        public const float LaneWidth = 3.75f;
        public const int Lanes = 6;
        public const float GutterWidth = 1.5f;
        /// <summary>Half the asphalt (all six lanes).</summary>
        public const float WideHalf = LaneWidth * Lanes * 0.5f;
        /// <summary>Half the whole surface, gutters included. The barriers stand just outside it.</summary>
        public const float WideSurfaceHalf = WideHalf + GutterWidth;
        public const float BarrierOffset = WideSurfaceHalf + 0.5f;

        const string WideDir = ArtTrack + "Boulevard/";

        internal static Spline BoulevardRoad(Transform root, List<Vector3> points, bool loop = true)
        {
            Directory.CreateDirectory(WideDir);
            var asphalt = WideMat("M_Boulevard", WideRoadTexture(), Color.white, 0.3f);
            var road = WidePrefab("P_BoulevardPiece", WideRoadMesh(10f, WideSurfaceHalf * 2f), asphalt, true);
            var concrete = WideMat("M_JerseyBarrier", null, new Color32(196, 192, 184, 255), 0.12f);
            var barrier = WidePrefab("P_JerseyBarrier", JerseyMesh(8f), concrete, true);
            // Frictionless like the rails: a glancing hit slides you along instead of stopping you dead.
            using (var edit = new PrefabUtility.EditPrefabContentsScope(AssetDatabase.GetAssetPath(barrier)))
                edit.prefabContentsRoot.GetComponent<MeshCollider>().sharedMaterial = WallMaterial();

            var go = new GameObject("Road Spline (drag points to reshape)");
            go.transform.SetParent(root, false);
            var triples = new List<Vector3>();
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 prev = points[(i - 1 + points.Count) % points.Count], p = points[i], next = points[(i + 1) % points.Count];
                if (!loop && i == 0) prev = p - (next - p);
                if (!loop && i == points.Count - 1) next = p + (p - prev);
                Vector3 dir = (next - prev).normalized;
                float tl = 0.33f * Mathf.Min(Vector3.Distance(prev, p), Vector3.Distance(p, next));
                triples.Add(p); triples.Add(p - dir * tl); triples.Add(p + dir * tl);
            }
            var spline = SplineUtility.Create(go, triples, new Color(1f, 0.25f, 0.85f), Space.World);
            spline.SetLoop(loop);
            for (int i = 0; i < spline.SegmentCount; i++)
            {
                var seg = spline.GetSegmentAtIndex(i);
                seg.ApplyAutoSmooth();
                seg.ZRotation = 0f;
            }
            spline.ComponentMode = ComponentMode.ACTIVE; // Spline Architect only deforms on an active spline
            spline.RebuildCache();
            AddPopulation(spline, road, 0f, 0f, 0f, 0f, true, "Road");
            AddPopulation(spline, barrier, BarrierOffset, 0f, 0f, 0f, true, "Barrier L");
            AddPopulation(spline, barrier, -BarrierOffset, 0f, 0f, 0f, true, "Barrier R");
            return spline;
        }

        /// <summary>Gutter | 3 lanes | double yellow | 3 lanes | gutter. One texture tile = one 10 m road piece.</summary>
        static Texture2D WideRoadTexture()
        {
            string path = WideDir + "T_Boulevard.png";
            const int w = 512, h = 512;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, true);
            var rng = new System.Random(11);
            var px = new Color32[w * h];
            float total = WideSurfaceHalf * 2f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float m = x / (float)w * total, v = y / (float)h;
                    float n = (float)rng.NextDouble();
                    float grain = 0.19f + n * 0.05f + Mathf.PerlinNoise(x * 0.04f, y * 0.04f) * 0.05f;
                    Color c = new Color(grain, grain, grain * 1.05f);
                    float a = m - GutterWidth; // metres across the asphalt from its left edge
                    float asphaltW = WideHalf * 2f;
                    if (a < 0f || a > asphaltW)
                    {
                        float g = 0.42f + n * 0.06f; // concrete gutter
                        c = new Color(g, g * 0.99f, g * 0.96f);
                        // the joint where gutter meets asphalt
                        if (Mathf.Abs(a) < 0.08f || Mathf.Abs(a - asphaltW) < 0.08f) c *= 0.6f;
                    }
                    else
                    {
                        bool edge = (a > 0.25f && a < 0.42f) || (a < asphaltW - 0.25f && a > asphaltW - 0.42f);
                        bool lane = false;
                        foreach (float k in new[] { 1f, 2f, 4f, 5f })
                            if (Mathf.Abs(a - k * LaneWidth) < 0.08f && v < 0.3f) lane = true; // 3 m dash, 7 m gap
                        float mid = asphaltW * 0.5f;
                        bool yellow = Mathf.Abs(a - mid) > 0.06f && Mathf.Abs(a - mid) < 0.2f;
                        if (edge || lane) c = Color.Lerp(c, new Color(0.93f, 0.93f, 0.9f), 0.9f - n * 0.15f);
                        if (yellow) c = Color.Lerp(c, new Color(0.95f, 0.72f, 0.12f), 0.9f - n * 0.15f);
                        // tyre-polished wheel tracks in each lane
                        float inLane = Mathf.Repeat(a, LaneWidth) / LaneWidth;
                        if (Mathf.Abs(inLane - 0.27f) < 0.07f || Mathf.Abs(inLane - 0.73f) < 0.07f) c *= 0.93f;
                    }
                    px[y * w + x] = c;
                }
            tex.SetPixels32(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.wrapModeU = TextureWrapMode.Clamp; imp.wrapModeV = TextureWrapMode.Repeat;
            imp.anisoLevel = 16;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Mesh WideRoadMesh(float length, float width)
        {
            const int cols = 16;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int r = 0; r <= 1; r++)
                for (int c = 0; c <= cols; c++)
                {
                    float u = c / (float)cols;
                    v.Add(new Vector3((u - 0.5f) * width, 0f, r * length));
                    uv.Add(new Vector2(u, r));
                }
            for (int c = 0; c < cols; c++)
            {
                int a = c, b = c + 1, d = c + cols + 1, e = c + cols + 2;
                tri.AddRange(new[] { a, d, b, b, d, e });
            }
            var m = new Mesh();
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            return WideMesh(m, "Mesh_BoulevardPiece");
        }

        /// <summary>A New Jersey concrete barrier, 1.1 m tall, extruded along z.</summary>
        static Mesh JerseyMesh(float length)
        {
            // Profile across (x, y), left to right over the top.
            Vector2[] prof = { new(-0.42f, 0f), new(-0.4f, 0.08f), new(-0.26f, 0.3f), new(-0.13f, 1.1f), new(0.13f, 1.1f), new(0.26f, 0.3f), new(0.4f, 0.08f), new(0.42f, 0f) };
            var v = new List<Vector3>(); var tri = new List<int>(); var uv = new List<Vector2>();
            // Each face strip gets its own vertices so the edges stay crisp.
            for (int f = 0; f < prof.Length - 1; f++)
            {
                int b = v.Count;
                Vector2 p0 = prof[f], p1 = prof[f + 1];
                v.Add(new Vector3(p0.x, p0.y, 0)); v.Add(new Vector3(p1.x, p1.y, 0));
                v.Add(new Vector3(p0.x, p0.y, length)); v.Add(new Vector3(p1.x, p1.y, length));
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, 1));
                tri.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 });
            }
            // End caps so a barrier ends cleanly.
            foreach (float z in new[] { 0f, length })
            {
                int b = v.Count;
                foreach (var p in prof) { v.Add(new Vector3(p.x, p.y, z)); uv.Add(Vector2.zero); }
                for (int k = 1; k < prof.Length - 1; k++)
                {
                    if (z == 0f) tri.AddRange(new[] { b, b + k, b + k + 1 });
                    else tri.AddRange(new[] { b, b + k + 1, b + k });
                }
            }
            var m = new Mesh();
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            return WideMesh(m, "Mesh_JerseyBarrier");
        }

        static Mesh WideMesh(Mesh m, string name)
        {
            string path = WideDir + name + ".asset";
            m.name = name;
            m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) { EditorUtility.CopySerialized(m, existing); EditorUtility.SetDirty(existing); return existing; }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static Material WideMat(string name, Texture2D tex, Color c, float smooth)
        {
            string path = WideDir + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static GameObject WidePrefab(string name, Mesh mesh, Material mat, bool collider)
        {
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, WideDir + name + ".prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }
    }
}
