using System.Collections;
using System.Collections.Generic;
using ShiftRush.Core;
using ShiftRush.Vehicles;
using UnityEngine;

namespace ShiftRush.Race.Skills
{
    /// <summary>
    /// One racer's skills and damage: three skill slots, the selected one, what's currently up (shield, untouchable,
    /// charge) and the damage bar (0..100). The player drives it from the buttons (<see cref="PlayerSkills"/>),
    /// rivals from simple rules (<see cref="RivalSkills"/>). Firing is the same for both.
    /// </summary>
    public class SkillUser : MonoBehaviour
    {
        public static readonly List<SkillUser> All = new List<SkillUser>();

        /// <summary>Someone fired: who, what, which way (+1/-1), buffed.</summary>
        public static event System.Action<SkillUser, SkillType, int, bool> Fired;
        /// <summary>Someone picked a skill up.</summary>
        public static event System.Action<SkillUser, SkillType> Picked;
        /// <summary>A car's damage bar filled: who, and who did it.</summary>
        public static event System.Action<SkillUser, SkillUser> Wrecked;

        public const float MaxDamage = 100f;

        public RaceManager.Racer Racer { get; private set; }
        public IVehicle Vehicle { get; private set; }
        public Rigidbody Body { get { return Vehicle != null ? Vehicle.Body : null; } }
        public bool IsPlayer { get { return Racer != null && Racer.isPlayer; } }

        public readonly SkillType[] slots = { SkillType.None, SkillType.None, SkillType.None };
        /// <summary>Uses left in each slot: a Bolt pickup is three shots, one per click; everything else is one.</summary>
        public readonly int[] ammo = { 0, 0, 0 };
        public int CurrentAmmo { get { return ammo[Selected]; } }
        public int Selected { get; private set; }
        public SkillType Current { get { return slots[Selected]; } }
        public bool HasAny { get { foreach (var s in slots) if (s != SkillType.None) return true; return false; } }
        public bool Full { get { foreach (var s in slots) if (s == SkillType.None) return false; return true; } }

        public bool Shielded { get { return Time.time < shieldUntil; } }
        public bool ShieldReflects { get; private set; }
        public float ShieldLeft01 { get { return shieldFor > 0f ? Mathf.Clamp01((shieldUntil - Time.time) / shieldFor) : 0f; } }
        public bool Untouchable { get { return Time.time < untouchableUntil; } }
        public bool Jammed { get { return false; } }
        public float CooldownLeft01 { get { return Mathf.Clamp01((readyAt - Time.time) / Cooldown); } }
        public bool Ready { get { return Time.time >= readyAt; } }

        public float Damage { get; private set; }
        public float Damage01 { get { return Damage / MaxDamage; } }
        /// <summary>When this car last took damage (Time.time), for rival health bars.</summary>
        public float LastDamagedAt { get; private set; } = -100f;

        GripMoves moves;
        /// <summary>The car's moves (rolls), if it has them (the player's car does).</summary>
        public GripMoves Moves { get { if (moves == null && Vehicle != null) moves = Vehicle.Transform.GetComponent<GripMoves>(); return moves; } }
        /// <summary>True while a roll's dodge window is open: attacks pass this car by.</summary>
        public bool Dodging { get { var m = Moves; return m != null && m.Dodging; } }

        /// <summary>An attack missed because this car rolled out of it. A perfect dodge slows time for a beat.</summary>
        public void Evaded()
        {
            var m = Moves; if (m == null) return;
            bool perfect = m.Evade();
            if (!IsPlayer) return;
            SkillBar.Warn(perfect ? "PERFECT DODGE" : "DODGED");
            RaceHudDocument.Dodged(perfect);
            SkillFx.Tint(false, perfect ? 0.6f : 0.35f);
            if (perfect && !dodgeSlowMo) StartCoroutine(DodgeSlowMo());
        }

        bool dodgeSlowMo;
        const float DodgeSlowMoScale = 0.4f;
        IEnumerator DodgeSlowMo()
        {
            dodgeSlowMo = true;
            if (Time.timeScale > DodgeSlowMoScale) Time.timeScale = DodgeSlowMoScale;
            yield return new WaitForSecondsRealtime(0.35f);
            if (Mathf.Approximately(Time.timeScale, DodgeSlowMoScale)) Time.timeScale = 1f;
            dodgeSlowMo = false;
        }

        /// <summary>
        /// Rival health bar visibility, 0..1, for the HUD (drawn by the UI): shows while the rival is close to the viewer
        /// or was just hurt, then fades. Name plates can always show.
        /// </summary>
        public static float BarAlpha(SkillUser rival, SkillUser viewer, float nearMetres = 40f, float holdSeconds = 3f, float fadeSeconds = 1f)
        {
            if (rival == null || rival.Vehicle == null) return 0f;
            float near = 0f;
            if (viewer != null && viewer.Vehicle != null)
            {
                float d = Vector3.Distance(rival.Vehicle.Transform.position, viewer.Vehicle.Transform.position);
                near = Mathf.Clamp01((nearMetres - d) / (nearMetres * 0.25f));
            }
            float since = Time.time - rival.LastDamagedAt;
            float hurt = since < holdSeconds ? 1f : Mathf.Clamp01(1f - (since - holdSeconds) / fadeSeconds);
            return Mathf.Max(near, hurt);
        }
        /// <summary>Time of the last hit that did damage (the HUD flashes).</summary>
        public float LastHurtAt { get; private set; } = -10f;
        public float WreckedAt { get; private set; } = -10f;

        /// <summary>The charge on the held button, 0..1 (1 = buffed is ready).</summary>
        public float Charge01 { get; private set; }
        public bool Charging { get; private set; }

        const float Cooldown = 0.6f, BoltCooldown = 0.25f;
        /// <summary>Effects that sit on a car are sized down from the picker's preview: the chase camera is only a few metres behind.</summary>
        const float OnCar = 0.4f;
        float shieldUntil, shieldFor, readyAt, untouchableUntil;
        GameObject bubble;
        RaceManager race;

        public static SkillUser Of(IVehicle v)
        {
            foreach (var u in All) if (u.Vehicle == v) return u;
            return null;
        }

        public static SkillUser Of(Rigidbody rb)
        {
            if (rb == null) return null;
            foreach (var u in All) if (u.Body == rb) return u;
            return null;
        }

        public void Init(RaceManager race, RaceManager.Racer racer)
        {
            this.race = race;
            Racer = racer;
            Vehicle = racer.vehicle;
        }

        /// <summary>Carries the inventory and cooldown over to a new car (Relay hand-over), with a short grace. The new car starts undamaged.</summary>
        public void TakeOver(SkillUser from, float graceSeconds)
        {
            if (from == null) return;
            for (int i = 0; i < slots.Length; i++) { slots[i] = from.slots[i]; ammo[i] = from.ammo[i]; }
            Selected = from.Selected;
            readyAt = from.readyAt;
            untouchableUntil = Mathf.Max(from.untouchableUntil, Time.time + graceSeconds);
        }

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); EndCharge(); }

        // ------------------------------------------------------------------ inventory

        /// <summary>Puts a skill in the first empty slot. False when all three are full.</summary>
        public bool Give(SkillType s)
        {
            // Nitro isn't kept: it goes straight into the tank.
            if (s == SkillType.Nitro)
            {
                if (Vehicle is INitroTank tank && tank.Nitro01 >= 0f) tank.AddNitro(0.5f);
                if (IsPlayer) { Audio.GameSfx.Play(Audio.Sfx.NitroGain, 1f, 1f); SkillFx.Tint(false); }
                Picked?.Invoke(this, s);
                return true;
            }
            for (int i = 0; i < slots.Length; i++)
            {
                int k = (Selected + i) % slots.Length;
                if (slots[k] != SkillType.None) continue;
                slots[k] = s;
                ammo[k] = Skills.Uses(s);
                if (slots[Selected] == SkillType.None) Selected = k;
                Picked?.Invoke(this, s);
                return true;
            }
            return false;
        }

        /// <summary>Moves the selection to the next (or previous) held skill.</summary>
        public void Cycle(int dir)
        {
            if (Charging) return;
            for (int i = 1; i <= slots.Length; i++)
            {
                int k = ((Selected + dir * i) % slots.Length + slots.Length) % slots.Length;
                if (slots[k] != SkillType.None) { Selected = k; return; }
            }
        }

        /// <summary>Throws the selected skill out on the road behind, where anyone can grab it.</summary>
        public void DropSelected()
        {
            var s = Current;
            if (s == SkillType.None || Charging) return;
            slots[Selected] = SkillType.None; ammo[Selected] = 0;
            var t = Vehicle.Transform;
            FanDrops.DropLoose(s, t.position - Flat(t.forward) * 6f);
            Cycle(1);
        }

        public void ClearAll() { for (int i = 0; i < slots.Length; i++) { slots[i] = SkillType.None; ammo[i] = 0; } EndCharge(); }

        // ------------------------------------------------------------------ damage

        /// <summary>
        /// Hidden damage (there's no bar on screen for now). Full: wrecked. A big blast throws the car up and over, the
        /// world slows for a beat (on your own car), then the car is put back on the road, fixed, with a moment
        /// before the next hit can land. Never stops the race for anyone.
        /// </summary>
        public void AddDamage(float amount, SkillUser by)
        {
            if (amount <= 0f || Untouchable || wrecking) return;
            // The car's armour (CarCombat): heavy cars soak hits, light speed cars break easier.
            if (Vehicle != null) amount *= CarCombat.Armour(Vehicle.Transform);
            Damage = Mathf.Min(MaxDamage, Damage + amount);
            LastDamagedAt = Time.time;
            LastHurtAt = Time.time;
            if (Damage < MaxDamage) return;
            StartCoroutine(Wreck(by));
        }

        bool wrecking;
        const float WreckSlowMo = 0.3f;

        IEnumerator Wreck(SkillUser by)
        {
            wrecking = true;
            WreckedAt = Time.time;
            untouchableUntil = Time.time + 5f;
            var t = Vehicle.Transform;
            var body = Body;
            Vector3 at = t.position + Vector3.up;
            // The blast: the mine's explosion, twice the size, with the Barge ring rolling out under it.
            SkillFx.SlotBurst("mine.blast", at, Quaternion.identity, 4f, 2.2f, true);
            SkillFx.SlotBurst("barge.wave", t.position + Vector3.up * 0.1f, t.rotation, 3f, 1.2f, false);
            if (body != null)
            {
                Vector3 v = body.linearVelocity;
                // A big shove, no flip (owner's call): speed cut hard and the car thrown sideways on its wheels.
                body.linearVelocity = new Vector3(v.x * 0.35f, v.y, v.z * 0.35f);
                KnockTumble.Hit(body, Flat(t.right), 1.1f, by != null && by.Vehicle != null ? by.Vehicle.Transform.gameObject : null, 1, null, false);
                var stab = body.GetComponent<KnockStabilizer>();
                if (stab == null) stab = body.gameObject.AddComponent<KnockStabilizer>();
                stab.Kick(); // stays on its wheels through the shove
            }
            Wrecked?.Invoke(this, by);
            if (IsPlayer)
            {
                SkillBar.Warn("WRECKED");
                CinematicMoment.Play(CinematicMoment.Reason.Wreck, 1.7f);
                CameraFX.SpeedFeel.Jolt(1f);
                SkillFx.Tint(true, 1f);
                var kit = SkillKit.Instance;
                if (kit != null) SkillFx.Screen(kit.Prefab("screen.hit"), 1.4f);
                // Slow motion for a beat while it flies. Only puts time back if nothing else (the pause menu) changed it.
                if (Time.timeScale > WreckSlowMo) Time.timeScale = WreckSlowMo;
                yield return new WaitForSecondsRealtime(1.1f);
                if (Mathf.Approximately(Time.timeScale, WreckSlowMo)) Time.timeScale = 1f;
                yield return new WaitForSecondsRealtime(0.6f);
            }
            else yield return new WaitForSeconds(1.7f);

            // Back on the road, fixed.
            if (Vehicle != null && (Racer == null || !Racer.finished))
            {
                var reset = t.GetComponentInParent<VehicleReset>();
                if (reset == null) reset = t.GetComponentInChildren<VehicleReset>();
                if (reset != null) reset.ResetNow();
                SkillFx.SlotBurst("repair.aura", Vehicle.Transform.position + Vector3.up * 0.8f, Vehicle.Transform.rotation, 2.5f, OnCar, IsPlayer);
            }
            Damage = 0f;
            RepairBody();
            untouchableUntil = Time.time + 2.5f;
            wrecking = false;
        }

        public void Repair(float amount)
        {
            Damage = Mathf.Max(0f, Damage - amount);
            RepairBody();
        }

        /// <summary>Springs the body panels back (the car controller's own dent repair), through the vehicle layer.</summary>
        void RepairBody()
        {
            var r = Vehicle as IVehicleRepair;
            if (r != null) r.RepairBody();
        }

        // ------------------------------------------------------------------ charge and fire

        // Holding builds lightning over the car (kit "charge.lightning"): red for attacks, green for the helpful ones.
        // It grows with the charge. The charge is also heard (PlayerSkills) and shown on the skill bar's ring.
        GameObject chargeFx;
        CarLightning chargeLightning;
        Vector3 chargeFxScale;

        public void BeginCharge()
        {
            if (Charging || !Ready || Current == SkillType.None) return;
            Charging = true;
            Charge01 = 0f;
            var kit = SkillKit.Instance;
            var bolt = kit != null ? kit.Prefab("charge.lightning") : null;
            if (Vehicle != null && bolt != null && bolt.GetComponent<LightningSystemMeshEnchant>() != null)
            {
                // The Lightning System pack: arcs crawl over the car's own body.
                chargeLightning = CarLightning.On(Vehicle.Transform, bolt, Skills.Hurts(Current) ? CarLightning.Red : CarLightning.Green, 0f, 0f);
            }
            else if (Vehicle != null && chargeFx == null)
            {
                var t = Vehicle.Transform;
                chargeFx = SkillFx.Slot("charge.lightning", t.position + t.up * 0.7f, t.rotation, t, CarRadius() * OnCar);
                if (chargeFx != null)
                {
                    chargeFxScale = chargeFx.transform.localScale;
                    chargeFx.transform.localScale = chargeFxScale * 0.35f;
                    TintCharge(chargeFx, Skills.Hurts(Current) ? new Color(1f, 0.25f, 0.3f) : new Color(0.3f, 1f, 0.5f));
                }
            }
        }

        public void TickCharge(float dt)
        {
            if (!Charging) return;
            if (Current == SkillType.None) { EndCharge(); return; }
            Charge01 = Mathf.Clamp01(Charge01 + dt / Skills.ChargeTime(Current));
            if (chargeFx != null) chargeFx.transform.localScale = chargeFxScale * Mathf.Lerp(0.35f, 1f, Charge01);
            if (chargeLightning != null) chargeLightning.Strength(Charge01);
        }

        public void EndCharge()
        {
            Charging = false;
            Charge01 = 0f;
            if (chargeFx != null) { SkillFx.Fade(chargeFx, 0.25f); chargeFx = null; }
            if (chargeLightning != null) { chargeLightning.Stop(); chargeLightning = null; }
        }

        /// <summary>Colours the lightning: every particle and line in it takes the colour (keeping its own brightness pattern).</summary>
        static void TintCharge(GameObject go, Color c)
        {
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
            {
                var m = ps.main; float a = m.startColor.color.a;
                m.startColor = new Color(c.r, c.g, c.b, a <= 0f ? 1f : a);
            }
            foreach (var lr in go.GetComponentsInChildren<LineRenderer>(true)) { lr.startColor = c; lr.endColor = c; }
        }

        /// <summary>Fires the selected skill. dir +1 forward, -1 back. False if nothing went.</summary>
        public bool Fire(int dir, bool buffed)
        {
            EndCharge();
            var s = Current;
            if (s == SkillType.None || !Ready || Vehicle == null) return false;
            if (dir == 0) dir = 1;
            if (!Use(s, dir, buffed)) return false;
            readyAt = Time.time + (s == SkillType.Bolt ? BoltCooldown : Cooldown);
            Fired?.Invoke(this, s, dir, buffed);
            if (IsPlayer)
            {
                CameraFX.SpeedFeel.Jolt(buffed ? 0.55f : 0.3f);
                SkillFx.Tint(Skills.Hurts(s), buffed ? 0.8f : 0.5f);
            }
            // A Bolt pickup is three shots: the slot stays until the last one is gone.
            if (--ammo[Selected] > 0) return true;
            ammo[Selected] = 0;
            slots[Selected] = SkillType.None;
            Cycle(1);
            return true;
        }

        bool Use(SkillType s, int dir, bool buffed)
        {
            var t = Vehicle.Transform;
            switch (s)
            {
                case SkillType.Shield:
                {
                    shieldFor = buffed ? 9f : 6f;
                    shieldUntil = Time.time + shieldFor;
                    ShieldReflects = buffed;
                    Projectile.BreakLocksOn(this); // a shield shakes off any Shunt locked on you
                    if (bubble == null)
                    {
                        bubble = SkillFx.Slot("shield.bubble", t.position, t.rotation, t);
                        if (bubble != null) FitShield(bubble, t);
                    }
                    SkillFx.SlotSound("shield.bubble", t.position, IsPlayer);
                    return true;
                }

                case SkillType.Bolt:
                {
                    // One shot per click. Charged: a heavier, faster shot that hits harder.
                    var spec = new Projectile.Spec
                    {
                        skill = SkillType.Bolt, flySlot = "bolt.shot", hitSlot = "bolt.hit",
                        gain = buffed ? 80f : 65f, turn = buffed ? 40f : 25f, spin = 900f,
                        damage = Skills.BoltDamage * (buffed ? 2.5f : 1f),
                        power = buffed ? 1.1f : 0.7f, life = 3f, reach = buffed ? 2.8f : 2.2f, size = buffed ? 1.6f : 1f,
                    };
                    Projectile.Launch(this, dir, Target(dir, 140f), spec);
                    return true;
                }

                case SkillType.Shunt:
                {
                    var spec = new Projectile.Spec
                    {
                        skill = SkillType.Shunt, flySlot = "shunt.orb", hitSlot = "shunt.blast",
                        gain = 48f, turn = buffed ? 170f : 110f, damage = Skills.ShuntDamage * (buffed ? 1.3f : 1f),
                        power = buffed ? 2f : 1.5f, life = 6f, reach = 2.8f, size = 1f,
                    };
                    var target = Target(dir, 220f);
                    Projectile.Launch(this, dir, target, spec);
                    return true;
                }

                case SkillType.Mine:
                    Mine.Throw(this, dir, buffed);
                    return true;

                case SkillType.Barge:
                {
                    float radius = buffed ? 18f : 12f;
                    SkillFx.SlotBurst("barge.wave", t.position + Vector3.up * 0.1f, t.rotation, 3f, buffed ? 1.3f : 1f, IsPlayer);
                    // A defence too: shots and bombs close by are wiped out.
                    Projectile.ClearNear(t.position, radius, this);
                    Mine.ClearNear(t.position, radius, this);
                    if (buffed) { Tornado.ClearNear(t.position, radius); Projectile.BreakLocksOn(this); }
                    foreach (var u in All.ToArray())
                    {
                        if (u == this || u.Vehicle == null) continue;
                        Vector3 to = u.Vehicle.Transform.position - t.position;
                        if (to.magnitude > radius) continue;
                        SkillHit.Hit(u, buffed ? 2f : 1.3f, Skills.BargeDamage * (buffed ? 1.5f : 1f), Flat(to), this, SkillType.Barge);
                        if (u.Body != null) u.Body.linearVelocity += Flat(to) * (buffed ? 9f : 6f);
                    }
                    return true;
                }

                case SkillType.Shock:
                    Tornado.Send(this, Target(dir, 260f), dir, buffed);
                    return true;

                case SkillType.Repair:
                {
                    Repair(buffed ? MaxDamage : MaxDamage * 0.5f);
                    if (buffed) untouchableUntil = Time.time + 2f;
                    var fx = SkillFx.Slot("repair.aura", t.position + Vector3.up * 0.8f, t.rotation, t, OnCar);
                    if (fx != null) Destroy(fx, 2.5f);
                    SkillFx.SlotSound("repair.aura", t.position, IsPlayer);
                    if (IsPlayer)
                    {
                        var kit = SkillKit.Instance;
                        if (kit != null) SkillFx.Screen(kit.Prefab("screen.repair"), 1.2f);
                    }
                    return true;
                }

                case SkillType.Nitro:
                    if (Vehicle is INitroTank tank && tank.Nitro01 >= 0f) tank.AddNitro(buffed ? 1f : 0.5f);
                    // Just more nitro in the tank: no effect on the car.
                    if (IsPlayer) Audio.GameSfx.Play(Audio.Sfx.NitroGain, buffed ? 1.1f : 1f, 1f);
                    return true;
            }
            return false;
        }

        /// <summary>
        /// The shield over the car. Its dome is sized from the car's own length, width and height (or one size all
        /// ways when the kit's shieldRound is on), times the kit's shield sliders, and sat on the road under it. The
        /// floating hexagons spread round the car, and the pack's ground rings are taken off. The sliders are read
        /// live, so changing them in Play mode reshapes every shield that's up.
        /// </summary>
        void FitShield(GameObject fx, Transform car)
        {
            fx.transform.SetParent(car, false);
            fx.transform.localRotation = Quaternion.identity;
            fx.transform.localScale = Vector3.one;
            foreach (var c in fx.GetComponentsInChildren<Transform>(true))
                if (c != fx.transform && c.name.Contains("Ring")) Destroy(c.gameObject);
            shieldShapeKey = "";
            ShapeShield(fx, car);
        }

        string shieldShapeKey = "";

        static string ShapeKey(SkillKit k)
        {
            if (k == null) return "none";
            return k.shieldRound + "|" + k.shieldWidth + "|" + k.shieldHeight + "|" + k.shieldLength + "|" + k.shieldOffset + "|" + k.shieldRim;
        }

        void ShapeShield(GameObject fx, Transform car)
        {
            var kit = SkillKit.Instance;
            shieldShapeKey = ShapeKey(kit);
            bool round = kit != null && kit.shieldRound;
            Vector3 mul = kit != null ? new Vector3(kit.shieldWidth, kit.shieldHeight, kit.shieldLength) : Vector3.one;
            Vector3 off = kit != null ? kit.shieldOffset : Vector3.zero;
            float rim = kit != null ? kit.shieldRim : 2.2f;

            Bounds b = LocalBounds(car);
            Vector3 e = b.extents;
            // Half-sizes of the dome: a little bigger than the car so it clears the bodywork.
            Vector3 half = new Vector3(e.x * 1.35f, e.y * 2.2f, e.z * 1.16f);
            if (round) { float r = Mathf.Max(half.x, half.z) * 0.85f; half = new Vector3(r, r, r); }
            half = Vector3.Scale(half, mul);
            fx.transform.localPosition = new Vector3(b.center.x, b.min.y - 0.05f, b.center.z) + off;

            // No spin: any rotator script on the effect goes.
            foreach (var mb2 in fx.GetComponentsInChildren<MonoBehaviour>(true))
                if (mb2 != null && mb2.GetType().Name.ToLowerInvariant().Contains("rotat")) Destroy(mb2);

            foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (ps.name.Contains("Ring")) continue;
                var r = ps.GetComponent<ParticleSystemRenderer>();
                var m = ps.main;
                // Held still: no turning over life, no random start angle, no orbit, no sweep round the ring.
                var rol = ps.rotationOverLifetime; rol.enabled = false;
                var rbs = ps.rotationBySpeed; rbs.enabled = false;
                m.startRotation = 0f;
                if (m.startRotation3D) { m.startRotationX = 0f; m.startRotationY = 0f; m.startRotationZ = 0f; }
                var vol = ps.velocityOverLifetime;
                if (vol.enabled) { vol.orbitalX = 0f; vol.orbitalY = 0f; vol.orbitalZ = 0f; }
                var shp = ps.shape;
                if (shp.enabled && shp.arcMode != ParticleSystemShapeMultiModeValue.Random) shp.arcMode = ParticleSystemShapeMultiModeValue.Random;
                if (r != null && r.renderMode == ParticleSystemRenderMode.Mesh && r.mesh != null)
                {
                    // The dome: a mesh about a metre round, its rim at its own centre.
                    var mb = r.mesh.bounds;
                    m.scalingMode = ParticleSystemScalingMode.Local;
                    m.startSize3D = true;
                    m.startSizeX = half.x / Mathf.Max(0.01f, mb.extents.x);
                    m.startSizeY = half.y / Mathf.Max(0.01f, mb.max.y);
                    m.startSizeZ = half.z / Mathf.Max(0.01f, mb.extents.z);
                    r.alignment = ParticleSystemRenderSpace.Local;
                    // Glow on the rim, so the car reads inside it (this car's own copy of the material).
                    var mat = r.material;
                    if (mat.HasProperty("_FresnelPower")) mat.SetFloat("_FresnelPower", rim);
                }
                else
                {
                    // The hexagons: spread over a ring round the car, just off the road.
                    ps.transform.localPosition = new Vector3(0f, 0.15f, 0f);
                    var sh = ps.shape;
                    if (sh.enabled) sh.scale = new Vector3(half.x * 0.93f, half.z * 0.99f, 1f);
                }
                ps.Clear(true);
                ps.Play(true);
            }
        }

        /// <summary>The car's size in its own space, from its meshes (not effects on it).</summary>
        static Bounds LocalBounds(Transform car)
        {
            Bounds lb = new Bounds(Vector3.zero, new Vector3(2f, 1.4f, 4.6f));
            bool first = true;
            foreach (var r in car.GetComponentsInChildren<MeshRenderer>())
            {
                if (r.GetComponentInParent<ParticleSystem>() != null || r.GetComponentInParent<CarLightning>() != null) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 lp = car.InverseTransformPoint(r.transform.TransformPoint(c));
                    if (first) { lb = new Bounds(lp, Vector3.zero); first = false; } else lb.Encapsulate(lp);
                }
            }
            return lb;
        }

        /// <summary>A shield hit: a plain shield pops, a buffed one holds.</summary>
        public void ShieldTook()
        {
            if (ShieldReflects) return;
            shieldUntil = 0f;
        }

        void Update()
        {
            if (bubble != null && !Shielded) { SkillFx.Fade(bubble, 0.6f); bubble = null; }
            // The shield sliders on the kit were moved (Play mode tuning): reshape it straight away.
            if (bubble != null && Vehicle != null && ShapeKey(SkillKit.Instance) != shieldShapeKey) ShapeShield(bubble, Vehicle.Transform);
        }

        float CarRadius()
        {
            var rs = Vehicle.Transform.GetComponentsInChildren<MeshRenderer>();
            if (rs.Length == 0) return 2.5f;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            return Mathf.Clamp(Mathf.Max(b.extents.x, b.extents.z), 1.5f, 4f);
        }

        // ------------------------------------------------------------------ targeting

        /// <summary>The nearest racer ahead (dir +1) or behind (-1) along the lap, within maxGap metres.</summary>
        public SkillUser Target(int dir, float maxGap)
        {
            if (race == null || race.Line == null || Racer == null) return null;
            float len = race.Line.length, mine = Racer.Score(len);
            SkillUser best = null; float bestGap = maxGap;
            foreach (var u in All)
            {
                if (u == this || u.Racer == null || u.Racer.finished || u.Racer.suspended) continue;
                float gap = (u.Racer.Score(len) - mine) * dir;
                if (gap <= 1f || gap > bestGap) continue;
                bestGap = gap; best = u;
            }
            return best;
        }

        /// <summary>Gap to another racer along the lap, metres (positive = they're ahead).</summary>
        public float GapTo(SkillUser other)
        {
            if (race == null || race.Line == null || Racer == null || other == null || other.Racer == null) return 0f;
            float len = race.Line.length;
            return other.Racer.Score(len) - Racer.Score(len);
        }

        public static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward;
        }
    }
}
