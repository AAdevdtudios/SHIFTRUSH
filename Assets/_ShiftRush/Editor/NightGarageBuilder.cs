using System.Collections.Generic;
using ShiftRush.UI;
using ShiftRush.VFX;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TextCore.LowLevel;

namespace ShiftRush.EditorTools
{
    /// <summary>
    /// The Night Garage: the crew's after-hours bay. Black tiled floor polished to a mirror, a dark ceiling grid with
    /// bright LED panels doing the main lighting, purple graffiti murals on three walls with Channel 13 slogans,
    /// purple neon along the wall tops, blue and magenta tubes in the corners, teal floor lamps, a parking mat with an
    /// orange border, a photo softbox and a big "013" segment display. Sits next to the daylight Workshop: the player
    /// switches rooms in the garage (ROOM tabs, GarageRooms on the Showroom).
    ///
    /// SHIFT RUSH → Garage Set → Build Night Garage   builds (or rebuilds) it and switches to it.
    /// SHIFT RUSH → Garage Set → Use Night Garage     switches to it without rebuilding.
    ///
    /// Murals: Art/NightGarage/T_Mural_*.png are paint only (no words). The slogans are real text on top: change them
    /// on the "Slogan" objects in the scene, or in Slogans below and rebuild. Font: Sedgwick Ave Display (OFL).
    /// </summary>
    public static class NightGarageBuilder
    {
        const string Dir = "Assets/_ShiftRush/Art/NightGarage/";
        const string FontTtf = "Assets/_ShiftRush/Art/Fonts/SedgwickAveDisplay-Regular.ttf";
        const string FontAssetPath = "Assets/_ShiftRush/Art/Fonts/SedgwickAveDisplay SDF.asset";
        internal const string SetName = "Night Garage Set";
        const string WorkshopName = "Workshop Set";

        // Sized to the set: the stream screen and the name board just fit, the ceiling sits just over the screen.
        const float HX = 11.4f, Back = -8.6f, Front = 9f, H = 4.3f;
        const float CarYaw = 352f;

        static readonly string[] Slogans = { "WRECK IT. FILM IT. WIN IT.", "SIXTH NAME\nON THE BOARD", "OUTRUN\nTHE COUNTY" };

        static readonly Color Purple = new Color(0.55f, 0.2f, 1f);
        static readonly Color Magenta = new Color(1f, 0.2f, 0.75f);
        static readonly Color Blue = new Color(0.25f, 0.5f, 1f);
        static readonly Color Teal = new Color(0.2f, 1f, 0.85f);
        static readonly Color Led = new Color(0.92f, 0.95f, 1f);
        static readonly Color Orange = new Color(1f, 0.45f, 0.1f);
        static readonly Color Ink = new Color(0.9f, 0.86f, 0.97f);

        static Transform root;
        static Material charcoal, steel;
        static TMP_FontAsset font;

        [MenuItem("SHIFT RUSH/Garage Set/Build Night Garage")]
        public static void Build()
        {
            var showroom = Object.FindFirstObjectByType<Showroom>();
            if (showroom == null) { Debug.LogError("[Night Garage] Open the MainMenu scene first."); return; }
            if (!AssetDatabase.IsValidFolder("Assets/_ShiftRush/Art/NightGarage")) AssetDatabase.CreateFolder("Assets/_ShiftRush/Art", "NightGarage");
            font = Font();

            var old = showroom.transform.Find(SetName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            root = new GameObject(SetName).transform;
            root.SetParent(showroom.transform, false);

            charcoal = Lit("M_NG_Charcoal", new Color(0.045f, 0.042f, 0.05f), 0.25f, 0f);
            steel = Lit("M_NG_Steel", new Color(0.05f, 0.05f, 0.055f), 0.5f, 0.6f);

            Floor();
            Walls();
            Murals();
            Ceiling();
            Neon();
            FloorLamps();
            NeonRig();
            Mat();
            Props();
            Softbox();
            Display("013");
            var nameText = Placard(showroom);
            bool ssr = Look();

            var set = root.gameObject.AddComponent<StudioSet>();
            root.gameObject.AddComponent<GarageLighting>(); // Settings → Garage Lighting scales the GI and reflections
            set.ambient = new Color(0.11f, 0.095f, 0.14f); // dark room, lit details
            set.fog = new Color(0.04f, 0.03f, 0.07f);
            set.fogDensity = 0.006f;
            set.shadowDistance = 20f;
            set.carNameDecal = nameText;

            // Shared garage framing (still car, camera, stream screen spot) comes from the workshop's switch.
            if (showroom.transform.Find(WorkshopName) != null) GarageStudioBuilder.Use(true);
            Rooms(showroom);
            Pick(1);
            AssetDatabase.SaveAssets();
            set.liveProbe = LiveProbe();
            ShowroomCameraSetup.Blockers(root); // what the garage camera keeps clear of
            EditorSceneManager.MarkSceneDirty(showroom.gameObject.scene);
            EditorSceneManager.SaveScene(showroom.gameObject.scene);
            Debug.Log("[Night Garage] Built" + (ssr ? " with Shiny SSR floor reflections." : "."));
        }

        [MenuItem("SHIFT RUSH/Garage Set/Use Night Garage")]
        public static void UseNight()
        {
            var showroom = Object.FindFirstObjectByType<Showroom>();
            if (showroom == null || showroom.transform.Find(SetName) == null) { Debug.LogError("[Night Garage] Build it first."); return; }
            if (showroom.transform.Find(WorkshopName) != null) GarageStudioBuilder.Use(true);
            Pick(1);
            EditorSceneManager.MarkSceneDirty(showroom.gameObject.scene);
            EditorSceneManager.SaveScene(showroom.gameObject.scene);
        }

        /// <summary>Shows one room in the editor and makes it the room new players start in.</summary>
        internal static void Pick(int index)
        {
            var showroom = Object.FindFirstObjectByType<Showroom>();
            var rooms = showroom != null ? showroom.GetComponent<GarageRooms>() : null;
            if (rooms == null) return;
            rooms.startRoom = index;
            for (int k = 0; k < rooms.rooms.Length; k++) if (rooms.rooms[k].set != null) rooms.rooms[k].set.SetActive(k == index);
            EditorUtility.SetDirty(rooms);
            PlayerPrefs.DeleteKey("GripPro.GarageRoom"); // your own saved pick would hide the change in play mode
        }

        static void Rooms(Showroom showroom)
        {
            var rooms = showroom.GetComponent<GarageRooms>();
            if (rooms == null) rooms = showroom.gameObject.AddComponent<GarageRooms>();
            var list = new List<GarageRooms.Room>();
            var ws = showroom.transform.Find(WorkshopName);
            if (ws != null) list.Add(new GarageRooms.Room { name = "WORKSHOP", set = ws.gameObject });
            list.Add(new GarageRooms.Room { name = "NIGHT SHIFT", set = root.gameObject });
            rooms.rooms = list.ToArray();
            // Track select hides the set like the others.
            var so = new SerializedObject(showroom);
            var hide = so.FindProperty("hideWhenPosed");
            bool has = false;
            for (int i = 0; i < hide.arraySize; i++) if (hide.GetArrayElementAtIndex(i).objectReferenceValue == root.gameObject) has = true;
            if (!has)
            {
                hide.arraySize++;
                hide.GetArrayElementAtIndex(hide.arraySize - 1).objectReferenceValue = root.gameObject;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------------------------------------------------------------- room

        static void Floor()
        {
            // Big black porcelain tiles, 1 m, thin grout: 8 x 8 tiles per texture repeat.
            var tex = MakeTex(Dir + "T_NG_Tiles.png", 1024, (u, v) =>
            {
                int tx = Mathf.FloorToInt(u * 8f), ty = Mathf.FloorToInt(v * 8f);
                float tone = 0.11f + (Hash(tx, ty) - 0.5f) * 0.025f;
                float gu = Mathf.Abs(Mathf.Repeat(u * 8f, 1f) - 0.5f), gv = Mathf.Abs(Mathf.Repeat(v * 8f, 1f) - 0.5f);
                float grout = Mathf.Max(Mathf.InverseLerp(0.488f, 0.497f, gu), Mathf.InverseLerp(0.488f, 0.497f, gv));
                tone = Mathf.Lerp(tone, 0.025f, grout);
                return new Color(tone, tone * 0.98f, tone * 1.06f, 1f);
            });
            var m = Lit("M_NG_Floor", Color.white, 0.82f, 0f);
            m.SetTexture("_BaseMap", tex);
            // Runs well past the walls and the open camera side, so no camera angle ever finds its edge.
            float w = 2f * HX + 40f, far = Front + 25f, d = far - Back;
            m.SetTextureScale("_BaseMap", new Vector2(w / 8f, d / 8f));
            var f = Prim(PrimitiveType.Cube, "Floor", root, new Vector3(0f, -0.05f, (far + Back) * 0.5f), new Vector3(w, 0.1f, d), m);
            f.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Receive(f);
        }

        /// <summary>
        /// Walls and ceiling are one-sided sheets facing into the room: from inside they're solid, and when the free
        /// camera swings outside them they simply aren't drawn, so the room can hug the car without blocking the view.
        /// No front wall: that side is the camera's.
        /// </summary>
        static void Walls()
        {
            var t = Group("Walls");
            float d = Front - Back, cz = (Front + Back) * 0.5f;
            Off(Prim(PrimitiveType.Quad, "Wall Back", t, new Vector3(0f, H * 0.5f, Back), new Vector3(2f * HX, H, 1f), charcoal, new Vector3(0f, 180f, 0f)));
            Off(Prim(PrimitiveType.Quad, "Wall Left", t, new Vector3(-HX, H * 0.5f, cz), new Vector3(d, H, 1f), charcoal, new Vector3(0f, -90f, 0f)));
            Off(Prim(PrimitiveType.Quad, "Wall Right", t, new Vector3(HX, H * 0.5f, cz), new Vector3(d, H, 1f), charcoal, new Vector3(0f, 90f, 0f)));
            // Closed on the camera side too: from inside it's a wall, from the camera's spot outside it isn't drawn.
            Off(Prim(PrimitiveType.Quad, "Wall Front", t, new Vector3(0f, H * 0.5f, Front), new Vector3(2f * HX, H, 1f), charcoal));
            var skirt = Lit("M_NG_Skirt", new Color(0.02f, 0.02f, 0.025f), 0.5f, 0.2f);
            Off(Prim(PrimitiveType.Quad, "Skirt Back", t, new Vector3(0f, 0.08f, Back + 0.03f), new Vector3(2f * HX, 0.16f, 1f), skirt, new Vector3(0f, 180f, 0f)));
            Off(Prim(PrimitiveType.Quad, "Skirt Left", t, new Vector3(-HX + 0.03f, 0.08f, cz), new Vector3(d, 0.16f, 1f), skirt, new Vector3(0f, -90f, 0f)));
            Off(Prim(PrimitiveType.Quad, "Skirt Right", t, new Vector3(HX - 0.03f, 0.08f, cz), new Vector3(d, 0.16f, 1f), skirt, new Vector3(0f, 90f, 0f)));
        }

        static void Murals()
        {
            var t = Group("Murals");
            float d = Front - Back, cz = (Front + Back) * 0.5f;
            // The paint keeps its own shape (2.33:1) and repeats, mirrored, along each wall.
            Mural(t, "Back", new Vector3(0f, H * 0.5f, Back + 0.02f), 180f, 2f * HX, Slogans[0], new Vector2(11f, 1.3f), new Vector3(0f, 0.2f, 0f), 0f);
            Mural(t, "Left", new Vector3(-HX + 0.02f, H * 0.5f, cz), 270f, d, Slogans[1], new Vector2(5f, 1.4f), new Vector3(-d * 0.5f + 5.5f, 1.1f, 0f), -4f);
            Mural(t, "Right", new Vector3(HX - 0.02f, H * 0.5f, cz), 90f, d, Slogans[2], new Vector2(4.6f, 1.4f), new Vector3(d * 0.5f - 6f, 1.1f, 0f), 3f);
        }

        static void Mural(Transform parent, string side, Vector3 pos, float yaw, float width, string slogan, Vector2 textBox, Vector3 textPos, float tilt)
        {
            var g = new GameObject("Mural " + side).transform;
            g.SetParent(parent, false);
            g.localPosition = pos;
            g.localRotation = Quaternion.Euler(0f, yaw, 0f);
            string path = Dir + "T_Mural_" + side + ".png";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex != null)
            {
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                if (imp.maxTextureSize < 4096 || imp.wrapMode != TextureWrapMode.Mirror)
                {
                    imp.maxTextureSize = 4096; imp.wrapMode = TextureWrapMode.Mirror; imp.anisoLevel = 8;
                    imp.SaveAndReimport();
                }
            }
            var m = Lit("M_NG_Mural" + side, Color.white, 0.18f, 0f);
            m.SetTexture("_BaseMap", tex);
            float repeats = width / (H * 2.33f);
            m.SetTextureScale("_BaseMap", new Vector2(repeats, 1f));
            m.SetTextureOffset("_BaseMap", new Vector2(-(repeats - 1f) * 0.5f, 0f)); // a whole copy in the middle
            // Its own glow: the paint is the hero of the room, it reads bright even away from the lamps.
            // (Realtime emissive: with no GI flag URP strips the emission keyword on save.)
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", tex);
            m.SetColor("_EmissionColor", Color.white * 0.75f);
            // Quads and text face their -Z side; the group's yaw turns that into the room.
            Off(Prim(PrimitiveType.Quad, "Paint", g, Vector3.zero, new Vector3(width, H, 1f), m));
            if (font == null) return;
            var s = new GameObject("Slogan", typeof(RectTransform)).AddComponent<TextMeshPro>();
            s.transform.SetParent(g, false);
            s.transform.localPosition = textPos + new Vector3(0f, 0f, -0.03f);
            s.transform.localRotation = Quaternion.Euler(0f, 0f, tilt);
            s.rectTransform.sizeDelta = textBox;
            s.font = font;
            s.text = slogan;
            s.enableAutoSizing = true; s.fontSizeMin = 3f; s.fontSizeMax = 30f;
            s.lineSpacing = -18f;
            s.alignment = TextAlignmentOptions.Center;
            s.color = Ink;
            s.textWrappingMode = TextWrappingModes.NoWrap;
        }

        static void Ceiling()
        {
            var t = Group("Ceiling");
            float d = Front - Back, cz = (Front + Back) * 0.5f;
            var ceil = Lit("M_NG_Ceiling", new Color(0.02f, 0.02f, 0.024f), 0.2f, 0f);
            Off(Prim(PrimitiveType.Quad, "Ceiling", t, new Vector3(0f, H, cz), new Vector3(2f * HX, d, 1f), ceil, new Vector3(-90f, 0f, 0f)));
            // A shallow beam grid the LED panels sit in.
            for (float x = -HX + 3f; x < HX; x += 3f)
                Off(Prim(PrimitiveType.Cube, "Beam", t, new Vector3(x, H - 0.09f, cz), new Vector3(0.16f, 0.18f, d), steel));
            for (float z = Back + 3f; z < Front; z += 3f)
                Off(Prim(PrimitiveType.Cube, "Beam", t, new Vector3(0f, H - 0.1f, z), new Vector3(2f * HX, 0.2f, 0.18f), steel));

            // LED panels: the room's main light. Two rows of three; the middle one of the back row is right over the car.
            var panel = Emissive("M_NG_LedPanel", Led * 2.2f);
            var frame = Lit("M_NG_PanelFrame", new Color(0.15f, 0.15f, 0.16f), 0.4f, 0.5f);
            var lights = Group("Lights");
            foreach (var z in new[] { -1.5f, 4.5f })
                foreach (var x in new[] { -4.5f, 0f, 4.5f })
                {
                    var p = new Vector3(x, H - 0.22f, z);
                    Off(Prim(PrimitiveType.Cube, "Panel Frame", t, p + Vector3.up * 0.03f, new Vector3(2.6f, 0.05f, 0.9f), frame));
                    var q = Off(Prim(PrimitiveType.Quad, "Panel", t, p, new Vector3(2.45f, 0.75f, 1f), panel, new Vector3(-90f, 0f, 0f)));
                    q.GetComponent<Renderer>().receiveShadows = false;
                    bool key = Mathf.Abs(x) < 0.1f && z < 0f;
                    var l = AddLight(lights, key ? "LED Key" : "LED Fill", LightType.Spot, p - Vector3.up * 0.05f, new Vector3(90f, 0f, 0f), Led, key ? 40f : 16f, 9f, key ? 100f : 115f);
                    if (key)
                    {
                        // The one shadow caster: the car sits on the mat under it.
                        l.shadows = LightShadows.Soft;
                        l.shadowStrength = 0.85f;
                        l.shadowBias = 0.03f;
                        l.shadowNormalBias = 0.3f;
                    }
                }
        }

        static void Neon()
        {
            var t = Group("Neon");
            var lights = root.Find("Lights");
            var purple = Emissive("M_NG_NeonPurple", Purple * 4f);
            var blue = Emissive("M_NG_NeonBlue", Blue * 4f);
            var magenta = Emissive("M_NG_NeonMagenta", Magenta * 4f);
            float d = Front - Back, cz = (Front + Back) * 0.5f;
            // Purple strips along the top of each wall.
            Off(Prim(PrimitiveType.Cube, "Strip Back", t, new Vector3(0f, H - 0.32f, Back + 0.06f), new Vector3(2f * HX - 0.4f, 0.05f, 0.05f), purple));
            Off(Prim(PrimitiveType.Cube, "Strip Left", t, new Vector3(-HX + 0.06f, H - 0.32f, cz), new Vector3(0.05f, 0.05f, d), purple));
            Off(Prim(PrimitiveType.Cube, "Strip Right", t, new Vector3(HX - 0.06f, H - 0.32f, cz), new Vector3(0.05f, 0.05f, d), purple));
            // Soft purple washes down the walls (low: the murals carry their own glow).
            foreach (var x in new[] { -6f, 6f })
            {
                var p = new Vector3(x, H - 0.4f, Back + 1.4f);
                AddLight(lights, "Graze Back", LightType.Spot, p, Aim(p, new Vector3(x, 0.8f, Back)), Purple, 12f, 7f, 100f);
            }
            // Upright tubes either side of the back wall's centre: blue left, magenta right.
            foreach (var side in new[] { -1f, 1f })
            {
                var x = side < 0 ? -5.4f : 5.2f; // beside each prop cluster
                var m = side < 0 ? blue : magenta;
                Off(Prim(PrimitiveType.Cube, "Tube", t, new Vector3(x, 1.35f, Back + 0.08f), new Vector3(0.06f, 2.5f, 0.06f), m));
                AddLight(lights, "Tube Glow", LightType.Point, new Vector3(x, 1.4f, Back + 0.5f), Vector3.zero, side < 0 ? Blue : Magenta, 2.5f, 4f, 0f);
            }
        }

        /// <summary>
        /// Teal floor lamps: in front of each prop cluster on the back wall (they light the kit from below and lift
        /// it off the wall, like a showroom), and a few along the side walls.
        /// </summary>
        /// <summary>
        /// A neon scaffold rig on the front wall: what the spoiler close-up (straight behind the car) looks at. Built
        /// from one-sided glowing sheets facing into the room, so the home camera outside that wall sees through it.
        /// </summary>
        static void NeonRig()
        {
            var t = Group("Neon Rig");
            var blue = Emissive("M_NG_RigBlue", new Color(0.2f, 0.6f, 1f) * 1.6f);
            var frame = Emissive("M_NG_RigFrame", new Color(0.55f, 0.2f, 0.9f) * 0.9f);
            float z = Front - 0.04f, y0 = 0.7f, y1 = H - 0.5f;
            foreach (var cx in new[] { -4.2f, 0f, 4.2f })
            {
                const float w = 3.3f;
                for (int k = 0; k < 6; k++)
                {
                    float y = Mathf.Lerp(y0 + 0.2f, y1 - 0.2f, k / 5f);
                    Prim(PrimitiveType.Quad, "Tube", t, new Vector3(cx, y, z), new Vector3(w, 0.06f, 1f), blue);
                }
                foreach (var sx in new[] { -0.5f, 0.5f })
                    Prim(PrimitiveType.Quad, "Post", t, new Vector3(cx + sx * (w + 0.1f), (y0 + y1) * 0.5f, z + 0.01f), new Vector3(0.05f, y1 - y0 + 0.3f, 1f), frame);
                float diag = Mathf.Atan2(y1 - y0, w) * Mathf.Rad2Deg;
                float len = Mathf.Sqrt(w * w + (y1 - y0) * (y1 - y0));
                Prim(PrimitiveType.Quad, "Brace", t, new Vector3(cx, (y0 + y1) * 0.5f, z + 0.015f), new Vector3(len, 0.035f, 1f), frame, new Vector3(0f, 0f, diag));
                Prim(PrimitiveType.Quad, "Brace", t, new Vector3(cx, (y0 + y1) * 0.5f, z + 0.015f), new Vector3(len, 0.035f, 1f), frame, new Vector3(0f, 0f, -diag));
            }
            Prim(PrimitiveType.Quad, "Top Bar", t, new Vector3(0f, y1 + 0.15f, z + 0.01f), new Vector3(12.8f, 0.06f, 1f), frame);
            foreach (var r in t.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }
            AddLight(root.Find("Lights"), "Rig Glow", LightType.Spot, new Vector3(0f, 2f, Front - 0.4f), new Vector3(0f, 180f, 0f), new Color(0.25f, 0.55f, 1f), 4f, 9f, 110f);
        }

        static void FloorLamps()
        {
            var t = Group("Floor Lamps");
            var lights = root.Find("Lights");
            var body = Lit("M_NG_LampBody", new Color(0.03f, 0.03f, 0.035f), 0.5f, 0.4f);
            var glow = Emissive("M_NG_Teal", Teal * 3f);
            var spots = new List<(Vector3 pos, float yaw, Vector3 aim)>();
            foreach (var x in new[] { 3.9f, 6.3f, 8.7f, -2.0f, -4.2f })
                spots.Add((new Vector3(x, 0f, Back + 0.75f), 180f, new Vector3(x, 1.6f, Back)));
            foreach (var side in new[] { -1f, 1f })
                foreach (var z in new[] { Back + 7f, Back + 12.5f })
                    spots.Add((new Vector3(side * (HX - 0.6f), 0f, z), side < 0 ? 90f : -90f, new Vector3(side * HX, 2.2f, z)));
            foreach (var (pos, yaw, aim) in spots)
            {
                var g = new GameObject("Uplight").transform;
                g.SetParent(t, false);
                g.localPosition = pos;
                g.localRotation = Quaternion.Euler(0f, yaw, 0f);
                Prim(PrimitiveType.Cube, "Body", g, new Vector3(0f, 0.1f, 0f), new Vector3(0.7f, 0.2f, 0.3f), body, new Vector3(-12f, 0f, 0f));
                for (int k = 0; k < 3; k++)
                    Off(Prim(PrimitiveType.Cube, "Slit", g, new Vector3(-0.21f + k * 0.21f, 0.17f, 0.07f), new Vector3(0.15f, 0.025f, 0.1f), glow, new Vector3(-12f, 0f, 0f)));
                var p = pos + Vector3.up * 0.25f;
                AddLight(lights, "Uplight", LightType.Spot, p, Aim(p, aim), Teal, 9f, 4.5f, 75f);
            }
        }

        static void Mat()
        {
            var g = new GameObject("Parking Mat").transform;
            g.SetParent(root, false);
            g.localRotation = Quaternion.Euler(0f, CarYaw, 0f);
            var rubber = Lit("M_NG_Mat", new Color(0.055f, 0.055f, 0.06f), 0.15f, 0f);
            var line = Lit("M_NG_MatLine", Orange, 0.4f, 0f);
            line.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            line.EnableKeyword("_EMISSION"); line.SetColor("_EmissionColor", Orange * 0.25f);
            var corner = Lit("M_NG_MatCorner", new Color(0.6f, 0.6f, 0.62f), 0.4f, 0.4f);
            const float w = 4.6f, l = 7.6f; // the biggest cars (Phobos 3.3 m wide, Blackout 5.8 m long) sit inside the lines
            Off(Prim(PrimitiveType.Cube, "Mat", g, new Vector3(0f, 0.002f, -0.2f), new Vector3(w, 0.004f, l), rubber));
            Off(Prim(PrimitiveType.Cube, "Line L", g, new Vector3(-w * 0.5f + 0.06f, 0.005f, -0.2f), new Vector3(0.07f, 0.002f, l - 0.12f), line));
            Off(Prim(PrimitiveType.Cube, "Line R", g, new Vector3(w * 0.5f - 0.06f, 0.005f, -0.2f), new Vector3(0.07f, 0.002f, l - 0.12f), line));
            Off(Prim(PrimitiveType.Cube, "Line F", g, new Vector3(0f, 0.005f, -0.2f + l * 0.5f - 0.06f), new Vector3(w - 0.12f, 0.002f, 0.07f), line));
            Off(Prim(PrimitiveType.Cube, "Line B", g, new Vector3(0f, 0.005f, -0.2f - l * 0.5f + 0.06f), new Vector3(w - 0.12f, 0.002f, 0.07f), line));
            foreach (var sx in new[] { -1f, 1f })
                foreach (var szz in new[] { -1f, 1f })
                    Off(Prim(PrimitiveType.Cube, "Corner", g, new Vector3(sx * (w * 0.5f + 0.12f), 0.01f, -0.2f + szz * (l * 0.5f + 0.05f)), new Vector3(0.3f, 0.02f, 0.18f), corner));
        }

        const string Synty = "Assets/Synty/PolygonStreetRacer/Prefabs/";
        static Transform propGroup;

        /// <summary>A Synty Street Racer prop, by name: front faces +Z (into the room on the back wall), no colliders.</summary>
        static GameObject Place(string name, Vector3 pos, float yaw = 0f, float scale = 1f)
        {
            var guids = AssetDatabase.FindAssets(name + " t:Prefab", new[] { Synty.TrimEnd('/') });
            GameObject prefab = null;
            foreach (var g in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(g);
                if (System.IO.Path.GetFileNameWithoutExtension(path) == name) { prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path); break; }
            }
            if (prefab == null) { Debug.LogWarning("[Night Garage] Synty prop not found: " + name); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, propGroup);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            return go;
        }

        /// <summary>Puts b on top of a (by their meshes' bounds).</summary>
        static void StackOn(GameObject a, GameObject b)
        {
            if (a == null || b == null) return;
            float top = Bounds(a).max.y, bottom = Bounds(b).min.y;
            b.transform.position += Vector3.up * (top - bottom);
        }

        static Bounds Bounds(GameObject g)
        {
            var rs = g.GetComponentsInChildren<Renderer>();
            var b = rs.Length > 0 ? rs[0].bounds : new Bounds(g.transform.position, Vector3.zero);
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>
        /// The crew's kit, from the Synty Street Racer pack, in tight clusters against the walls, each with its own
        /// wall wash, a neon strip beside it and floor lamps in front, so it reads clearly against the dark murals.
        ///   Back wall, left of the car (as the camera sees it): shelving, a wall of parts bins over a red tool cabinet,
        ///   a tyre stack. Back wall, right: workbench under a tool wall, parts washer, air compressor.
        ///   Right wall: engine crane, engine stand, creeper. Left wall, by the camera: the two-post lift.
        /// </summary>
        static void Props()
        {
            propGroup = Group("Props");
            var lights = root.Find("Lights");
            float wall = Back;

            // Cluster A (+X: left of the car on screen).
            var shelf = Place("SM_Prop_Shelves_Tall_02", new Vector3(8.6f, 0f, wall + 0.34f));
            Place("SM_Prop_ScrewShelf_Large_01", new Vector3(6.4f, 1.35f, wall + 0.02f));
            var cab = Place("SM_Prop_ToolCabinet_02", new Vector3(6.4f, 0f, wall + 0.32f));
            StackOn(cab, Place("SM_Prop_ToolCabinet_Top_02", new Vector3(6.4f, 0f, wall + 0.3f)));
            Place("SM_Prop_TyreStack_02", new Vector3(4.4f, 0f, wall + 0.6f), 15f);
            Place("SM_Prop_TyreSingle_01", new Vector3(3.5f, 0f, wall + 0.45f), -30f);
            Place("SM_Prop_GasCan_01", new Vector3(9.8f, 0f, wall + 1.1f), 40f);
            Place("SM_Prop_OilCan_01", new Vector3(7.5f, 0f, wall + 0.75f), 10f);
            var washA = new Vector3(6.4f, H - 0.3f, wall + 2.6f);
            AddLight(lights, "Kit Wash A", LightType.Spot, washA, Aim(washA, new Vector3(6.4f, 1.1f, wall)), new Color(1f, 0.9f, 0.85f), 55f, 8f, 100f);
            AddLight(lights, "Kit Fill A", LightType.Point, new Vector3(6.4f, 1.4f, wall + 1.7f), Vector3.zero, new Color(1f, 0.92f, 0.85f), 3f, 4.5f, 0f);

            // Cluster B (-X: right of the car on screen, before the stream screen).
            Place("SM_Prop_WorkBench_02", new Vector3(-3.0f, 0f, wall + 0.46f));
            Place("SM_Prop_ToolWall_01", new Vector3(-3.0f, 1.75f, wall + 0.01f));
            Place("SM_Prop_Light_Hanging_01", new Vector3(-3.0f, H, wall + 0.9f));
            Place("SM_Prop_PartsWasher_01", new Vector3(-0.9f, 0f, wall + 0.42f));
            Place("SM_Prop_AirCompressorTank_01", new Vector3(-4.7f, 0f, wall + 0.7f), 0f);
            Place("SM_Prop_Speaker_Workshop_01", new Vector3(1.9f, 3.4f, wall + 0.01f));
            Place("SM_Prop_Speaker_Workshop_01", new Vector3(-1.9f, 3.4f, wall + 0.01f));
            var washB = new Vector3(-2.6f, H - 0.3f, wall + 2.6f);
            AddLight(lights, "Kit Wash B", LightType.Spot, washB, Aim(washB, new Vector3(-2.6f, 1.1f, wall)), new Color(1f, 0.88f, 0.75f), 50f, 8f, 100f);
            AddLight(lights, "Kit Fill B", LightType.Point, new Vector3(-2.6f, 1.4f, wall + 1.7f), Vector3.zero, new Color(1f, 0.9f, 0.8f), 3f, 4.5f, 0f);

            // Right wall (+X): the engine corner.
            Place("SM_Prop_EngineCrane_01", new Vector3(HX - 2.1f, 0f, -1.2f), -110f);
            var stand = Place("SM_Prop_EngineStand_01", new Vector3(HX - 2.4f, 0f, 1.8f), -95f);
            if (stand != null) StackOn(stand, Place("SM_Prop_EngineRusted_01", new Vector3(HX - 2.4f, 0f, 1.8f), -95f));
            Place("SM_Prop_Fan_01", new Vector3(HX - 1.6f, 0f, 4.6f), -120f);
            var washC = new Vector3(HX - 4.2f, H - 0.3f, 0.4f);
            AddLight(lights, "Kit Wash C", LightType.Spot, washC, Aim(washC, new Vector3(HX - 2f, 0.8f, 0.4f)), new Color(1f, 0.9f, 0.82f), 40f, 8f, 95f);
            AddLight(lights, "Kit Fill C", LightType.Point, new Vector3(HX - 3.2f, 1.4f, 0.4f), Vector3.zero, new Color(1f, 0.92f, 0.85f), 2.5f, 4.5f, 0f);

            // Floor: creeper, jack, oil spills round the bay.
            Place("SM_Prop_Garage_Creeper_01", new Vector3(3.2f, 0f, 2.8f), 30f);
            Place("SM_Prop_CarJack_01", new Vector3(-3.0f, 0f, 2.4f), -20f);
            Place("SM_Prop_OilSpill_01", new Vector3(-1.4f, 0.006f, -4.6f));
            Place("SM_Prop_OilSpill_02", new Vector3(2.6f, 0.006f, 4.2f), 60f);

            // Left wall (-X), toward the camera: the two-post lift.
            Place("SM_Prop_MechanicLift_01", new Vector3(-HX + 1.9f, 0f, 4.0f));
        }

        /// <summary>A photo softbox on a tripod, front right of the car: also the car's soft key light.</summary>
        static void Softbox()
        {
            var g = new GameObject("Softbox").transform;
            g.SetParent(root, false);
            g.localPosition = new Vector3(6.6f, 0f, -1.4f);
            var leg = Lit("M_NG_Tripod", new Color(0.04f, 0.04f, 0.045f), 0.5f, 0.6f);
            for (int k = 0; k < 3; k++)
            {
                float a = k * 120f * Mathf.Deg2Rad;
                var foot = new Vector3(Mathf.Cos(a) * 0.5f, 0f, Mathf.Sin(a) * 0.5f);
                var mid = (foot + new Vector3(0f, 1f, 0f)) * 0.5f;
                var l3 = Prim(PrimitiveType.Cylinder, "Leg", g, mid, new Vector3(0.03f, 0.56f, 0.03f), leg);
                l3.transform.localRotation = Quaternion.FromToRotation(Vector3.up, (new Vector3(0f, 1f, 0f) - foot).normalized);
            }
            Prim(PrimitiveType.Cylinder, "Pole", g, new Vector3(0f, 1.55f, 0f), new Vector3(0.035f, 0.6f, 0.035f), leg);
            var head = new GameObject("Head").transform;
            head.SetParent(g, false);
            head.localPosition = new Vector3(0f, 2.35f, 0f);
            var toCar = new Vector3(0f, 0.8f, 0f) - (g.localPosition + head.localPosition);
            head.localRotation = Quaternion.LookRotation(toCar.normalized);
            var cloth = Lit("M_NG_Softbox", new Color(0.05f, 0.05f, 0.055f), 0.2f, 0f);
            var diffuser = Emissive("M_NG_Diffuser", Led * 2.2f);
            Prim(PrimitiveType.Cube, "Box", head, new Vector3(0f, 0f, -0.22f), new Vector3(1.1f, 1.1f, 0.44f), cloth);
            Off(Prim(PrimitiveType.Quad, "Diffuser", head, new Vector3(0f, 0f, 0.01f), new Vector3(1.05f, 1.05f, 1f), diffuser, new Vector3(0f, 180f, 0f)));
            var key = AddLight(head, "Softbox Key", LightType.Spot, new Vector3(0f, 0f, 0.1f), Vector3.zero, Led, 40f, 12f, 70f);
            key.transform.localRotation = Quaternion.identity;
        }

        /// <summary>A small seven-segment display on the right wall: the channel number, a quiet detail.</summary>
        static void Display(string digits)
        {
            var g = new GameObject("Segment Display").transform;
            g.SetParent(root, false);
            g.localPosition = new Vector3(HX - 0.04f, 3.1f, 4.2f);
            g.localRotation = Quaternion.Euler(0f, 90f, 0f); // reads left to right from inside the room
            var on = Emissive("M_NG_SegmentOn", new Color(0.85f, 0.92f, 1f) * 1.3f);
            var off = Lit("M_NG_SegmentOff", new Color(0.025f, 0.025f, 0.03f), 0.6f, 0.3f);
            var back = Lit("M_NG_SegmentBack", new Color(0.015f, 0.015f, 0.02f), 0.4f, 0.2f);
            const float w = 0.42f, h = 0.8f, th = 0.07f, gap = 0.26f;
            float total = digits.Length * w + (digits.Length - 1) * gap;
            Off(Prim(PrimitiveType.Cube, "Backing", g, new Vector3(0f, 0f, 0.03f), new Vector3(total + 0.3f, h + 0.3f, 0.03f), back));
            // Segments: a top, b top right, c bottom right, d bottom, e bottom left, f top left, g middle.
            string[] map = { "abcdef", "bc", "abdeg", "abcdg", "bcfg", "acdfg", "acdefg", "abc", "abcdefg", "abcdfg" };
            for (int i = 0; i < digits.Length; i++)
            {
                int n = digits[i] - '0';
                if (n < 0 || n > 9) continue;
                float cx = -total * 0.5f + w * 0.5f + i * (w + gap);
                foreach (char s in "abcdefg")
                {
                    Vector3 p; Vector3 size;
                    float hw = w * 0.5f, hh = h * 0.5f;
                    switch (s)
                    {
                        case 'a': p = new Vector3(0f, hh, 0f); size = new Vector3(w - th, th, th); break;
                        case 'd': p = new Vector3(0f, -hh, 0f); size = new Vector3(w - th, th, th); break;
                        case 'g': p = Vector3.zero; size = new Vector3(w - th, th, th); break;
                        case 'b': p = new Vector3(hw, hh * 0.5f, 0f); size = new Vector3(th, hh - th, th); break;
                        case 'c': p = new Vector3(hw, -hh * 0.5f, 0f); size = new Vector3(th, hh - th, th); break;
                        case 'e': p = new Vector3(-hw, -hh * 0.5f, 0f); size = new Vector3(th, hh - th, th); break;
                        default: p = new Vector3(-hw, hh * 0.5f, 0f); size = new Vector3(th, hh - th, th); break;
                    }
                    bool lit = map[n].IndexOf(s) >= 0;
                    Off(Prim(PrimitiveType.Cube, "Seg " + s, g, new Vector3(cx, 0f, 0f) + p, size, lit ? on : off));
                }
            }
        }

        /// <summary>A copy of the owner's car-name placard from the Workshop, so both rooms show the same board.</summary>
        static TMP_Text Placard(Showroom showroom)
        {
            var src = showroom.transform.Find(WorkshopName + "/Car Name Placard");
            if (src == null) return null;
            var copy = Object.Instantiate(src.gameObject, root, false);
            copy.name = "Car Name Placard";
            copy.transform.localPosition = src.localPosition;
            copy.transform.localRotation = src.localRotation;
            copy.transform.localScale = src.localScale;
            return copy.GetComponentInChildren<TMP_Text>(true);
        }

        // ---------------------------------------------------------------- look

        static bool Look()
        {
            // Renderer features first: adding one saves assets, which must happen before the new profile fills up.
            var giType = FindType("RadiantGI.Universal.RadiantGlobalIllumination");
            var giFeature = FindType("RadiantGI.Universal.RadiantRenderFeature");
            bool radiant = giType != null && giFeature != null && AddFeature(giFeature, "Radiant GI");
            string vpPath = Dir + "VP_NightGarage.asset";
            AssetDatabase.DeleteAsset(vpPath);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, vpPath);
            var ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.15f); ca.contrast.Override(20f); ca.saturation.Override(10f);
            var wb = profile.Add<WhiteBalance>(true); wb.temperature.Override(-6f); wb.tint.Override(6f);
            var bloom = profile.Add<Bloom>(true); bloom.intensity.Override(0.9f); bloom.threshold.Override(1.0f); bloom.scatter.Override(0.65f);
            var vig = profile.Add<Vignette>(true); vig.intensity.Override(0.28f); vig.smoothness.Override(0.5f);
            var split = profile.Add<SplitToning>(true); split.shadows.Override(new Color(0.5f, 0.48f, 0.56f)); split.highlights.Override(new Color(0.5f, 0.5f, 0.5f)); split.balance.Override(0f);
            var chroma = profile.Add<ChromaticAberration>(true); chroma.intensity.Override(0.04f);

            var volumeType = System.Type.GetType("ShinySSRR.ShinyScreenSpaceRaytracedReflections, ShinySSRR");
            bool ssr = volumeType != null && System.Type.GetType("ShinySSRR.ShinySSRR, ShinySSRR") != null;
            if (ssr)
            {
                // The renderer feature itself is added by the Workshop build (same PC renderer).
                var comp = profile.Add(volumeType, true);
                Set(comp, "reflectionsMultiplier", 1f);
                Set(comp, "reflectionsMaxIntensity", 1f);
                Set(comp, "sampleCount", 16);
                Set(comp, "maxRayLength", 30f);
                Set(comp, "thickness", 0.4f);
                Set(comp, "smoothnessThreshold", 0.5f);
                Set(comp, "fresnel", 0.5f);
                Set(comp, "decay", 1.5f);
                Set(comp, "temporalFilter", true);
                Set(comp, "jitter", 0.4f);
            }
            // Radiant GI (paid, optional, git-ignored): soft bounce light from the murals, neon and LEDs onto the floor,
            // the car and the kit. Its renderer feature only runs where a volume turns it on, and only this one does.
            if (radiant)
            {
                var gi = profile.Add(giType, true);
                Set(gi, "indirectIntensity", 1.3f);
                Set(gi, "indirectMaxSourceBrightness", 6f);
                Set(gi, "rayBounce", true);
                Set(gi, "rayMaxLength", 6f);
                Set(gi, "nearFieldObscurance", 0.25f); // light corner shading: props against the walls stay readable
                Set(gi, "fallbackReflectionProbes", true);
                Set(gi, "unityAmbientLighting", 0.7f);
                Set(gi, "saturation", 1.15f);
                // Smooth, not grainy (the grain showed most on matte grey paint): two rays, wider and finer
                // filtering, steadier blending between frames, less jitter.
                Set(gi, "rayCount", 2);
                Set(gi, "downsampling", 2f); // half resolution: bounce light is soft anyway, about half the cost
                Set(gi, "rayJitter", 0.15f);
                Set(gi, "highQualityFiltering", true);
                Set(gi, "blurSpread", 1.6f);
                Set(gi, "temporalStabilization", 12);
            }
            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            AssetDatabase.SaveAssets();
            var vol = new GameObject("Night Look").AddComponent<Volume>();
            vol.transform.SetParent(root, false);
            vol.isGlobal = true;
            vol.priority = 5f;
            vol.sharedProfile = profile;
            return ssr;
        }

        /// <summary>A type from any loaded assembly (Radiant GI compiles into URP's own).</summary>
        static System.Type FindType(string name)
        {
            foreach (var a in System.AppDomain.CurrentDomain.GetAssemblies())
            {
                var t = a.GetType(name);
                if (t != null) return t;
            }
            return null;
        }

        /// <summary>Adds a renderer feature (by type, so the project compiles without the pack) to the PC renderer once.</summary>
        static bool AddFeature(System.Type featureType, string name)
        {
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
            if (data == null) return false;
            if (data.rendererFeatures.Exists(f => f != null && f.GetType() == featureType)) return true;
            var feature = (ScriptableRendererFeature)ScriptableObject.CreateInstance(featureType);
            feature.name = name;
            AssetDatabase.AddObjectToAsset(feature, data);
            var so = new SerializedObject(data);
            var list = so.FindProperty("m_RendererFeatures");
            var map = so.FindProperty("m_RendererFeatureMap");
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = feature;
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long localId);
            map.arraySize++;
            map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            return true;
        }

        static void Set(VolumeComponent comp, string field, object value)
        {
            var f = comp.GetType().GetField(field);
            var p = f != null ? f.GetValue(comp) as VolumeParameter : null;
            var m = p != null ? p.GetType().GetMethod("Override") : null;
            if (m != null) m.Invoke(p, new[] { value });
        }

        static void Receive(GameObject g)
        {
            var type = System.Type.GetType("ShinySSRR.Reflections, ShinySSRR");
            if (type != null && g.GetComponent(type) == null) g.AddComponent(type);
        }

        /// <summary>
        /// A probe captured live each time the room comes on (StudioSet.liveProbe), from high over the bay so the floor
        /// mirrors the ceiling, neon and murals. The car is left out of it: the floor's real reflections (Shiny SSR) show it.
        /// </summary>
        static ReflectionProbe LiveProbe()
        {
            var go = new GameObject("Night Probe");
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(0f, 2.4f, 1f);
            var probe = go.AddComponent<ReflectionProbe>();
            float d = Front - Back;
            probe.size = new Vector3(2f * HX, H + 0.5f, d);
            probe.center = new Vector3(0f, H * 0.5f - 2.4f, (Front + Back) * 0.5f - 1f);
            probe.boxProjection = true;
            probe.resolution = 256;
            probe.hdr = true;
            probe.importance = 2;
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            int mask = ~0;
            foreach (var layer in new[] { "RCCP_Vehicle", "RCCP_WheelCollider" })
            {
                int l = LayerMask.NameToLayer(layer);
                if (l >= 0) mask &= ~(1 << l);
            }
            probe.cullingMask = mask;
            return probe;
        }

        /// <summary>The graffiti font as a TextMeshPro asset, made once from the TTF (static, all capitals and marks).</summary>
        static TMP_FontAsset Font()
        {
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (existing != null) return existing;
            var ttf = AssetDatabase.LoadAssetAtPath<Font>(FontTtf);
            if (ttf == null) { Debug.LogWarning("[Night Garage] " + FontTtf + " missing: slogans skipped."); return null; }
            var fa = TMP_FontAsset.CreateFontAsset(ttf, 96, 10, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            fa.name = "SedgwickAveDisplay SDF";
            AssetDatabase.CreateAsset(fa, FontAssetPath);
            fa.atlasTexture.name = "SedgwickAveDisplay Atlas";
            AssetDatabase.AddObjectToAsset(fa.atlasTexture, fa);
            fa.material.name = "SedgwickAveDisplay Material";
            AssetDatabase.AddObjectToAsset(fa.material, fa);
            fa.TryAddCharacters("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 .,!?'-/&#:");
            fa.atlasPopulationMode = AtlasPopulationMode.Static;
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
            return fa;
        }

        // ---------------------------------------------------------------- helpers

        static Vector3 Aim(Vector3 from, Vector3 to) { return Quaternion.LookRotation(to - from).eulerAngles; }

        static GameObject Off(GameObject g)
        {
            g.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            return g;
        }

        static Transform Group(string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            return t;
        }

        static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material m, Vector3 euler = default(Vector3))
        {
            var g = GameObject.CreatePrimitive(type);
            g.name = name;
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localRotation = Quaternion.Euler(euler);
            g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = m;
            return g;
        }

        static Light AddLight(Transform parent, string name, LightType type, Vector3 pos, Vector3 euler, Color color, float intensity, float range, float angle)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            var l = go.AddComponent<Light>();
            l.type = type;
            l.color = color;
            l.intensity = intensity;
            if (type != LightType.Directional) l.range = range;
            if (type == LightType.Spot) { l.spotAngle = angle; l.innerSpotAngle = angle * 0.55f; }
            l.shadows = LightShadows.None;
            return l;
        }

        static Material Lit(string name, Color color, float smooth, float metal)
        {
            string path = Dir + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Emissive(string name, Color hdr)
        {
            string path = Dir + name + ".mat";
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(unlit); AssetDatabase.CreateAsset(m, path); }
            m.shader = unlit;
            m.SetColor("_BaseColor", hdr);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Texture2D MakeTex(string path, int size, System.Func<float, float, Color> pixel)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    px[y * size + x] = pixel((float)x / size, (float)y / size);
            tex.SetPixels(px);
            tex.Apply();
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.anisoLevel = 8;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static float Hash(int x, int y)
        {
            uint h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return (h ^ (h >> 16)) / (float)uint.MaxValue;
        }
    }
}
