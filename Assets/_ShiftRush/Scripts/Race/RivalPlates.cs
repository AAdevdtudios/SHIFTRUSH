using System.Collections.Generic;
using ShiftRush.Core;
using ShiftRush.Race.Skills;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ShiftRush.Race
{
    /// <summary>
    /// Rival name plates: a thin marker over each rival car with the driver's name in slanted italic on an ink plate
    /// (the same plate style as the skill cards), and a health bar above it. The name is always there. The bar shows
    /// while you're close to that rival or just after they were hurt, then fades (<see cref="SkillUser.BarAlpha"/>).
    /// Plates shrink with distance, hide behind the camera and past <see cref="MaxMetres"/>, and fade out during a
    /// cinematic moment. Spawns itself on any race track.
    /// </summary>
    public class RivalPlates : MonoBehaviour
    {
        const float MaxMetres = 160f, HeadMetres = 2.1f;

        class Plate
        {
            public SkillUser user;
            public RectTransform root;
            public CanvasGroup group;
            public TMP_Text name;
            public CanvasGroup barGroup;
            public Image barFill;
            public float shown = 1f;
        }

        readonly Dictionary<SkillUser, Plate> plates = new Dictionary<SkillUser, Plate>();
        RectTransform canvasRect;
        TMP_FontAsset font;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Spawn()
        {
            if (FindFirstObjectByType<RaceLine>() == null || FindFirstObjectByType<RivalPlates>() != null) return;
            new GameObject("Rival Plates").AddComponent<RivalPlates>();
        }

        void Awake()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20; // under the skill bar and race HUD
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            canvasRect = (RectTransform)transform;
            var sk = SpectacleKit.Instance;
            font = sk != null && sk.bannerFont != null ? sk.bannerFont : TMP_Settings.defaultFontAsset;
        }

        void LateUpdate()
        {
            if (RaceHudDocument.Active)
            {
                if (canvasRect != null && canvasRect.TryGetComponent<Canvas>(out var canvas)) canvas.enabled = false;
                enabled = false;
                return;
            }
            canvasRect.GetComponent<Canvas>().enabled = GameSettings.RaceHudVisible;
            if (!GameSettings.RaceHudVisible) return;
            var cam = Camera.main;
            SkillUser viewer = null;
            foreach (var u in SkillUser.All) if (u.IsPlayer) { viewer = u; break; }
            float cine = 1f - CinematicMoment.Strength;

            // Drop plates for racers that are gone.
            List<SkillUser> gone = null;
            foreach (var kv in plates) if (kv.Key == null || kv.Key.Vehicle == null) (gone ??= new List<SkillUser>()).Add(kv.Key);
            if (gone != null) foreach (var g in gone) { if (plates[g].root != null) Destroy(plates[g].root.gameObject); plates.Remove(g); }

            foreach (var u in SkillUser.All)
            {
                if (u == null || u.IsPlayer || u.Vehicle == null) continue;
                if (!plates.TryGetValue(u, out var p)) { p = Make(u); plates[u] = p; }

                bool visible = false;
                float dist = 0f;
                Vector2 local = Vector2.zero;
                if (cam != null)
                {
                    Vector3 head = u.Vehicle.Transform.position + Vector3.up * HeadMetres;
                    Vector3 sp = cam.WorldToScreenPoint(head);
                    dist = Vector3.Distance(cam.transform.position, head);
                    visible = sp.z > 0.5f && dist < MaxMetres
                        && RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, sp, null, out local);
                }
                bool finished = u.Racer != null && (u.Racer.finished || u.Racer.suspended);
                float want = visible && !finished ? cine : 0f;
                p.shown = Mathf.MoveTowards(p.shown, want, Time.unscaledDeltaTime * 6f);
                p.group.alpha = p.shown;
                if (p.shown <= 0.001f) continue;

                p.root.anchoredPosition = local;
                p.root.localScale = Vector3.one * Mathf.Lerp(1f, 0.55f, Mathf.Clamp01(dist / MaxMetres));
                if (u.Racer != null && p.name.text != u.Racer.name) p.name.text = u.Racer.name;

                float health = 1f - u.Damage01;
                p.barFill.fillAmount = health;
                p.barFill.color = health > 0.5f ? Color.Lerp(Skills.Skills.Magenta, Skills.Skills.Cyan, (health - 0.5f) * 2f)
                                                : Color.Lerp(new Color(1f, 0.12f, 0.15f), Skills.Skills.Magenta, health * 2f);
                p.barGroup.alpha = SkillUser.BarAlpha(u, viewer);
            }
        }

        Plate Make(SkillUser u)
        {
            var p = new Plate { user = u };
            p.root = Rect("Plate " + (u.Racer != null ? u.Racer.name : "Rival"), transform);
            p.root.anchorMin = p.root.anchorMax = new Vector2(0.5f, 0.5f);
            p.root.pivot = new Vector2(0.5f, 0f);
            p.root.sizeDelta = new Vector2(200f, 80f);
            p.group = p.root.gameObject.AddComponent<CanvasGroup>();
            p.group.blocksRaycasts = false; p.group.interactable = false;

            // The marker: a thin line down to the car.
            var line = Rect("Marker", p.root);
            line.anchorMin = line.anchorMax = line.pivot = new Vector2(0.5f, 0f);
            line.anchoredPosition = Vector2.zero; line.sizeDelta = new Vector2(2f, 16f);
            line.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.7f);

            // The name plate: slanted ink with a magenta drop shadow, like the skill cards.
            var plate = Rect("Name Plate", p.root);
            plate.anchorMin = plate.anchorMax = plate.pivot = new Vector2(0.5f, 0f);
            plate.anchoredPosition = new Vector2(0f, 26f); plate.sizeDelta = new Vector2(150f, 30f);
            plate.localEulerAngles = new Vector3(0f, 0f, 3f);
            var sh = Rect("Shadow", plate); Fill(sh); sh.anchoredPosition = new Vector2(5f, -5f);
            sh.gameObject.AddComponent<Image>().color = new Color(Skills.Skills.Magenta.r, Skills.Skills.Magenta.g, Skills.Skills.Magenta.b, 0.8f);
            var ink = Rect("Ink", plate); Fill(ink);
            ink.gameObject.AddComponent<Image>().color = Skills.Skills.Ink;

            p.name = Rect("Name", plate).gameObject.AddComponent<TextMeshProUGUI>();
            Fill(p.name.rectTransform);
            if (font != null) p.name.font = font;
            p.name.text = u.Racer != null ? u.Racer.name : "RIVAL";
            p.name.fontSize = 22; p.name.fontStyle = FontStyles.Italic | FontStyles.Bold | FontStyles.UpperCase;
            p.name.alignment = TextAlignmentOptions.Center; p.name.color = Skills.Skills.Paper;
            p.name.characterSpacing = 3f; p.name.textWrappingMode = TextWrappingModes.NoWrap; p.name.raycastTarget = false;

            // Health bar under the name.
            var bar = Rect("Health", p.root);
            bar.anchorMin = bar.anchorMax = bar.pivot = new Vector2(0.5f, 0f);
            bar.anchoredPosition = new Vector2(0f, 62f); bar.sizeDelta = new Vector2(140f, 12f);
            bar.localEulerAngles = new Vector3(0f, 0f, 3f);
            p.barGroup = bar.gameObject.AddComponent<CanvasGroup>();
            p.barGroup.alpha = 0f;
            var back = Rect("Back", bar); Fill(back); back.gameObject.AddComponent<Image>().color = Skills.Skills.Ink;
            var lip = Rect("Lip", bar); Fill(lip); lip.offsetMin = new Vector2(3f, -3f); lip.offsetMax = new Vector2(3f, -3f);
            lip.gameObject.AddComponent<Image>().color = Skills.Skills.Magenta;
            lip.SetAsFirstSibling();
            var fill = Rect("Fill", bar); Fill(fill); fill.offsetMin = new Vector2(2.5f, 2.5f); fill.offsetMax = new Vector2(-2.5f, -2.5f);
            p.barFill = fill.gameObject.AddComponent<Image>();
            p.barFill.sprite = WhiteSprite();
            p.barFill.type = Image.Type.Filled; p.barFill.fillMethod = Image.FillMethod.Horizontal;
            foreach (var g in p.root.GetComponentsInChildren<Graphic>()) g.raycastTarget = false;
            return p;
        }

        static Sprite white;
        static Sprite WhiteSprite()
        {
            if (white == null) white = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
            return white;
        }

        static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static void Fill(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero; }
    }
}
