using System;
using System.Linq;
using ShiftRush.Cinematics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace ShiftRush.EditorTools
{
    public static class StoryIntroPolish
    {
        const string ScenePath = "Assets/_ShiftRush/Scenes/StoryIntroDemo.unity";
        const string Art = "Assets/_ShiftRush/Art/StoryIntro";
        const string SourceTextures = "Assets/SplineArchitect/Examples/Textures/";
        const string City = "Assets/JC_LP_MegaCity/Prefabs/";
        const string LookName = "Intro look - lighting and yard";

        [MenuItem("SHIFT RUSH/Story Intro/Apply Workshop Look")]
        public static void ApplyOpenScene()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
                throw new InvalidOperationException("Open StoryIntroDemo before applying the Workshop look.");
            Apply(scene);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        public static void Apply(Scene scene)
        {
            if (!scene.IsValid() || scene.path != ScenePath)
                throw new ArgumentException("The look is for StoryIntroDemo only.");
            var roots = scene.GetRootGameObjects();
            if (roots.Any(g => g.name == LookName))
                throw new InvalidOperationException("The look already exists. Edit its lights, volume and yard in the scene.");
            var workshop = Root(roots, "Crew Workshop");
            var opening = Root(roots, "Opening and apron");
            var director = Root(roots, "Story Intro Director").GetComponent<StoryIntroDemo>();
            var data = new SerializedObject(director);
            var shutter = Reference<Transform>(data, "shutter");
            var mark = Reference<Transform>(data, "shutterOpen");
            var car = Reference<Transform>(data, "car");
            var output = Reference<Camera>(data, "output");
            var port = shutter.parent;
            var oldLook = workshop.GetComponentsInChildren<Volume>(true).FirstOrDefault(v => v.name == "Workshop Look");

            var look = New(LookName, null, Vector3.zero);
            SceneManager.MoveGameObjectToScene(look.gameObject, scene);
            var grade = look.gameObject.AddComponent<Volume>();
            grade.isGlobal = true;
            grade.priority = 30f;
            grade.sharedProfile = Grade(oldLook != null ? oldLook.sharedProfile : null);
            if (oldLook != null) oldLook.enabled = false;
            var cameraData = output.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = true;
            cameraData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            cameraData.antialiasingQuality = AntialiasingQuality.High;
            output.allowHDR = true;

            var deck = Find(workshop, "Floor");
            var apron = Find(opening, "Wet apron");
            deck.GetComponent<Renderer>().sharedMaterial = Surface("Workshop sealed concrete", "bridge_concrete", new Color(.79f, .78f, .77f), .63f, new Vector2(12f, 11f));
            apron.GetComponent<Renderer>().sharedMaterial = Surface("Yard wet asphalt", "asphalt01", new Color(.73f, .76f, .79f), .52f, new Vector2(29f, 21f));
            Reflect(deck);
            Reflect(apron);
            SetDressing(look, port, opening);
            LightStage(look, port, shutter, mark, car, workshop, opening);
            DetailRims(car);
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
        }

        static void DetailRims(Transform car)
        {
            const string rimPath = "Assets/RIMS - Lite Edition/Prefabs/W20_S1.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(rimPath);
            var donor = prefab != null ? prefab.GetComponentsInChildren<MeshFilter>(true)
                .FirstOrDefault(m => m.name == "Wheel_20_LOD0") : null;
            if (donor == null || donor.sharedMesh == null) return;
            string path = Art + "/Picture car rim.mat";
            var finish = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (finish == null)
            {
                finish = new Material(donor.GetComponent<MeshRenderer>().sharedMaterial);
                finish.color = new Color(.95f, .96f, 1f);
                finish.SetFloat("_Smoothness", .64f);
                AssetDatabase.CreateAsset(finish, path);
            }
            var meshes = car.GetComponentsInChildren<MeshFilter>().Where(m =>
                m.name is "FrontRightWheel" or "FrontLeftWheel" or "RearRightWheel" or "RearLeftWheel").ToArray();
            var sidewall = SidewallMesh();
            var rubber = Mat("Raised sidewall rubber", new Color(.08f, .085f, .092f), .34f, 0f);
            foreach (var wheel in meshes)
            {
                if (wheel.sharedMesh == null) continue;
                var bounds = wheel.sharedMesh.bounds;
                bool right = car.InverseTransformPoint(wheel.transform.position).x > 0f;
                float axis = Vector3.Dot(wheel.transform.right, car.right) * (right ? 1f : -1f) >= 0f ? 1f : -1f;
                var rim = wheel.transform.Find("Cinematic spoke rim");
                if (rim == null) rim = New("Cinematic spoke rim", wheel.transform, wheel.transform.position);
                rim.localRotation = axis < 0f ? Quaternion.Euler(0, 180, 0) : Quaternion.identity;
                var trim = donor.sharedMesh.bounds;
                float radius = Mathf.Min(bounds.extents.y, bounds.extents.z);
                float scale = radius * .71f / Mathf.Max(.001f, Mathf.Max(trim.extents.y, trim.extents.z));
                rim.localScale = new Vector3(scale * .24f, scale, scale);
                float baseX = bounds.center.x + (bounds.extents.x + .006f) * axis;
                Vector3 rimFace = Vector3.Scale(new Vector3(trim.min.x, trim.center.y, trim.center.z), rim.localScale);
                rim.localPosition = new Vector3(baseX, bounds.center.y, bounds.center.z) - rim.localRotation * rimFace;
                SetTrim(rim, donor.sharedMesh, finish);

                var relief = wheel.transform.Find("Embossed tyre rings");
                if (relief == null) relief = New("Embossed tyre rings", wheel.transform, wheel.transform.position);
                relief.localRotation = axis < 0f ? Quaternion.Euler(0, 180, 0) : Quaternion.identity;
                relief.localScale = Vector3.one * radius;
                relief.localPosition = new Vector3(baseX, bounds.center.y, bounds.center.z);
                SetTrim(relief, sidewall, rubber);
            }
        }

        static void SetTrim(Transform trim, Mesh mesh, Material material)
        {
            var filter = trim.GetComponent<MeshFilter>();
            if (filter == null) filter = trim.gameObject.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            var renderer = trim.GetComponent<MeshRenderer>();
            if (renderer == null) renderer = trim.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        static Mesh SidewallMesh()
        {
            const string path = Art + "/Embossed Sidewall.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null) return mesh;
            const int count = 64;
            var vertices = new Vector3[count * 4];
            var triangles = new int[count * 12];
            var radii = new[] { .765f, .782f, .902f, .92f };
            for (int ring = 0; ring < 2; ring++)
            for (int i = 0; i < count; i++)
            {
                float angle = i * (2f * Mathf.PI / count);
                int point = (ring * count + i) * 2;
                Vector3 direction = new Vector3(0, Mathf.Cos(angle), Mathf.Sin(angle));
                vertices[point] = direction * radii[ring * 2];
                vertices[point + 1] = direction * radii[ring * 2 + 1];
                int next = (ring * count + (i + 1) % count) * 2;
                int tri = (ring * count + i) * 6;
                triangles[tri] = point;
                triangles[tri + 1] = point + 1;
                triangles[tri + 2] = next;
                triangles[tri + 3] = next;
                triangles[tri + 4] = point + 1;
                triangles[tri + 5] = next + 1;
            }
            mesh = new Mesh { name = "Embossed Sidewall", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static void LightStage(Transform look, Transform port, Transform shutter, Transform openMark,
            Transform car, Transform workshop, Transform opening)
        {
            var rig = New("Door spill and wheel lighting", look, port.position);
            var sun = Find(opening, "Low warm daylight").GetComponent<Light>();
            sun.intensity = 1.65f;
            sun.color = new Color(1f, .80f, .65f);
            sun.shadowStrength = .8f;
            var doorLamp = Find(opening, "Warm door lamp").GetComponent<Light>();
            doorLamp.intensity = 8f;
            doorLamp.range = 8f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.20f, .215f, .245f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = .0045f;
            RenderSettings.fogColor = new Color(.48f, .49f, .52f);

            Vector3 p = port.position;
            var direct = Spot("Sun through shutter", rig, p + new Vector3(2.15f, 1.95f, 2.8f),
                p + new Vector3(-1.2f, .18f, -7.4f), new Color(1f, .66f, .37f), 0f, 21f, 45f, true);
            var returnLight = Spot("Warm floor bounce", rig, p + new Vector3(-2.1f, .6f, -.35f),
                p + new Vector3(.6f, 1.7f, -6.4f), new Color(1f, .48f, .24f), .15f, 14f, 73f);
            var softbox = Spot("Cool rim softbox", rig, car.position + new Vector3(3.25f, 1.5f, 2.5f),
                car.position + new Vector3(.9f, -.2f, 1.55f), new Color(.70f, .84f, 1f), 17f, 12f, 60f);
            softbox.innerSpotAngle = 42f;
            Spot("Threshold edge fill", rig, p + new Vector3(3.75f, 2.05f, .5f),
                p + new Vector3(.7f, .45f, -3f), new Color(.64f, .76f, 1f), 9f, 14f, 53f);
            Spot("Apron roof bounce", rig, p + new Vector3(-2.9f, 4.6f, 5.2f),
                p + new Vector3(.1f, .4f, 2.4f), new Color(1f, .82f, .66f), 13f, 17f, 68f);
            Transform existingDust = workshop.Find("Dust");
            ParticleSystem dust = null;
            if (existingDust != null && existingDust.TryGetComponent<ParticleSystem>(out _))
            {
                dust = Object.Instantiate(existingDust.GetComponent<ParticleSystem>(), p + new Vector3(0f, 1.9f, -3.5f), Quaternion.identity, rig);
                dust.name = "Dust in the door light";
                dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = dust.main;
                main.prewarm = false;
                main.startSize = new ParticleSystem.MinMaxCurve(.009f, .027f);
                main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 7f);
                main.maxParticles = 80;
                var shape = dust.shape;
                shape.scale = new Vector3(6.3f, 2.8f, 7f);
                var emission = dust.emission;
                emission.rateOverTime = 0f;
            }
            var lightSettings = new SerializedObject(rig.gameObject.AddComponent<StoryIntroLighting>());
            lightSettings.FindProperty("shutter").objectReferenceValue = shutter;
            lightSettings.FindProperty("openMark").objectReferenceValue = openMark;
            lightSettings.FindProperty("litDust").objectReferenceValue = dust;
            var spill = lightSettings.FindProperty("spill");
            spill.arraySize = 2;
            SetSpill(spill.GetArrayElementAtIndex(0), direct, 0f, 72f, .07f);
            SetSpill(spill.GetArrayElementAtIndex(1), returnLight, .15f, 23f, .20f);
            lightSettings.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetSpill(SerializedProperty entry, Light light, float closed, float open, float start)
        {
            entry.FindPropertyRelative("light").objectReferenceValue = light;
            entry.FindPropertyRelative("closed").floatValue = closed;
            entry.FindPropertyRelative("open").floatValue = open;
            entry.FindPropertyRelative("startAt").floatValue = start;
        }

        static void SetDressing(Transform look, Transform port, Transform opening)
        {
            Vector3 p = port.position;
            var apron = New("Apron markings and drainage", look, p);
            var rubber = Mat("Drain iron", new Color(.04f, .046f, .052f), .35f, .49f);
            var rim = Mat("Drain rim", new Color(.16f, .17f, .18f), .42f, .58f);
            var paint = Mat("Worn bay paint", new Color(.56f, .37f, .12f), .38f, 0f);
            Box("Trench drain bed", apron, new Vector3(0, .008f, -.83f), new Vector3(8f, .018f, .36f), rubber);
            for (int i = 0; i < 46; i++)
                Box("Grate bar " + (i + 1), apron, new Vector3(-3.94f + i * .175f, .026f, -.83f), new Vector3(.043f, .018f, .31f), rim);
            foreach (float side in new[] { -1f, 1f })
            {
                for (int i = 0; i < 6; i++)
                    Box("Guide stripe", apron, new Vector3(side * 2.52f, .007f, -7.4f + i * 2.1f), new Vector3(.083f, .012f, 1.36f), paint);
                for (int i = 0; i < 4; i++)
                    Box("Shutter guard stripe", apron, new Vector3(side * 4.23f, .41f + i * .33f, .353f), new Vector3(.16f, .14f, .013f), paint)
                        .localRotation = Quaternion.Euler(0, 0, -22);
            }

            var yard = New("Dockyard background", look, p);
            var old = opening.Find("Industrial yard backdrop");
            bool detailed = false;
            detailed |= Prop(yard, "IndustrialProps/SM_IndustrialProps_TowerCrane_01.prefab", "Dock crane west", new Vector3(-9f, 0, 53f), -25, 1.20f);
            detailed |= Prop(yard, "IndustrialProps/SM_IndustrialProps_TowerCrane_01.prefab", "Dock crane east", new Vector3(39f, 0, 65f), 110, 1.34f);
            detailed |= Prop(yard, "Buildings/SM_Buildings_Warehouse_02.prefab", "Warehouse east", new Vector3(34f, 0, 39f), 180, 1.12f);
            detailed |= Prop(yard, "Buildings/SM_Buildings_Warehouse_01.prefab", "Warehouse west", new Vector3(-29f, 0, 47f), 90, 1.1f);
            for (int i = 0; i < 8; i++)
            {
                bool upper = i % 4 == 3;
                int baseIndex = upper ? i - 1 : i;
                float x = baseIndex < 4 ? -18f + baseIndex * 4f : 23f + (baseIndex - 4) * 3f;
                float z = 23f + baseIndex % 3 * 5f;
                detailed |= Prop(yard, "IndustrialProps/SM_IndustrialProps_ShippingContainer_0" + (baseIndex % 3 + 1) + ".prefab",
                    "Cargo stack " + (i + 1), new Vector3(x, upper ? 2.58f : 0, z), i < 4 ? 93 : 88, 1f);
            }
            if (detailed && old != null)
                foreach (Transform bay in old)
                    if (bay.name.StartsWith("Loading bay ", StringComparison.Ordinal)) bay.gameObject.SetActive(false);

            foreach (var x in new[] { -10.2f, 12.8f, 20f })
            {
                var pole = New("Yard floodlight", yard, p + new Vector3(x, 0f, 16f + Mathf.Abs(x) * .7f));
                Box("Steel mast", pole, new Vector3(0, 4.6f, 0), new Vector3(.16f, 9.2f, .16f), rim);
                Box("Crossbar", pole, new Vector3(0, 9.15f, 0), new Vector3(1.9f, .1f, .16f), rim);
                for (int sign = -1; sign < 2; sign += 2)
                    Box("Fixture", pole, new Vector3(sign * .65f, 9.03f, 0), new Vector3(.50f, .18f, .28f), rubber);
            }
        }

        static bool Prop(Transform parent, string file, string name, Vector3 position, float heading, float scale)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(City + file);
            if (prefab == null) return false;
            var prop = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            prop.name = name;
            prop.transform.localPosition = position;
            prop.transform.localRotation = Quaternion.Euler(0, heading, 0);
            prop.transform.localScale = Vector3.one * scale;
            return true;
        }

        static VolumeProfile Grade(VolumeProfile workshop)
        {
            const string path = Art + "/VP_StoryIntro.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile != null) return profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);
            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(.05f);
            color.contrast.Override(10f);
            color.saturation.Override(4f);
            var white = profile.Add<WhiteBalance>(true);
            white.temperature.Override(-3f);
            white.tint.Override(2f);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.1f);
            bloom.intensity.Override(.27f);
            bloom.scatter.Override(.57f);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(.15f);
            vignette.smoothness.Override(.53f);
            if (workshop != null)
            {
                var ssr = workshop.components.FirstOrDefault(c => c != null && c.GetType().Name == "ShinyScreenSpaceRaytracedReflections");
                if (ssr != null)
                {
                    var reflection = Object.Instantiate(ssr);
                    reflection.name = ssr.name;
                    if (reflection.GetType().GetField("reflectionsMultiplier")?.GetValue(reflection) is FloatParameter strength)
                        strength.Override(.59f);
                    profile.components.Add(reflection);
                }
            }
            foreach (var component in profile.components) AssetDatabase.AddObjectToAsset(component, profile);
            EditorUtility.SetDirty(profile);
            return profile;
        }

        static Material Surface(string name, string maps, Color tint, float smoothness, Vector2 tiling)
        {
            var mat = Mat(name, tint, smoothness, .04f);
            var source = AssetDatabase.LoadAssetAtPath<Texture2D>(SourceTextures + maps + "-albedo.png");
            if (source != null) mat.SetTexture("_BaseMap", source);
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(SourceTextures + maps + "-normal.png");
            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.SetFloat("_BumpScale", .64f);
                mat.EnableKeyword("_NORMALMAP");
            }
            mat.SetTextureScale("_BaseMap", tiling);
            mat.SetTextureScale("_BumpMap", tiling);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void Reflect(Transform surface)
        {
            Type type = Type.GetType("ShinySSRR.Reflections, ShinySSRR");
            if (type != null && surface.GetComponent(type) == null) surface.gameObject.AddComponent(type);
        }

        static Material Mat(string name, Color color, float smoothness, float metallic)
        {
            string path = Art + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                mat.color = color;
                mat.SetFloat("_Smoothness", smoothness);
                mat.SetFloat("_Metallic", metallic);
                AssetDatabase.CreateAsset(mat, path);
            }
            return mat;
        }

        static Light Spot(string name, Transform parent, Vector3 location, Vector3 target,
            Color color, float intensity, float range, float angle, bool shadows = false)
        {
            var spot = New(name, parent, location).gameObject.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.transform.rotation = Quaternion.LookRotation(target - location);
            spot.color = color;
            spot.intensity = intensity;
            spot.range = range;
            spot.spotAngle = angle;
            spot.innerSpotAngle = angle * .42f;
            spot.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            spot.renderMode = LightRenderMode.ForcePixel;
            return spot;
        }

        static Transform Box(string name, Transform parent, Vector3 position, Vector3 size, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go.transform;
        }

        static Transform New(string name, Transform parent, Vector3 position)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.position = position;
            return t;
        }

        static Transform Root(GameObject[] roots, string name) =>
            roots.FirstOrDefault(g => g.name == name)?.transform ?? throw new InvalidOperationException("Missing " + name);

        static Transform Find(Transform parent, string name) =>
            parent.Find(name) ?? throw new InvalidOperationException("Missing " + parent.name + "/" + name);

        static T Reference<T>(SerializedObject data, string property) where T : Object =>
            data.FindProperty(property).objectReferenceValue as T ?? throw new InvalidOperationException("Missing director " + property);
    }
}
