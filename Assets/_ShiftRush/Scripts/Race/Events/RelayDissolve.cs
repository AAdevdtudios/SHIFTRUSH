using System.Collections.Generic;
using UnityEngine;

namespace ShiftRush.Race
{
    /// <summary>
    /// The Relay hand-over look, on INab's Interactive Dissolve "Smooth" shader. A copy of the old car's body rides
    /// along with the new car while a glowing plane sweeps roof to road: above the line the new car has arrived,
    /// below it the old one is still dissolving away. Top to bottom reads from the chase camera (nose to tail
    /// doesn't: the tail hides the cut). The new car gets its own materials back when the sweep is done.
    /// The look (edge colour, width, glare, noise) lives on Resources/Relay/RelayDissolve.mat: tune it there.
    /// </summary>
    public class RelayDissolve : MonoBehaviour
    {
        public const string TemplatePath = "Relay/RelayDissolve";
        public static float Duration = 0.9f;

        static Material template;
        readonly List<Material> incoming = new(), outgoing = new();
        readonly List<(Renderer r, Material[] mats)> restore = new();
        Transform car, ghost;
        float front, back, started;

        /// <summary>Plays the hand-over from <paramref name="oldCar"/> (about to be destroyed) to <paramref name="newCar"/>.</summary>
        public static void Play(GameObject oldCar, GameObject newCar)
        {
            if (template == null) template = Resources.Load<Material>(TemplatePath);
            if (template == null || oldCar == null || newCar == null) return;
            var fx = new GameObject("Relay Dissolve").AddComponent<RelayDissolve>();
            fx.Begin(oldCar, newCar);
        }

        void Begin(GameObject oldCar, GameObject newCar)
        {
            car = newCar.transform;
            started = Time.time;

            // The old body, frozen as plain meshes, riding with the new car.
            ghost = new GameObject("Relay Ghost").transform;
            ghost.SetPositionAndRotation(oldCar.transform.position, oldCar.transform.rotation);
            foreach (var r in oldCar.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
                Mesh mesh = null;
                if (r is SkinnedMeshRenderer skin) { mesh = new Mesh(); skin.BakeMesh(mesh, true); }
                else { var f = r.GetComponent<MeshFilter>(); if (f != null) mesh = f.sharedMesh; }
                if (mesh == null) continue;
                var part = new GameObject(r.name);
                part.transform.SetParent(ghost, false);
                part.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation);
                part.transform.localScale = Divide(r.transform.lossyScale, ghost.lossyScale);
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = part.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = r.shadowCastingMode;
                mr.sharedMaterials = Convert(r.sharedMaterials, outgoing, true);
            }

            // The new car wears dissolve copies of its own materials until the sweep has passed.
            var bounds = new Bounds(car.position, Vector3.zero);
            bool any = false;
            foreach (var r in newCar.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
                restore.Add((r, r.sharedMaterials));
                r.sharedMaterials = Convert(r.sharedMaterials, incoming, false);
                if (any) bounds.Encapsulate(r.bounds); else { bounds = r.bounds; any = true; }
            }
            ghost.SetParent(car, true); // only now: before, the new car's pass would convert the ghost too
            // Roof and road along the car's up axis, with a little room so the edge starts and ends off the body.
            Vector3 e = bounds.extents, up = car.up;
            float reach = Mathf.Abs(up.x) * e.x + Mathf.Abs(up.y) * e.y + Mathf.Abs(up.z) * e.z;
            float mid = Vector3.Dot(bounds.center - car.position, up);
            front = mid + reach + 0.4f;
            back = mid - reach - 0.4f;
            Sweep(0f);
        }

        Material[] Convert(Material[] source, List<Material> made, bool leaving)
        {
            var result = new Material[source.Length];
            for (int i = 0; i < source.Length; i++)
            {
                var src = source[i];
                var m = new Material(template) { name = "Relay " + (src != null ? src.name : "") };
                m.DisableKeyword("_TYPE_BOX");
                m.DisableKeyword("_TYPE_ELLIPSE");
                m.EnableKeyword("_TYPE_PLANE");
                if (src != null)
                {
                    var tex = src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap") : src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : null;
                    m.SetTexture("_BaseMap", tex);
                    if (src.HasProperty("_BaseMap")) { m.SetTextureScale("_BaseMap", src.GetTextureScale("_BaseMap")); m.SetTextureOffset("_BaseMap", src.GetTextureOffset("_BaseMap")); }
                    m.SetColor("_BaseColor", src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white);
                    Copy(src, m, "_Metallic");
                    Copy(src, m, "_Smoothness");
                    if (src.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", src.GetTexture("_BumpMap"));
                    if (src.HasProperty("_EmissionColor") && src.IsKeywordEnabled("_EMISSION"))
                    {
                        m.SetColor("_EmissionColor", src.GetColor("_EmissionColor"));
                        m.SetFloat("_Use_Emission", 1f);
                    }
                }
                // One plane, two sides: Invert 1 keeps what's above the plane (the new car), 0 what's below (the old).
                m.SetInt("_Invert", leaving ? 0 : 1);
                made.Add(m);
                result[i] = m;
            }
            return result;
        }

        static void Copy(Material from, Material to, string name) { if (from.HasProperty(name) && to.HasProperty(name)) to.SetFloat(name, from.GetFloat(name)); }
        static Vector3 Divide(Vector3 a, Vector3 b) => new(a.x / Mathf.Max(1e-4f, b.x), a.y / Mathf.Max(1e-4f, b.y), a.z / Mathf.Max(1e-4f, b.z));

        void Sweep(float t)
        {
            if (car == null) return;
            Vector3 point = car.position + car.up * Mathf.Lerp(front, back, t);
            Vector4 normal = car.up;
            foreach (var list in new[] { incoming, outgoing })
                foreach (var m in list)
                {
                    m.SetVector("_PositionVector", point);
                    m.SetVector("_UpVector", normal);
                    m.SetVector("_ScaleVector", Vector4.one);
                }
        }

        void LateUpdate()
        {
            float t = Mathf.Clamp01((Time.time - started) / Duration);
            Sweep(Mathf.SmoothStep(0f, 1f, t));
            if (t >= 1f || car == null) Destroy(gameObject);
        }

        void OnDestroy()
        {
            foreach (var (r, mats) in restore) if (r != null) r.sharedMaterials = mats;
            if (ghost != null) Destroy(ghost.gameObject);
            foreach (var m in incoming) Destroy(m);
            foreach (var m in outgoing) Destroy(m);
        }
    }
}
