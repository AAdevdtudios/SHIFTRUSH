using System;
using System.Linq;
using ShiftRush.Cinematics;
using ShiftRush.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ShiftRush.EditorTools
{
    public static class StoryIntroDemoBuilder
    {
        const string ScenePath = "Assets/_ShiftRush/Scenes/StoryIntroDemo.unity";
        const string MenuPath = "Assets/_ShiftRush/Scenes/MainMenu.unity";
        const string Art = "Assets/_ShiftRush/Art/StoryIntro";
        const string CarPath = "Assets/_ShiftRush/Prefabs/Vehicles/Car_Nemean.prefab";
        const string HelicopterPath = "Assets/ARCADE - Ultimate Vehicles Pack/Prefabs (Meshes Only)/Air/Aglaea.prefab";

        [MenuItem("SHIFT RUSH/Story Intro/Open Demo")]
        public static void OpenDemo()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null) Create();
            EditorSceneManager.OpenScene(ScenePath);
        }

        public static void Create()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
                throw new InvalidOperationException("StoryIntroDemo already exists. Edit the saved scene.");
            var carAsset = Require<GameObject>(CarPath);
            var helicopterAsset = AssetDatabase.LoadAssetAtPath<GameObject>(HelicopterPath);
            if (helicopterAsset == null)
                helicopterAsset = Require<GameObject>("Assets/JC_LP_MegaCity/Prefabs/Vehicles/SM_Vehilces_Helicopter_V2.prefab");
            var frameShader = Require<Shader>("Assets/_ShiftRush/Resources/SR_StoryIntroFrame.shader");
            var menu = EditorSceneManager.OpenPreviewScene(MenuPath);
            var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var demo = default(UnityEngine.SceneManagement.Scene);
            try
            {
                var showroom = menu.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Showroom>(true)).FirstOrDefault();
                var source = showroom != null ? showroom.transform.Find("Workshop Set") : null;
                if (source == null) throw new InvalidOperationException("The MainMenu scene needs the crew's Workshop Set.");
                demo = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                UnityEngine.SceneManagement.SceneManager.SetActiveScene(demo);
                var garage = Object.Instantiate(source.gameObject, Vector3.zero, Quaternion.identity);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(garage, demo);
                garage.name = "Crew Workshop";
                garage.SetActive(true);
                foreach (var script in garage.GetComponentsInChildren<MonoBehaviour>(true))
                    if (script is VFX.StudioSet || script is VFX.GarageLighting) Object.DestroyImmediate(script);

                var walls = garage.transform.Find("Walls");
                var front = walls != null ? walls.Find("Wall Front") : null;
                if (front == null) throw new InvalidOperationException("The Workshop front wall was not found.");
                var wallMat = front.GetComponent<Renderer>().sharedMaterial;
                front.gameObject.SetActive(false);
                var dado = walls.Find("Dado Front");
                if (dado != null) dado.gameObject.SetActive(false);

                if (!AssetDatabase.IsValidFolder(Art)) AssetDatabase.CreateFolder("Assets/_ShiftRush/Art", "StoryIntro");
                var shutterMat = MaterialAsset("Shutter Steel", new Color(.085f, .091f, .106f), .58f, .55f);
                var concrete = MaterialAsset("Wet Concrete", new Color(.13f, .122f, .113f), .76f, .08f);
                var cableMat = MaterialAsset("Cargo Cable", new Color(.07f, .053f, .044f), .36f, .3f);
                var unit = Group("Opening and apron");
                Transform shutter = BuildOpening(unit, wallMat, shutterMat, concrete);
                var marks = Group("Motion marks");
                var doorOpen = Group("Door fully open", marks, shutter.position + Vector3.up * 5.5f);
                var carEnd = Group("Car exit mark", marks, new Vector3(0, 0, 32));
                var car = Object.Instantiate(carAsset, new Vector3(0, 0, 16.2f), Quaternion.identity);
                car.name = "Picture car - Nemean";
                Showroom.Strip(car);
                var body = car.GetComponentsInChildren<Renderer>();
                float floor = body.Where(r => r.enabled && r.bounds.size.y > .01f)
                    .Min(r => r.bounds.min.y);
                car.transform.position += Vector3.up * .025f - Vector3.up * floor;
                carEnd.position = new Vector3(0, car.transform.position.y, 32);
                var wheels = car.GetComponentsInChildren<Transform>().Where(t =>
                    t.name is "FrontRightWheel" or "FrontLeftWheel" or "RearRightWheel" or "RearLeftWheel").ToArray();
                var frontRight = wheels.FirstOrDefault(t => t.name == "FrontRightWheel");
                var closeUp = frontRight != null ? frontRight.GetComponentsInChildren<Renderer>() : body;

                var heli = Group("Heavy lift helicopter - hover mark", null, new Vector3(6.6f, 8.2f, 48f));
                var helicopter = Object.Instantiate(helicopterAsset, heli);
                helicopter.name = helicopterAsset.name;
                helicopter.transform.localRotation = Quaternion.Euler(0, 215, 0);
                helicopter.transform.localScale = Vector3.one * .84f;
                Showroom.Strip(helicopter);
                var rotors = helicopter.GetComponentsInChildren<Transform>().Where(t =>
                    t.name is "FrontPropeller" or "RearPropeller").ToArray();
                var cable = Group("Suspended cargo cable", heli, heli.position + new Vector3(0, -.65f, 0));
                Box("Steel line", cable, new Vector3(0, -2.5f, 0), new Vector3(.04f, 5f, .04f), cableMat);
                Box("Hook stem", cable, new Vector3(0, -5.08f, 0), new Vector3(.078f, .19f, .078f), cableMat);
                Box("Hook bend", cable, new Vector3(.104f, -5.17f, 0), new Vector3(.25f, .07f, .077f), cableMat);
                Box("Hook return", cable, new Vector3(.22f, -5.08f, 0), new Vector3(.065f, .19f, .077f), cableMat);

                SetLighting(unit, garage.transform);
                var shots = Group("Editable shot cameras");
                var locked = Lens("01 - Locked exterior door", shots, new(0, 2.15f, 35f), new(0, 2.22f, 24f), 36);
                var tyre = Lens("02 - Low right tyre", shots, new(1.58f, .36f, 16.72f), new(-.15f, .5f, 20.1f), 60);
                var frontShot = Lens("03 - Low front three quarter", shots, new(3.75f, .59f, 24.7f), new(-.15f, 1.44f, 21f), 46);
                var diagonal = Lens("04 - Diagonal bodywork", shots, new(4.1f, .62f, 27.9f), new(-.12f, 1.2f, 24f), 49);
                var exit = Lens("05 - Wide rear and helicopter", shots, new(-2.95f, 1.38f, 21.6f), new(2.2f, 2.9f, 36f), 56);

                var runtime = Group("Story Intro Director");
                var output = Lens("Main Camera - preview output", null, locked.transform.position,
                    locked.transform.position + locked.transform.forward, locked.fieldOfView);
                output.enabled = true;
                output.gameObject.tag = "MainCamera";
                output.gameObject.AddComponent<AudioListener>();
                output.clearFlags = CameraClearFlags.Skybox;
                output.backgroundColor = new Color(.49f, .38f, .37f);
                var cameraData = output.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                cameraData.renderPostProcessing = true;

                var matteRoot = new GameObject("Cinematic Matte", typeof(RectTransform), typeof(Canvas));
                matteRoot.transform.SetParent(runtime, false);
                matteRoot.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                matteRoot.GetComponent<Canvas>().sortingOrder = 500;
                var raw = new GameObject("Black frame and silhouette", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                raw.rectTransform.SetParent(matteRoot.transform, false);
                raw.rectTransform.anchorMin = Vector2.zero;
                raw.rectTransform.anchorMax = Vector2.one;
                raw.rectTransform.offsetMin = raw.rectTransform.offsetMax = Vector2.zero;
                raw.raycastTarget = false;
                raw.enabled = false;
                var frame = runtime.gameObject.AddComponent<StoryIntroFrame>();
                var frameSerial = new SerializedObject(frame);
                Ref(frameSerial, "output", output);
                Ref(frameSerial, "matte", raw);
                Ref(frameSerial, "shader", frameShader);
                frameSerial.ApplyModifiedPropertiesWithoutUndo();

                var director = new SerializedObject(runtime.gameObject.AddComponent<StoryIntroDemo>());
                Ref(director, "output", output);
                Ref(director, "frame", frame);
                Ref(director, "shutter", shutter);
                Ref(director, "shutterOpen", doorOpen);
                Ref(director, "car", car.transform);
                Ref(director, "carFinish", carEnd);
                Ref(director, "helicopter", heli);
                Refs(director.FindProperty("rotors"), rotors);
                Refs(director.FindProperty("wheels"), wheels);
                var timeline = director.FindProperty("shots");
                timeline.arraySize = 5;
                Shot(timeline, 0, locked, 2.9f, StoryIntroDemo.Frame.Full, Array.Empty<Renderer>());
                Shot(timeline, 1, tyre, 2.6f, StoryIntroDemo.Frame.Horizontal, closeUp, .26f);
                Shot(timeline, 2, frontShot, 1.9f, StoryIntroDemo.Frame.Horizontal, body, .22f);
                Shot(timeline, 3, diagonal, 1.8f, StoryIntroDemo.Frame.Diagonal, body, .175f);
                Shot(timeline, 4, exit, 4.4f, StoryIntroDemo.Frame.Diagonal, Array.Empty<Renderer>(), showHelicopter: true);
                director.ApplyModifiedPropertiesWithoutUndo();
                if (!EditorSceneManager.SaveScene(demo, ScenePath))
                    throw new InvalidOperationException("Unity could not save the story intro scene.");
                AssetDatabase.SaveAssets();
                Debug.Log("[Story Intro] Demo saved. Play to preview and press R to replay.");
            }
            finally
            {
                if (original.IsValid()) UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
                if (demo.IsValid()) EditorSceneManager.CloseScene(demo, true);
                EditorSceneManager.ClosePreviewScene(menu);
            }
        }

        static Transform BuildOpening(Transform parent, Material wall, Material steel, Material floor)
        {
            const float z = 24f;
            var portal = Group("Industrial rolling door", parent, new Vector3(0, 0, z));
            foreach (int side in new[] { -1, 1 })
            {
                Box("Workshop facade", portal, new Vector3(side * 15.2f, 5.5f, 0), new Vector3(21.6f, 11f, .3f), wall);
                Box("Steel track", portal, new Vector3(side * 4.22f, 2.8f, .17f), new Vector3(.28f, 5.6f, .34f), steel);
            }
            Box("Lintel", portal, new Vector3(0, 8.15f, 0), new Vector3(8.85f, 5.7f, .34f), wall);
            Box("Roller housing", portal, new Vector3(0, 5.52f, .27f), new Vector3(8.9f, .44f, .65f), steel);
            Box("Threshold", portal, new Vector3(0, .011f, .06f), new Vector3(8.7f, .034f, .55f), steel);
            var shutter = Group("Moving shutter", portal, portal.position);
            Box("Steel shutter panel", shutter, new Vector3(0, 2.63f, 0), new Vector3(8.32f, 5.24f, .13f), steel);
            for (int i = 0; i < 23; i++)
            {
                float y = .16f + i * .224f;
                Box("Rolled rib " + (i + 1), shutter, new Vector3(0, y, 0), new Vector3(8.36f, .054f, .19f), steel);
            }
            Box("Bottom seal", shutter, new Vector3(0, .07f, 0), new Vector3(8.36f, .15f, .24f), steel);
            Box("Wet apron", parent, new Vector3(0, -.085f, 56.3f), new Vector3(98f, .16f, 65f), floor);
            var yard = Group("Industrial yard backdrop", parent);
            for (int i = 0; i < 7; i++)
            {
                float height = 2.6f + (i % 3) * 1.2f;
                Box("Loading bay " + (i + 1), yard, new Vector3(-25f + 8.5f * i, height * .5f, 80f),
                    new Vector3(6.9f, height, 7f), i % 2 == 0 ? wall : steel);
            }
            return shutter;
        }

        static void SetLighting(Transform stage, Transform garage)
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.29f, .26f, .28f);
            string skyPath = Art + "/Intro Sky.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if (sky == null)
            {
                sky = new Material(Shader.Find("Skybox/Procedural"));
                sky.SetColor("_SkyTint", new Color(.55f, .47f, .46f));
                sky.SetColor("_GroundColor", new Color(.28f, .22f, .23f));
                sky.SetFloat("_AtmosphereThickness", 1.2f);
                sky.SetFloat("_Exposure", .95f);
                AssetDatabase.CreateAsset(sky, skyPath);
            }
            RenderSettings.skybox = sky;
            foreach (var light in garage.GetComponentsInChildren<Light>())
                if (light.type == LightType.Directional) light.enabled = false;
            var sun = Group("Low warm daylight", stage).gameObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.LookRotation(new Vector3(.25f, -.30f, -1f));
            sun.color = new Color(1f, .75f, .52f);
            sun.intensity = 2.4f;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
            var lamp = Group("Warm door lamp", stage, new Vector3(0, 5.6f, 25f)).gameObject.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.color = new Color(1f, .65f, .36f);
            lamp.intensity = 12;
            lamp.range = 11;
        }

        static Camera Lens(string name, Transform parent, Vector3 position, Vector3 target, float fov)
        {
            var t = Group(name, parent, position);
            t.rotation = Quaternion.LookRotation(target - position);
            var camera = t.gameObject.AddComponent<Camera>();
            camera.fieldOfView = fov;
            camera.nearClipPlane = .035f;
            camera.farClipPlane = 180;
            camera.enabled = false;
            return camera;
        }

        static Transform Group(string name, Transform parent = null, Vector3 position = default)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.position = position;
            return t;
        }

        static void Box(string name, Transform parent, Vector3 position, Vector3 size, Material material)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = name;
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = position;
            obj.transform.localScale = size;
            obj.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(obj.GetComponent<Collider>());
        }

        static Material MaterialAsset(string name, Color color, float smoothness, float metal)
        {
            string path = Art + "/" + name + ".mat";
            var asset = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (asset != null) return asset;
            asset = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            asset.color = color;
            asset.SetFloat("_Smoothness", smoothness);
            asset.SetFloat("_Metallic", metal);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        static T Require<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) throw new InvalidOperationException("Missing asset " + path);
            return asset;
        }

        static void Ref(SerializedObject data, string key, Object obj) =>
            data.FindProperty(key).objectReferenceValue = obj;

        static void Refs(SerializedProperty data, Object[] values)
        {
            data.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) data.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        static void Shot(SerializedProperty list, int index, Camera camera, float time, StoryIntroDemo.Frame frame,
            Renderer[] foreground, float frameThickness = 0f, bool showHelicopter = false)
        {
            var shot = list.GetArrayElementAtIndex(index);
            shot.FindPropertyRelative("composition").objectReferenceValue = camera;
            shot.FindPropertyRelative("seconds").floatValue = time;
            shot.FindPropertyRelative("framing").enumValueIndex = (int)frame;
            shot.FindPropertyRelative("frameThickness").floatValue = frameThickness;
            shot.FindPropertyRelative("showHelicopter").boolValue = showHelicopter;
            Refs(shot.FindPropertyRelative("foreground"), foreground);
        }
    }
}
