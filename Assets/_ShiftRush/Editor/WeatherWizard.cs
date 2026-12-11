using ShiftRush.Weather;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace ShiftRush.EditorTools
{
    /// <summary>
    /// SHIFT RUSH → Tracks → Weather Wizard. Every weather players can pick (Quick Race, story episodes), in one window.
    /// Make one from a Kroma profile or from the scene you have open, add rain or snow, screen drops and sound,
    /// then preview it on any open track and put it back. Presets live in Assets/_ShiftRush/Weather and the list
    /// players see is Resources/SR_Weather.
    /// </summary>
    public class WeatherWizard : EditorWindow
    {
        const string CatalogPath = "Assets/_ShiftRush/Resources/SR_Weather.asset";
        const string Folder = "Assets/_ShiftRush/Weather";
        const string Lana = "Assets/Lana Studio/Environment VFX pack/Prefabs/";
        const string Hovl = "Assets/Hovl Studio/Fullscreen effects/Prefabs/";
        const string Kroma = "Assets/FayLabs/Kroma";

        WeatherCatalog catalog;
        WeatherPreset selected;
        Editor presetEditor;
        ScriptableObject kromaSource;
        Vector2 scroll;
        Snapshot before;
        GameObject previewHost;

        [MenuItem("SHIFT RUSH/Tracks/Weather Wizard")]
        static void Open() => GetWindow<WeatherWizard>("Weather").Show();

        void OnEnable() => catalog = LoadCatalog();
        void OnDisable() { Revert(); if (presetEditor != null) DestroyImmediate(presetEditor); }

        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("Weather", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("These are the weathers players can pick in Quick Race (after Track default). A story episode picks its own in its Weather field. Order here is the order in the menu.", MessageType.None);

            if (catalog.presets.Count == 0)
                EditorGUILayout.HelpBox("No weathers yet. Build the starter set: Dusk (the opening film's look), Golden Hour, Rain, Storm and Night.", MessageType.Info);
            if (GUILayout.Button(catalog.presets.Count == 0 ? "Build starter set" : "Rebuild starter set (overwrites those five)", GUILayout.Height(24f))) { BuildStarterSet(); catalog = LoadCatalog(); }

            EditorGUILayout.Space(6f);
            for (int i = 0; i < catalog.presets.Count; i++)
            {
                var p = catalog.presets[i];
                if (p == null) continue;
                EditorGUILayout.BeginHorizontal();
                GUI.backgroundColor = p == selected ? new Color(1f, .5f, .85f) : Color.white;
                if (GUILayout.Button(p.displayName + "   (" + p.id + ")", EditorStyles.miniButtonLeft)) Select(p);
                GUI.backgroundColor = Color.white;
                using (new EditorGUI.DisabledScope(i == 0)) if (GUILayout.Button("▲", EditorStyles.miniButtonMid, GUILayout.Width(24f))) Swap(i, i - 1);
                using (new EditorGUI.DisabledScope(i == catalog.presets.Count - 1)) if (GUILayout.Button("▼", EditorStyles.miniButtonMid, GUILayout.Width(24f))) Swap(i, i + 1);
                if (GUILayout.Button("Remove", EditorStyles.miniButtonRight, GUILayout.Width(60f))) { catalog.presets.RemoveAt(i); Save(); break; }
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("New weather", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            kromaSource = (ScriptableObject)EditorGUILayout.ObjectField("From Kroma profile", kromaSource, typeof(ScriptableObject), false);
            using (new EditorGUI.DisabledScope(kromaSource == null))
                if (GUILayout.Button("Make", GUILayout.Width(60f))) Select(Add(FromKroma(kromaSource, kromaSource.name.Replace("Kroma_Profile_", ""))));
            EditorGUILayout.EndHorizontal();
            if (GUILayout.Button("Make from the open scene's lighting")) Select(Add(FromScene(EditorSceneManager.GetActiveScene().name + " look")));

            if (selected != null)
            {
                EditorGUILayout.Space(8f);
                EditorGUILayout.BeginHorizontal();
                GUI.backgroundColor = new Color(1f, .5f, .85f);
                if (GUILayout.Button("Preview on open scene", GUILayout.Height(26f))) Preview(selected);
                GUI.backgroundColor = Color.white;
                using (new EditorGUI.DisabledScope(before == null))
                    if (GUILayout.Button("Put scene back", GUILayout.Height(26f))) Revert();
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.HelpBox("Preview shows sky, sun, fog and look. Rain, snow, screen drops and sound only run in Play mode: pick the weather in Quick Race, or set it on an episode.", MessageType.None);
                if (presetEditor == null || presetEditor.target != selected) { if (presetEditor != null) DestroyImmediate(presetEditor); presetEditor = Editor.CreateEditor(selected); }
                presetEditor.OnInspectorGUI();
            }
            EditorGUILayout.EndScrollView();
        }

        void Select(WeatherPreset p) { selected = p; Selection.activeObject = p; }
        void Swap(int a, int b) { (catalog.presets[a], catalog.presets[b]) = (catalog.presets[b], catalog.presets[a]); Save(); }
        void Save() { EditorUtility.SetDirty(catalog); AssetDatabase.SaveAssets(); }

        WeatherPreset Add(WeatherPreset p)
        {
            if (!catalog.presets.Contains(p)) catalog.presets.Add(p);
            Save();
            return p;
        }

        // ------------------------------------------------------------------ preview

        class Snapshot
        {
            public Material sky; public AmbientMode mode; public Color a, b, c, light; public float intensity;
            public bool fog; public FogMode fogMode; public Color fogColor; public float density, start, end;
            public Light sun; public Quaternion sunRot; public Color sunColor; public float sunIntensity, shadow;
        }

        void Preview(WeatherPreset p)
        {
            if (before == null)
            {
                var sun = RenderSettings.sun;
                before = new Snapshot
                {
                    sky = RenderSettings.skybox, mode = RenderSettings.ambientMode, a = RenderSettings.ambientSkyColor, b = RenderSettings.ambientEquatorColor,
                    c = RenderSettings.ambientGroundColor, light = RenderSettings.ambientLight, intensity = RenderSettings.ambientIntensity,
                    fog = RenderSettings.fog, fogMode = RenderSettings.fogMode, fogColor = RenderSettings.fogColor, density = RenderSettings.fogDensity,
                    start = RenderSettings.fogStartDistance, end = RenderSettings.fogEndDistance, sun = sun,
                };
                if (sun == null) foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional && l.isActiveAndEnabled) { before.sun = l; break; }
                if (before.sun != null) { before.sunRot = before.sun.transform.rotation; before.sunColor = before.sun.color; before.sunIntensity = before.sun.intensity; before.shadow = before.sun.shadowStrength; }
            }
            if (previewHost == null) { previewHost = new GameObject("WEATHER PREVIEW (not saved)") { hideFlags = HideFlags.DontSave }; }
            WeatherDirector.ApplyLook(p, previewHost);
            SceneView.RepaintAll();
        }

        void Revert()
        {
            if (previewHost != null) DestroyImmediate(previewHost);
            if (before == null) return;
            RenderSettings.skybox = before.sky; RenderSettings.ambientMode = before.mode; RenderSettings.ambientSkyColor = before.a;
            RenderSettings.ambientEquatorColor = before.b; RenderSettings.ambientGroundColor = before.c; RenderSettings.ambientLight = before.light;
            RenderSettings.ambientIntensity = before.intensity; RenderSettings.fog = before.fog; RenderSettings.fogMode = before.fogMode;
            RenderSettings.fogColor = before.fogColor; RenderSettings.fogDensity = before.density; RenderSettings.fogStartDistance = before.start;
            RenderSettings.fogEndDistance = before.end;
            if (before.sun != null) { before.sun.transform.rotation = before.sunRot; before.sun.color = before.sunColor; before.sun.intensity = before.sunIntensity; before.sun.shadowStrength = before.shadow; }
            before = null;
            DynamicGI.UpdateEnvironment();
            SceneView.RepaintAll();
        }

        // ------------------------------------------------------------------ making presets

        static WeatherCatalog LoadCatalog()
        {
            var c = AssetDatabase.LoadAssetAtPath<WeatherCatalog>(CatalogPath);
            if (c != null) return c;
            c = CreateInstance<WeatherCatalog>();
            AssetDatabase.CreateAsset(c, CatalogPath);
            return c;
        }

        static WeatherPreset NewPreset(string name)
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_ShiftRush", "Weather");
            string id = name.ToLowerInvariant().Replace(" ", "");
            string path = Folder + "/Weather_" + id + ".asset";
            var p = AssetDatabase.LoadAssetAtPath<WeatherPreset>(path);
            if (p == null) { p = CreateInstance<WeatherPreset>(); AssetDatabase.CreateAsset(p, path); }
            p.id = id; p.displayName = name;
            EditorUtility.SetDirty(p);
            return p;
        }

        /// <summary>Copies sky, sun, ambient, fog and look out of a Kroma profile (read by field name, no hard link to Kroma).</summary>
        public static WeatherPreset FromKroma(ScriptableObject profile, string name)
        {
            var p = NewPreset(name);
            var so = new SerializedObject(profile);
            T Obj<T>(string f) where T : Object => so.FindProperty(f)?.objectReferenceValue as T;
            Color Col(string f, Color d) { var x = so.FindProperty(f); return x != null ? x.colorValue : d; }
            float Num(string f, float d) { var x = so.FindProperty(f); return x != null ? x.floatValue : d; }
            p.skybox = Obj<Material>("skyboxMaterial");
            p.look = Obj<VolumeProfile>("volumeProfile");
            var rot = so.FindProperty("sunRotation"); if (rot != null) p.sunRotation = rot.vector3Value;
            p.sunColor = Col("sunColor", p.sunColor);
            p.sunIntensity = Num("sunIntensity", p.sunIntensity);
            p.shadowStrength = Num("shadowStrength", p.shadowStrength);
            var src = so.FindProperty("environmentSource"); if (src != null) p.ambientMode = (AmbientMode)src.intValue;
            p.ambientSky = Col("ambientSkyColor", p.ambientSky);
            p.ambientEquator = Col("ambientEquatorColor", p.ambientEquator);
            p.ambientGround = Col("ambientGroundColor", p.ambientGround);
            if (p.ambientMode == AmbientMode.Flat) p.ambientSky = Col("ambientColor", p.ambientSky);
            p.ambientIntensity = Num("environmentMultiplier", 1f);
            var fog = so.FindProperty("fogEnabled"); if (fog != null) p.fog = fog.boolValue;
            p.fogColor = Col("fogColor", p.fogColor);
            var fm = so.FindProperty("fogMode"); if (fm != null) p.fogMode = (FogMode)fm.intValue;
            p.fogDensity = Num("fogDensity", p.fogDensity);
            p.fogStart = Num("fogStartDistance", p.fogStart);
            p.fogEnd = Num("fogEndDistance", p.fogEnd);
            EditorUtility.SetDirty(p);
            return p;
        }

        /// <summary>Copies the open scene's lighting: render settings, its sun and its strongest global volume.</summary>
        public static WeatherPreset FromScene(string name)
        {
            var p = NewPreset(name);
            p.skybox = RenderSettings.skybox;
            p.ambientMode = RenderSettings.ambientMode;
            p.ambientSky = RenderSettings.ambientMode == AmbientMode.Flat ? RenderSettings.ambientLight : RenderSettings.ambientSkyColor;
            p.ambientEquator = RenderSettings.ambientEquatorColor; p.ambientGround = RenderSettings.ambientGroundColor;
            p.ambientIntensity = RenderSettings.ambientIntensity;
            p.fog = RenderSettings.fog; p.fogMode = RenderSettings.fogMode; p.fogColor = RenderSettings.fogColor;
            p.fogDensity = RenderSettings.fogDensity; p.fogStart = RenderSettings.fogStartDistance; p.fogEnd = RenderSettings.fogEndDistance;
            var sun = RenderSettings.sun;
            if (sun == null || !sun.isActiveAndEnabled)
                foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional && l.isActiveAndEnabled) { sun = l; break; }
            if (sun != null) { p.sunRotation = sun.transform.eulerAngles; p.sunColor = sun.color; p.sunIntensity = sun.intensity; p.shadowStrength = sun.shadowStrength; }
            Volume best = null;
            foreach (var v in FindObjectsByType<Volume>(FindObjectsSortMode.None))
                if (v.isGlobal && v.isActiveAndEnabled && v.sharedProfile != null && (best == null || v.priority > best.priority)) best = v;
            p.look = best != null ? best.sharedProfile : null;
            EditorUtility.SetDirty(p);
            return p;
        }

        /// <summary>Dusk (from the opening film), Day, Golden Hour, Rain, Storm and Night.</summary>
        public static void BuildStarterSet()
        {
            var hadScene = EditorSceneManager.GetActiveScene().path;

            // Dusk: the Haldane yard film's own lighting, so the first race matches it.
            EditorSceneManager.OpenScene("Assets/_ShiftRush/Scenes/StoryIntroDemo.unity");
            var dusk = FromScene("Dusk");
            dusk.blurb = "Last light over the docks. The opening film's look.";
            dusk.fog = true;

            ScriptableObject K(string n) => AssetDatabase.LoadAssetAtPath<ScriptableObject>(FindKroma(n));
            var gold = FromKroma(K("27_GoldenHour"), "Golden Hour");
            gold.blurb = "Low warm sun and long shadows.";

            var rain = FromKroma(K("03_RainyDay"), "Rain");
            rain.blurb = "Grey sky, wet air, drops on the lens.";
            rain.precipitation = AssetDatabase.LoadAssetAtPath<GameObject>(Lana + "Rain/Rain_average.prefab");
            rain.screenEffect = AssetDatabase.LoadAssetAtPath<GameObject>(Hovl + "Screen raindrops.prefab");
            rain.precipitationAmount = 3f; rain.rainHiss = true; rain.ambienceVolume = .4f;

            // Storm is the rainy day pushed darker (Kroma's NightOps is a green night-vision look, not weather).
            var storm = FromKroma(K("03_RainyDay"), "Storm");
            storm.blurb = "Black clouds, heavy rain, the road barely there.";
            storm.sunIntensity *= .35f; storm.shadowStrength = .3f;
            storm.ambientSky *= .45f; storm.ambientEquator *= .45f; storm.ambientGround *= .45f;
            storm.fogColor *= .55f; storm.fogColor.a = 1f;
            storm.precipitation = AssetDatabase.LoadAssetAtPath<GameObject>(Lana + "Rain/Rain_heavy.prefab");
            storm.precipitationAmount = 4f;
            storm.screenEffect = AssetDatabase.LoadAssetAtPath<GameObject>(Hovl + "Screen raindrops polar.prefab");
            storm.rainHiss = true; storm.ambienceVolume = .6f; storm.nightLights = true;
            storm.fog = true; storm.fogDensity = Mathf.Max(storm.fogDensity * 1.4f, .03f);

            var night = FromKroma(K("02_StarryNight"), "Night");
            night.blurb = "Clear and dark. Headlights matter.";
            night.nightLights = true;

            var cat = LoadCatalog(); // after the scene switch, which can unload a catalog loaded before it
            foreach (var p in new[] { dusk, gold, rain, storm, night })
            {
                EditorUtility.SetDirty(p);
                if (!cat.presets.Contains(p)) cat.presets.Add(p);
            }
            EditorUtility.SetDirty(cat);
            AssetDatabase.SaveAssets();
            if (!string.IsNullOrEmpty(hadScene) && hadScene != EditorSceneManager.GetActiveScene().path) EditorSceneManager.OpenScene(hadScene);
            WeatherDayBuilder.Build(); // real daylight, neutral colours
            Debug.Log("[Weather] Starter set built: Dusk, Day, Golden Hour, Rain, Storm, Night.");
        }

        static string FindKroma(string key)
        {
            foreach (var guid in AssetDatabase.FindAssets("Kroma_Profile_" + key, new[] { Kroma }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.EndsWith(".asset")) return path;
            }
            return null;
        }
    }
}
