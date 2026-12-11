using System;
using UnityEngine;

namespace ShiftRush.Cinematics
{
    /// <summary>Lighting driven by the shutter's actual travel, so lighting follows camera and timing edits.</summary>
    [DefaultExecutionOrder(200)]
    public sealed class StoryIntroLighting : MonoBehaviour
    {
        [Serializable]
        public struct SpillLight
        {
            public Light light;
            [Min(0f)] public float closed;
            [Min(0f)] public float open;
            [Range(0f, .9f)] public float startAt;
        }

        [SerializeField] Transform shutter;
        [SerializeField] Transform openMark;
        [SerializeField] SpillLight[] spill = Array.Empty<SpillLight>();
        [SerializeField] ParticleSystem litDust;
        [SerializeField, Min(0f)] float dustRate = 9f;
        [Tooltip("Uses the scene's closed and open reflection captures as the shutter lifts.")]
        [SerializeField] ReflectionProbe bayReflections;
        [SerializeField] Texture closedReflection;
        [SerializeField] Texture openReflection;
        Vector3 original;
        int probeState = -1;

        void Awake()
        {
            if (shutter != null) original = shutter.position;
        }

        void LateUpdate()
        {
            if (shutter == null || openMark == null) return;
            Vector3 travel = openMark.position - original;
            float opened = Mathf.Clamp01(Vector3.Dot(shutter.position - original, travel) / Mathf.Max(.001f, travel.sqrMagnitude));
            foreach (var entry in spill)
            {
                if (entry.light == null) continue;
                float blend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(entry.startAt, 1f, opened));
                entry.light.intensity = Mathf.Lerp(entry.closed, entry.open, blend);
            }
            if (litDust != null)
            {
                var emission = litDust.emission;
                emission.rateOverTime = dustRate * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.22f, .8f, opened));
            }
            if (bayReflections == null) return;
            int state = opened <= .025f ? 0 : opened >= .82f ? 1 : -1;
            if (state >= 0 && state != probeState)
            {
                probeState = state;
                var capture = state == 0 ? closedReflection : openReflection;
                if (capture != null) bayReflections.customBakedTexture = capture;
                else if (bayReflections.mode == UnityEngine.Rendering.ReflectionProbeMode.Realtime) bayReflections.RenderProbe();
            }
        }
    }
}
