using System.Collections.Generic;
using ShiftRush.Vehicles;
using UnityEngine;

namespace ShiftRush.VFX
{
    /// <summary>
    /// A sci-fi HUD ring on each rear tyre while drifting (Gabriel Aguiar's vfx_SciFiAoE02 by default). The ring
    /// stays on and spins with the wheel for the whole drift; its quick parts (shockwave, arrows, beam) pop when the
    /// drift starts and again on each tier-up; the rising sparks play once per drift. Some parts take the tier's tint
    /// (white, yellow, orange) while the rest keep their own colours. Everything is set in
    /// <see cref="DriftToonSettings"/>. Added by <see cref="DriftFX"/>.
    /// </summary>
    public class DriftTyreSpin : MonoBehaviour
    {
        class Ring
        {
            public WheelCollider collider;
            public Transform holder;
            public float angle;
            public readonly List<ParticleSystem> hold = new List<ParticleSystem>(), pop = new List<ParticleSystem>(), tinted = new List<ParticleSystem>();
            public ParticleSystem once;
            public readonly Dictionary<ParticleSystem, Color> baseColour = new Dictionary<ParticleSystem, Color>();
        }

        DriftMoves drift;
        DriftToonSettings cfg;
        DriftToonSettings.TyreStyle style;
        Ring[] rings;
        bool wasOn;
        float show;
        int shownTier = -1;

        void Start()
        {
            drift = GetComponent<DriftMoves>();
            cfg = DriftToonSettings.Instance;
            if (drift == null || cfg == null || !cfg.spinEnabled) { enabled = false; return; }
            // The player's car wears the style picked in the garage; rivals wear the default.
            style = DriftRoadText.IsPlayersCar(drift) ? cfg.ChosenStyle : cfg.DefaultStyle;
            if (style == null || style.prefab == null) { enabled = false; return; }

            var wc = GetComponentsInChildren<WheelCollider>(true);
            if (wc.Length < 2) { enabled = false; return; }
            System.Array.Sort(wc, (a, c) => transform.InverseTransformPoint(a.transform.position).z.CompareTo(transform.InverseTransformPoint(c.transform.position).z));

            rings = new Ring[2];
            for (int i = 0; i < 2; i++) rings[i] = Build(wc[i]);
            DriftMoves.TierUp += OnTier;
        }

        void OnDestroy() { DriftMoves.TierUp -= OnTier; }

        Ring Build(WheelCollider wc)
        {
            var r = new Ring { collider = wc };
            r.holder = new GameObject("Drift Tyre Ring").transform;
            r.holder.SetParent(transform, false);
            var fx = Instantiate(style.prefab, r.holder);
            fx.transform.localPosition = Vector3.zero;
            fx.transform.localRotation = Quaternion.identity;
            fx.transform.localScale = Vector3.one * style.scale;

            foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (Has(style.hiddenParts, ps.name)) { ps.gameObject.SetActive(false); continue; }
                var m = ps.main;
                m.playOnAwake = false;
                m.loop = false;
                m.scalingMode = ParticleSystemScalingMode.Hierarchy;
                m.simulationSpace = ParticleSystemSimulationSpace.Local; // rides on the wheel
                var rend = ps.GetComponent<ParticleSystemRenderer>();
                if (rend != null) { rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; rend.receiveShadows = false; }

                if (Has(style.holdParts, ps.name))
                {
                    // The ring itself: plays its own build-up, then is frozen fully formed for the rest of the drift.
                    // Its built-in twirl is switched off so the only spin is ours, which follows the tyre.
                    var rol = ps.rotationOverLifetime; rol.enabled = false;
                    r.hold.Add(ps);
                }
                else if (ps.name == style.onceOnlyPart) r.once = ps;
                else if (ps.transform != fx.transform) r.pop.Add(ps);

                if (Has(style.tintedParts, ps.name))
                {
                    r.tinted.Add(ps);
                    r.baseColour[ps] = m.startColor.color;
                }
            }
            DriftFxOverlay.Adopt(r.holder.gameObject);
            r.holder.gameObject.SetActive(false);
            return r;
        }

        static bool Has(string[] names, string n)
        {
            if (names == null) return false;
            foreach (var s in names) if (s == n) return true;
            return false;
        }

        void OnTier(DriftMoves d, int tier)
        {
            if (d != drift || rings == null) return;
            Tint(tier);
            foreach (var r in rings) Play(r.pop);
        }

        void Tint(int tier)
        {
            shownTier = tier;
            Color c = cfg.RingTint(tier);
            foreach (var r in rings)
                foreach (var ps in r.tinted)
                {
                    var m = ps.main;
                    Color b = r.baseColour[ps];
                    m.startColor = new Color(c.r, c.g, c.b, b.a);
                    // Recolour what's already alive too, so a tier-up changes the ring at once.
                    int n = ps.particleCount;
                    if (n == 0) continue;
                    var buf = new ParticleSystem.Particle[n];
                    ps.GetParticles(buf);
                    for (int i = 0; i < n; i++) { Color32 pc = buf[i].startColor; buf[i].startColor = new Color(c.r, c.g, c.b, pc.a / 255f); }
                    ps.SetParticles(buf, n);
                }
        }

        // Stop-and-clear first so a paused (held) part restarts from its beginning and re-fires its burst.
        static void Restart(ParticleSystem ps) { ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear); ps.Play(false); }
        static void Play(List<ParticleSystem> list) { foreach (var ps in list) Restart(ps); }

        void LateUpdate()
        {
            if (rings == null) return;
            bool on = drift.Drifting && (cfg.spinOnRivals || DriftRoadText.IsPlayersCar(drift));

            if (on && !wasOn)
            {
                DriftFxOverlay.Ensure();
                Tint(Mathf.Max(1, drift.Tier));
                foreach (var r in rings)
                {
                    r.holder.gameObject.SetActive(true);
                    // Jump the held parts straight to their fully formed look and keep them there (Simulate leaves
                    // them paused). The ring's grow-in comes from the scale pop below.
                    foreach (var ps in r.hold) ps.Simulate(style.formedAfter, false, true);
                    Play(r.pop);
                    if (r.once != null) Restart(r.once);
                }
            }
            wasOn = on;

            show = Mathf.MoveTowards(show, on ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, cfg.popTime));
            if (!on && show <= 0f)
            {
                foreach (var r in rings)
                    if (r.holder.gameObject.activeSelf) { r.holder.gameObject.SetActive(false); }
                return;
            }

            float spin = Mathf.Abs(cfg.spinDegreesPerSecond) * Mathf.Lerp(0.7f, 1.3f, drift.Intensity);
            foreach (var r in rings)
            {
                Vector3 pos; Quaternion rot;
                r.collider.GetWorldPose(out pos, out rot);
                Vector3 axle = r.collider.transform.right;
                float side = Mathf.Sign(Vector3.Dot(pos - transform.position, transform.right));
                Vector3 outward = axle * (side == 0f ? 1f : side);
                // Turn the same way the tyre rolls (the wheel's own rpm says which way), or the opposite if flipped.
                float roll = r.collider.rpm >= 0f ? 1f : -1f;
                r.angle += spin * roll * (cfg.spinSameWayAsTyre ? 1f : -1f) * Time.deltaTime;
                r.holder.position = pos + outward * style.outFromTyre;
                // The ring's flat face is its local Z. Point that face straight out of the tyre's side (like a hubcap),
                // add the optional tilt from settings (mirrored on the right tyre), then turn it in its own plane.
                Vector3 e = cfg.ringAngle;
                if (side > 0f) { e.y = -e.y; e.z = -e.z; }
                Vector3 spinAxis = cfg.spinAxis == DriftToonSettings.Axis.X ? Vector3.right : cfg.spinAxis == DriftToonSettings.Axis.Y ? Vector3.up : Vector3.forward;
                Quaternion face = Quaternion.LookRotation(outward, r.collider.transform.up);
                r.holder.rotation = face * Quaternion.Euler(e) * Quaternion.AngleAxis(r.angle * -side, spinAxis);
                r.holder.localScale = Vector3.one * Mathf.SmoothStep(0f, 1f, show);
            }
        }
    }
}
