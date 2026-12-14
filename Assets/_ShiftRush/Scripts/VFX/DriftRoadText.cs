using ShiftRush.Vehicles;
using TMPro;
using UnityEngine;

namespace ShiftRush.VFX
{
    /// <summary>
    /// The drift words painted on the road in the left lane, like a road marking that rides along with the player's
    /// car (e.g. INSANE / DRIFT!). On each tier-up the letters rise in one after another from the camera side while
    /// fading in, the words land with a small jolt, buzz lightly while they hold, then fade out fast. Words, colours,
    /// sizes and timings live in <see cref="DriftToonSettings"/>. Player only. Added by <see cref="DriftFX"/>.
    /// </summary>
    public class DriftRoadText : MonoBehaviour
    {
        DriftMoves drift;
        Rigidbody body;
        DriftToonSettings cfg;
        Transform root, shaker;
        TextMeshPro top, bottom;
        Material mat;
        Collider[] ownColliders;
        Vector3 travel;
        float clock = -1f;
        int tier;
        float side = 1f; // 1 = left of the car, -1 = right
        readonly RaycastHit[] hits = new RaycastHit[8];

        void Start()
        {
            drift = GetComponent<DriftMoves>();
            body = GetComponent<Rigidbody>();
            cfg = DriftToonSettings.Instance;
            if (drift == null || cfg == null || !cfg.textEnabled) { enabled = false; return; }
            travel = transform.forward;
            DriftMoves.TierUp += OnTier;
        }

        void OnDestroy()
        {
            DriftMoves.TierUp -= OnTier;
            if (root != null) Destroy(root.gameObject);
            if (mat != null) Destroy(mat);
        }

        TextMeshPro Line(string name, TMP_FontAsset font)
        {
            var go = new GameObject(name);
            go.transform.SetParent(shaker, false);
            var t = go.AddComponent<TextMeshPro>();
            if (font != null) t.font = font;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.fontStyle = FontStyles.Bold;
            t.characterSpacing = -2f;
            t.rectTransform.sizeDelta = new Vector2(30f, 4f);
            var r = go.GetComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return t;
        }

        /// <summary>The race's player car, even while the trailer autopilot drives it; else whoever holds the controls.</summary>
        public static bool IsPlayersCar(DriftMoves d)
        {
            var race = Race.RaceManager.Current;
            if (race != null && race.Player != null && race.Player.vehicle != null)
                return race.Player.vehicle.Transform == d.transform;
            return d.IsPlayer;
        }

        void Build()
        {
            ownColliders = GetComponentsInChildren<Collider>(true);
            root = new GameObject("Drift Road Text").transform;
            shaker = new GameObject("Shake").transform;
            shaker.SetParent(root, false);
            var font = cfg.font != null ? cfg.font : Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            top = Line("Top", font);
            bottom = Line("Bottom", font);
            mat = new Material(top.fontSharedMaterial) { name = "Drift Road Text" };
            top.fontSharedMaterial = mat; bottom.fontSharedMaterial = mat;
            // Keep the words crisp at speed: no motion blur smear on them (they ride with the car anyway),
            // and no extra softening when the road is seen at a low angle.
            foreach (var t in new[] { top, bottom })
            {
                var mr = t.GetComponent<MeshRenderer>();
                mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            mat.SetFloat(ShaderUtilities.ID_PerspectiveFilter, 0f);
            DriftFxOverlay.Adopt(root.gameObject);
            if (mat.HasProperty("_Sharpness")) mat.SetFloat("_Sharpness", cfg.textSharpness);
        }

        void OnTier(DriftMoves d, int newTier)
        {
            if (d != drift || !IsPlayersCar(d)) return;
            DriftFxOverlay.Ensure();
            if (root == null) Build();
            var look = cfg.Tier(newTier);
            if (look == null) return;
            tier = Mathf.Clamp(newTier, 1, 3);

            top.text = look.topWord; bottom.text = look.bottomWord;
            top.color = look.topColour; bottom.color = look.bottomColour;
            top.fontSize = cfg.topSize * PointsPerMetre; bottom.fontSize = cfg.bottomSize * PointsPerMetre;
            float lineH = (cfg.topSize + cfg.bottomSize) * 0.5f;
            top.transform.localPosition = new Vector3(0f, lineH * 0.5f + cfg.lineGap * 0.5f, 0f);
            bottom.transform.localPosition = new Vector3(-cfg.topSize * 0.25f, -lineH * 0.5f - cfg.lineGap * 0.5f, 0f);

            Style(look);
            side = PickSide();
            clock = 0f;
            Place(true);
            root.gameObject.SetActive(true);
            Animate();
        }

        void Style(DriftToonSettings.TierLook look)
        {
            mat.SetFloat(ShaderUtilities.ID_OutlineWidth, cfg.outlineWidth);
            mat.SetColor(ShaderUtilities.ID_OutlineColor, Color.black);
            mat.SetFloat(ShaderUtilities.ID_FaceDilate, 0.05f);
            mat.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            mat.SetColor(ShaderUtilities.ID_UnderlayColor, look.shadowColour);
            mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, cfg.shadowOffset.x);
            mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, cfg.shadowOffset.y);
            mat.SetFloat(ShaderUtilities.ID_UnderlayDilate, cfg.shadowDilate);
            mat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0f);
            if (look.glowColour.a > 0.01f)
            {
                mat.EnableKeyword(ShaderUtilities.Keyword_Glow);
                mat.SetColor(ShaderUtilities.ID_GlowColor, look.glowColour);
                mat.SetFloat(ShaderUtilities.ID_GlowOffset, 0.3f);
                mat.SetFloat(ShaderUtilities.ID_GlowOuter, 0.12f);
                mat.SetFloat(ShaderUtilities.ID_GlowPower, 1f);
            }
            else mat.DisableKeyword(ShaderUtilities.Keyword_Glow);
        }

        // A TextMeshPro point is a tenth of a metre of em; capitals are about 0.7 em tall.
        const float PointsPerMetre = 10f / 0.7f;

        float Total { get { return LettersIn + cfg.hold + cfg.fadeOut; } }
        float LettersIn
        {
            get
            {
                float a = (Count(top.text) - 1) * cfg.letterStagger + cfg.letterRise;
                float b = cfg.bottomDelay + (Count(bottom.text) - 1) * cfg.letterStagger + cfg.letterRise;
                return Mathf.Max(a, b);
            }
        }
        static int Count(string s) { int n = 0; if (s != null) foreach (char c in s) if (!char.IsWhiteSpace(c)) n++; return Mathf.Max(1, n); }

        void LateUpdate()
        {
            if (clock < 0f) return;
            clock += Time.deltaTime;
            if (clock >= Total) { clock = -1f; root.gameObject.SetActive(false); return; }
            Place(false);
            Animate();
        }

        /// <summary>Rides along with the car: left lane, flat on the road, facing the way the car travels.</summary>
        void Place(bool snap)
        {
            Vector3 v = body != null ? body.linearVelocity : Vector3.zero;
            Vector3 want = Vector3.ProjectOnPlane(v.sqrMagnitude > 25f ? v : transform.forward, Vector3.up);
            if (want.sqrMagnitude < 0.0001f) want = transform.forward;
            want.Normalize();
            travel = snap ? want : Vector3.Slerp(travel, want, 1f - Mathf.Exp(-8f * Time.deltaTime));

            Vector3 left = Vector3.Cross(travel, Vector3.up).normalized; // left of the travel line
            Vector3 p = transform.position + left * cfg.sideOffset * side + travel * cfg.aheadOffset;
            Vector3 normal = Vector3.up;
            int n = Physics.RaycastNonAlloc(p + Vector3.up * 4f, Vector3.down, hits, 12f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                if (System.Array.IndexOf(ownColliders, hits[i].collider) >= 0 || hits[i].collider.attachedRigidbody != null) continue;
                if (hits[i].distance < best) { best = hits[i].distance; p.y = hits[i].point.y; normal = hits[i].normal; }
            }
            if (best == float.MaxValue) p.y = transform.position.y - 0.4f;
            root.rotation = Quaternion.LookRotation(-normal, Vector3.ProjectOnPlane(travel, normal).normalized) * Quaternion.Euler(-cfg.tilt, 0f, 0f);
            // Tilted, the near half would sink into the road: raise it by what it drops.
            float half = (cfg.topSize + cfg.bottomSize + Mathf.Max(0f, cfg.lineGap)) * 0.75f * cfg.alongRoadStretch;
            root.position = p + normal * (cfg.lift + half * Mathf.Sin(cfg.tilt * Mathf.Deg2Rad));
            root.localScale = new Vector3(1f, Mathf.Max(0.1f, cfg.alongRoadStretch), 1f);
        }

        /// <summary>Left lane unless the car hugs the left edge: then the side with more road under it.</summary>
        float PickSide()
        {
            if (!cfg.flipWhenNoRoom) return 1f;
            Collider road = GroundUnder(transform.position);
            if (road == null) return 1f;
            Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            Vector3 left = Vector3.Cross(fwd, Vector3.up).normalized;
            float need = cfg.sideOffset + 1.5f;
            float l = Room(road, left, need), r = Room(road, -left, need);
            return l >= need || l >= r ? 1f : -1f;
        }

        float Room(Collider road, Vector3 dir, float max)
        {
            float room = 0f;
            for (float x = 0.75f; x <= max; x += 0.75f)
            {
                Vector3 at = transform.position + dir * x + Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized * cfg.aheadOffset;
                if (GroundUnder(at) != road) break;
                room = x;
            }
            return room;
        }

        Collider GroundUnder(Vector3 p)
        {
            int n = Physics.RaycastNonAlloc(p + Vector3.up * 4f, Vector3.down, hits, 12f, ~0, QueryTriggerInteraction.Ignore);
            Collider best = null; float d = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                if (System.Array.IndexOf(ownColliders, hits[i].collider) >= 0 || hits[i].collider.attachedRigidbody != null) continue;
                if (hits[i].distance < d) { d = hits[i].distance; best = hits[i].collider; }
            }
            return best;
        }

        void Animate()
        {
            float fade = 1f - Mathf.Clamp01((clock - LettersIn - cfg.hold) / Mathf.Max(0.01f, cfg.fadeOut));
            Letters(top, 0f, fade);
            Letters(bottom, cfg.bottomDelay, fade);

            // Jolt when the last letter lands, then a light buzz while held. Bigger at higher tiers.
            float k = 1f + cfg.perTierExtra * (tier - 1);
            Vector3 off = Vector3.zero; float twist = 0f;
            float since = clock - LettersIn;
            if (since >= 0f && since < cfg.punchTime)
            {
                float d = 1f - since / cfg.punchTime;
                off += new Vector3(Mathf.Sin(since * 90f), Mathf.Cos(since * 70f), 0f) * cfg.landPunch * k * d;
                twist = Mathf.Sin(since * 60f) * cfg.punchTwist * d;
            }
            if (fade > 0f)
            {
                float t = Time.time * 28f;
                off += new Vector3(Mathf.PerlinNoise(t, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, t) - 0.5f, 0f) * 2f * cfg.jitter * k * fade;
            }
            shaker.localPosition = off;
            shaker.localRotation = Quaternion.Euler(0f, 0f, twist);
        }

        /// <summary>Each letter rises from the camera side and fades in after the one before it; slanted for speed.</summary>
        void Letters(TextMeshPro t, float delay, float fade)
        {
            t.ForceMeshUpdate();
            var info = t.textInfo;
            float slant = Mathf.Tan(cfg.slant * Mathf.Deg2Rad);
            float rise = cfg.riseDistance; // text space is metres
            int idx = 0;
            for (int i = 0; i < info.characterCount; i++)
            {
                var ch = info.characterInfo[i];
                if (!ch.isVisible) continue;
                float lt = Mathf.Clamp01((clock - delay - idx * cfg.letterStagger) / Mathf.Max(0.01f, cfg.letterRise));
                idx++;
                float e = lt >= 1f ? 1f : BackOut(lt);
                byte a = (byte)(255f * Mathf.Clamp01(lt * 1.6f) * fade);
                int mi = ch.materialReferenceIndex, vi = ch.vertexIndex;
                var verts = info.meshInfo[mi].vertices;
                var cols = info.meshInfo[mi].colors32;
                float baseY = ch.baseLine;
                for (int j = 0; j < 4; j++)
                {
                    Vector3 v = verts[vi + j];
                    v.x += (v.y - baseY) * slant;
                    v.y -= (1f - e) * rise;
                    verts[vi + j] = v;
                    cols[vi + j].a = a;
                }
            }
            t.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices | TMP_VertexDataUpdateFlags.Colors32);
        }

        static float BackOut(float t) { const float c = 1.7f; t -= 1f; return 1f + (c + 1f) * t * t * t + c * t * t; }
    }
}
