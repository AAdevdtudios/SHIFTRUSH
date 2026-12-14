using System.Collections.Generic;
using UnityEngine;

namespace ShiftRush.VFX
{
    /// <summary>
    /// Shows a drift tyre style on the garage car's rear wheels, so players see what they are picking. It spins the
    /// way it does in a race, replays its quick parts, and steps through the three tier colours. Call
    /// <see cref="Show"/> with null to take it away. Uses the same style data as <see cref="DriftTyreSpin"/>.
    /// </summary>
    public class DriftFxPreview : MonoBehaviour
    {
        const string HolderName = "Drift FX Preview";

        DriftToonSettings cfg;
        DriftToonSettings.TyreStyle style;
        readonly List<Transform> holders = new List<Transform>();
        readonly List<float> sides = new List<float>();
        readonly List<ParticleSystem> pop = new List<ParticleSystem>(), tinted = new List<ParticleSystem>(), once = new List<ParticleSystem>();
        float angle, clock;
        int tier = 1;

        /// <summary>Put <paramref name="style"/> on <paramref name="model"/>'s rear wheels (null or OFF clears it).</summary>
        public static void Show(GameObject model, DriftToonSettings.TyreStyle style)
        {
            if (model == null) return;
            var old = model.GetComponent<DriftFxPreview>();
            if (old != null) { old.Clear(); Destroy(old); }
            if (style == null || style.prefab == null) return;
            var p = model.AddComponent<DriftFxPreview>();
            p.Build(style);
        }

        void Clear()
        {
            foreach (var h in holders) if (h != null) Destroy(h.gameObject);
            holders.Clear();
        }

        void OnDestroy() => Clear();

        void Build(DriftToonSettings.TyreStyle s)
        {
            cfg = DriftToonSettings.Instance;
            style = s;
            foreach (var wheel in RearWheels())
            {
                float side = Mathf.Sign(transform.InverseTransformPoint(wheel.center).x);
                if (side == 0f) side = 1f;
                var holder = new GameObject(HolderName).transform;
                holder.SetParent(transform, false);
                float scale = transform.lossyScale.x;
                Vector3 outward = transform.right * side;
                holder.position = wheel.center + outward * style.outFromTyre * scale;
                holder.localScale = Vector3.one;
                var fx = Instantiate(style.prefab, holder);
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
                    m.simulationSpace = ParticleSystemSimulationSpace.Local;
                    m.useUnscaledTime = true;
                    if (Has(style.holdParts, ps.name))
                    {
                        var rol = ps.rotationOverLifetime; rol.enabled = false;
                        ps.Simulate(style.formedAfter, false, true);
                    }
                    else if (ps.name == style.onceOnlyPart) once.Add(ps);
                    else if (ps.transform != fx.transform) pop.Add(ps);
                    if (Has(style.tintedParts, ps.name)) tinted.Add(ps);
                }
                holders.Add(holder);
                sides.Add(side);
            }
            Tint();
            Replay(true);
        }

        /// <summary>The two rearmost tyres: the fitted tyre parts if any, else anything named like a wheel.</summary>
        List<Bounds> RearWheels()
        {
            var found = new List<Renderer>();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                if (r.name == "Part Tyre") found.Add(r);
            if (found.Count < 2)
            {
                found.Clear();
                foreach (var r in GetComponentsInChildren<Renderer>(true))
                {
                    string n = r.name.ToLowerInvariant();
                    if (n.Contains("wheel") || n.Contains("tyre") || n.Contains("tire")) found.Add(r);
                }
            }
            found.Sort((a, b) => transform.InverseTransformPoint(a.bounds.center).z.CompareTo(transform.InverseTransformPoint(b.bounds.center).z));
            var result = new List<Bounds>();
            for (int i = 0; i < found.Count && result.Count < 2; i++)
            {
                // Skip a second hit on the same side (a rim inside its tyre).
                float x = transform.InverseTransformPoint(found[i].bounds.center).x;
                bool dup = false;
                foreach (var b in result) if (Mathf.Sign(transform.InverseTransformPoint(b.center).x) == Mathf.Sign(x)) dup = true;
                if (!dup) result.Add(found[i].bounds);
            }
            return result;
        }

        static bool Has(string[] names, string n)
        {
            if (names == null) return false;
            foreach (var s in names) if (s == n) return true;
            return false;
        }

        void Tint()
        {
            Color c = cfg != null ? cfg.RingTint(tier) : Color.white;
            foreach (var ps in tinted)
            {
                var m = ps.main;
                float a = m.startColor.color.a;
                m.startColor = new Color(c.r, c.g, c.b, a);
                int n = ps.particleCount;
                if (n == 0) continue;
                var buf = new ParticleSystem.Particle[n];
                ps.GetParticles(buf);
                for (int i = 0; i < n; i++) { Color32 pc = buf[i].startColor; buf[i].startColor = new Color(c.r, c.g, c.b, pc.a / 255f); }
                ps.SetParticles(buf, n);
            }
        }

        void Replay(bool first)
        {
            foreach (var ps in pop) { ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear); ps.Play(false); }
            if (first) foreach (var ps in once) { ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear); ps.Play(false); }
        }

        void Update()
        {
            if (cfg == null) return;
            // Every so often step up a tier (white, yellow, orange, round again), like a drift building.
            clock += Time.unscaledDeltaTime;
            if (clock > 1.4f)
            {
                clock = 0f;
                tier = tier % 3 + 1;
                Tint();
                Replay(tier == 1);
            }
            angle += Mathf.Abs(cfg.spinDegreesPerSecond) * (cfg.spinSameWayAsTyre ? 1f : -1f) * Time.unscaledDeltaTime;
            Vector3 axis = cfg.spinAxis == DriftToonSettings.Axis.X ? Vector3.right : cfg.spinAxis == DriftToonSettings.Axis.Y ? Vector3.up : Vector3.forward;
            for (int i = 0; i < holders.Count; i++)
            {
                var h = holders[i];
                if (h == null) continue;
                float side = sides[i];
                Vector3 e = cfg.ringAngle;
                if (side > 0f) { e.y = -e.y; e.z = -e.z; }
                Quaternion face = Quaternion.LookRotation(transform.right * side, transform.up);
                h.rotation = face * Quaternion.Euler(e) * Quaternion.AngleAxis(angle * -side, axis);
            }
        }
    }
}
