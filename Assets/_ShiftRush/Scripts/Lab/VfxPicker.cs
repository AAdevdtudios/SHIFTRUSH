using System.Collections.Generic;
using ShiftRush.Core;
using ShiftRush.Race.Skills;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ShiftRush.Lab
{
    /// <summary>
    /// The VFX picker (Scenes/VfxPicker, editor only), for the power-up set: Bolt, Shunt, Mine, Barge, Shock,
    /// Shield, Repair and Nitro, plus the pickups. Every effect each one needs, previewed on a real car the way the
    /// game will use it, with its sound. Flip through the effects and the sounds, size it, and PICK saves both to
    /// SR_VfxPicks (Assets/_ShiftRush/Lab). Picks are not used by the game yet.
    /// Up / Down: slot. Left / Right: effect. [ / ]: sound. - / =: size. Enter: pick. Space: replay.
    /// </summary>
    public class VfxPicker : MonoBehaviour
    {
        enum Show { Projectile, Burst, Marker, Wave, Strike, Shield, OnCar, Exhaust, Screen, Lob, Sound, Trap }

        class SlotDef
        {
            public string key, label, group, note, preferred, preferredSound;
            public Show show;
            public float scale;
            public bool loopSound;
            public string[] pools; // "folder|name filter,name filter" ; "!" before a filter excludes
            public string[] soundPools;
            public List<GameObject> candidates = new List<GameObject>();
            public List<AudioClip> sounds = new List<AudioClip>();
            public int index, soundIndex;
        }

        const string MSP = "Assets/MasterStylizedProjectiles/Projectiles";
        const string GAB = "Assets/GabrielAguiarProductions/UniqueSciFiVol_1/Prefabs";
        const string HSCI = "Assets/Hovl Studio/Sci-fi effects/Prefabs";
        const string HSCR = "Assets/Hovl Studio/Fullscreen effects/Prefabs";
        const string PIX = "Assets/PixPlays";
        const string SYN = "Assets/Synty/PolygonParticleFX/Prefabs";
        const string SR = "Assets/Synty/PolygonStreetRacer/Prefabs/FX";
        const string VEF = "Assets/Vefects/Anime VFX URP/Shared/Particles";
        const string VSND = "Assets/Vefects/Anime VFX URP/Sounds/WAV";
        const string MSF = "Assets/MasterStylizedFX/Prefabs";
        const string UISND = "Assets/UI SFX Mega Pack";
        const string KLS = "Assets/VFX_Klaus/Prefabs";
        const string VAR = "Assets/_ShiftRush/Art/FX/Variants";
        const string FWV2 = "Assets/_ShiftRush/Futuristics Weapons Vol 2"; // sound-only pack (Pulse Rifle, Trace Rifle)
        const string LSE = "Assets/SineVFX/LightningSystem/CompleteEffectsPrefabs/SingleVFXOnly/Enchant";
        const string PicksPath = "Assets/_ShiftRush/Lab/SR_VfxPicks.asset";

        static SlotDef S(string group, string key, string label, Show show, float scale, string preferred, string sound, string note, params string[] pools)
        {
            var def = new SlotDef { group = group, key = key, label = label, show = show, scale = scale, preferred = preferred, note = note };
            var fx = new List<string>(); var snd = new List<string>();
            foreach (var p in pools) (p.StartsWith("snd:") ? snd : fx).Add(p.StartsWith("snd:") ? p.Substring(4) : p);
            def.pools = fx.ToArray(); def.soundPools = snd.ToArray();
            if (!string.IsNullOrEmpty(sound)) { def.loopSound = sound.StartsWith("loop:"); def.preferredSound = VSND + "/" + (def.loopSound ? sound.Substring(5) : sound) + ".wav"; }
            return def;
        }

        // Sound pools: every slot can try any of the anime pack's sounds (and the UI pack's), its own match first.
        static readonly string AnySound = "snd:" + VSND + "|";

        readonly List<SlotDef> slots = Defs();

        static List<SlotDef> Defs() { return new List<SlotDef>
        {
            S("BOLT", "bolt.shot", "Shot in flight", Show.Projectile, 1.6f, MSP + "/SmallEnergyBullet/Prefabs/SmallEnergyBullet.prefab", "SFX_Arrow_Shot_Cast",
                "Tiny blue light with a short trail, spinning as it flies. Straight ahead or behind.", MSP + "|Shuriken,!Hit,!Muzzle", VEF + "|Arrow_Shot,Gunshot_Projectile,!Impact", MSF + "|Bullet", MSP + "|Bullet", KLS + "|_projectile,!Bomb,!EnergyBall,!Gas,!Poison,!Obsidian", AnySound),
            S("BOLT", "bolt.hit", "Shot hits a car", Show.Burst, 2f, MSP + "/SmallEnergyBullet/Prefabs/SmallEnergyBulletHit.prefab", "SFX_Arrow_Shot_Hit",
                "", MSP + "|SmallEnergy,Shuriken,Hit", VEF + "|Impact,Gunshot,Basic_Attack", MSF + "|Hit", KLS + "|_hit", AnySound),

            S("SHUNT", "shunt.orb", "Orb shot out, homing", Show.Projectile, 1.5f, MSF + "/Lightnings/LightingBall.prefab", "SFX_Lightning_Launch",
                "An orb fired at the car ahead (or behind) that follows it round corners.", MSF + "|LightingBall,Projectile,Charge,Bullet", VEF + "|Fireball_Projectile,Lightning_Spawn,Pickup_Loop", KLS + "|EnergyBall_projectile,Laser_01_projectile,Laser_02_projectile,Poison_projectile,Gas_projectile,Ice_projectile,Obsidian_projectile", AnySound),
            S("SHUNT", "shunt.blast", "Orb hits", Show.Burst, 1.5f, MSF + "/NewExplosions/LightningExplosion.prefab", "SFX_Lightning_Hit",
                "", MSF + "|Explosion", VEF + "|Explosion,Lightning_Explosion,Fireball_Impact", KLS + "|_hit", AnySound),

            S("MINE", "mine.bomb", "Trap tossed a few metres", Show.Trap, 1.5f, VAR + "/AnimeBombTrap.prefab", "SFX_Bomb_Launch",
                "A trap: tossed just a few metres from the car, then it sits still on the road until a car drives into it.", VAR + "|Bomb,Orb", VEF + "|Bomb,!Explosion", MSF + "|Projectile,Loot", KLS + "|Bomb_01_projectile,Bomb_02_projectile", AnySound),
            S("MINE", "mine.blast", "Bomb goes off", Show.Burst, 2f, VEF + "/VFX_Bomb_Explosion.prefab", "SFX_Bomb_Explosion",
                "", VEF + "|Explosion", MSF + "|Explosion", KLS + "|Bomb_01_hit,Bomb_02_hit,_hit", AnySound),

            S("BARGE", "barge.wave", "Blast spreading out round the car", Show.Wave, 2.5f, GAB + "/vfx_SciFiAoE01.prefab", "SFX_Explosion",
                "Rings spread out over the road and knock every car in range away from you. Also a defence: clears what's right on you. Also try GreenBlast, HolyExplosion, LightningRing1.", VEF + "|Explosion_Omni,Explosion_Floor", MSF + "|Blast,LightningRing,MagicAirExplosions,Toon3DExplosionAir,Toon3DExplosionBlueAir,HolyExplosion,GroundExp", HSCI + "|GroundWave,Explosion electro", PIX + "|WindBlast,WindAoe,WaterAoe,Aoe", GAB + "|AoE", AnySound),

            S("SHOCK", "shock.tornado", "Tornado on the road", Show.Marker, 1f, MSF + "/Tornado/EnergyTornado.prefab", "loop:SFX_Debuff_Loop",
                "Sent down the road ahead: any car that drives into it gets spun.", MSF + "|Tornado,VerticalLightning", AnySound),
            S("SHOCK", "shock.hit", "Car caught in it", Show.OnCar, 2f, VEF + "/VFX_Debuff_Cast.prefab", "SFX_Debuff_Cast",
                "", VEF + "|Debuff,Lightning", MSF + "|Dizziness,Debuff,LightingHit,LightningRing", KLS + "|_hit", AnySound),

            S("SHIELD", "shield.bubble", "Shield round the car", Show.Shield, 1f, MSF + "/Shield/BluePolygonShield.prefab", "SFX_Buff_Cast",
                "Sized to the car it's on. Same whichever button, tap or hold.", MSF + "|Shield", PIX + "|Shield,!Hit,!Shard", GAB + "|Shield", AnySound),
            S("SHIELD", "shield.hit", "Shield takes a hit", Show.OnCar, 2f, MSF + "/Hit/PunchHitBlue.prefab", "SFX_Gun_Shot_Impact",
                "", MSF + "|Hit", PIX + "|ShieldHit,ShieldlHit", VEF + "|Impact", KLS + "|_hit", AnySound),

            S("REPAIR", "repair.aura", "Repair on the car", Show.OnCar, 2.5f, VEF + "/VFX_Heal_Loop.prefab", "SFX_Heal_Cast",
                "Fixes the car over a couple of seconds.", VEF + "|Heal,Buff", MSF + "|LevelUp,EnhanceBuff", SYN + "|Heal", AnySound),

            S("NITRO", "nitro.burst", "Boost kick", Show.OnCar, 1.5f, PIX + "/ElementalBlastVFX/WindBlast/Version_URP/WindBlast.prefab", "SFX_Dash",
                "The moment the boost fires.", PIX + "|Blast", VEF + "|Dash", MSF + "|Dash", SYN + "|Boost,Booster", AnySound),
            S("NITRO", "nitro.exhaust", "Boost flames out the back", Show.Exhaust, 1f, GAB + "/vfx_SciFiThruster03.prefab", null,
                "", GAB + "|Thruster", SYN + "|Booster,Exhaust", AnySound),

            S("PICKUP", "pickup.any", "Pickup on the road (any skill)", Show.Marker, 3f, SYN + "/FX_Pickup_Question_01.prefab", "loop:SFX_Pick_Up_Loop",
                "Each pickup shows what's inside, so you can choose which one to drive through.", SR + "|Pickup", SYN + "|Pickup", VEF + "|Pickup_Loop", MSF + "|Loot,Pickable", AnySound),
            S("PICKUP", "pickup.bolt", "Pickup: Bolt", Show.Marker, 3f, SR + "/FX_Pickup_Ammo_01.prefab", null, "", SR + "|Pickup", SYN + "|Pickup", MSF + "|Loot,Pickable"),
            S("PICKUP", "pickup.mine", "Pickup: Mine", Show.Marker, 3f, SR + "/FX_Pickup_Bomb_01.prefab", null, "", SR + "|Pickup", SYN + "|Pickup", MSF + "|Loot,Pickable"),
            S("PICKUP", "pickup.nitro", "Pickup: Nitro", Show.Marker, 3f, SR + "/FX_Pickup_Boost_01.prefab", null, "", SR + "|Pickup", SYN + "|Pickup", MSF + "|Loot,Pickable"),
            S("PICKUP", "pickup.repair", "Pickup: Repair", Show.Marker, 3f, SR + "/FX_Pickup_Repair_01.prefab", null, "", SR + "|Pickup", SYN + "|Pickup", MSF + "|Loot,Pickable"),
            S("PICKUP", "pickup.shield", "Pickup: Shield", Show.Marker, 3f, VAR + "/PickupShield.prefab", null, "", VAR + "|PickupShield", SR + "|Pickup", SYN + "|Pickup", MSF + "|Loot,Pickable"),
            S("PICKUP", "pickup.grab", "Grabbing a pickup", Show.Burst, 2f, VEF + "/VFX_Pickup_Cast.prefab", "SFX_Pick_Up",
                "", VEF + "|Pickup_Cast,Buff_Cast", MSF + "|LevelUp", SYN + "|Pickup", KLS + "|_muzzle", AnySound),

            S("HOLD", "hold.sound", "Sound while held (no effect)", Show.Sound, 1f, null, "loop:SFX_Buff_Loop",
                "The sound while you hold fire (the item's own sound, its pickup sound, or another). The lightning below fills the car at the same time.", AnySound),
            S("HOLD", "charge.lightning", "Lightning over the car while held", Show.OnCar, 1f, LSE + "/LS_Enchant_01.prefab", null,
                "Arcs crawl over the car's body as the charge fills (red for attacks, green for the helpful skills). When it's full the skill goes off by itself.",
                LSE + "|", MSF + "|Lighting,Lightning"),
            S("SHOCK", "shock.zap", "Car hit by a Shock (blue lightning)", Show.OnCar, 1f, LSE + "/LS_Enchant_01.prefab", null,
                "Blue lightning crawls over whoever the Shock catches.", LSE + "|"),

            S("SCREEN", "screen.hit", "Screen: you got hit", Show.Screen, 1f, HSCR + "/Screen debuff.prefab", null, "", HSCR + "|"),
            S("SCREEN", "screen.shock", "Screen: caught in the tornado", Show.Screen, 1f, HSCR + "/Screen microcircuit.prefab", null, "", HSCR + "|"),
            S("SCREEN", "screen.nitro", "Screen: nitro", Show.Screen, 1f, HSCR + "/Screen wind straight.prefab", null, "", HSCR + "|"),
            S("SCREEN", "screen.repair", "Screen: repaired", Show.Screen, 1f, HSCR + "/Screen healing.prefab", null, "", HSCR + "|"),
        }; }

        [SerializeField] Transform car;
        int current;
        float nextPlay;
        readonly List<GameObject> spawned = new List<GameObject>();
        VfxPicks picks;
        readonly Dictionary<string, float> sizes = new Dictionary<string, float>();
        float carRadius = 2.5f;
        string toast; float toastUntil;
        Vector2 scroll;
        GUIStyle panel, row, rowOn, rowPicked, title, small, button, big, note;

        void Start()
        {
            var cam = Camera.main;
            if (cam != null && car != null)
            {
                cam.transform.position = car.position + car.right * -24f + car.forward * 7f + Vector3.up * 8f;
                cam.transform.rotation = Quaternion.LookRotation(car.position + car.forward * 9f + car.right * 4f + Vector3.up * 1.5f - cam.transform.position, Vector3.up);
                cam.fieldOfView = 50f;
            }
            if (car != null)
            {
                var rs = car.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0)
                {
                    var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                    carRadius = Mathf.Max(b.extents.x, b.extents.z);
                }
            }
            LoadPicks();
            foreach (var s in slots)
            {
                Gather(s);
                var p = picks != null ? picks.Get(s.key) : null;
                var want = p != null && p.prefab != null ? p.prefab : Preferred(s);
                s.index = Mathf.Max(0, s.candidates.IndexOf(want));
                GatherSounds(s);
                var wantSound = p != null && p.sound != null ? p.sound : PreferredSound(s);
                s.soundIndex = Mathf.Max(0, s.sounds.IndexOf(wantSound));
                sizes[s.key] = p != null ? p.scale : 1f;
            }
            Replay();
        }

        void LoadPicks()
        {
#if UNITY_EDITOR
            picks = UnityEditor.AssetDatabase.LoadAssetAtPath<VfxPicks>(PicksPath);
            if (picks == null)
            {
                if (!UnityEditor.AssetDatabase.IsValidFolder("Assets/_ShiftRush/Lab")) UnityEditor.AssetDatabase.CreateFolder("Assets/_ShiftRush", "Lab");
                picks = ScriptableObject.CreateInstance<VfxPicks>();
                UnityEditor.AssetDatabase.CreateAsset(picks, PicksPath);
            }
#endif
        }

        GameObject Preferred(SlotDef s)
        {
#if UNITY_EDITOR
            return string.IsNullOrEmpty(s.preferred) ? null : UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(s.preferred);
#else
            return null;
#endif
        }

        AudioClip PreferredSound(SlotDef s)
        {
#if UNITY_EDITOR
            return string.IsNullOrEmpty(s.preferredSound) ? null : UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(s.preferredSound);
#else
            return null;
#endif
        }

        void GatherSounds(SlotDef s)
        {
#if UNITY_EDITOR
            var pools = new List<string>(s.soundPools);
            if (!pools.Contains(FWV2)) pools.Add(FWV2);
            foreach (var pool in pools)
            {
                var parts = pool.Split('|');
                if (!UnityEditor.AssetDatabase.IsValidFolder(parts[0])) continue;
                foreach (var guid in UnityEditor.AssetDatabase.FindAssets("t:AudioClip", new[] { parts[0] }))
                {
                    var clip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
                    if (clip != null && !s.sounds.Contains(clip) && !clip.name.StartsWith("SFX_Demo")) s.sounds.Add(clip);
                }
            }
            s.sounds.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
#endif
            var pref = PreferredSound(s);
            if (pref != null) { s.sounds.Remove(pref); s.sounds.Insert(0, pref); }
            s.sounds.Insert(0, null); // "no sound" is always an option, first
            if (pref != null) { s.sounds.Remove(pref); s.sounds.Insert(0, pref); }
        }

        AudioClip Sound { get { var s = Slot; return s.sounds.Count > 0 ? s.sounds[Mathf.Clamp(s.soundIndex, 0, s.sounds.Count - 1)] : null; } }

        AudioSource sfx;
        void PlaySound(AudioClip clip, float pitch = 1f)
        {
            if (clip == null) return;
            if (sfx == null)
            {
                sfx = gameObject.AddComponent<AudioSource>();
                sfx.playOnAwake = false; sfx.spatialBlend = 0f;
                sfx.outputAudioMixerGroup = AudioBoot.Group("SFX");
            }
            sfx.pitch = pitch;
            sfx.PlayOneShot(clip, 0.9f);
        }

        void StepSound(int d)
        {
            var s = Slot;
            if (s.sounds.Count == 0) return;
            s.soundIndex = (s.soundIndex + d + s.sounds.Count) % s.sounds.Count;
            Replay();
        }

        void Gather(SlotDef s)
        {
#if UNITY_EDITOR
            var seen = new HashSet<string>();
            foreach (var pool in s.pools)
            {
                var parts = pool.Split('|');
                if (!UnityEditor.AssetDatabase.IsValidFolder(parts[0])) continue;
                var filters = parts.Length > 1 && parts[1].Length > 0 ? parts[1].Split(',') : new string[0];
                foreach (var guid in UnityEditor.AssetDatabase.FindAssets("t:Prefab", new[] { parts[0] }))
                {
                    var path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                    // PixPlays ships an old-pipeline copy of everything: only its URP versions draw here.
                    if (path.Contains("/PixPlays/") && !path.Contains("Version_URP")) continue;
                    string name = System.IO.Path.GetFileNameWithoutExtension(path);
                    bool any = false, include = false, excluded = false;
                    foreach (var f in filters)
                    {
                        if (f.StartsWith("!")) { if (name.IndexOf(f.Substring(1), System.StringComparison.OrdinalIgnoreCase) >= 0) excluded = true; continue; }
                        any = true;
                        if (name.IndexOf(f, System.StringComparison.OrdinalIgnoreCase) >= 0) include = true;
                    }
                    if (excluded || (any && !include)) continue;
                    if (!seen.Add(path)) continue;
                    var go = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (go != null && go.GetComponentInChildren<ParticleSystem>(true) != null) s.candidates.Add(go);
                }
            }
            s.candidates.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
#endif
            var pref = Preferred(s);
            if (pref != null) { s.candidates.Remove(pref); s.candidates.Insert(0, pref); }
        }

        SlotDef Slot { get { return slots[current]; } }
        GameObject Candidate { get { var s = Slot; return s.candidates.Count > 0 ? s.candidates[Mathf.Clamp(s.index, 0, s.candidates.Count - 1)] : null; } }
        float Size { get { return sizes.TryGetValue(Slot.key, out var v) ? v : 1f; } set { sizes[Slot.key] = Mathf.Clamp(value, 0.1f, 10f); } }

        GameObject Picked(SlotDef s)
        {
            var p = picks != null ? picks.Get(s.key) : null;
            return p != null ? p.prefab : null;
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.upArrowKey.wasPressedThisFrame) Select(current - 1);
                if (kb.downArrowKey.wasPressedThisFrame) Select(current + 1);
                if (kb.leftArrowKey.wasPressedThisFrame) Step(-1);
                if (kb.rightArrowKey.wasPressedThisFrame) Step(1);
                if (kb.leftBracketKey.wasPressedThisFrame) StepSound(-1);
                if (kb.rightBracketKey.wasPressedThisFrame) StepSound(1);
                if (kb.minusKey.wasPressedThisFrame) { Size /= 1.15f; Replay(); }
                if (kb.equalsKey.wasPressedThisFrame) { Size *= 1.15f; Replay(); }
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) Pick();
                if (kb.spaceKey.wasPressedThisFrame) Replay();
            }
            if (Time.time >= nextPlay) Play();
            // Race HUD pieces some systems bring along when a car is in the scene: not wanted here.
            if ((Time.frameCount & 15) == 0)
                foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                    if (c.isRootCanvas && c.gameObject.activeSelf && c.gameObject.scene == gameObject.scene) c.gameObject.SetActive(false);
        }

        void Select(int i) { current = (i + slots.Count) % slots.Count; Replay(); }

        void Step(int d)
        {
            var s = Slot;
            if (s.candidates.Count == 0) return;
            s.index = (s.index + d + s.candidates.Count) % s.candidates.Count;
            Replay();
        }

        void Replay()
        {
            foreach (var g in spawned) if (g != null) Destroy(g);
            spawned.Clear();
            nextPlay = 0f;
        }

        // ------------------------------------------------------------------ previews

        void Play()
        {
            var s = Slot;
            var prefab = Candidate;
            float again;
            switch (s.show)
            {
                case Show.Projectile: again = 2.2f; break;
                case Show.Shield: case Show.Exhaust: again = 30f; break;
                case Show.Marker: case Show.OnCar: again = 4f; break;
                case Show.Strike: again = 3.5f; break;
                case Show.Lob: again = 3.2f; break;
                case Show.Trap: again = 4f; break;
                default: again = 2.6f; break;
            }
            nextPlay = Time.time + again;
            if (s.show == Show.Sound)
            {
                // Just the sound, held for a couple of seconds the way a charge would be.
                Replay2();
                var held = Sound;
                if (held == null) return;
                var holder = new GameObject("Held Sound");
                spawned.Add(holder);
                var a = holder.AddComponent<AudioSource>();
                a.clip = held; a.loop = s.loopSound; a.spatialBlend = 0f; a.volume = 0.8f;
                a.outputAudioMixerGroup = AudioBoot.Group("SFX");
                a.Play();
                Destroy(holder, 2.2f);
                return;
            }
            if (prefab == null || car == null) return;
            Replay2();
            // The slot's sound with its preview: a loop rides on the effect, a one-shot plays now.
            var clip = Sound;
            if (clip != null && !s.loopSound) PlaySound(clip);
            float k = s.scale * Size;
            Vector3 front = car.position + car.forward * 16f;
            switch (s.show)
            {
                case Show.Projectile:
                {
                    var go = Make(prefab, car.position + car.forward * 3.6f + Vector3.up * 1.1f, car.rotation, k, null);
                    var fl = go.AddComponent<Flyer>();
                    fl.velocity = car.forward * 45f;
                    if (s.key == "bolt.shot") fl.spin = 900f; // the bolt spins as it flies
                    Destroy(go, 2.2f);
                    break;
                }
                case Show.Burst:
                    Burst(Make(prefab, front + Vector3.up * 0.6f, Quaternion.identity, k, null), front, 2.5f);
                    break;
                case Show.Marker:
                    Burst(Make(prefab, front + Vector3.up * 0.15f, Quaternion.identity, k, null), front, 4f);
                    break;
                case Show.Wave:
                    Burst(Make(prefab, car.position + Vector3.up * 0.1f, car.rotation, k, null), car.position, 2.5f);
                    break;
                case Show.Strike:
                {
                    Vector3 hit = car.position + car.forward * 18f;
                    var go = Make(prefab, hit, Quaternion.identity, k, null);
                    var sky = new GameObject("Sky").transform; sky.position = hit + Vector3.up * 60f; sky.SetParent(go.transform, true);
                    if (!PixPlay(go, sky, hit, 2f, 3f * k)) foreach (var ps in go.GetComponentsInChildren<ParticleSystem>()) ps.Play();
                    Destroy(go, 3.4f);
                    break;
                }
                case Show.Shield:
                {
                    var go = Make(prefab, car.position + Vector3.up * 0.6f, car.rotation, k, car);
                    // Sized to the car: PixPlays shields take a radius, the others are scaled to it.
                    if (!PixPlay(go, car, car.position + car.forward * 10f, 60f, carRadius * 1.15f * Size))
                    {
                        go.transform.localScale = prefab.transform.localScale * carRadius * 0.9f * k;
                        foreach (var ps in go.GetComponentsInChildren<ParticleSystem>()) ps.Play();
                    }
                    break;
                }
                case Show.OnCar:
                {
                    if (prefab.GetComponent<LightningSystemMeshEnchant>() != null)
                    {
                        var col = s.key == "shock.zap" ? Race.Skills.CarLightning.Blue : (Mathf.Repeat(Time.time / 8f, 1f) < 0.5f ? Race.Skills.CarLightning.Red : Race.Skills.CarLightning.Green);
                        Race.Skills.CarLightning.Off(car);
                        var cl = Race.Skills.CarLightning.On(car, prefab, col, 3.5f, 1f);
                        if (cl != null) spawned.Add(cl.gameObject);
                        break;
                    }
                    bool charge = s.key == "hold.ready";
                    Vector3 at = charge ? car.position + car.up * 1f + car.forward * 2.6f : car.position + Vector3.up * 0.8f;
                    var go = Make(prefab, at, car.rotation, k, car);
                    if (!PixPlay(go, car, car.position + car.forward * 10f, 3f, carRadius * Size)) foreach (var ps in go.GetComponentsInChildren<ParticleSystem>()) ps.Play();
                    break;
                }
                case Show.Exhaust:
                {
                    // Out the back, pointing backwards.
                    var go = Make(prefab, car.position - car.forward * carRadius + Vector3.up * 0.6f, Quaternion.LookRotation(-car.forward, Vector3.up), k, car);
                    foreach (var ps in go.GetComponentsInChildren<ParticleSystem>()) ps.Play();
                    break;
                }
                case Show.Lob:
                {
                    // Thrown off the nose, then bouncing down the road: three hops, each smaller, a bounce sound on each.
                    var go = Make(prefab, car.position + car.forward * 3f + Vector3.up * 1.2f, car.rotation, k, null);
                    foreach (var ps in go.GetComponentsInChildren<ParticleSystem>()) ps.Play();
                    var b = go.AddComponent<Bouncer>();
                    b.from = go.transform.position; b.dir = car.forward; b.ground = car.position.y + 0.5f;
#if UNITY_EDITOR
                    var bounce = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(VSND + "/SFX_Bomb_Bounce.wav");
                    b.onBounce = () => PlaySound(bounce);
#endif
                    Destroy(go, 3.1f);
                    break;
                }
                case Show.Trap:
                {
                    // Tossed a few metres ahead, then it just sits there on the road.
                    var go = Make(prefab, car.position + car.forward * 3f + Vector3.up * 1.2f, car.rotation, k, null);
                    foreach (var ps in go.GetComponentsInChildren<ParticleSystem>()) ps.Play();
                    var b = go.AddComponent<Tosser>();
                    b.from = go.transform.position; b.to = car.position + car.forward * 7f + Vector3.up * 0.9f;
                    break;
                }
                case Show.Screen:
                    SkillFx.Screen(prefab, 1.6f);
                    break;
            }
            // A looping sound rides on the effect, so it's heard for as long as the effect is there.
            if (clip != null && s.loopSound && spawned.Count > 0 && spawned[0] != null)
            {
                var a = spawned[0].AddComponent<AudioSource>();
                a.clip = clip; a.loop = true; a.spatialBlend = 0f; a.volume = 0.8f;
                a.outputAudioMixerGroup = AudioBoot.Group("SFX");
                a.Play();
            }
        }

        /// <summary>The trap preview: one short arc, then still.</summary>
        class Tosser : MonoBehaviour
        {
            public Vector3 from, to;
            float t;
            int hop;
            Vector3 p0, p1, p2;
            void Start()
            {
                // A short toss to p1, then one small bounce on to p2 in the same direction.
                p0 = from; p1 = to;
                Vector3 flat = to - from; flat.y = 0f;
                p2 = to + flat.normalized * 3f;
            }
            void Update()
            {
                if (hop > 1) return;
                Vector3 a = hop == 0 ? p0 : p1, b = hop == 0 ? p1 : p2;
                float dur = hop == 0 ? 0.45f : 0.3f, h = hop == 0 ? 1.6f : 0.6f;
                t = Mathf.Min(1f, t + Time.deltaTime / dur);
                transform.position = Vector3.Lerp(a, b, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * h;
                if (t >= 1f) { hop++; t = 0f; }
            }
        }

        /// <summary>The bounce preview: an arc from the car, then hops down the road, each lower and shorter.</summary>
        class Bouncer : MonoBehaviour
        {
            public Vector3 from, dir;
            public float ground;
            public System.Action onBounce;
            static readonly float[] Lengths = { 16f, 9f, 5f }, Heights = { 3.5f, 1.8f, 0.8f };
            float t; int hop; Vector3 start;

            void Start() { start = from; }

            void Update()
            {
                if (hop >= Lengths.Length) return;
                float dur = 0.35f + Lengths[hop] * 0.025f;
                t += Time.deltaTime / dur;
                Vector3 end = start + dir * Lengths[hop]; end.y = ground;
                Vector3 a = start; if (hop > 0) a.y = ground;
                Vector3 p = Vector3.Lerp(a, end, Mathf.Min(t, 1f));
                p.y += Mathf.Sin(Mathf.Min(t, 1f) * Mathf.PI) * Heights[hop];
                transform.position = p;
                if (t >= 1f) { onBounce?.Invoke(); start = end; t = 0f; hop++; }
            }
        }

        void Replay2()
        {
            foreach (var g in spawned) if (g != null) Destroy(g);
            spawned.Clear();
        }

        GameObject Make(GameObject prefab, Vector3 pos, Quaternion rot, float scale, Transform parent)
        {
            // SkillFx swaps any old-pipeline particle materials for URP ones, so nothing draws pink.
            var go = SkillFx.Spawn(prefab, pos, rot, scale, parent);
            spawned.Add(go);
            return go;
        }

        void Burst(GameObject go, Vector3 target, float life)
        {
            if (go == null) return;
            if (!PixPlay(go, go.transform, target, life * 0.7f, 3f * Size)) foreach (var ps in go.GetComponentsInChildren<ParticleSystem>()) ps.Play();
            Destroy(go, life);
        }

        /// <summary>PixPlays effects start from their own script (a source, a target, how long, how big).</summary>
        static bool PixPlay(GameObject go, Transform source, Vector3 target, float duration, float radius)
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
                var play = t.GetMethod("Play", new[] { dataType });
                if (ctor == null || play == null) return false;
                play.Invoke(mb, new[] { ctor.Invoke(new object[] { source, target, duration, radius }) });
                return true;
            }
            return false;
        }

        void Pick()
        {
            var s = Slot;
            var prefab = Candidate;
            if (picks == null || prefab == null) return;
            picks.Set(s.key, prefab, Size, Sound);
#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(picks);
            UnityEditor.AssetDatabase.SaveAssets();
#endif
            toast = s.group + " / " + s.label.ToUpperInvariant() + "  =  " + prefab.name + (Sound != null ? "  +  " + Sound.name : "");
            toastUntil = Time.time + 2.5f;
            Audio.GameSfx.Play(Audio.Sfx.RingPass, 1.3f, 0.8f);
        }

        // ------------------------------------------------------------------ the panel

        void Styles()
        {
            if (panel != null) return;
            var ink = Tex(Skills.Ink);
            var magenta = Tex(Skills.Magenta);
            var dim = Tex(new Color(1f, 1f, 1f, 0.06f));
            panel = new GUIStyle { normal = { background = ink }, padding = new RectOffset(14, 14, 12, 12) };
            row = new GUIStyle { normal = { background = dim, textColor = new Color(1f, 1f, 1f, 0.75f) }, fontSize = 15, padding = new RectOffset(10, 10, 5, 5), margin = new RectOffset(0, 0, 2, 2), richText = true };
            rowOn = new GUIStyle(row) { normal = { background = magenta, textColor = Color.white }, fontStyle = FontStyle.Bold };
            rowPicked = new GUIStyle(row) { normal = { background = Tex(new Color(0.18f, 0.95f, 1f, 0.16f)), textColor = Color.white } };
            title = new GUIStyle { fontSize = 26, fontStyle = FontStyle.Bold, normal = { textColor = Skills.Paper } };
            small = new GUIStyle { fontSize = 13, normal = { textColor = new Color(1f, 1f, 1f, 0.6f) }, wordWrap = true };
            note = new GUIStyle { fontSize = 15, normal = { textColor = new Color(1f, 1f, 1f, 0.85f) }, wordWrap = true };
            big = new GUIStyle { fontSize = 20, fontStyle = FontStyle.Bold, normal = { textColor = Skills.Cyan }, wordWrap = true };
            button = new GUIStyle { fontSize = 17, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { background = Tex(new Color(1f, 1f, 1f, 0.12f)), textColor = Color.white }, hover = { background = magenta, textColor = Color.white }, padding = new RectOffset(10, 10, 8, 8) };
        }

        static Texture2D Tex(Color c) { var t = new Texture2D(1, 1); t.SetPixel(0, 0, c); t.Apply(); return t; }

        void OnGUI()
        {
            Styles();
            float scale = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float h = 1080f, width = Screen.width / scale;

            GUILayout.BeginArea(new Rect(24, 24, 400, h - 48), panel);
            GUILayout.Label("VFX PICKER", title);
            GUILayout.Label("Up / Down slot   Left / Right effect   [ / ] sound   - / = size   Enter pick   Space replay", small);
            int done = 0; foreach (var s in slots) if (Picked(s) != null) done++;
            GUILayout.Label(done + " / " + slots.Count + " PICKED", small);
            GUILayout.Space(6);
            scroll = GUILayout.BeginScrollView(scroll);
            string lastGroup = null;
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                if (s.group != lastGroup) { GUILayout.Space(6); GUILayout.Label(s.group, small); lastGroup = s.group; }
                var p = Picked(s);
                string mark = p != null ? "  ·  " + p.name : "";
                if (GUILayout.Button((p != null ? "✓ " : "") + s.label + "<size=11>" + mark + "</size>", i == current ? rowOn : p != null ? rowPicked : row)) Select(i);
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();

            var slot = Slot;
            var cand = Candidate;
            GUILayout.BeginArea(new Rect(448, h - 214, width - 472, 190), panel);
            GUILayout.Label(slot.group + "  /  " + slot.label.ToUpperInvariant() + "     " + (slot.candidates.Count > 0 ? (slot.index + 1) + " of " + slot.candidates.Count : "no candidates") + "     size x" + Size.ToString("0.00"), small);
            GUILayout.Label(cand != null ? cand.name : "-", big);
            GUILayout.Label(slot.note, note);
            var snd = Sound;
            GUILayout.Label("SOUND   " + (snd != null ? snd.name + (slot.loopSound ? "  (loops)" : "") : "none") + "     " + (slot.sounds.Count > 0 ? (slot.soundIndex + 1) + " of " + slot.sounds.Count : ""), small);
            bool isPicked = cand != null && cand == Picked(slot);
            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("<  PREV", button, GUILayout.Width(130))) Step(-1);
            if (GUILayout.Button("REPLAY", button, GUILayout.Width(130))) Replay();
            if (GUILayout.Button("NEXT  >", button, GUILayout.Width(130))) Step(1);
            GUILayout.Space(20);
            if (GUILayout.Button("SMALLER", button, GUILayout.Width(120))) { Size /= 1.15f; Replay(); }
            if (GUILayout.Button("BIGGER", button, GUILayout.Width(120))) { Size *= 1.15f; Replay(); }
            GUILayout.Space(20);
            if (GUILayout.Button("< SOUND", button, GUILayout.Width(120))) StepSound(-1);
            if (GUILayout.Button("SOUND >", button, GUILayout.Width(120))) StepSound(1);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(isPicked ? "PICKED" : "PICK THIS", button, GUILayout.Width(200))) Pick();
            GUILayout.EndHorizontal();
            GUILayout.EndArea();

            if (Time.time < toastUntil)
                GUI.Label(new Rect(448, 24, width - 472, 40), "SAVED   " + toast, big);
        }

#if UNITY_EDITOR
        /// <summary>
        /// Copies the picks into the game's skill kit (Resources/SR_Skills): every slot's effect, its size as seen in
        /// the picker (the slot's base size times the size picked) and its sound. A slot not picked keeps the picker's
        /// default. Menu: SHIFT RUSH / Skills / Use VFX Picks In Game.
        /// </summary>
        [UnityEditor.MenuItem("SHIFT RUSH/Skills/Use VFX Picks In Game")]
        public static void ExportToKit()
        {
            var picks = UnityEditor.AssetDatabase.LoadAssetAtPath<VfxPicks>(PicksPath);
            var kit = UnityEditor.AssetDatabase.LoadAssetAtPath<SkillKit>("Assets/_ShiftRush/Resources/SR_Skills.asset");
            if (kit == null) { Debug.LogError("[VFX Picker] SR_Skills missing."); return; }
            kit.entries.Clear();
            foreach (var d in Defs())
            {
                var p = picks != null ? picks.Get(d.key) : null;
                var prefab = p != null && p.prefab != null ? p.prefab : (string.IsNullOrEmpty(d.preferred) ? null : UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(d.preferred));
                var sound = p != null ? p.sound : (string.IsNullOrEmpty(d.preferredSound) ? null : UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(d.preferredSound));
                if (p == null && sound == null && !string.IsNullOrEmpty(d.preferredSound)) sound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(d.preferredSound);
                float size = p != null ? p.scale : 1f;
                kit.entries.Add(new SkillKit.Entry { slot = d.key, prefab = prefab, scale = d.scale * size, size = size, sound = sound, loop = d.loopSound });
            }
            // Sounds the game needs that have no slot of their own.
            kit.entries.Add(new SkillKit.Entry { slot = "mine.bounce", sound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(VSND + "/SFX_Bomb_Bounce.wav") });
            UnityEditor.EditorUtility.SetDirty(kit);
            UnityEditor.AssetDatabase.SaveAssets();
            Debug.Log("[VFX Picker] " + kit.entries.Count + " slots copied into SR_Skills.");
        }
#endif

        /// <summary>Editor aid: screenshots every candidate of one slot whose name contains any of the filters (all when empty).</summary>
        public System.Collections.IEnumerator CaptureCandidates(string key, string folder, string filters, float wait)
        {
            int si = slots.FindIndex(x => x.key == key);
            if (si < 0) yield break;
            Select(si);
            var f = string.IsNullOrEmpty(filters) ? new string[0] : filters.Split(',');
            var s = slots[si];
            for (int i = 0; i < s.candidates.Count; i++)
            {
                string n = s.candidates[i].name;
                bool ok = f.Length == 0;
                foreach (var x in f) if (n.IndexOf(x, System.StringComparison.OrdinalIgnoreCase) >= 0) ok = true;
                if (!ok) continue;
                s.index = i; Replay();
                yield return new WaitForSeconds(wait);
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder, key + "_" + i.ToString("00") + "_" + n + ".png"));
                yield return new WaitForSeconds(0.3f);
            }
        }

        /// <summary>Editor aid: steps through every slot and saves a screenshot of each at its best moment.</summary>
        public System.Collections.IEnumerator CaptureAll(string folder)
        {
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i].show == Show.Screen) continue;
                Select(i);
                float wait;
                switch (slots[i].show)
                {
                    case Show.Burst: case Show.Wave: wait = 0.18f; break;
                    case Show.Projectile: wait = 0.35f; break;
                    case Show.Strike: wait = 0.25f; break;
                    case Show.Trap: wait = 1.2f; break;
                    case Show.Sound: wait = 0.2f; break;
                    default: wait = 1.2f; break;
                }
                if (slots[i].key == "shield.hit" || slots[i].key == "nitro.burst" || slots[i].key == "shock.hit" || slots[i].key == "repair.aura") wait = 0.3f;
                if (slots[i].show == Show.Lob) wait = 0.5f;
                yield return new WaitForSeconds(wait);
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder, i.ToString("00") + "_" + slots[i].key + ".png"));
                yield return new WaitForSeconds(0.3f);
            }
        }

        /// <summary>Moves a preview projectile.</summary>
        class Flyer : MonoBehaviour
        {
            public Vector3 velocity;
            public float spin; // degrees a second round the way it's flying
            void Update()
            {
                transform.position += velocity * Time.deltaTime;
                if (spin != 0f) transform.Rotate(0f, 0f, spin * Time.deltaTime, Space.Self);
            }
        }
    }
}
