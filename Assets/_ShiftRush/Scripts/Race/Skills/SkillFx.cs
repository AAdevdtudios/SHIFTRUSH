using UnityEngine;

namespace ShiftRush.Race.Skills
{
    /// <summary>
    /// Spawning the store effects safely: the projectile pack's prefabs carry their own movers, colliders and
    /// rigidbodies, which are stripped (skills move and hit things themselves, and nothing may push a car).
    /// Particles are switched to follow the transform's scale, so the effects can be sized up for cars.
    /// </summary>
    public static class SkillFx
    {
        static GameObject holder;

        /// <summary>A copy of the prefab, cleaned, scaled. Stays until destroyed.</summary>
        public static GameObject Spawn(GameObject prefab, Vector3 pos, Quaternion rot, float scale, Transform parent = null)
        {
            if (prefab == null) return null;
            // Built under an inactive holder, so the pack's colliders are gone before physics ever sees them.
            if (holder == null) { holder = new GameObject("Skill FX Holder"); holder.SetActive(false); Object.DontDestroyOnLoad(holder); }
            var go = Object.Instantiate(prefab, holder.transform);
            Clean(go);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = prefab.transform.localScale * scale;
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = ps.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            }
            return go;
        }

        /// <summary>A one-shot: plays and is cleaned up after <paramref name="life"/> seconds.</summary>
        public static GameObject Burst(GameObject prefab, Vector3 pos, Quaternion rot, float scale, float life = 3f)
        {
            var go = Spawn(prefab, pos, rot, scale);
            if (go == null) return null;
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>()) ps.Play();
            Object.Destroy(go, life);
            return go;
        }

        /// <summary>Stops emitting and lets the live particles finish before it goes.</summary>
        public static void Fade(GameObject go, float after = 1.5f)
        {
            if (go == null) return;
            go.transform.SetParent(null, true);
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>()) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Object.Destroy(go, after);
        }

        static void Clean(GameObject go)
        {
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null) continue;
                string n = mb.GetType().Name;
                // The projectile pack's movers and shooters, and the demo helpers.
                if (n == "Bullet" || n == "BulletShooter" || n == "ParticleDropdownController" || n == "AutoRotate"
                    || n == "ProjectileMove" || n == "RotateToMouse" || n == "SpawnProjectiles")
                    Object.DestroyImmediate(mb);
            }
            foreach (var j in go.GetComponentsInChildren<Joint>(true)) Object.DestroyImmediate(j);
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(rb);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                FixMaterials(r);
            }
            foreach (var l in go.GetComponentsInChildren<Light>(true)) l.shadows = LightShadows.None;
        }

        // ------------------------------------------------------------------ old-pipeline materials

        static readonly System.Collections.Generic.Dictionary<Material, Material> swapped = new System.Collections.Generic.Dictionary<Material, Material>();

        /// <summary>
        /// Some pack materials still use the old pipeline's particle shaders, which URP draws bright pink. Each is
        /// swapped (once, cached) for a URP particle copy with the same texture and tint: additive ones onto the
        /// additive material, blended ones onto the smoke (alpha) material. A material whose shader is missing
        /// altogether has nothing to copy from, so its renderer is switched off rather than drawn pink.
        /// </summary>
        public static void FixMaterials(Renderer r)
        {
            var mats = r.sharedMaterials;
            bool changed = false, broken = false;
            for (int i = 0; i < mats.Length; i++)
            {
                var src = mats[i];
                if (src == null) continue;
                var sh = src.shader;
                string n = sh != null ? sh.name : "";
                if (sh == null || n == "Hidden/InternalErrorShader") { broken = true; continue; }
                bool legacy = !sh.isSupported || n.StartsWith("Legacy Shaders/") || n.StartsWith("Particles/") || n.StartsWith("Mobile/Particles") || n == "Standard";
                if (!legacy) continue;
                if (!swapped.TryGetValue(src, out var m) || m == null)
                {
                    m = Convert(src, n);
                    swapped[src] = m;
                }
                if (m == null) { broken = true; continue; }
                mats[i] = m; changed = true;
            }
            if (changed) r.sharedMaterials = mats;
            if (broken && !changed) r.enabled = false;
        }

        static Material Convert(Material src, string shaderName)
        {
            var kit = ShiftRush.Core.SpectacleKit.Instance;
            if (kit == null) return null;
            // The built-in Standard particle shaders keep their blend in _Mode (4 = additive).
            bool additive = shaderName.Contains("Additive") || shaderName.Contains("Premultiply") || (src.HasProperty("_Mode") && Mathf.RoundToInt(src.GetFloat("_Mode")) == 4);
            var template = additive ? kit.additive : (kit.smoke != null ? kit.smoke : kit.additive);
            if (template == null) return null;
            var m = new Material(template) { name = src.name + " (URP)" };
            Texture tex = src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : null;
            if (tex != null)
            {
                m.SetTexture("_BaseMap", tex);
                m.SetTextureScale("_BaseMap", src.GetTextureScale("_MainTex"));
                m.SetTextureOffset("_BaseMap", src.GetTextureOffset("_MainTex"));
            }
            // The old particle shaders double their tint colour.
            Color tint = src.HasProperty("_TintColor") ? src.GetColor("_TintColor") * 2f : src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white;
            tint.a = Mathf.Clamp01(tint.a);
            m.SetColor("_BaseColor", tint);
            m.renderQueue = src.renderQueue > 0 ? Mathf.Max(src.renderQueue, 3000) : m.renderQueue;
            return m;
        }

        /// <summary>
        /// A Hovl full-screen effect over the view for <paramref name="seconds"/>. Its script snaps it in front of
        /// the camera: placed just past the near clip plane so it isn't clipped away.
        /// </summary>
        public static void Screen(GameObject prefab, float seconds)
        {
            if (prefab == null) return;
            var cam = ShiftRush.VFX.ScreenFX.ActiveCamera();
            if (cam == null) return;
            var go = Object.Instantiate(prefab);
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null || mb.GetType().Name != "HS_ScreenEffect") continue;
                var t = mb.GetType();
                var f = t.GetField("sourceCamera"); if (f != null) f.SetValue(mb, cam);
                var d = t.GetField("fallbackDistance"); if (d != null) d.SetValue(mb, cam.nearClipPlane + 0.03f);
            }
            go.transform.SetParent(cam.transform, false);
            go.transform.localPosition = Vector3.forward * (cam.nearClipPlane + 0.03f);
            go.transform.localRotation = Quaternion.identity;
            Object.Destroy(go, seconds);
        }

        /// <summary>A quick colour wash at the screen edges: red for an attack (or a hit), green for a helpful effect.</summary>
        public static void Tint(bool attack, float strength = 0.5f)
        {
            SkillBar.Tint(attack ? new Color(1f, 0.1f, 0.12f) : new Color(0.2f, 1f, 0.45f), strength);
        }

        // ------------------------------------------------------------------ by kit slot

        /// <summary>The kit slot's effect at its picked size (times <paramref name="extra"/>), playing; null if the slot is empty.</summary>
        public static GameObject Slot(string slot, Vector3 pos, Quaternion rot, Transform parent = null, float extra = 1f)
        {
            var kit = ShiftRush.Core.SkillKit.Instance;
            if (kit == null) return null;
            var go = Spawn(kit.Prefab(slot), pos, rot, kit.Scale(slot) * extra, parent);
            if (go == null) return null;
            if (!PixPlay(go, parent != null ? parent : go.transform, pos + rot * Vector3.forward * 10f, 30f, 3f * kit.Size(slot) * extra))
                foreach (var ps in go.GetComponentsInChildren<ParticleSystem>()) ps.Play();
            var e = kit.Get(slot);
            if (e != null && e.loop && e.sound != null) Loop(go, e.sound, 0.8f);
            return go;
        }

        /// <summary>A one-shot of the slot: effect and sound, cleaned up after <paramref name="life"/> seconds.</summary>
        public static GameObject SlotBurst(string slot, Vector3 pos, Quaternion rot, float life = 3f, float extra = 1f, bool loud = false)
        {
            var go = Slot(slot, pos, rot, null, extra);
            if (go != null) Object.Destroy(go, life);
            SlotSound(slot, pos, loud);
            return go;
        }

        /// <summary>The slot's sound at a spot in the world (heard louder the closer the camera is). loud: right in your ears.</summary>
        public static void SlotSound(string slot, Vector3 pos, bool loud = false)
        {
            var kit = ShiftRush.Core.SkillKit.Instance;
            var e = kit != null ? kit.Get(slot) : null;
            if (e == null || e.sound == null || e.loop) return;
            At(e.sound, pos, loud ? 1f : 0.85f, loud);
        }

        public static void At(AudioClip clip, Vector3 pos, float volume, bool flat)
        {
            if (clip == null) return;
            var go = new GameObject("SFX " + clip.name);
            go.transform.position = pos;
            var a = go.AddComponent<AudioSource>();
            a.clip = clip; a.volume = volume;
            a.spatialBlend = flat ? 0f : 0.85f; a.minDistance = 12f; a.maxDistance = 160f; a.rolloffMode = AudioRolloffMode.Linear;
            a.outputAudioMixerGroup = ShiftRush.Core.AudioBoot.Group("SFX");
            a.Play();
            Object.Destroy(go, clip.length + 0.1f);
        }

        public static AudioSource Loop(GameObject on, AudioClip clip, float volume)
        {
            var a = on.AddComponent<AudioSource>();
            a.clip = clip; a.loop = true; a.volume = volume;
            a.spatialBlend = 0.85f; a.minDistance = 12f; a.maxDistance = 160f; a.rolloffMode = AudioRolloffMode.Linear;
            a.outputAudioMixerGroup = ShiftRush.Core.AudioBoot.Group("SFX");
            a.Play();
            return a;
        }

        /// <summary>PixPlays effects start from their own script (a source, a target, how long, how big). True if it was one.</summary>
        public static bool PixPlay(GameObject go, Transform source, Vector3 target, float duration, float radius)
        {
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null) continue;
                var t = mb.GetType();
                bool vfx = false;
                for (var b = t; b != null; b = b.BaseType) if (b.Name == "BaseVfx") { vfx = true; break; }
                if (!vfx) continue;
                var dataType = t.Assembly.GetType("PixPlays.ElementalVFX.VfxData");
                var ctor = dataType != null ? dataType.GetConstructor(new[] { typeof(Transform), typeof(Vector3), typeof(float), typeof(float) }) : null;
                var play = dataType != null ? t.GetMethod("Play", new[] { dataType }) : null;
                if (ctor == null || play == null) return false;
                play.Invoke(mb, new[] { ctor.Invoke(new object[] { source, target, duration, radius }) });
                return true;
            }
            return false;
        }
    }
}
