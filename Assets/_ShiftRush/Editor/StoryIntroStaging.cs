using System;
using System.Linq;
using ShiftRush.Cinematics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ShiftRush.EditorTools
{
    /// <summary>Authors the scene-only bay, picture car finish and departure timing.</summary>
    public static class StoryIntroStaging
    {
        const string ScenePath = "Assets/_ShiftRush/Scenes/StoryIntroDemo.unity";
        const string Art = "Assets/_ShiftRush/Art/StoryIntro";
        const string StageName = "Picture bay - reflections and practicals";
        const string EngineDir = "Assets/Realistic Car Controller Pro/Audio/Engine/";

        [MenuItem("SHIFT RUSH/Story Intro/Apply Picture Bay")]
        public static void ApplyOpenScene() => Apply(SceneManager.GetActiveScene());

        [MenuItem("SHIFT RUSH/Story Intro/Bake Picture Car Reflections")]
        public static void BakeOpenScene() => BakeReflections(SceneManager.GetActiveScene());

        public static void Apply(Scene scene)
        {
            if (!scene.IsValid() || scene.path != ScenePath)
                throw new InvalidOperationException("Open StoryIntroDemo before applying the picture bay.");
            var roots = scene.GetRootGameObjects();
            if (roots.Any(root => root.name == StageName))
                throw new InvalidOperationException("The picture bay already exists. Edit it and the director in the scene.");
            var director = roots.Select(root => root.GetComponent<StoryIntroDemo>()).FirstOrDefault(x => x != null);
            if (director == null) throw new InvalidOperationException("Missing Story Intro Director.");
            var config = new SerializedObject(director);
            var car = Read<Transform>(config, "car");
            var shutter = Read<Transform>(config, "shutter");
            var open = Read<Transform>(config, "shutterOpen");
            var helicopter = Read<Transform>(config, "helicopter");
            Vector3 threshold = shutter.position;
            var rig = Group(StageName, null, threshold);
            SceneManager.MoveGameObjectToScene(rig.gameObject, scene);
            rig.rotation = shutter.parent.rotation;

            var body = car.GetComponentsInChildren<MeshRenderer>()
                .FirstOrDefault(renderer => renderer.name == "Body");
            if (body == null || body.sharedMaterial == null)
                throw new InvalidOperationException("The picture car needs a visible Body mesh.");
            var coat = Paint(body.sharedMaterial);
            var slots = body.sharedMaterials;
            slots[0] = coat;
            body.sharedMaterials = slots;
            body.reflectionProbeUsage = ReflectionProbeUsage.BlendProbesAndSkybox;

            BuildBay(rig);
            var probe = Probe("Bay reflections", rig, new Vector3(0, 1.62f, -5.0f), new Vector3(8.3f, 4.4f, 12.5f), 5);
            Probe("Apron reflections", rig, new Vector3(0, 1.95f, 6.4f), new Vector3(12f, 6f, 15f), 4);
            var lighting = roots.SelectMany(root => root.GetComponentsInChildren<StoryIntroLighting>())
                .FirstOrDefault();
            if (lighting != null)
            {
                var settings = new SerializedObject(lighting);
                settings.FindProperty("bayReflections").objectReferenceValue = probe;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
            else probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;

            float roofHeight = body.bounds.max.y - threshold.y;
            float overhead = Mathf.Max(1.78f, roofHeight + .32f);
            open.position = shutter.position + Vector3.up * (overhead + .28f);
            helicopter.position += rig.forward * 4.4f + rig.right * .8f - Vector3.up * 1.05f;
            config.FindProperty("clearanceBeforeRoll").floatValue = overhead;
            config.FindProperty("doorDelay").floatValue = 2.65f;
            config.FindProperty("doorSeconds").floatValue = 5.8f;
            config.FindProperty("carDelay").floatValue = 6.85f;
            config.FindProperty("carSeconds").floatValue = 12.4f;
            config.FindProperty("engine").objectReferenceValue = Engine(car);

            var shots = config.FindProperty("shots");
            float[] timing = { 4.7f, 3.9f, 2.15f, 2.45f, 6.2f };
            for (int i = 0; i < Mathf.Min(timing.Length, shots.arraySize); i++)
                shots.GetArrayElementAtIndex(i).FindPropertyRelative("seconds").floatValue = timing[i];
            if (shots.arraySize > 0)
                shots.GetArrayElementAtIndex(shots.arraySize - 1).FindPropertyRelative("showHelicopter").boolValue = true;
            config.ApplyModifiedPropertiesWithoutUndo();
            TuneDaylight(scene);
            BakeReflections(scene);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
        }

        static void TuneDaylight(Scene scene)
        {
            var roots = scene.GetRootGameObjects();
            var exterior = roots.First(root => root.name == "Opening and apron").transform;
            var sun = exterior.Find("Low warm daylight").GetComponent<Light>();
            sun.transform.rotation = Quaternion.LookRotation(new Vector3(.31f, -.19f, -1f));
            sun.color = new Color(1f, .82f, .65f);
            sun.intensity = 3.05f;
            sun.shadowStrength = .90f;
            var lighting = roots.SelectMany(root => root.GetComponentsInChildren<StoryIntroLighting>()).First();
            var settings = new SerializedObject(lighting);
            var spill = settings.FindProperty("spill");
            var key = spill.GetArrayElementAtIndex(0);
            var sunThroughDoor = (Light)key.FindPropertyRelative("light").objectReferenceValue;
            sunThroughDoor.innerSpotAngle = 43f;
            sunThroughDoor.spotAngle = 65f;
            sunThroughDoor.color = new Color(1f, .79f, .60f);
            key.FindPropertyRelative("open").floatValue = 68f;
            var warmReturn = spill.GetArrayElementAtIndex(1);
            var returnLight = (Light)warmReturn.FindPropertyRelative("light").objectReferenceValue;
            returnLight.color = new Color(1f, .68f, .44f);
            warmReturn.FindPropertyRelative("open").floatValue = 44f;

            if (lighting.transform.Find("Broad floor bounce") == null)
            {
                var root = Group("Broad floor bounce", lighting.transform, new Vector3(.8f, .34f, -2.1f));
                var fill = root.gameObject.AddComponent<Light>();
                fill.type = LightType.Spot;
                root.localRotation = Quaternion.LookRotation(new Vector3(-.24f, .18f, -1f));
                fill.color = new Color(1f, .79f, .60f);
                fill.spotAngle = 100f;
                fill.innerSpotAngle = 67f;
                fill.range = 13f;
                fill.intensity = 0f;
                fill.shadows = LightShadows.None;
                int i = spill.arraySize;
                spill.arraySize = i + 1;
                var bounce = spill.GetArrayElementAtIndex(i);
                bounce.FindPropertyRelative("light").objectReferenceValue = fill;
                bounce.FindPropertyRelative("closed").floatValue = 0f;
                bounce.FindPropertyRelative("open").floatValue = 43f;
                bounce.FindPropertyRelative("startAt").floatValue = .16f;
            }
            settings.ApplyModifiedPropertiesWithoutUndo();
            PracticalMaterial();
            EditorSceneManager.MarkSceneDirty(scene);
        }

        public static void BakeReflections(Scene scene)
        {
            if (!scene.IsValid() || scene.path != ScenePath || scene != SceneManager.GetActiveScene())
                throw new InvalidOperationException("Open StoryIntroDemo before baking its reflections.");
            var roots = scene.GetRootGameObjects();
            var director = roots.Select(root => root.GetComponent<StoryIntroDemo>()).FirstOrDefault(x => x != null);
            var lighting = roots.SelectMany(root => root.GetComponentsInChildren<StoryIntroLighting>()).FirstOrDefault();
            var stage = roots.FirstOrDefault(root => root.name == StageName);
            if (director == null || lighting == null || stage == null)
                throw new InvalidOperationException("The intro needs its director, workshop look and picture bay.");

            var serialized = new SerializedObject(director);
            var car = Read<Transform>(serialized, "car");
            var shutter = Read<Transform>(serialized, "shutter");
            var open = Read<Transform>(serialized, "shutterOpen");
            var bay = stage.transform.Find("Bay reflections").GetComponent<ReflectionProbe>();
            var apron = stage.transform.Find("Apron reflections").GetComponent<ReflectionProbe>();
            var data = new SerializedObject(lighting);
            var spill = data.FindProperty("spill");
            var gains = Enumerable.Range(0, spill.arraySize).Select(i =>
            {
                var entry = spill.GetArrayElementAtIndex(i);
                var light = (Light)entry.FindPropertyRelative("light").objectReferenceValue;
                return (light, original: light != null ? light.intensity : 0f, target: entry.FindPropertyRelative("open").floatValue);
            }).ToArray();
            bool shown = car.gameObject.activeSelf;
            Vector3 closed = shutter.position;
            Texture closeCapture, openCapture, apronCapture;
            try
            {
                car.gameObject.SetActive(false);
                closeCapture = Capture(bay, "Bay - shutter closed");
                shutter.position = open.position;
                foreach (var gain in gains)
                    if (gain.light != null) gain.light.intensity = gain.target;
                openCapture = Capture(bay, "Bay - sunlight");
                apronCapture = Capture(apron, "Apron - yard");
            }
            finally
            {
                shutter.position = closed;
                car.gameObject.SetActive(shown);
                foreach (var gain in gains)
                    if (gain.light != null) gain.light.intensity = gain.original;
            }

            bay.mode = ReflectionProbeMode.Custom;
            bay.customBakedTexture = closeCapture;
            apron.mode = ReflectionProbeMode.Custom;
            apron.customBakedTexture = apronCapture;
            data.FindProperty("bayReflections").objectReferenceValue = bay;
            data.FindProperty("closedReflection").objectReferenceValue = closeCapture;
            data.FindProperty("openReflection").objectReferenceValue = openCapture;
            data.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
        }

        static Texture Capture(ReflectionProbe probe, string name)
        {
            string path = Art + "/" + name + ".exr";
            var mode = probe.mode;
            try
            {
                probe.mode = ReflectionProbeMode.Baked;
                if (!Lightmapping.BakeReflectionProbe(probe, path))
                    throw new InvalidOperationException("Could not bake " + name + ".");
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var texture = AssetDatabase.LoadAssetAtPath<Texture>(path);
                return texture != null ? texture : throw new InvalidOperationException("Missing reflection capture " + name);
            }
            finally
            {
                probe.mode = mode;
            }
        }

        static Material Paint(Material source)
        {
            string path = Art + "/Picture car clear coat.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;

            var shader = Shader.Find("Universal Render Pipeline/Complex Lit");
            if (shader == null) throw new InvalidOperationException("Missing URP Complex Lit.");
            material = new Material(source) { shader = shader };
            material.SetFloat("_Metallic", .42f);
            material.SetFloat("_Smoothness", .68f);
            material.SetFloat("_ClearCoat", 1f);
            material.SetFloat("_ClearCoatMask", .92f);
            material.SetFloat("_ClearCoatSmoothness", .92f);
            material.SetFloat("_EnvironmentReflections", 1f);
            material.SetFloat("_GlossyReflections", 1f);
            material.SetFloat("_SpecularHighlights", 1f);
            material.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            material.DisableKeyword("_GLOSSYREFLECTIONS_OFF");
            material.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
            material.EnableKeyword("_CLEARCOAT");
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static void BuildBay(Transform rig)
        {
            var architecture = Group("Bay walls and ceiling", rig, Vector3.zero);
            var wall = Mat("Picture bay walls", new Color(.10f, .114f, .136f), .29f);
            var steel = Mat("Picture bay steelwork", new Color(.12f, .135f, .15f), .42f);
            var rubber = Mat("Picture bay bumper rail", new Color(.033f, .039f, .052f), .26f);
            var red = Mat("Picture bay tool red", new Color(.39f, .056f, .038f), .50f);
            var pale = PracticalMaterial();

            const float halfWidth = 4.4f;
            Box("Lower roof", architecture, new Vector3(0, 4.22f, -7.65f), new Vector3(9f, .25f, 15.3f), wall);
            Box("Back wall", architecture, new Vector3(0, 2.03f, -15.3f), new Vector3(9f, 4.1f, .22f), wall);
            foreach (int side in new[] { -1, 1 })
            {
                float x = halfWidth * side;
                Box("Workshop side wall", architecture, new Vector3(x, 2.04f, -7.66f), new Vector3(.21f, 4.1f, 15.2f), wall);
                Box("Dark wall bumper", architecture, new Vector3(x - side * .13f, .62f, -7.66f), new Vector3(.11f, .20f, 15.1f), rubber);
                for (int i = 0; i < 5; i++)
                    Box("Upright", architecture, new Vector3(x - side * .14f, 1.99f, -.43f - i * 3.45f), new Vector3(.16f, 4f, .18f), steel);
            }
            for (int i = 0; i < 4; i++)
                Box("Roof joist", architecture, new Vector3(0, 4f, -1.7f - 3.95f * i), new Vector3(8.75f, .18f, .19f), steel);
            var props = Group("Service bench and cabinets", rig, Vector3.zero);
            Box("Bench worktop", props, new Vector3(0, 1.17f, -14.25f), new Vector3(5.5f, .14f, 1.32f), steel);
            Box("Bench backboard", props, new Vector3(0, 2f, -14.82f), new Vector3(5.5f, 1.5f, .15f), rubber);
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * 1.95f;
                Box("Tool chest", props, new Vector3(x, .62f, -14.25f), new Vector3(1.28f, 1.09f, 1f), red);
                for (int i = 0; i < 5; i++)
                    Box("Drawer pull", props, new Vector3(x, .25f + i * .18f, -13.73f), new Vector3(.96f, .032f, .035f), steel);
                Box("Service shelf", props, new Vector3(side * 3.82f, 1.05f, -10.15f), new Vector3(.82f, .12f, 3.4f), steel);
                Box("Oil can", props, new Vector3(side * 3.83f, 1.26f, -9.78f), new Vector3(.26f, .29f, .39f), red);
            }

            var practicals = Group("Overhead reflection strips", rig, Vector3.zero);
            for (int i = 0; i < 3; i++)
            {
                float z = -3.2f - i * 4.6f;
                foreach (int side in new[] { -1, 1 })
                {
                    var loc = new Vector3(side * 2.05f, 3.86f, z);
                    Box("Recessed light housing", practicals, loc, new Vector3(.63f, .15f, 3.05f), rubber);
                    Box("Emissive strip", practicals, loc + Vector3.down * .09f, new Vector3(.45f, .035f, 2.83f), pale);
                }
                var spot = Group("Overhead key " + (i + 1), practicals, new Vector3(-.6f, 3.72f, z + .8f)).gameObject.AddComponent<Light>();
                spot.type = LightType.Spot;
                spot.transform.localRotation = Quaternion.LookRotation(new Vector3(.23f, -1f, -.24f));
                spot.color = i == 0 ? new Color(1f, .78f, .59f) : new Color(.71f, .83f, 1f);
                spot.spotAngle = 91f;
                spot.innerSpotAngle = 50f;
                spot.range = 11f;
                spot.intensity = i == 0 ? 31f : 24f;
            }
        }

        static Material PracticalMaterial()
        {
            var material = Mat("Picture bay work light", Color.white, .62f);
            material.shader = Shader.Find("Universal Render Pipeline/Unlit");
            material.SetColor("_BaseColor", new Color(2.0f, 2.22f, 2.55f, 1f));
            EditorUtility.SetDirty(material);
            return material;
        }

        static ReflectionProbe Probe(string label, Transform parent, Vector3 location, Vector3 size, int importance)
        {
            var probe = Group(label, parent, location).gameObject.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = importance > 4 ? ReflectionProbeRefreshMode.ViaScripting : ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            probe.boxProjection = true;
            probe.hdr = true;
            probe.intensity = importance > 4 ? 1.1f : 1f;
            probe.resolution = 256;
            probe.size = size;
            probe.importance = importance;
            probe.blendDistance = 2.2f;
            probe.shadowDistance = 20f;
            probe.nearClipPlane = .08f;
            probe.farClipPlane = 97f;
            return probe;
        }

        static StoryIntroEngine Engine(Transform car)
        {
            var root = Group("Cinematic engine audio", car, Vector3.zero);
            var engine = root.gameObject.AddComponent<StoryIntroEngine>();
            var audio = new SerializedObject(engine);
            audio.FindProperty("idle").objectReferenceValue = Source("Stationary idle", root, "Engine_Sport2_Idle.wav");
            audio.FindProperty("rev").objectReferenceValue = Source("Rev and low load", root, "Engine_Sport2_Low.wav");
            audio.ApplyModifiedPropertiesWithoutUndo();
            return engine;
        }

        static AudioSource Source(string label, Transform parent, string file)
        {
            var source = Group(label, parent, Vector3.zero).gameObject.AddComponent<AudioSource>();
            source.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(EngineDir + file);
            source.loop = true;
            source.playOnAwake = false;
            source.volume = 0f;
            source.spatialBlend = .37f;
            source.minDistance = 3.7f;
            source.maxDistance = 32f;
            source.dopplerLevel = 0f;
            return source;
        }

        static Material Mat(string name, Color tint, float smoothness)
        {
            string path = Art + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                material.color = tint;
                material.SetFloat("_Smoothness", smoothness);
                AssetDatabase.CreateAsset(material, path);
            }
            return material;
        }

        static void Box(string label, Transform parent, Vector3 centre, Vector3 size, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = label;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = centre;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
        }

        static Transform Group(string label, Transform parent, Vector3 local)
        {
            var tr = new GameObject(label).transform;
            tr.SetParent(parent, false);
            tr.localPosition = local;
            return tr;
        }

        static T Read<T>(SerializedObject data, string key) where T : UnityEngine.Object
        {
            var value = data.FindProperty(key).objectReferenceValue as T;
            return value != null ? value : throw new InvalidOperationException("Missing director field " + key);
        }
    }
}
