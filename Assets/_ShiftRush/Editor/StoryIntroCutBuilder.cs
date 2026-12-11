using System.Collections.Generic;
using Cinemachine;
using ShiftRush.Cinematics;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using UnityEngine.UI;

namespace ShiftRush.EditorTools
{
    /// <summary>
    /// SHIFT RUSH → Story Intro → Build Cinematic Cut. Run it with StoryIntroDemo open.
    /// Builds the Timeline cut: six moving Cinemachine shots, door and car animation, revs with backfire,
    /// muffled engine through the door, ambience, music, fades, captions and the VFX.
    /// Rebuilding replaces the Timeline and the shots, so only rebuild to start the edit fresh.
    /// </summary>
    public static class StoryIntroCutBuilder
    {
        const string Folder = "Assets/_ShiftRush/Cinematics/StoryIntro";
        const string TimelinePath = Folder + "/StoryIntro_Cut.playable";
        const string RootName = "Cinematic cut";
        const float Length = 27f; // authored time; the film runs Paced(Length) seconds

        // Pacing: every time below is written on the original 27 s grid and stretched here per shot.
        // Calm shots got longer, the launch stays short. Change a "to" value to retime that section.
        static readonly Vector2[] Pace =
        {
            new(0f, 0f),        // black
            new(7.2f, 10f),     // 01 door push-in ends
            new(10.4f, 14.5f),  // 02 tyre ends
            new(13.6f, 18.5f),  // 03 exhaust ends
            new(16.5f, 22.5f),  // 04 nose ends
            new(19.3f, 25.8f),  // 05 launch ends
            new(27f, 37f),      // 06 yard reveal ends
        };

        static float Paced(float t)
        {
            for (int i = 1; i < Pace.Length; i++)
                if (t <= Pace[i].x || i == Pace.Length - 1)
                    return Mathf.LerpUnclamped(Pace[i - 1].y, Pace[i].y, (t - Pace[i - 1].x) / (Pace[i].x - Pace[i - 1].x));
            return t;
        }

        static float PaceRate(float t)
        {
            for (int i = 1; i < Pace.Length; i++)
                if (t <= Pace[i].x || i == Pace.Length - 1)
                    return (Pace[i].y - Pace[i - 1].y) / (Pace[i].x - Pace[i - 1].x);
            return 1f;
        }

        static readonly string RCCAudio = "Assets/Realistic Car Controller Pro/Audio/";

        [MenuItem("SHIFT RUSH/Story Intro/Build Cinematic Cut")]
        public static void Build()
        {
            var directorGo = GameObject.Find("Story Intro Director");
            var demo = directorGo != null ? directorGo.GetComponent<StoryIntroDemo>() : null;
            if (demo == null) { EditorUtility.DisplayDialog("Story Intro", "Open the StoryIntroDemo scene first.", "OK"); return; }
            if (GameObject.Find(RootName) != null &&
                !EditorUtility.DisplayDialog("Rebuild the cut?", "This replaces the intro Timeline and the shot cameras, and your edits to them are lost.", "Rebuild", "Cancel"))
                return;

            Ensure("Assets/_ShiftRush", "Cinematics");
            Ensure("Assets/_ShiftRush/Cinematics", "StoryIntro");

            var demoSo = new SerializedObject(demo);
            var car = (Transform)demoSo.FindProperty("car").objectReferenceValue;
            var shutter = (Transform)demoSo.FindProperty("shutter").objectReferenceValue;
            var shutterOpen = (Transform)demoSo.FindProperty("shutterOpen").objectReferenceValue;
            var engine = (StoryIntroEngine)demoSo.FindProperty("engine").objectReferenceValue;
            var output = (Camera)demoSo.FindProperty("output").objectReferenceValue;
            var helicopter = (Transform)demoSo.FindProperty("helicopter").objectReferenceValue;
            var oldShots = demoSo.FindProperty("shots");
            Renderer[] Foreground(int i)
            {
                if (oldShots == null || i >= oldShots.arraySize) return new Renderer[0];
                var arr = oldShots.GetArrayElementAtIndex(i).FindPropertyRelative("foreground");
                var list = new List<Renderer>();
                for (int k = 0; k < arr.arraySize; k++) if (arr.GetArrayElementAtIndex(k).objectReferenceValue is Renderer r) list.Add(r);
                return list.ToArray();
            }

            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject(RootName).transform;

            // Brain on the output camera: hard cuts by default, blends only where clips overlap.
            var brain = Get<CinemachineBrain>(output.gameObject);
            brain.m_DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Style.Cut, 0f);
            brain.m_UpdateMethod = CinemachineBrain.UpdateMethod.LateUpdate;

            var director = Get<PlayableDirector>(directorGo.gameObject);
            var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            AssetDatabase.DeleteAsset(TimelinePath);
            AssetDatabase.CreateAsset(timeline, TimelinePath);
            timeline.editorSettings.frameRate = 30;
            director.playableAsset = timeline;
            director.playOnAwake = false;
            director.extrapolationMode = DirectorWrapMode.Hold;
            director.timeUpdateMode = DirectorUpdateMode.GameTime;

            // ---------- focus marks ----------
            var focusBody = Mark("Focus - body", car, new Vector3(0f, -.05f, 0f));
            var focusRear = Mark("Focus - rear", car, new Vector3(0f, -.2f, -2.15f));
            var focusFront = Mark("Focus - nose", car, new Vector3(0f, -.15f, 2.1f));
            var focusReveal = Mark("Focus - yard reveal", root, new Vector3(4f, 3.2f, 46f));

            // ---------- shots ----------
            var shotsRoot = new GameObject("Shots").transform;
            shotsRoot.SetParent(root, false);
            var track = timeline.CreateTrack<CinemachineTrack>(null, "Cameras");
            director.SetGenericBinding(track, brain);
            var noise = AssetDatabase.LoadAssetAtPath<NoiseSettings>("Packages/com.unity.cinemachine/Presets/Noise/Handheld_normal_mild.asset");

            StoryIntroShot Shot(string name, float start, float end, Vector3 from, Vector3 fromLook, Vector3 to, Vector3 toLook,
                Transform lookAt, Vector2 fov, Vector2 dutch, float shake, StoryIntroDemo.Frame frame, bool heli, Renderer[] fg, float damping = .7f)
            {
                var shotGo = new GameObject(name);
                shotGo.transform.SetParent(shotsRoot, false);
                var f = new GameObject("From").transform; f.SetParent(shotGo.transform, false);
                f.SetPositionAndRotation(from, Quaternion.LookRotation(fromLook - from));
                var t = new GameObject("To").transform; t.SetParent(shotGo.transform, false);
                t.SetPositionAndRotation(to, Quaternion.LookRotation(toLook - to));
                var camGo = new GameObject("Camera"); camGo.transform.SetParent(shotGo.transform, false);
                camGo.transform.SetPositionAndRotation(f.position, f.rotation);
                var vcam = camGo.AddComponent<CinemachineVirtualCamera>();
                vcam.m_Lens = new LensSettings(fov.x, 5f, .05f, 600f, dutch.x);
                if (lookAt != null)
                {
                    vcam.LookAt = lookAt;
                    var composer = vcam.AddCinemachineComponent<CinemachineComposer>();
                    composer.m_HorizontalDamping = damping;
                    composer.m_VerticalDamping = damping;
                    composer.m_DeadZoneWidth = 0f;
                    composer.m_DeadZoneHeight = 0f;
                    composer.m_SoftZoneWidth = .8f;
                    composer.m_SoftZoneHeight = .8f;
                    composer.m_LookaheadTime = 0f;
                }
                if (noise != null && shake > 0f)
                {
                    var perlin = vcam.AddCinemachineComponent<CinemachineBasicMultiChannelPerlin>();
                    perlin.m_NoiseProfile = noise;
                    perlin.m_AmplitudeGain = shake;
                    perlin.m_FrequencyGain = .6f;
                }
                var shot = shotGo.AddComponent<StoryIntroShot>();
                shot.director = director;
                shot.cam = vcam;
                shot.from = f;
                shot.to = t;
                shot.fieldOfView = fov;
                shot.dutch = dutch;
                shot.framing = frame;
                shot.showHelicopter = heli;
                shot.foreground = fg;

                var clip = track.CreateDefaultClip();
                clip.start = Paced(start);
                clip.duration = Paced(end) - Paced(start);
                clip.displayName = name;
                var asset = (CinemachineShot)clip.asset;
                asset.DisplayName = name;
                var reference = asset.VirtualCamera;
                reference.exposedName = GUID.Generate().ToString();
                asset.VirtualCamera = reference;
                director.SetReferenceValue(reference.exposedName, vcam);
                return shot;
            }

            Vector3 door = new(0f, 2.8f, 24f), sign = new(0f, 8.8f, 24f);
            Shot("01 Haldane door - slow push in", 0f, 7.2f,
                new Vector3(-1.4f, 6.6f, 50f), sign, new Vector3(0f, 2.0f, 33.5f), door,
                null, new Vector2(30f, 36f), new Vector2(0f, 0f), .45f, StoryIntroDemo.Frame.Full, false, new Renderer[0]);
            Shot("02 Inside - tyre in the dark", 7.2f, 10.4f,
                new Vector3(2.25f, .32f, 19.5f), new Vector3(.97f, .4f, 17.5f), new Vector3(2.05f, .38f, 18.3f), new Vector3(.85f, .45f, 16.9f),
                null, new Vector2(40f, 33f), new Vector2(4f, 1.5f), .25f, StoryIntroDemo.Frame.Horizontal, false, Foreground(1));
            Shot("03 Rear - exhaust against the light", 10.4f, 13.6f,
                new Vector3(-1.9f, .34f, 10.9f), new Vector3(0f, .5f, 14f), new Vector3(-.55f, .3f, 11.5f), new Vector3(0f, .5f, 14f),
                focusRear, new Vector2(42f, 37f), new Vector2(-3f, 0f), .3f, StoryIntroDemo.Frame.Horizontal, false, new Renderer[0]);
            Shot("04 Threshold - the nose creeps out", 13.6f, 16.5f,
                new Vector3(2.7f, .42f, 26.8f), new Vector3(0f, .6f, 18.6f), new Vector3(2.3f, .5f, 28.7f), new Vector3(0f, .6f, 20f),
                focusFront, new Vector2(34f, 30f), new Vector2(0f, 0f), .3f, StoryIntroDemo.Frame.Horizontal, false, Foreground(2));
            Shot("05 Launch - whip past", 16.5f, 19.3f,
                new Vector3(4.6f, .55f, 29.5f), new Vector3(0f, .7f, 22f), new Vector3(4.9f, .7f, 31.6f), new Vector3(0f, .7f, 34f),
                focusBody, new Vector2(38f, 45f), new Vector2(6f, -4f), .55f, StoryIntroDemo.Frame.Diagonal, false, Foreground(3), .25f);
            Shot("06 Yard - helicopter reveal", 19.3f, Length,
                new Vector3(-2f, .5f, 31f), new Vector3(2f, 2f, 46f), new Vector3(-6.5f, 4.4f, 28.5f), new Vector3(4f, 3.2f, 46f),
                focusReveal, new Vector2(40f, 46f), new Vector2(0f, 0f), .5f, StoryIntroDemo.Frame.Full, true, new Renderer[0], 1.1f)
                // Crane halfway up, then hold on the yard and the city behind it.
                .move = new AnimationCurve(new Keyframe(0f, 0f, 0f, 0f), new Keyframe(.6f, 1f, 0f, 0f), new Keyframe(1f, 1f, 0f, 0f));

            // ---------- VFX ----------
            var flameMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Realistic Car Controller Pro/Materials/Particle Materials/RCCP_ExhaustFlame.mat");
            var smokeMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Realistic Car Controller Pro/Materials/Particle Materials/RCCP_Exhaust.mat");
            var dustMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_ShiftRush/Art/Studio/M_WS_Dust.mat");
            var oldFx = car.Find("Car FX"); if (oldFx != null) Object.DestroyImmediate(oldFx.gameObject);
            var fx = new GameObject("Car FX").transform; fx.SetParent(car, false);
            var flames = new List<ParticleSystem>(); var exhaustSmoke = new List<ParticleSystem>(); var tyreSmoke = new List<ParticleSystem>();
            foreach (float x in new[] { -.62f, .62f })
            {
                flames.Add(Flame(fx, new Vector3(x, -.34f, -2.36f), flameMat));
                exhaustSmoke.Add(Smoke(fx, "Exhaust smoke", new Vector3(x, -.27f, -2.36f), Quaternion.Euler(0f, 180f, 0f), smokeMat,
                    new Vector2(1.4f, 2.4f), new Vector2(.4f, .9f), new Vector2(.25f, .4f), 4f, new Color(.75f, .74f, .72f, .22f)));
            }
            var popLight = new GameObject("Backfire flash").AddComponent<Light>();
            popLight.transform.SetParent(fx, false);
            popLight.transform.localPosition = new Vector3(0f, -.2f, -2.7f);
            popLight.type = LightType.Point; popLight.color = new Color(1f, .55f, .2f); popLight.range = 4.5f; popLight.intensity = 0f; popLight.enabled = false;
            popLight.shadows = LightShadows.None;
            foreach (float x in new[] { -.97f, .97f })
                tyreSmoke.Add(Smoke(fx, "Launch tyre smoke", new Vector3(x, -.6f, -1.5f), Quaternion.Euler(-10f, 180f, 0f), smokeMat,
                    new Vector2(1.8f, 3.2f), new Vector2(.8f, 2.2f), new Vector2(.7f, 1.2f), 0f, new Color(.86f, .84f, .8f, .45f), 2.6f));
            var lights = new List<Light>();
            foreach (float x in new[] { -.72f, .72f })
            {
                var head = new GameObject(x < 0 ? "Headlight L" : "Headlight R").AddComponent<Light>();
                head.transform.SetParent(fx, false);
                head.transform.localPosition = new Vector3(x, -.02f, 2.75f);
                head.transform.localRotation = Quaternion.Euler(4f, 0f, 0f);
                head.type = LightType.Spot; head.spotAngle = 54f; head.innerSpotAngle = 26f; head.range = 22f;
                head.color = new Color(.86f, .92f, 1f); head.intensity = 0f; head.shadows = LightShadows.None;
                lights.Add(head);
            }
            var doorDust = Smoke(root, "Shutter dust fall", new Vector3(0f, 5.35f, 24.25f), Quaternion.Euler(90f, 0f, 0f), dustMat,
                new Vector2(2.5f, 4f), new Vector2(.05f, .3f), new Vector2(.04f, .12f), 30f, new Color(1f, .9f, .75f, .8f), 1f, .25f, new Vector3(8f, .3f, .2f));
            var dm = doorDust.main; dm.loop = false; dm.duration = 4.5f; dm.playOnAwake = false;
            var puff = Smoke(doorDust.transform, "Threshold puff", Vector3.zero, Quaternion.identity, smokeMat,
                new Vector2(1.5f, 2.6f), new Vector2(.3f, .9f), new Vector2(.6f, 1.2f), 0f, new Color(.8f, .74f, .66f, .35f), 2.2f, 0f, new Vector3(8f, .1f, .4f));
            puff.transform.position = new Vector3(0f, .1f, 24.4f);
            puff.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var pm = puff.main; pm.loop = false; pm.playOnAwake = false;
            var pe = puff.emission; pe.SetBursts(new[] { new ParticleSystem.Burst(0f, 26) });
            Vector3 heliGround = helicopter != null ? new Vector3(helicopter.position.x, .05f, helicopter.position.z) : new Vector3(7.4f, .05f, 52.4f);
            var wash = Smoke(root, "Helicopter downwash", heliGround, Quaternion.Euler(90f, 0f, 0f), smokeMat,
                new Vector2(1.6f, 2.8f), new Vector2(6f, 10f), new Vector2(1.2f, 2.4f), 34f, new Color(.82f, .72f, .6f, .28f), 3f, 0f, Vector3.zero, true);
            var wm = wash.main; wm.prewarm = true;

            // ---------- sound ----------
            var engineSo = new SerializedObject(engine);
            var idle = (AudioSource)engineSo.FindProperty("idle").objectReferenceValue;
            var rev = (AudioSource)engineSo.FindProperty("rev").objectReferenceValue;
            var ignition = Source(engine.transform, "Ignition", null, idle != null ? idle.spatialBlend : .4f, false);
            var popper = Source(fx, "Exhaust pops", null, .6f, false);
            popper.transform.localPosition = new Vector3(0f, -.25f, -2.5f);
            var muffles = new List<AudioLowPassFilter>();
            foreach (var s in new[] { idle, rev, ignition, popper })
                if (s != null) muffles.Add(Get<AudioLowPassFilter>(s.gameObject));
            engineSo.FindProperty("popSource").objectReferenceValue = popper;
            Assign(engineSo.FindProperty("pops"), new Object[] { Clip("Exhaust/Exhaust_Fire1.wav"), Clip("Exhaust/Exhaust_Fire2.wav"), Clip("Exhaust/Exhaust_Fire3.wav"), Clip("Exhaust/Exhaust_Fire4.wav") });
            Assign(engineSo.FindProperty("flames"), flames.ToArray());
            Assign(engineSo.FindProperty("smoke"), exhaustSmoke.ToArray());
            Assign(engineSo.FindProperty("muffles"), muffles.ToArray());
            engineSo.FindProperty("popLight").objectReferenceValue = popLight;
            engineSo.FindProperty("ignition").floatValue = 0f;
            engineSo.FindProperty("throttle").floatValue = 0f;
            engineSo.ApplyModifiedPropertiesWithoutUndo();

            var sound = new GameObject("Sound").transform; sound.SetParent(root, false);
            var motor = Source(sound, "Shutter motor", Clip("Engine/Engine_Generic_Low.wav"), .85f, true);
            motor.transform.position = new Vector3(0f, 5.5f, 24.2f); motor.volume = 0f; motor.minDistance = 4f; motor.maxDistance = 40f;
            var rotor = Source(sound, "Helicopter rotor", Clip("Engine/Engine_Bus_Low.wav"), 1f, true);
            rotor.transform.position = helicopter != null ? helicopter.position : new Vector3(7.4f, 7f, 52f);
            rotor.pitch = .42f; rotor.rolloffMode = AudioRolloffMode.Linear; rotor.minDistance = 10f; rotor.maxDistance = 75f;
            var gen = Source(sound, "Generator hum", Clip("Engine/Engine_Generic_Idle.wav"), 1f, true);
            gen.transform.position = new Vector3(21f, .8f, 27f); gen.pitch = .6f; gen.volume = .3f; gen.playOnAwake = true;
            gen.rolloffMode = AudioRolloffMode.Linear; gen.minDistance = 2f; gen.maxDistance = 16f;

            demoSo.FindProperty("timeline").objectReferenceValue = director;
            demoSo.FindProperty("brain").objectReferenceValue = brain;
            Assign(demoSo.FindProperty("wheelSmoke"), tyreSmoke.ToArray());
            demoSo.FindProperty("doorMotor").objectReferenceValue = motor;
            demoSo.FindProperty("doorStartClunk").objectReferenceValue = Clip("Impact/Impact2.wav");
            demoSo.FindProperty("doorTopClunk").objectReferenceValue = Clip("Impact/Impact4.wav");
            demoSo.FindProperty("doorDust").objectReferenceValue = doorDust;
            demoSo.FindProperty("rotorSound").objectReferenceValue = rotor;
            demoSo.ApplyModifiedPropertiesWithoutUndo();

            // ---------- screen: fade, caption, title ----------
            var matte = directorGo.transform.Find("Cinematic Matte");
            var font = Object.FindFirstObjectByType<TextMeshPro>()?.font;
            foreach (var n in new[] { "Fade to black", "Location caption", "Title card", "Radio talk" }) { var o = matte.Find(n); if (o != null) Object.DestroyImmediate(o.gameObject); }
            var fade = new GameObject("Fade to black", typeof(RectTransform)).AddComponent<Image>();
            fade.transform.SetParent(matte, false); Stretch(fade.rectTransform);
            fade.color = new Color(0f, 0f, 0f, 0f); fade.raycastTarget = false;
            var caption = Group(matte, "Location caption");
            var captionRect = (RectTransform)caption.transform;
            captionRect.anchorMin = captionRect.anchorMax = captionRect.pivot = new Vector2(0f, 0f);
            captionRect.anchoredPosition = new Vector2(110f, 120f); captionRect.sizeDelta = new Vector2(900f, 160f);
            var rule = new GameObject("Rule", typeof(RectTransform)).AddComponent<Image>();
            rule.transform.SetParent(caption.transform, false);
            rule.rectTransform.anchorMin = rule.rectTransform.anchorMax = rule.rectTransform.pivot = new Vector2(0f, 1f);
            rule.rectTransform.sizeDelta = new Vector2(64f, 4f); rule.color = new Color(.95f, .45f, .15f); rule.raycastTarget = false;
            Text(caption.transform, "Text", "<b>COUNTY LINE DOCKS</b>\n<size=55%><color=#F0A060>YARD 13   ·   18:14</color></size>",
                font, 44f, TextAlignmentOptions.BottomLeft, 6f, new Vector2(0f, -16f));
            var title = Group(matte, "Title card");
            Stretch((RectTransform)title.transform);
            var band = new GameObject("Shade", typeof(RectTransform)).AddComponent<Image>();
            band.transform.SetParent(title.transform, false);
            band.rectTransform.anchorMin = new Vector2(0f, .5f); band.rectTransform.anchorMax = new Vector2(1f, .5f);
            band.rectTransform.sizeDelta = new Vector2(0f, 300f); band.color = new Color(0f, 0f, 0f, .45f); band.raycastTarget = false;
            Text(title.transform, "Title", "<b>GRIP PRO</b>", font, 150f, TextAlignmentOptions.Center, 10f, new Vector2(0f, 30f));
            Text(title.transform, "Subtitle", "CHANNEL  13", font, 38f, TextAlignmentOptions.Center, 30f, new Vector2(0f, -70f)).color = new Color(.95f, .5f, .18f);

            // ---------- radio talk: Slim on Channel 13, random lines each play ----------
            var radioGroup = Group(matte, "Radio talk");
            var radioRect = (RectTransform)radioGroup.transform;
            radioRect.anchorMin = radioRect.anchorMax = radioRect.pivot = new Vector2(.5f, 0f);
            radioRect.anchoredPosition = new Vector2(0f, 150f); radioRect.sizeDelta = new Vector2(1500f, 110f);
            var speaker = Text(radioGroup.transform, "Speaker", "", font, 24f, TextAlignmentOptions.Top, 8f, Vector2.zero);
            speaker.color = new Color(.96f, .94f, .9f, .85f);
            var line = Text(radioGroup.transform, "Line", "", null, 38f, TextAlignmentOptions.Bottom, 1f, Vector2.zero);
            line.fontStyle = FontStyles.Italic;
            var radioGo = new GameObject("Radio voice"); radioGo.transform.SetParent(root, false);
            var radioSource = radioGo.AddComponent<AudioSource>();
            radioSource.playOnAwake = false; radioSource.spatialBlend = 0f;
            radioGo.AddComponent<AudioHighPassFilter>().cutoffFrequency = 450f;
            radioGo.AddComponent<AudioLowPassFilter>().cutoffFrequency = 3800f;
            radioGo.AddComponent<AudioDistortionFilter>().distortionLevel = .35f;
            var radio = Get<StoryIntroRadio>(directorGo.gameObject);
            radio.director = director; radio.talk = IntroTalkAsset();
            radio.group = radioGroup; radio.speakerLabel = speaker; radio.body = line;
            radio.radio = radioSource;
            radio.keyIn = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Heat - Complete Modern UI/Audio/Click.wav");
            EditorUtility.SetDirty(radio);

            // ---------- animation tracks ----------
            var carClip = NewClip("Picture car - drive and revs");
            Vector3 cp = car.localPosition;
            Curve(carClip, "", typeof(Transform), "m_LocalPosition.x", K(0f, cp.x), K(Length, cp.x));
            Curve(carClip, "", typeof(Transform), "m_LocalPosition.y", K(0f, cp.y), K(Length, cp.y));
            Curve(carClip, "", typeof(Transform), "m_LocalPosition.z",
                K(0f, cp.z), K(13.6f, cp.z), K(16.5f, cp.z + 3.8f, 2.6f), K(19.3f, cp.z + 19.8f, 8.8f), K(21.6f, cp.z + 29.8f), K(Length, cp.z + 29.8f));
            string enginePath = AnimationUtility.CalculateTransformPath(engine.transform, car);
            Curve(carClip, enginePath, typeof(StoryIntroEngine), "ignition", Step(0f, 0f), Step(1.35f, 0f), K(1.9f, 1f), K(Length, 1f));
            Curve(carClip, enginePath, typeof(StoryIntroEngine), "throttle",
                K(0f, 0f), K(3.8f, .04f), K(4.15f, .7f), K(4.45f, .06f),
                K(5.4f, .05f), K(5.8f, .95f), K(6.15f, .95f), K(6.35f, .05f),
                K(8.4f, .05f), K(8.75f, 1f), K(9.1f, 1f), K(9.3f, .08f),
                K(10.9f, .05f), K(11.25f, 1f), K(11.6f, 1f), K(11.75f, .08f),
                K(12.3f, .08f), K(12.48f, .8f), K(12.62f, .1f), K(12.85f, .78f), K(13f, .1f),
                K(13.6f, .22f), K(16.3f, .26f), K(16.5f, 1f), K(18.05f, 1f), K(18.2f, .3f), K(18.45f, 1f), K(19.5f, 1f),
                K(20.2f, .35f), K(21f, .1f), K(Length, .06f));
            foreach (var l in lights)
            {
                string p = AnimationUtility.CalculateTransformPath(l.transform, car);
                Curve(carClip, p, typeof(Light), "m_Intensity", Step(0f, 0f), Step(8.74f, 0f), Step(8.8f, 3f), Step(8.86f, .6f), Step(8.94f, 2.6f), Step(9.02f, .9f), K(9.15f, 3f), K(Length, 3f));
            }
            AddAnim(timeline, director, "Picture car (drive, throttle, headlights)", Animator(car.gameObject), carClip);

            var doorClip = NewClip("Shutter - lift");
            Vector3 sp = shutter.localPosition;
            Vector3 openLocal = shutter.parent != null ? shutter.parent.InverseTransformPoint(shutterOpen.position) : shutterOpen.position;
            Curve(doorClip, "", typeof(Transform), "m_LocalPosition.x", K(0f, sp.x), K(Length, sp.x));
            Curve(doorClip, "", typeof(Transform), "m_LocalPosition.y", K(0f, sp.y), K(7.6f, sp.y), K(7.85f, sp.y + .06f), K(8.1f, sp.y + .05f), K(12.4f, openLocal.y), K(Length, openLocal.y));
            Curve(doorClip, "", typeof(Transform), "m_LocalPosition.z", K(0f, sp.z), K(Length, sp.z));
            AddAnim(timeline, director, "Shutter (opening)", Animator(shutter.gameObject), doorClip);

            var screenClip = NewClip("Screen - fade and titles");
            Curve(screenClip, "Cinematic Matte/Fade to black", typeof(Image), "m_Color.a", K(0f, 1f), K(2.6f, 1f), K(4.8f, 0f), K(25.2f, 0f), K(26.4f, 1f), K(Length, 1f));
            Curve(screenClip, "Cinematic Matte/Location caption", typeof(CanvasGroup), "m_Alpha", K(0f, 0f), K(3.4f, 0f), K(4.3f, 1f), K(6.3f, 1f), K(6.9f, 0f), K(Length, 0f));
            Curve(screenClip, "Cinematic Matte/Title card", typeof(CanvasGroup), "m_Alpha", K(0f, 0f), K(22.6f, 0f), K(23.6f, 1f), K(Length, 1f));
            AddAnim(timeline, director, "Screen (fade, caption, title)", Animator(directorGo), screenClip);

            // ---------- audio tracks ----------
            Audio(timeline, director, "Ambience - wind", null, Clip("Vehicle/Vehicle_Wind.wav"), 0f, Length, .55f, 2.6f, 1.2f, true);
            Audio(timeline, director, "Engine - starter (muffled by the door)", ignition, AssetDatabase.LoadAssetAtPath<AudioClip>(RCCAudio + "Engine/Engine_Start.WAV"), .9f, 0f, 1f, 0f, 0f, false);
            var sfx = timeline.CreateTrack<AudioTrack>(null, "Car SFX - turbo, gear, brakes");
            Place(sfx, Clip("Turbo/Turbo_Blow1.wav"), 11.8f, .8f);
            Place(sfx, Clip("Gearbox/Gearbox_Shifting1.WAV"), 18.12f, .9f);
            Place(sfx, Clip("Turbo/Turbo_Blow2.wav"), 18.2f, .7f);
            var brake = Place(sfx, Clip("Vehicle/Vehicle_Brakes.wav"), 20.3f, .5f); if (brake != null) { brake.duration = 1.4f; brake.easeOutDuration = .5f; }
            var music = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_ShiftRush/Resources/Audio/Music/furious-fass-main-version-24599-01-26.mp3");
            if (music != null)
            {
                var m = Audio(timeline, director, "Music - drops on the launch", null, music, 16.45f, Length, .8f, .05f, 1.8f, false);
                m.clipIn = Onset(music);
            }

            var legacy = GameObject.Find("Editable shot cameras");
            if (legacy != null) legacy.SetActive(false);

            EditorUtility.SetDirty(timeline);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(directorGo.scene);
            Selection.activeObject = director.gameObject;
            Debug.Log("[Story Intro] Cinematic cut built. Window → Sequencing → Timeline, select Story Intro Director to edit.");
        }

        // ---------- helpers ----------
        static void Ensure(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
        }

        static Transform Mark(string name, Transform parent, Vector3 pos)
        {
            var old = parent.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            if (parent.parent == null && parent.name == RootName) t.position = pos; else t.localPosition = pos;
            return t;
        }

        static ParticleSystem Flame(Transform parent, Vector3 local, Material mat)
        {
            var go = new GameObject("Backfire flame");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 1f; main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.06f, .12f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(5f, 9f);
            main.startSize = new ParticleSystem.MinMaxCurve(.3f, .55f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, .55f, .15f), new Color(1f, .85f, .45f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 80;
            var em = ps.emission; em.rateOverTime = 0f;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 4f; shape.radius = .02f;
            var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, .2f));
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, .35f, .1f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = .06f; r.lengthScale = 1.4f;
            ps.Play();
            return ps;
        }

        static ParticleSystem Smoke(Transform parent, string name, Vector3 pos, Quaternion rot, Material mat, Vector2 life, Vector2 speed, Vector2 size,
            float rate, Color color, float grow = 2.5f, float gravity = -.04f, Vector3 box = default, bool ring = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.duration = 5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = color;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 300;
            var em = ps.emission; em.rateOverTime = rate;
            var shape = ps.shape;
            if (ring) { shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = 1.2f; shape.radiusThickness = 0f; }
            else if (box != default) { shape.shapeType = ParticleSystemShapeType.Box; shape.scale = box; }
            else { shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 18f; shape.radius = .05f; }
            var limit = ps.limitVelocityOverLifetime; limit.enabled = true; limit.limit = .4f; limit.dampen = ring ? .08f : .15f;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(grow, AnimationCurve.EaseInOut(0f, 1f / grow, 1f, 1f));
            var rotl = ps.rotationOverLifetime; rotl.enabled = true; rotl.z = new ParticleSystem.MinMaxCurve(-.6f, .6f);
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .15f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.sortingFudge = 2f;
            ps.Play();
            return ps;
        }

        static AudioSource Source(Transform parent, string name, AudioClip clip, float spatial, bool loop)
        {
            var old = parent.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var s = go.AddComponent<AudioSource>();
            s.clip = clip; s.loop = loop; s.playOnAwake = false; s.spatialBlend = spatial; s.dopplerLevel = 0f;
            return s;
        }

        static AudioClip Clip(string rel) => AssetDatabase.LoadAssetAtPath<AudioClip>(RCCAudio + rel);

        static void Assign(SerializedProperty array, Object[] items)
        {
            array.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }

        static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        }

        static CanvasGroup Group(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var g = go.AddComponent<CanvasGroup>();
            g.alpha = 0f; g.interactable = false; g.blocksRaycasts = false;
            return g;
        }

        static TextMeshProUGUI Text(Transform parent, string name, string text, TMP_FontAsset font, float size, TextAlignmentOptions align, float spacing, Vector2 offset)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.text = text; t.fontSize = size; t.alignment = align; t.characterSpacing = spacing;
            t.color = new Color(.96f, .94f, .9f); t.raycastTarget = false; t.enableWordWrapping = false;
            var r = t.rectTransform; Stretch(r); r.anchoredPosition = offset;
            return t;
        }

        static AnimationClip NewClip(string name)
        {
            string path = Folder + "/" + name + ".anim";
            AssetDatabase.DeleteAsset(path);
            var clip = new AnimationClip { name = name, frameRate = 30f };
            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }

        const string TalkPath = Folder + "/IntroTalk_Haldane.asset";

        /// <summary>The talk lives in its own asset, so rebuilding the cut never wipes your lines.</summary>
        static IntroTalk IntroTalkAsset()
        {
            var talk = AssetDatabase.LoadAssetAtPath<IntroTalk>(TalkPath);
            if (talk != null) return talk;
            talk = ScriptableObject.CreateInstance<IntroTalk>();
            IntroTalk.Beat Beat(string note, float at, float hold, params string[] lines)
            {
                var b = new IntroTalk.Beat { note = note, at = at, hold = hold };
                foreach (var l in lines) b.pool.Add(new IntroTalk.Line { text = l });
                talk.beats.Add(b);
                return b;
            }
            Beat("Cold open, over black", .8f, 2.2f,
                "Channel 13. The frequency they still can't find.",
                "Evening, {TRACK}. Slim here. Lock your doors.",
                "This is Channel 13. If the cops are listening, hi.",
                "Two hundred copies of this app and not one trace. Evening.");
            Beat("The race, as the shutter lifts", 10.6f, 2.4f,
                "Tonight's run starts at Yard 13 and ends where I say it ends.",
                "{TRACK} tonight. Docks, overpass, and no brakes worth mentioning.",
                "Rules are simple. First across the line gets paid. Second gets a tow.",
                "Fresh rain on {TRACK}. Somebody is kissing a wall tonight.");
            Beat("The rival, on the exhaust", 15f, 2.2f,
                "{RIVAL} is already on the grid. Says you won't see the first corner.",
                "{RIVAL} paid good money to race you. Don't make it cheap.",
                "Message from {RIVAL}. Bring a tow truck.",
                "Chat is betting on {RIVAL}. Change their minds.");
            Beat("Last word before the launch", 19.2f, 1.8f,
                "Door's open. Show me something.",
                "Cameras are rolling. Don't stall it.",
                "Whole city is watching. Go.",
                "We're live in three, two...");
            Beat("After the launch, on the yard", 26.6f, 2.4f,
                "Now that is how you leave a building.",
                "Somebody tell Haldane his yard is on fire.",
                "Chopper's hot. Get in, we have a race.",
                "Ha. Chat just doubled. Keep it coming.");
            AssetDatabase.CreateAsset(talk, TalkPath);
            return talk;
        }

        static Keyframe K(float t, float v, float slope = 0f) => new(Paced(t), v, slope / PaceRate(t), slope / PaceRate(t));
        static Keyframe Step(float t, float v) => new(Paced(t), v, float.PositiveInfinity, float.PositiveInfinity);

        static void Curve(AnimationClip clip, string path, System.Type type, string prop, params Keyframe[] keys)
        {
            var curve = new AnimationCurve(keys);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, type, prop), curve);
            EditorUtility.SetDirty(clip);
        }

        static Animator Animator(GameObject go) => Get<Animator>(go);
        static T Get<T>(GameObject go) where T : Component { var c = go.GetComponent<T>(); return c != null ? c : go.AddComponent<T>(); }

        static void AddAnim(TimelineAsset timeline, PlayableDirector director, string name, Animator target, AnimationClip clip)
        {
            var track = timeline.CreateTrack<AnimationTrack>(null, name);
            track.trackOffset = TrackOffset.ApplyTransformOffsets;
            track.position = Vector3.zero;
            track.rotation = Quaternion.identity;
            var c = track.CreateClip(clip);
            c.start = 0;
            c.duration = Paced(Length);
            c.displayName = clip.name;
            if (c.asset is AnimationPlayableAsset a) { a.removeStartOffset = false; a.applyFootIK = false; }
            director.SetGenericBinding(track, target);
            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssetIfDirty(clip);
        }

        static TimelineClip Audio(TimelineAsset timeline, PlayableDirector director, string name, AudioSource bind, AudioClip clip,
            float start, float end, float volume, float easeIn, float easeOut, bool loop)
        {
            var track = timeline.CreateTrack<AudioTrack>(null, name);
            if (bind != null) director.SetGenericBinding(track, bind);
            var c = Place(track, clip, start, volume);
            if (c == null) return null;
            if (end > start) c.duration = Paced(end) - Paced(start);
            if (c.asset is AudioPlayableAsset a) a.loop = loop;
            c.easeInDuration = easeIn;
            c.easeOutDuration = easeOut;
            return c;
        }

        static TimelineClip Place(AudioTrack track, AudioClip clip, float start, float volume)
        {
            if (clip == null) { Debug.LogWarning("[Story Intro] Missing audio clip on " + track.name); return null; }
            var c = track.CreateClip(clip);
            c.start = Paced(start);
            var so = new SerializedObject(c.asset);
            var vol = so.FindProperty("m_ClipProperties.volume");
            if (vol != null) { vol.floatValue = volume; so.ApplyModifiedPropertiesWithoutUndo(); }
            return c;
        }

        /// <summary>Finds where the music first gets loud, so the drop lands on the launch.</summary>
        static double Onset(AudioClip clip)
        {
            if (clip.loadType != AudioClipLoadType.DecompressOnLoad || !clip.LoadAudioData()) return 0;
            int ch = clip.channels, rate = clip.frequency, window = rate / 10;
            var data = new float[clip.samples * ch];
            if (!clip.GetData(data, 0)) return 0;
            int blocks = clip.samples / window;
            var rms = new float[blocks];
            float max = 0f;
            for (int b = 0; b < blocks; b++)
            {
                double sum = 0;
                for (int i = b * window * ch; i < (b + 1) * window * ch; i++) sum += data[i] * data[i];
                rms[b] = Mathf.Sqrt((float)(sum / (window * ch)));
                max = Mathf.Max(max, rms[b]);
            }
            for (int b = 0; b < blocks; b++)
                if (rms[b] > max * .7f) return Mathf.Max(0f, b * .1f - .05f);
            return 0;
        }
    }
}
