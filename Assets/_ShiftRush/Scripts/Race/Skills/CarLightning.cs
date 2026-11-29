using System.Collections.Generic;
using UnityEngine;
using UnityEngine.VFX;

namespace ShiftRush.Race.Skills
{
    /// <summary>
    /// Lightning crawling over a car's body, using the Lightning System pack's Enchant effects (Sine VFX). The effect
    /// arcs between points on a mesh, so it's put on the car's body mesh and coloured as asked: red or green while a
    /// skill charges, blue on a car caught by a Shock. If the body mesh can't be read (some imported cars), a
    /// stand-in shell the size of the car is used instead, so the lightning still hugs the car.
    /// One per car: asking again recolours it and keeps it going.
    /// </summary>
    public class CarLightning : MonoBehaviour
    {
        // Deep, saturated values: the pack brightens the arcs itself, so anything lighter washes out to white.
        public static readonly Color Red = new Color(0.9f, 0f, 0.02f, 1f);
        public static readonly Color Green = new Color(0.05f, 0.9f, 0.1f, 1f);
        public static readonly Color Blue = new Color(0f, 0.12f, 0.9f, 1f);

        /// <summary>The pack's colour settings: the main arc, its branches and the flash where it touches the car.</summary>
        static readonly string[] ColorNames = { "Lightning Main Strip Color", "Lightning Branched Strip Color", "Lightning Hit Color" };

        const float Glow = 1f;

        static readonly Dictionary<Transform, CarLightning> onCar = new Dictionary<Transform, CarLightning>();

        Transform car;
        VisualEffect fx;
        LightningSystemMeshEnchant enchant;
        float until = float.MaxValue, baseSpeed;
        bool ending;

        /// <summary>
        /// Lightning on the car's body in <paramref name="color"/>. seconds 0 = until <see cref="Stop"/>.
        /// strength 0..1 sets how often it arcs. Null if the prefab isn't a Lightning System Enchant effect.
        /// </summary>
        public static CarLightning On(Transform car, GameObject prefab, Color color, float seconds = 0f, float strength = 1f)
        {
            if (car == null || prefab == null || prefab.GetComponent<LightningSystemMeshEnchant>() == null) return null;
            CarLightning cl;
            if (onCar.TryGetValue(car, out cl) && cl != null && !cl.ending)
            {
                cl.SetColor(color);
                cl.Strength(strength);
                cl.until = seconds > 0f ? Mathf.Max(cl.until == float.MaxValue ? 0f : cl.until, Time.time + seconds) : float.MaxValue;
                return cl;
            }
            var body = BodyMesh(car);
            if (body == null) return null;

            // Made under an inactive holder so the mesh is set before the pack's script starts.
            var holder = new GameObject("Lightning Holder");
            holder.SetActive(false);
            var go = Instantiate(prefab, holder.transform);
            go.name = "Car Lightning";
            var en = go.GetComponent<LightningSystemMeshEnchant>();
            en.mesh = body.gameObject;
            en.meshScaleAutoScaleEnabled = false;
            en.masterScale = 1f;
            // The pack is set up for small props: on a car the arcs would only hop half a metre. Bigger cells and a
            // longer minimum make them jump a metre or two across the bodywork, with a few branches.
            en.cellsScale = 0.9f;
            en.minDistance = 0.9f;
            en.maxNumberOfMainStrips = Mathf.Max(en.maxNumberOfMainStrips, 2);
            en.bonusBranchProbability = Mathf.Max(en.bonusBranchProbability, 0.45f);
            go.transform.SetParent(body.transform, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            Destroy(holder);

            cl = go.AddComponent<CarLightning>();
            cl.car = car; cl.enchant = en; cl.fx = go.GetComponent<VisualEffect>();
            cl.baseSpeed = en.speed;
            cl.SetColor(color);
            cl.Strength(strength);
            cl.until = seconds > 0f ? Time.time + seconds : float.MaxValue;
            onCar[car] = cl;
            go.SetActive(true);
            return cl;
        }

        /// <summary>Stops the lightning on a car (the arcs already out finish, then it's gone).</summary>
        public static void Off(Transform car)
        {
            CarLightning cl;
            if (car != null && onCar.TryGetValue(car, out cl) && cl != null) cl.Stop();
        }

        public void SetColor(Color c)
        {
            if (fx == null) return;
            var hdr = new Vector4(c.r * Glow, c.g * Glow, c.b * Glow, 1f);
            foreach (var n in ColorNames) if (fx.HasVector4(n)) fx.SetVector4(n, hdr);
            if (fx.HasFloat("Main Strip Size")) fx.SetFloat("Main Strip Size", 1.1f);
        }

        /// <summary>0..1: a few arcs at the start of a charge up to the pack's full rate.</summary>
        public void Strength(float s)
        {
            if (enchant != null) enchant.speed = baseSpeed * Mathf.Lerp(0.2f, 1f, Mathf.Clamp01(s));
        }

        public void Stop()
        {
            if (ending) return;
            ending = true;
            if (enchant != null) enchant.enabled = false; // no new arcs
            if (car != null && onCar.ContainsKey(car) && onCar[car] == this) onCar.Remove(car);
            Destroy(gameObject, 1f);
        }

        void Update()
        {
            if (!ending && (car == null || Time.time >= until)) Stop();
        }

        void OnDestroy()
        {
            if (car != null && onCar.ContainsKey(car) && onCar[car] == this) onCar.Remove(car);
        }

        // ------------------------------------------------------------------ the mesh to crawl over

        static readonly Dictionary<Transform, MeshFilter> bodies = new Dictionary<Transform, MeshFilter>();

        /// <summary>The car's biggest readable mesh (its body), or a stand-in shell the size of the car.</summary>
        static MeshFilter BodyMesh(Transform car)
        {
            MeshFilter mf;
            if (bodies.TryGetValue(car, out mf) && mf != null) return mf;
            MeshFilter best = null; float bestSize = 0f;
            bool anyRenderer = false;
            Bounds all = new Bounds(car.position, Vector3.zero);
            foreach (var r in car.GetComponentsInChildren<MeshRenderer>())
            {
                if (r.GetComponentInParent<CarLightning>() != null) continue;
                var f = r.GetComponent<MeshFilter>();
                if (f == null || f.sharedMesh == null) continue;
                if (!anyRenderer) { all = r.bounds; anyRenderer = true; } else all.Encapsulate(r.bounds);
                if (!f.sharedMesh.isReadable) continue;
                var s = f.sharedMesh.bounds.size; var ls = f.transform.lossyScale;
                float size = s.x * ls.x * s.y * ls.y * s.z * ls.z;
                if (size > bestSize) { bestSize = size; best = f; }
            }
            // A readable body that's most of the car: use it as it is.
            float carSize = all.size.x * all.size.y * all.size.z;
            if (best != null && best.sharedMesh.vertexCount >= 24 && bestSize > carSize * 0.25f) { bodies[car] = best; return best; }
            if (!anyRenderer) return null;
            mf = Shell(car, all);
            bodies[car] = mf;
            return mf;
        }

        /// <summary>A rounded box over the car (no renderer), finely divided so the arcs have points all over it.</summary>
        static MeshFilter Shell(Transform car, Bounds world)
        {
            var go = new GameObject("Lightning Shell");
            go.transform.SetParent(car, false);
            Vector3 centre = car.InverseTransformPoint(world.center);
            Vector3 ls = car.lossyScale;
            Vector3 ext = world.extents;
            // Car-local size (cars aren't rotated against their own root much at spawn; close enough for arcs).
            Vector3 half = new Vector3(ext.x / Mathf.Max(0.01f, ls.x), ext.y / Mathf.Max(0.01f, ls.y), ext.z / Mathf.Max(0.01f, ls.z)) * 0.92f;
            const int n = 8;
            var v = new List<Vector3>(); var nr = new List<Vector3>(); var tri = new List<int>();
            Vector3[] axes = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var a in axes)
            {
                Vector3 u = Mathf.Abs(a.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 w = Vector3.Cross(a, u);
                int start = v.Count;
                for (int i = 0; i <= n; i++)
                    for (int j = 0; j <= n; j++)
                    {
                        Vector3 p = a + u * (i / (float)n * 2f - 1f) + w * (j / (float)n * 2f - 1f);
                        // Round the corners: push points onto a squashed sphere-cube.
                        Vector3 s = p.normalized;
                        Vector3 q = Vector3.Lerp(p, s * 1.2f, 0.45f);
                        v.Add(centre + Vector3.Scale(q, half));
                        nr.Add(Vector3.Scale(s, new Vector3(1f / Mathf.Max(0.01f, half.x), 1f / Mathf.Max(0.01f, half.y), 1f / Mathf.Max(0.01f, half.z))).normalized);
                    }
                for (int i = 0; i < n; i++)
                    for (int j = 0; j < n; j++)
                    {
                        int k = start + i * (n + 1) + j;
                        tri.Add(k); tri.Add(k + 1); tri.Add(k + n + 1);
                        tri.Add(k + 1); tri.Add(k + n + 2); tri.Add(k + n + 1);
                    }
            }
            var mesh = new Mesh { name = "Lightning Shell" };
            mesh.SetVertices(v); mesh.SetNormals(nr); mesh.SetTriangles(tri, 0);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            return mf;
        }
    }
}
