using ShiftRush.Core;
using UnityEngine;

namespace ShiftRush.Race
{
    /// <summary>
    /// A rectangular energy shield standing across the lane (SpectacleKit.shieldGate, Sci-Fi Shield 02): the gate
    /// you drive through for fan dares and Smoke Show drift zones. Drive through the panel and it bursts and goes;
    /// miss it and it fades once you're past. Falls back to a plain orange frame if the shield isn't assigned.
    /// </summary>
    public class ShieldGate : MonoBehaviour
    {
        public float width = 7f, height = 4.2f;
        public bool Passed { get; private set; }
        public bool Gone { get; private set; }
        float side = -1f, burst;
        Vector3 baseScale;
        Transform visual;

        public static ShieldGate Make(Transform parent, Vector3 groundPos, Vector3 forward, float width = 7f, float height = 4.2f)
        {
            var go = new GameObject("Shield Gate");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(groundPos, Quaternion.LookRotation(forward, Vector3.up));
            var g = go.AddComponent<ShieldGate>();
            g.width = width; g.height = height;
            var kit = SpectacleKit.Instance;
            if (kit != null && kit.shieldGate != null)
            {
                var v = Instantiate(kit.shieldGate, go.transform);
                // The shield faces up in the pack: stand it on end, facing the traffic. Uniform scale only, so the
                // panel keeps its own proportions (it looked stretched when width and height were scaled apart).
                v.transform.localPosition = Vector3.zero;
                v.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                v.transform.localScale = Vector3.one * (width / Mathf.Max(0.1f, kit.shieldGateSize.x));
                g.visual = v.transform;
                // The pack's shield plays once and dies: form it, then freeze it there (its texture keeps scrolling).
                foreach (var ps in v.GetComponentsInChildren<ParticleSystem>()) { ps.Simulate(1f, false, true); ps.Pause(); }
                // Measure where the panel really is and stand its bottom edge on the road, centred on the gate.
                if (PanelBounds(go.transform, v, out var mn, out var mx))
                {
                    v.transform.localPosition = new Vector3(-(mn.x + mx.x) * 0.5f, -mn.y, -(mn.z + mx.z) * 0.5f);
                    g.width = mx.x - mn.x; g.height = mx.y - mn.y;
                }
            }
            else
            {
                var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color32(255, 140, 30, 255) };
                var frame = new GameObject("Frame").transform; frame.SetParent(go.transform, false);
                foreach (var (p, sz) in new[] { (new Vector3(-width / 2, height / 2, 0), new Vector3(0.25f, height, 0.25f)), (new Vector3(width / 2, height / 2, 0), new Vector3(0.25f, height, 0.25f)), (new Vector3(0, height, 0), new Vector3(width, 0.25f, 0.25f)) })
                {
                    var b = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(b.GetComponent<Collider>());
                    b.transform.SetParent(frame, false); b.transform.localPosition = p; b.transform.localScale = sz;
                    b.GetComponent<Renderer>().sharedMaterial = m;
                }
                g.visual = frame;
            }
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            g.baseScale = g.visual.localScale;
            return g;
        }

        /// <summary>The frozen shield mesh's box in gate space, from the live particle (renderer bounds are far too loose).</summary>
        static bool PanelBounds(Transform gate, GameObject v, out Vector3 mn, out Vector3 mx)
        {
            mn = Vector3.one * 1e9f; mx = -mn; bool any = false;
            var buf = new ParticleSystem.Particle[4];
            foreach (var ps in v.GetComponentsInChildren<ParticleSystem>())
            {
                var pr = ps.GetComponent<ParticleSystemRenderer>();
                if (pr == null || pr.renderMode != ParticleSystemRenderMode.Mesh || pr.mesh == null) continue;
                var b = pr.mesh.bounds;
                int n = ps.GetParticles(buf);
                for (int i = 0; i < n; i++)
                {
                    var p = buf[i];
                    var m = ps.transform.localToWorldMatrix * Matrix4x4.TRS(p.position, Quaternion.Euler(p.rotation3D), p.GetCurrentSize3D(ps));
                    for (int c = 0; c < 8; c++)
                    {
                        var corner = new Vector3((c & 1) == 0 ? b.min.x : b.max.x, (c & 2) == 0 ? b.min.y : b.max.y, (c & 4) == 0 ? b.min.z : b.max.z);
                        var w = gate.InverseTransformPoint(m.MultiplyPoint3x4(corner));
                        mn = Vector3.Min(mn, w); mx = Vector3.Max(mx, w); any = true;
                    }
                }
            }
            return any;
        }

        /// <summary>Call every frame with the car's centre. True on the frame it drives through the panel.</summary>
        public bool Check(Vector3 carCentre)
        {
            if (Gone) return false;
            var local = transform.InverseTransformPoint(carCentre);
            float now = Mathf.Sign(local.z);
            bool through = !Passed && side < 0f && now > 0f && Mathf.Abs(local.z) < 6f
                && Mathf.Abs(local.x) < width * 0.5f + 0.4f && local.y > -1.5f && local.y < height + 0.5f;
            side = now;
            if (through) { Passed = true; burst = 1f; }
            else if (!Passed && local.z > 25f && local.z < 80f && Mathf.Abs(local.x) < 30f) Fade(); // driven past it, not just somewhere in front of its plane
            return through;
        }

        void Fade() { Gone = true; if (visual != null) visual.gameObject.SetActive(false); }

        void Update()
        {
            if (Gone || visual == null) return;
            if (Passed)
            {
                // Burst: the panel blows outward and is gone in a quarter second.
                burst -= Time.deltaTime * 4f;
                visual.localScale = baseScale * (1f + (1f - Mathf.Max(0f, burst)) * 0.6f);
                if (burst <= 0f) Fade();
            }
        }
    }
}
