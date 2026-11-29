using ShiftRush.Core;
using UnityEngine;

namespace ShiftRush.Race.Skills
{
    /// <summary>
    /// The player's skill buttons. Tap fire for the straight shot, hold it to charge: a hum rises and static creeps
    /// in from the screen edges, then snaps clean with a click when the buffed shot is ready. Let go to fire
    /// (let go early and it's the straight one). Wheel picks the skill, middle click drops it.
    /// </summary>
    [RequireComponent(typeof(SkillUser))]
    public class PlayerSkills : MonoBehaviour
    {
        const float HoldToCharge = 0.18f;

        SkillUser user;
        RaceManager race;
        bool pressed, fullCued, spent;
        int dir;
        float pressAt;
        AudioSource hum;
        bool pickedHold;

        /// <summary>0..1: how loud the charge cue is right now (the HUD's static follows it).</summary>
        public static float Noise { get; private set; }
        public static bool FullCharge { get; private set; }

        void Awake() { user = GetComponent<SkillUser>(); }

        void Start()
        {
            race = RaceManager.Current;
            var go = new GameObject("Charge Hum");
            go.transform.SetParent(transform, false);
            hum = go.AddComponent<AudioSource>();
            // The sound picked for holding fire (VFX picker, "hold.sound"), or the built-in hum.
            var kit = SkillKit.Instance;
            var picked = kit != null ? kit.Sound("hold.sound") : null;
            hum.clip = picked != null ? picked : HumClip();
            pickedHold = picked != null;
            hum.loop = true; hum.playOnAwake = false; hum.spatialBlend = 0f; hum.volume = 0f;
            hum.outputAudioMixerGroup = AudioBoot.Group("SFX");
        }

        void OnDisable() { Noise = 0f; FullCharge = false; }

        void Update()
        {
            float dt = Time.deltaTime;
            bool live = race != null && race.CurrentState == RaceManager.State.Racing && Time.timeScale > 0f
                        && user.Racer != null && !user.Racer.finished && !user.Racer.suspended;
            if (!live)
            {
                if (user.Charging) user.EndCharge();
                pressed = false;
                Cue(dt);
                return;
            }

            int c = SkillControls.CyclePressed;
            if (c != 0) { user.Cycle(c); UI.MenuSounds.Tick(); }
            if (SkillControls.DropPressed && user.Current != SkillType.None) { user.DropSelected(); SkillBar.Warn("SKILL DROPPED"); }

            int held = SkillControls.FireHeld;
            if (held != 0)
            {
                if (!pressed) { pressed = true; spent = false; dir = held; pressAt = Time.time; fullCued = false; }
                if (spent) { Cue(dt); return; } // already went off at full charge: wait for the button to come up
                if (!user.Charging && Time.time - pressAt > HoldToCharge && user.Ready && user.Current != SkillType.None) user.BeginCharge();
                user.TickCharge(dt);
                // You can only hold until the bar is full: then it goes off, buffed, without waiting for you to let go.
                if (user.Charging && user.Charge01 >= 1f)
                {
                    fullCued = true;
                    spent = true;
                    Audio.GameSfx.Play(Audio.Sfx.RingPass, 1.7f, 0.9f);
                    SkillBar.Flash();
                    if (user.Fire(dir, true)) Audio.GameSfx.Play(Audio.Sfx.Overtake, 0.8f, 1f);
                }
            }
            else if (pressed)
            {
                pressed = false;
                if (spent) { spent = false; user.EndCharge(); }
                else if (user.Current == SkillType.None) { user.EndCharge(); }
                else if (user.Jammed) { user.EndCharge(); SkillBar.Warn("JAMMED"); }
                else
                {
                    bool buffed = user.Charging && user.Charge01 >= 1f;
                    var s = user.Current;
                    if (user.Fire(dir, buffed)) Audio.GameSfx.Play(Audio.Sfx.Overtake, buffed ? 0.8f : 1.1f, 1f);

                }
            }
            Cue(dt);
        }

        void Cue(float dt)
        {
            float want = 0f; // no screen static while charging: the charge is a sound only
            Noise = Mathf.MoveTowards(Noise, want, dt * (want > Noise ? 3f : 5f));
            FullCharge = user.Charging && user.Charge01 >= 1f;
            if (hum == null) return;
            if (user.Charging)
            {
                // The camera trembles as the charge builds, and a little harder once it's ready.
                CameraFX.SpeedFeel.Jolt(FullCharge ? 0.5f + Mathf.Repeat(Time.time * 5f, 1f) * 0.15f : 0.2f + user.Charge01 * 0.3f);
                if (!hum.isPlaying) hum.Play();
                hum.pitch = pickedHold ? (FullCharge ? 1.15f : Mathf.Lerp(0.9f, 1.1f, user.Charge01)) : (FullCharge ? 1.6f : Mathf.Lerp(0.55f, 1.45f, user.Charge01));
                hum.volume = Mathf.MoveTowards(hum.volume, FullCharge ? 0.12f : 0.32f, dt * 3f);
            }
            else
            {
                hum.volume = Mathf.MoveTowards(hum.volume, 0f, dt * 4f);
                if (hum.volume <= 0f && hum.isPlaying) hum.Stop();
            }
        }

        /// <summary>A one-second loop: a low buzz with a grain of static in it, pitched up as the charge builds.</summary>
        static AudioClip HumClip()
        {
            const int rate = 44100;
            var d = new float[rate];
            var rnd = new System.Random(7);
            float lp = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)rate;
                float saw = 2f * Mathf.Repeat(110f * t, 1f) - 1f;
                float sub = Mathf.Sin(2f * Mathf.PI * 55f * t);
                float noise = (float)(rnd.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.08f;
                float wob = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 6f * t);
                d[i] = (saw * 0.25f + sub * 0.35f + lp * 0.5f) * wob * 0.6f;
            }
            var clip = AudioClip.Create("Charge Hum", d.Length, 1, rate, false);
            clip.SetData(d, 0);
            return clip;
        }
    }
}
