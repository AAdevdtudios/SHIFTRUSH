using ShiftRush.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ShiftRush.Race.Skills
{
    /// <summary>
    /// The skill bar, bottom centre (it takes the place of the HUD's old power-up placeholder): the selected skill
    /// in three cards in slot order (the selected one raised like a played card, the wheel skips empty ones), each a slanted ink plate with the painted icon and a rim in its kind's colour
    /// (cyan defence, magenta attack, gold boost). The big slot shows the fire keys with which way they shoot, a
    /// charge ring that fills while you hold, a cooldown sweep, the shield's time left and JAMMED when scrambled.
    /// Also owns the screen-edge static of the charge cue and the warning strip (incoming, air strike, towed).
    /// </summary>
    public class SkillBar : MonoBehaviour
    {
        static SkillBar instance;

        class Slot
        {
            public RectTransform root;
            public Image rim, shadow, sweep, plate;
            public RawImage icon;
            public TMP_Text empty;
        }

        Slot big; readonly Slot[] cards = new Slot[3];
        const float CardSize = 96f, CardGap = 108f, CardX = 18f, CardY = 34f, CardRaise = 30f;
        Image chargeRing, shieldBar, dmgFill;
        RectTransform dmgRoot;
        TMP_Text dmgText;
        float dmgShown;
        TMP_Text nameText, keysText, jamText, warnText, hintText;
        CanvasGroup warnGroup;
        Canvas hudCanvas;
        RawImage noise, tint;
        TMP_Text ammoText;
        // The Shunt lock-on alarm.
        RectTransform alarm;
        CanvasGroup alarmGroup;
        Image alarmSign;
        TMP_Text alarmText, alarmArrow;
        AudioSource beeper;
        AudioClip beep;
        float nextBeep;
        Color tintColor;
        float tintAmount;
        Texture2D[] noiseFrames;
        int noiseFrame;
        RectTransform bigFrame;
        float warnUntil, flash, punch;
        SkillUser player;
        SkillType lastShown = SkillType.None;
        TMP_FontAsset font;
        const float HealthX = 18f, HealthY = 204f;
        Sprite ringSprite, discSprite;

        public static void Ensure()
        {
            if (instance != null) return;
            instance = new GameObject("Skill Bar").AddComponent<SkillBar>();
        }

        public static void Warn(string text)
        {
            if (instance == null || instance.warnText == null) return;
            instance.warnText.text = text;
            instance.warnUntil = Time.unscaledTime + 1.8f;
            Audio.GameSfx.Play(Audio.Sfx.ShiftMiss, 1.3f, 0.5f);
        }

        public static void Flash() { if (instance != null) instance.flash = 1f; }

        /// <summary>A quick wash of colour in from the screen edges (see <see cref="SkillFx.Tint"/>).</summary>
        public static void Tint(Color c, float strength)
        {
            if (instance == null) return;
            instance.tintColor = c;
            instance.tintAmount = Mathf.Max(instance.tintAmount, Mathf.Clamp01(strength));
        }

        void Awake() { instance = this; }
        void OnDestroy() { if (instance == this) instance = null; SkillUser.Picked -= OnPicked; }

        void Start()
        {
            // The race HUD's placeholder slots step aside.
            var old = GameObject.Find("Power-ups");
            if (old != null) old.SetActive(false);
            var sk = SpectacleKit.Instance;
            font = sk != null && sk.bannerFont != null ? sk.bannerFont : TMP_Settings.defaultFontAsset;
            ringSprite = MakeRing(128, 0.8f);
            discSprite = MakeRing(128, 0f);
            Build();
            SkillUser.Picked += OnPicked;
        }

        void OnPicked(SkillUser u, SkillType s) { if (u.IsPlayer) punch = 1f; }

        // ------------------------------------------------------------------ build

        void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            hudCanvas = canvas;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 35;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;

            // Static at the edges of the screen (the charge cue). Under everything else.
            noiseFrames = new Texture2D[4];
            for (int f = 0; f < noiseFrames.Length; f++) noiseFrames[f] = MakeNoise(256, 144, f);
            var nz = Rect("Charge Static", transform);
            Fill(nz);
            noise = nz.gameObject.AddComponent<RawImage>();
            noise.texture = noiseFrames[0];
            noise.raycastTarget = false;
            noise.color = new Color(1f, 1f, 1f, 0f);

            // The fire flash: a soft glow in from the edges, red for attacks, green for the helpful ones.
            var tn = Rect("Fire Tint", transform);
            Fill(tn);
            tint = tn.gameObject.AddComponent<RawImage>();
            tint.texture = MakeEdgeGlow(256, 144);
            tint.raycastTarget = false;
            tint.color = new Color(1f, 1f, 1f, 0f);

            var root = Rect("Skills", transform);
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0f);
            root.anchoredPosition = new Vector2(0f, 58f);
            root.sizeDelta = new Vector2(340f, 230f);

            // Three cards in slot order, always in the same place. The selected one rises like a card being played.
            for (int i = 0; i < cards.Length; i++)
            {
                var r = Rect("Card " + (i + 1), root);
                r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 0f);
                r.anchoredPosition = new Vector2(CardX + i * CardGap, CardY);
                r.sizeDelta = new Vector2(CardSize, CardSize);
                r.localEulerAngles = new Vector3(0f, 0f, 3f);
                cards[i] = MakeSlot(r, CardSize, 16);
            }
            big = cards[0];

            // The selected card's extras (charge ring, shield time, ammo, jammed) ride on top of whichever card is up.
            bigFrame = Rect("Selected", root);
            bigFrame.anchorMin = bigFrame.anchorMax = bigFrame.pivot = new Vector2(0f, 0f);
            bigFrame.anchoredPosition = new Vector2(CardX, CardY + CardRaise);
            bigFrame.sizeDelta = new Vector2(CardSize, CardSize);
            bigFrame.localEulerAngles = new Vector3(0f, 0f, 3f);

            // The charge ring sits round the big slot.
            var ring = Rect("Charge", bigFrame);
            ring.anchorMin = ring.anchorMax = ring.pivot = new Vector2(0.5f, 0.5f);
            ring.sizeDelta = new Vector2(142f, 142f);
            chargeRing = ring.gameObject.AddComponent<Image>();
            chargeRing.sprite = ringSprite;
            chargeRing.type = Image.Type.Filled;
            chargeRing.fillMethod = Image.FillMethod.Radial360;
            chargeRing.fillOrigin = (int)Image.Origin360.Top;
            chargeRing.fillAmount = 0f;
            chargeRing.raycastTarget = false;
            ring.SetAsFirstSibling();

            var sb = Rect("Shield Time", bigFrame);
            sb.anchorMin = new Vector2(0f, 1f); sb.anchorMax = new Vector2(1f, 1f); sb.pivot = new Vector2(0f, 0f);
            sb.anchoredPosition = new Vector2(0f, 6f); sb.sizeDelta = new Vector2(0f, 6f);
            shieldBar = sb.gameObject.AddComponent<Image>();
            shieldBar.color = Skills.Cyan; shieldBar.raycastTarget = false;
            shieldBar.type = Image.Type.Filled; shieldBar.fillMethod = Image.FillMethod.Horizontal;
            shieldBar.sprite = discSprite;

            jamText = Text(bigFrame, "Jammed", "JAMMED", 30, Skills.Magenta, TextAlignmentOptions.Center);
            Fill(jamText.rectTransform);
            jamText.enabled = false;

            // Shots left (a Bolt pickup is three), in the big slot's corner.
            ammoText = Text(bigFrame, "Uses", "", 30, Skills.Paper, TextAlignmentOptions.BottomRight);
            ammoText.rectTransform.anchorMin = ammoText.rectTransform.anchorMax = ammoText.rectTransform.pivot = new Vector2(1f, 0f);
            ammoText.rectTransform.anchoredPosition = new Vector2(-6f, 2f);
            ammoText.rectTransform.sizeDelta = new Vector2(80f, 40f);
            ammoText.outlineWidth = 0.25f; ammoText.outlineColor = Skills.Ink;

            nameText = Text(root, "Name", "", 26, Skills.Paper, TextAlignmentOptions.BottomLeft);
            Place(nameText.rectTransform, new Vector2(CardX, 168f), new Vector2(320f, 30f));
            keysText = Text(root, "Keys", "", 15, new Color(1f, 1f, 1f, 0.75f), TextAlignmentOptions.TopLeft);
            Place(keysText.rectTransform, new Vector2(CardX, 8f), new Vector2(320f, 24f));
            hintText = Text(root, "Hint", "", 13, new Color(1f, 1f, 1f, 0.5f), TextAlignmentOptions.Center);
            Place(hintText.rectTransform, new Vector2(0f, -14f), new Vector2(340f, 18f));

            // Health: a slanted ink strip over the skill cards, cyan when healthy, magenta then red as hits land.
            dmgRoot = Rect("Health", root);
            dmgRoot.anchorMin = dmgRoot.anchorMax = dmgRoot.pivot = Vector2.zero;
            dmgRoot.anchoredPosition = new Vector2(HealthX, HealthY); dmgRoot.sizeDelta = new Vector2(300f, 16f);
            dmgRoot.localEulerAngles = new Vector3(0f, 0f, 3f);
            var dl = Rect("Lip", dmgRoot); Fill(dl); dl.offsetMin = new Vector2(5f, -5f); dl.offsetMax = new Vector2(5f, -5f);
            dl.gameObject.AddComponent<Image>().color = Skills.Magenta;
            var di = Rect("Ink", dmgRoot); Fill(di); di.gameObject.AddComponent<Image>().color = Skills.Ink;
            var df = Rect("Fill", dmgRoot); Fill(df); df.offsetMin = new Vector2(3f, 3f); df.offsetMax = new Vector2(-3f, -3f);
            dmgFill = df.gameObject.AddComponent<Image>();
            dmgFill.sprite = discSprite; dmgFill.type = Image.Type.Filled; dmgFill.fillMethod = Image.FillMethod.Horizontal; dmgFill.fillAmount = 0f;
            dmgText = Text(dmgRoot, "Label", "HEALTH", 17, Skills.Paper, TextAlignmentOptions.BottomLeft);
            Place(dmgText.rectTransform, new Vector2(0f, 18f), new Vector2(300f, 18f));
            foreach (var g in dmgRoot.GetComponentsInChildren<Graphic>()) g.raycastTarget = false;
            // No damage bar on screen for now (damage still counts under the hood, and a full load wrecks the car).
            dmgRoot.gameObject.SetActive(true);

            // The Shunt alarm: a slanted hazard plate with a warning sign, centre screen just above the car.
            alarm = Rect("Shunt Alarm", transform);
            alarm.anchorMin = alarm.anchorMax = alarm.pivot = new Vector2(0.5f, 0.5f);
            alarm.anchoredPosition = new Vector2(0f, 150f);
            alarm.sizeDelta = new Vector2(420f, 92f);
            alarm.localEulerAngles = new Vector3(0f, 0f, 2f);
            alarmGroup = alarm.gameObject.AddComponent<CanvasGroup>();
            alarmGroup.alpha = 0f;
            var al = Rect("Lip", alarm); Fill(al); al.offsetMin = new Vector2(8, -7); al.offsetMax = new Vector2(8, -7);
            al.gameObject.AddComponent<Image>().color = new Color(1f, 0.12f, 0.15f);
            var ai = Rect("Ink", alarm); Fill(ai); ai.gameObject.AddComponent<Image>().color = Skills.Ink;
            var sg = Rect("Sign", alarm);
            sg.anchorMin = sg.anchorMax = sg.pivot = new Vector2(0f, 0.5f);
            sg.anchoredPosition = new Vector2(14f, 0f); sg.sizeDelta = new Vector2(72f, 72f);
            alarmSign = sg.gameObject.AddComponent<Image>();
            alarmSign.sprite = MakeWarnSign(128);
            alarmSign.color = new Color(1f, 0.12f, 0.15f);
            alarmText = Text(alarm, "Text", "SHUNT LOCKED ON", 30, Skills.Paper, TextAlignmentOptions.Left);
            Place(alarmText.rectTransform, new Vector2(100f, 30f), new Vector2(300f, 40f));
            alarmArrow = Text(alarm, "From", "", 18, new Color(1f, 1f, 1f, 0.8f), TextAlignmentOptions.Left);
            Place(alarmArrow.rectTransform, new Vector2(100f, 8f), new Vector2(300f, 26f));
            foreach (var g in alarm.GetComponentsInChildren<Graphic>()) g.raycastTarget = false;
            beeper = gameObject.AddComponent<AudioSource>();
            beeper.playOnAwake = false; beeper.spatialBlend = 0f; beeper.volume = 0.5f;
            beeper.outputAudioMixerGroup = AudioBoot.Group("SFX");
            beep = MakeBeep();

            // Warning strip, high in the middle under the mirror.
            var w = Rect("Warning", transform);
            w.anchorMin = w.anchorMax = w.pivot = new Vector2(0.5f, 1f);
            w.anchoredPosition = new Vector2(0f, -190f);
            w.sizeDelta = new Vector2(640f, 58f);
            w.localEulerAngles = new Vector3(0f, 0f, -1.5f);
            warnGroup = w.gameObject.AddComponent<CanvasGroup>();
            warnGroup.alpha = 0f;
            var wl = Rect("Lip", w); Fill(wl); wl.offsetMin = new Vector2(8, -6); wl.offsetMax = new Vector2(8, -6);
            wl.gameObject.AddComponent<Image>().color = Skills.Magenta;
            var wi = Rect("Ink", w); Fill(wi); wi.gameObject.AddComponent<Image>().color = Skills.Ink;
            warnText = Text(w, "Text", "", 30, Skills.Paper, TextAlignmentOptions.Center);
            Fill(warnText.rectTransform);
        }

        Slot MakeSlot(RectTransform r, float size, int emptySize)
        {
            var s = new Slot { root = r };
            var sh = Rect("Shadow", r); Fill(sh); sh.anchoredPosition = new Vector2(7f, -7f);
            s.shadow = sh.gameObject.AddComponent<Image>();
            var rim = Rect("Rim", r); Fill(rim); rim.offsetMin = new Vector2(-4f, -4f); rim.offsetMax = new Vector2(4f, 4f);
            s.rim = rim.gameObject.AddComponent<Image>();
            var plate = Rect("Plate", r); Fill(plate);
            s.plate = plate.gameObject.AddComponent<Image>();
            s.plate.color = Skills.Ink;
            var ic = Rect("Icon", r); Fill(ic); ic.offsetMin = new Vector2(4f, 4f); ic.offsetMax = new Vector2(-4f, -4f);
            s.icon = ic.gameObject.AddComponent<RawImage>();
            var sw = Rect("Sweep", r); Fill(sw);
            s.sweep = sw.gameObject.AddComponent<Image>();
            s.sweep.sprite = discSprite;
            s.sweep.type = Image.Type.Filled; s.sweep.fillMethod = Image.FillMethod.Radial360; s.sweep.fillOrigin = (int)Image.Origin360.Top;
            s.sweep.fillClockwise = false;
            s.sweep.color = new Color(0f, 0f, 0f, 0.65f);
            s.sweep.fillAmount = 0f;
            s.empty = Text(r, "Empty", "EMPTY", emptySize, new Color(1f, 1f, 1f, 0.3f), TextAlignmentOptions.Center);
            Fill(s.empty.rectTransform);
            foreach (var g in r.GetComponentsInChildren<Graphic>()) g.raycastTarget = false;
            return s;
        }

        // ------------------------------------------------------------------ update

        void Update()
        {
            if (hudCanvas != null) hudCanvas.enabled = GameSettings.RaceHudVisible;
            if (player == null)
                foreach (var u in SkillUser.All) if (u.IsPlayer) { player = u; break; }
            float dt = Time.unscaledDeltaTime;
            flash = Mathf.MoveTowards(flash, 0f, dt * 3f);
            punch = Mathf.MoveTowards(punch, 0f, dt * 4f);

            // Warning strip blinks in, holds, fades.
            float wl = warnUntil - Time.unscaledTime;
            warnGroup.alpha = wl > 0f ? Mathf.Clamp01(wl * 3f) * (wl > 1.4f ? (Mathf.Repeat(Time.unscaledTime * 8f, 1f) < 0.5f ? 1f : 0.55f) : 1f) : 0f;

            // The static: random offsets each frame so it crawls.
            float nz = PlayerSkills.Noise + flash * 0.35f;
            noise.color = new Color(1f, 1f, 1f, nz);
            if (nz > 0.001f && (Time.frameCount & 1) == 0) noise.texture = noiseFrames[noiseFrame = (noiseFrame + 1 + Random.Range(0, 2)) % noiseFrames.Length];

            tintAmount = Mathf.MoveTowards(tintAmount, 0f, dt * 2.2f);
            tint.color = new Color(tintColor.r, tintColor.g, tintColor.b, tintAmount * 0.85f);

            var race = RaceManager.Current;
            bool racing = race != null && race.CurrentState != RaceManager.State.Finished;
            bool document = RaceHudDocument.Active;
            bigFrame.parent.gameObject.SetActive(racing && player != null && !document);
            if (player == null || !racing) return;

            UpdateAlarm(dt);
            if (document) return;

            float ease = 1f - Mathf.Exp(-14f * dt);
            for (int i = 0; i < cards.Length; i++)
            {
                bool sel = i == player.Selected;
                Show(cards[i], player.slots[i], sel);
                var r = cards[i].root;
                r.anchoredPosition = Vector2.Lerp(r.anchoredPosition, new Vector2(CardX + i * CardGap, CardY + (sel ? CardRaise : 0f)), ease);
                r.localScale = Vector3.Lerp(r.localScale, Vector3.one * (sel ? 1.1f : 0.9f), ease);
            }
            big = cards[player.Selected];
            bigFrame.anchoredPosition = big.root.anchoredPosition;

            var cur = player.Current;
            big.sweep.fillAmount = player.Jammed ? 1f : player.CooldownLeft01;
            jamText.enabled = player.Jammed;
            ammoText.text = cur != SkillType.None && Skills.Uses(cur) > 1 ? "x" + player.CurrentAmmo : "";
            chargeRing.fillAmount = player.Charging ? player.Charge01 : 0f;
            chargeRing.color = player.Charge01 >= 1f ? Color.Lerp(Skills.Paper, Skills.KindColor(cur), Mathf.Repeat(Time.time * 6f, 1f) < 0.5f ? 0f : 1f) : Skills.KindColor(cur);
            // Health: the fill catches up, flashes white on a hit, the strip shakes. WRECKED when it empties.
            dmgShown = Mathf.MoveTowards(dmgShown, player.Damage01, Time.unscaledDeltaTime * 1.5f);
            float health = 1f - dmgShown;
            dmgFill.fillAmount = health;
            float hurt = Mathf.Clamp01(1f - (Time.time - player.LastHurtAt) / 0.35f);
            Color dc = health > 0.5f ? Color.Lerp(Skills.Magenta, Skills.Cyan, (health - 0.5f) * 2f) : Color.Lerp(new Color(1f, 0.12f, 0.15f), Skills.Magenta, health * 2f);
            dmgFill.color = Color.Lerp(dc, Color.white, hurt);
            dmgRoot.anchoredPosition = new Vector2(HealthX + Mathf.Sin(Time.time * 70f) * 4f * hurt, HealthY);
            bool wrecked = Time.time - player.WreckedAt < 1.6f;
            dmgText.text = wrecked ? "WRECKED" : player.Untouchable ? "HEALTH  //  REPAIRED" : "HEALTH  " + Mathf.RoundToInt(SkillUser.MaxDamage - player.Damage);
            dmgText.color = wrecked ? new Color(1f, 0.2f, 0.2f) : Skills.Paper;
            shieldBar.enabled = player.Shielded;
            shieldBar.fillAmount = player.ShieldLeft01;

            float s = 1f + punch * 0.18f + flash * 0.1f + (player.Charging ? Mathf.Sin(Time.time * 40f) * 0.012f * player.Charge01 : 0f);
            bigFrame.localScale = big.root.localScale * s;

            if (cur != lastShown)
            {
                lastShown = cur;
                nameText.text = cur == SkillType.None ? "" : Skills.Name(cur);
                nameText.color = Skills.KindColor(cur);
                string f = SkillControls.Label(SkillControls.FireForward), b = SkillControls.Label(SkillControls.FireBack);
                keysText.text = cur == SkillType.None ? "" : Skills.IsAimed(cur) ? f + " ▲ FRONT   " + b + " ▼ BACK" : f + " / " + b + "  USE";
                hintText.text = cur == SkillType.None ? "DRIVE THROUGH A FAN DROP" : "HOLD TO CHARGE  //  WHEEL TO SWITCH";
            }
        }

        /// <summary>
        /// A Shunt locked on to you: the plate flashes red, says where it's coming from and how close, and beeps.
        /// Both speed up as it closes in.
        /// </summary>
        void UpdateAlarm(float dt)
        {
            var shot = Projectile.IncomingShunt(player);
            if (shot == null || player.Vehicle == null)
            {
                alarmGroup.alpha = Mathf.MoveTowards(alarmGroup.alpha, 0f, dt * 6f);
                return;
            }
            var t = player.Vehicle.Transform;
            Vector3 to = shot.transform.position - t.position;
            float dist = to.magnitude;
            float close = Mathf.Clamp01(1f - dist / 120f);
            float rate = Mathf.Lerp(2.5f, 12f, close);
            bool on = Mathf.Repeat(Time.unscaledTime * rate, 1f) < 0.55f;
            alarmGroup.alpha = RaceHudDocument.Active ? 0f : on ? 1f : 0.45f; // the race HUD shows its own shaking radio warning
            alarmSign.color = on ? new Color(1f, 0.12f, 0.15f) : Skills.Paper;
            alarm.localScale = Vector3.one * (1f + (on ? 0.04f : 0f) + close * 0.08f);
            bool behind = Vector3.Dot(to, t.forward) < 0f;
            alarmArrow.text = (behind ? "▼ FROM BEHIND" : "▲ FROM AHEAD") + "   " + Mathf.RoundToInt(dist) + " M";
            if (Time.unscaledTime >= nextBeep && beep != null)
            {
                beeper.pitch = Mathf.Lerp(1f, 1.35f, close);
                beeper.PlayOneShot(beep);
                nextBeep = Time.unscaledTime + 1f / rate * 1.6f;
            }
        }

        /// <summary>A short two-tone alarm blip.</summary>
        static AudioClip MakeBeep()
        {
            const int rate = 44100;
            int n = (int)(rate * 0.09f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float f = i < n / 2 ? 1320f : 1760f;
                float env = Mathf.Clamp01(i / 200f) * Mathf.Clamp01((n - i) / 600f);
                d[i] = (Mathf.Sign(Mathf.Sin(2f * Mathf.PI * f * t)) * 0.25f + Mathf.Sin(2f * Mathf.PI * f * t) * 0.35f) * env;
            }
            var clip = AudioClip.Create("Shunt Beep", n, 1, rate, false);
            clip.SetData(d, 0);
            return clip;
        }

        /// <summary>A warning triangle with an exclamation mark cut out of it.</summary>
        static Sprite MakeWarnSign(int n)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            Vector2 a = new Vector2(0.5f, 0.95f), b = new Vector2(0.04f, 0.1f), c = new Vector2(0.96f, 0.1f);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    Vector2 p = new Vector2((x + 0.5f) / n, (y + 0.5f) / n);
                    bool inside = Side(p, a, b) >= 0f && Side(p, b, c) >= 0f && Side(p, c, a) >= 0f;
                    bool bar = Mathf.Abs(p.x - 0.5f) < 0.055f && p.y > 0.38f && p.y < 0.76f;
                    bool dot = (p - new Vector2(0.5f, 0.24f)).magnitude < 0.065f;
                    byte al = (byte)(inside && !bar && !dot ? 255 : 0);
                    px[y * n + x] = new Color32(255, 255, 255, al);
                }
            tex.SetPixels32(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }

        static float Side(Vector2 p, Vector2 a, Vector2 b) { return (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x); }

        void Show(Slot s, SkillType t, bool selected)
        {
            var kit = SkillKit.Instance;
            bool has = t != SkillType.None;
            Color k = Skills.KindColor(t);
            s.rim.color = has ? k : new Color(1f, 1f, 1f, selected ? 0.35f : 0.18f);
            s.shadow.color = has ? new Color(k.r, k.g, k.b, 0.55f) : new Color(0f, 0f, 0f, 0.35f);
            var tex = has && kit != null && kit.icons != null && (int)t < kit.icons.Length ? kit.icons[(int)t] : null;
            s.icon.texture = tex;
            s.icon.enabled = tex != null;
            s.icon.color = selected ? Color.white : new Color(1f, 1f, 1f, 0.8f);
            s.empty.enabled = !has;
            if (has && tex == null) { s.empty.enabled = true; s.empty.text = Skills.Name(t); s.empty.color = k; }
            else { s.empty.text = "EMPTY"; s.empty.color = new Color(1f, 1f, 1f, 0.3f); }
            if (!selected) s.sweep.fillAmount = 0f;
        }

        // ------------------------------------------------------------------ helpers

        TMP_Text Text(Transform parent, string name, string text, float size, Color col, TextAlignmentOptions align)
        {
            var r = Rect(name, parent);
            var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.text = text; t.fontSize = size; t.color = col; t.alignment = align;
            t.textWrappingMode = TextWrappingModes.NoWrap; t.raycastTarget = false;
            t.characterSpacing = 2f;
            return t;
        }

        static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }
        static void Fill(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero; }
        static void Place(RectTransform r, Vector2 pos, Vector2 size)
        {
            r.anchorMin = r.anchorMax = r.pivot = Vector2.zero;
            r.anchoredPosition = pos; r.sizeDelta = size;
        }

        /// <summary>A white ring (or a disc when inner is 0) for the charge and cooldown fills.</summary>
        static Sprite MakeRing(int n, float inner)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = inner > 0f ? Mathf.Clamp01((1f - d) * n * 0.5f) * Mathf.Clamp01((d - inner) * n * 0.5f) : (d <= 1.5f ? 1f : 0f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }

        /// <summary>Clear in the middle, a soft glow at the edges (white, coloured by the image tint).</summary>
        static Texture2D MakeEdgeGlow(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w * 2f - 1f, v = (y + 0.5f) / h * 2f - 1f;
                    float d = Mathf.Pow(Mathf.Pow(Mathf.Abs(u), 3f) + Mathf.Pow(Mathf.Abs(v), 3f), 1f / 3f);
                    float a = Mathf.Clamp01((d - 0.55f) / 0.45f);
                    a = a * a;
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px); tex.Apply();
            return tex;
        }

        /// <summary>Speckled static, strong at the screen edges and clear in the middle (so the road stays readable).</summary>
        static Texture2D MakeNoise(int w, int h, int seed)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
            var px = new Color32[w * h];
            var rnd = new System.Random(13 + seed * 31);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w * 2f - 1f, v = (y + 0.5f) / h * 2f - 1f;
                    // 0 in the middle, 1 at the rim: a soft rounded-rectangle vignette.
                    float edge = Mathf.Clamp01((Mathf.Pow(Mathf.Pow(Mathf.Abs(u), 4f) + Mathf.Pow(Mathf.Abs(v), 4f), 0.25f) - 0.72f) / 0.28f);
                    int n = rnd.Next(256);
                    float a = n > 170 ? n / 255f : 0f;
                    byte c = (byte)(n > 235 ? 255 : 210);
                    // A few scan-line tears.
                    if (rnd.Next(400) == 0) a = 1f;
                    px[y * w + x] = new Color32(c, (byte)(n > 245 ? 90 : c), c, (byte)(a * edge * 255f));
                }
            tex.SetPixels32(px); tex.Apply();
            return tex;
        }
    }
}
