using System.Collections.Generic;
using ShiftRush.UI;
using ShiftRush.VFX;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ShiftRush.EditorTools
{
    /// <summary>
    /// The garage as the crew's workshop: an industrial hall with a row of tall windows on the back wall, real
    /// sunlight pouring through them and laying the window frames across a polished concrete floor, steel trusses
    /// overhead, shelving full of boxes and tyres, a tyre rack, coral tool chests, a workbench, a two-post lift, a
    /// compressor and oil drums round the walls. The car stands still on the floor in its bay (no turntable spin) under
    /// one fixed, tuned light. Builds into the open MainMenu under Showroom/Workshop Set. The stream screen, skyline
    /// and sky are shared with the airstrip and never touched.
    ///
    /// SHIFT RUSH → Garage Set → Build Workshop    builds (or rebuilds) it and switches to it.
    /// SHIFT RUSH → Garage Set → Use Workshop      switches to it without rebuilding.
    /// SHIFT RUSH → Garage Set → Use Airstrip      back to the night airstrip (turntable spinning again).
    ///
    /// Tall things only stand out past the camera's orbit (13 m from the car), so the orbiting camera never ends up
    /// behind a prop. Shiny SSR (paid, optional) is reached by type name, so the project compiles without it.
    /// </summary>
    public static class GarageStudioBuilder
    {
        const string Dir = "Assets/_ShiftRush/Art/Studio/";
        const string SetName = "Workshop Set";
        const float HX = 26f, HZ = 24f, H = 11f;   // half width, half depth, wall height: big, so the props sit far back and the car reads big
        const float WinBottom = 4f, WinTop = 10f, WinWidth = 4.2f;
        static readonly float[] WinX = { -21f, -15f, -9f, -3f, 3f, 9f, 15f, 21f };
        // Sun travels toward +Z (in through the back windows) and a little toward +X, low enough to reach the car.
        static readonly Vector3 SunEuler = new Vector3(20f, 10f, 0f);
        const float CarYaw = 352f;  // the car's fixed angle: a front three-quarter view from the camera's start
        // Stream screen placement: behind and right of the car from the garage camera, face turned to the camera.
        static readonly Vector3 ScreenPos = new Vector3(-7.5f, -1.39f, -4.2f);
        const float ScreenYaw = 219f;
        static readonly Vector3 AirScreenPos = new Vector3(0.3f, -1.39f, -15.07f);
        const float AirScreenYaw = 180.84f;

        static readonly Color Coral = new Color32(255, 128, 108, 255);
        static readonly Color Cream = new Color32(245, 233, 213, 255);
        static readonly Color ChestOrange = new Color(0.78f, 0.3f, 0.17f);
        static readonly Color Daylight = new Color(1f, 0.93f, 0.8f);

        static readonly string[] AirstripPieces = { "Wet Tarmac", "Runway", "Heavy Lifter", "Cargo Plane", "Floodlights", "Car Lights", "Police Far Off", "Atmosphere", "Wet Reflections" };

        static Transform root;
        static System.Random rng;
        static TMP_FontAsset font;

        [MenuItem("SHIFT RUSH/Garage Set/Build Workshop")]
        public static void Build()
        {
            var showroom = Object.FindFirstObjectByType<Showroom>();
            if (showroom == null) { Debug.LogError("[Workshop] Open the MainMenu scene first."); return; }
            if (!AssetDatabase.IsValidFolder("Assets/_ShiftRush/Art/Studio")) AssetDatabase.CreateFolder("Assets/_ShiftRush/Art", "Studio");
            rng = new System.Random(13);
            font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_ShiftRush/Art/Fonts/BigShouldersDisplay-Black SDF.asset");

            // The owner's own placard edits survive a rebuild: lift it out first, put it back after.
            var oldSet = showroom.transform.Find(SetName);
            var keptPlacard = oldSet != null ? oldSet.Find("Car Name Placard") : null;
            if (keptPlacard != null) keptPlacard.SetParent(showroom.transform, true);
            foreach (var n in new[] { SetName, "Studio Set" })
            {
                var old = showroom.transform.Find(n);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }
            root = new GameObject(SetName).transform;
            root.SetParent(showroom.transform, false);

            Floor();
            Walls();
            BackWall();
            Roof();
            var sun = Lights();
            SunShafts();
            Dust();
            Shelving();
            TyreRack();
            Chests();
            Workbench();
            Lift();
            Clutter();
            Stencil();
            TMP_Text nameDecal;
            if (keptPlacard != null) { keptPlacard.SetParent(root, true); nameDecal = keptPlacard.GetComponentInChildren<TMP_Text>(true); }
            else nameDecal = CarNameDecal();
            var logo = Logo(out var logoImage);
            ContactShadow();
            bool ssr = Reflections();
            if (ssr) Receive(root.Find("Floor").gameObject);

            var set = root.gameObject.AddComponent<StudioSet>();
            root.gameObject.AddComponent<GarageLighting>(); // Settings → Garage Lighting scales the reflections
            set.sun = sun;
            set.carNameDecal = nameDecal;
            set.logoText = logo;
            set.logoImage = logoImage;

            Use(true);
            AssetDatabase.SaveAssets();
            set.stageReflection = Probe(showroom, set);
            ShowroomCameraSetup.Blockers(root); // what the garage camera keeps clear of
            EditorSceneManager.MarkSceneDirty(showroom.gameObject.scene);
            EditorSceneManager.SaveScene(showroom.gameObject.scene);
            Debug.Log("[Workshop] Built the crew workshop" + (ssr ? " with Shiny SSR floor reflections." : "."));
        }

        [MenuItem("SHIFT RUSH/Garage Set/Use Workshop")]
        public static void UseWorkshop() { Use(true); NightGarageBuilder.Pick(0); Save(); }

        [MenuItem("SHIFT RUSH/Garage Set/Use Airstrip")]
        public static void UseAirstrip()
        {
            var sr = Object.FindFirstObjectByType<Showroom>();
            var air = sr != null ? sr.transform.Find("Showcase Set") : null;
            if (air == null || air.Find("Wet Tarmac") == null)
            {
                Debug.LogWarning("[Workshop] The airstrip pieces were removed to save space. Rebuild them with SHIFT RUSH → Build Menu Showcase first.");
                return;
            }
            Use(false); Save();
        }

        static void Save()
        {
            var showroom = Object.FindFirstObjectByType<Showroom>();
            if (showroom == null) return;
            EditorSceneManager.MarkSceneDirty(showroom.gameObject.scene);
            EditorSceneManager.SaveScene(showroom.gameObject.scene);
        }

        /// <summary>
        /// Switches the garage between the workshop and the airstrip. In the workshop the car stands still on the floor
        /// (no plinth, no glow ring, no spin); on the airstrip the turntable comes back.
        /// </summary>
        internal static void Use(bool workshop)
        {
            var showroom = Object.FindFirstObjectByType<Showroom>();
            if (showroom == null) { Debug.LogError("[Workshop] Open the MainMenu scene first."); return; }
            var set = showroom.transform.Find(SetName);
            if (workshop && set == null) { Debug.LogError("[Workshop] Build it first (SHIFT RUSH → Garage Set → Build Workshop)."); return; }
            if (set != null) set.gameObject.SetActive(workshop);
            var air = showroom.transform.Find("Showcase Set");
            if (air != null)
                foreach (var n in AirstripPieces)
                {
                    var t = air.Find(n);
                    if (t != null) t.gameObject.SetActive(!workshop);
                }

            var plinth = showroom.transform.Find("Turntable/Plinth");
            var ring = showroom.transform.Find("Glow Ring");
            var turntable = showroom.transform.Find("Turntable");
            var so = new SerializedObject(showroom);
            so.FindProperty("turntableSpeed").floatValue = workshop ? 0f : 9f;
            so.FindProperty("orbitSway").floatValue = workshop ? 0f : 6f;
            // Garage framing for the full-screen garage UI: the car sits in the open space, clear of the cards.
            so.FindProperty("garagePitch").floatValue = workshop ? 6f : 13f;
            so.FindProperty("garageDistance").floatValue = workshop ? 11.5f : 13f;
            so.FindProperty("garageOffset").vector3Value = workshop ? new Vector3(1.1f, -1.5f, 0f) : new Vector3(0f, -1f, 0.6f);
            if (workshop && turntable != null) turntable.localRotation = Quaternion.Euler(0f, CarYaw, 0f);

            // Track select shows and hides this list. The workshop leaves the plinth and ring out of it (they stay off).
            var hide = so.FindProperty("hideWhenPosed");
            var list = new List<GameObject>();
            for (int i = 0; i < hide.arraySize; i++)
            {
                var g = hide.GetArrayElementAtIndex(i).objectReferenceValue as GameObject;
                if (g == null) continue;
                if (workshop && plinth != null && g == plinth.gameObject) continue;
                if (workshop && ring != null && g == ring.gameObject) continue;
                if (!list.Contains(g)) list.Add(g);
            }
            if (set != null && !list.Contains(set.gameObject)) list.Add(set.gameObject);
            if (!workshop)
            {
                if (plinth != null && !list.Contains(plinth.gameObject)) list.Add(plinth.gameObject);
                if (ring != null && !list.Contains(ring.gameObject)) list.Add(ring.gameObject);
            }
            hide.arraySize = list.Count;
            for (int i = 0; i < list.Count; i++) hide.GetArrayElementAtIndex(i).objectReferenceValue = list[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            // The stream screen stands behind and to the right of the car in the workshop (owner's call, 3 Dec 2026),
            // and goes back to its airstrip spot when the airstrip is on. Only its placement changes.
            var screen = air != null ? air.Find("Stream Screen") : null;
            // Moved into the workshop only from its airstrip spot: once it's in the workshop, the owner's placement stays.
            bool atAirstrip = screen != null && (screen.localPosition - AirScreenPos).sqrMagnitude < 0.01f;
            if (screen != null && (workshop ? atAirstrip : true))
            {
                screen.localPosition = workshop ? ScreenPos : AirScreenPos;
                screen.localRotation = Quaternion.Euler(0f, workshop ? ScreenYaw : AirScreenYaw, 0f);
            }
            if (plinth != null) plinth.gameObject.SetActive(!workshop);
            if (ring != null) ring.gameObject.SetActive(!workshop);
            if (!workshop)
            {
                Swap(plinth, AssetDatabase.LoadAssetAtPath<Material>("Assets/_ShiftRush/Art/Materials/M_ShowroomPlinth.mat"));
                Swap(ring, AssetDatabase.LoadAssetAtPath<Material>("Assets/_ShiftRush/Art/Materials/M_ShowroomRing.mat"));
            }
        }

        static void Swap(Transform t, Material m)
        {
            if (t == null || m == null) return;
            var r = t.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = m;
        }

        // ---------------------------------------------------------------- floor

        static void Floor()
        {
            var tex = MakeTex(Dir + "T_WorkshopFloor.png", 1024, (u, v) =>
            {
                // Polished concrete: soft mottling, saw-cut joints, a few oil stains.
                float mottle = Fbm(u, v, 6, 5);
                float tone = 0.34f + (mottle - 0.5f) * 0.08f;
                float stain = Mathf.InverseLerp(0.62f, 0.78f, Fbm(u + 0.37f, v + 0.11f, 3, 4));
                tone -= stain * 0.12f;
                float gu = Mathf.Abs(Mathf.Repeat(u * 8f, 1f) - 0.5f), gv = Mathf.Abs(Mathf.Repeat(v * 8f, 1f) - 0.5f);
                float joint = Mathf.Max(Mathf.InverseLerp(0.494f, 0.5f, gu), Mathf.InverseLerp(0.494f, 0.5f, gv));
                tone = Mathf.Lerp(tone, tone * 0.55f, joint);
                return new Color(tone * 1.02f, tone, tone * 0.96f, 1f);
            });
            var m = Lit("M_WS_Floor", Color.white, 0.58f, 0f);
            m.SetTexture("_BaseMap", tex);
            m.SetTextureScale("_BaseMap", new Vector2(1.2f, 1.2f));
            // Top flush with the ground the car's wheels stand on.
            var f = Prim(PrimitiveType.Cube, "Floor", root, new Vector3(0f, -0.05f, 0f), new Vector3(2f * HX, 0.1f, 2f * HZ), m);
            f.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            // The car's bay: coral painted lines either side and across the back.
            var paint = Lit("M_WS_BayPaint", Coral * 0.85f, 0.4f, 0f);
            var bay = new GameObject("Bay Lines").transform;
            bay.SetParent(root, false);
            bay.localRotation = Quaternion.Euler(0f, CarYaw, 0f);
            Off(Prim(PrimitiveType.Cube, "Line L", bay, new Vector3(-1.75f, 0.002f, 0f), new Vector3(0.12f, 0.004f, 6.4f), paint));
            Off(Prim(PrimitiveType.Cube, "Line R", bay, new Vector3(1.75f, 0.002f, 0f), new Vector3(0.12f, 0.004f, 6.4f), paint));
            Off(Prim(PrimitiveType.Cube, "Line Back", bay, new Vector3(0f, 0.002f, -3.2f), new Vector3(3.62f, 0.004f, 0.12f), paint));
        }

        // ---------------------------------------------------------------- walls

        static Material wallMat, lowerMat, steelMat;

        static void Walls()
        {
            var t = Group("Walls");
            var tex = MakeTex(Dir + "T_WorkshopWall.png", 512, (u, v) =>
            {
                // Corrugated metal sheeting, weathered, grimier toward the floor.
                float rib = 0.5f + 0.5f * Mathf.Cos(u * Mathf.PI * 2f * 16f);
                float grime = Fbm(u, v, 6, 4) * Mathf.Lerp(0.6f, 0.15f, v);
                float tone = 0.55f + rib * 0.07f - grime * 0.18f;
                return new Color(tone * 0.98f, tone, tone * 1.02f, 1f);
            });
            wallMat = Lit("M_WS_Wall", Color.white, 0.3f, 0.25f);
            wallMat.SetTexture("_BaseMap", tex);
            wallMat.SetTextureScale("_BaseMap", new Vector2(3f, 1f));
            lowerMat = Lit("M_WS_LowerWall", new Color(0.34f, 0.35f, 0.36f), 0.2f, 0f);
            steelMat = Lit("M_WS_Steel", new Color(0.13f, 0.135f, 0.14f), 0.45f, 0.7f);

            // Side walls and the front wall (behind the camera's start).
            Off(Prim(PrimitiveType.Cube, "Wall Left", t, new Vector3(-HX, H * 0.5f, 0f), new Vector3(0.3f, H, 2f * HZ), wallMat));
            Off(Prim(PrimitiveType.Cube, "Wall Right", t, new Vector3(HX, H * 0.5f, 0f), new Vector3(0.3f, H, 2f * HZ), wallMat));
            Off(Prim(PrimitiveType.Cube, "Wall Front", t, new Vector3(0f, H * 0.5f, HZ), new Vector3(2f * HX, H, 0.3f), wallMat));
            foreach (var side in new[] { -1f, 1f })
                Off(Prim(PrimitiveType.Cube, "Dado", t, new Vector3(side * (HX - 0.17f), 0.6f, 0f), new Vector3(0.05f, 1.2f, 2f * HZ - 0.4f), lowerMat));
            Off(Prim(PrimitiveType.Cube, "Dado Front", t, new Vector3(0f, 0.6f, HZ - 0.17f), new Vector3(2f * HX - 0.4f, 1.2f, 0.05f), lowerMat));

            // Steel columns along the side walls, one under each roof truss.
            for (float z = -HZ + 3f; z < HZ; z += 6f)
                foreach (var side in new[] { -1f, 1f })
                    Off(Prim(PrimitiveType.Cube, "Column", t, new Vector3(side * (HX - 0.35f), H * 0.5f, z), new Vector3(0.4f, H, 0.3f), steelMat));

            // A closed roller door on the right wall.
            var door = Lit("M_WS_RollerDoor", new Color(0.3f, 0.31f, 0.32f), 0.35f, 0.5f);
            var g = new GameObject("Roller Door").transform;
            g.SetParent(t, false);
            g.localPosition = new Vector3(HX - 0.2f, 0f, 3f);
            Off(Prim(PrimitiveType.Cube, "Door", g, new Vector3(0f, 2.7f, 0f), new Vector3(0.1f, 5.4f, 6f), door));
            for (float y = 0.3f; y < 5.4f; y += 0.3f) Off(Prim(PrimitiveType.Cube, "Slat", g, new Vector3(-0.06f, y, 0f), new Vector3(0.02f, 0.03f, 6f), steelMat));
            Off(Prim(PrimitiveType.Cube, "Box", g, new Vector3(-0.2f, 5.7f, 0f), new Vector3(0.6f, 0.6f, 6.4f), steelMat));
        }

        /// <summary>The back wall is built round its window openings, so the sun really comes in through them.</summary>
        static void BackWall()
        {
            var t = Group("Back Wall");
            float z = -HZ;
            Prim(PrimitiveType.Cube, "Lower", t, new Vector3(0f, WinBottom * 0.5f, z), new Vector3(2f * HX, WinBottom, 0.3f), lowerMat);
            Prim(PrimitiveType.Cube, "Upper", t, new Vector3(0f, (WinTop + H) * 0.5f, z), new Vector3(2f * HX, H - WinTop, 0.3f), wallMat);
            // Piers between the windows (and out to the corners).
            var edges = new List<float> { -HX };
            foreach (var x in WinX) { edges.Add(x - WinWidth * 0.5f); edges.Add(x + WinWidth * 0.5f); }
            edges.Add(HX);
            for (int i = 0; i < edges.Count; i += 2)
            {
                float a = edges[i], b = edges[i + 1];
                Prim(PrimitiveType.Cube, "Pier", t, new Vector3((a + b) * 0.5f, (WinBottom + WinTop) * 0.5f, z), new Vector3(b - a, WinTop - WinBottom, 0.3f), wallMat);
            }
            // Each window: a steel frame grid (it throws the stripes on the floor) and bright, blown-out panes.
            var frame = Lit("M_WS_WindowFrame", new Color(0.08f, 0.085f, 0.09f), 0.4f, 0.6f);
            var pane = Emissive("M_WS_Daylight", Daylight * 1.35f);
            foreach (var x in WinX)
            {
                var w = new GameObject("Window").transform;
                w.SetParent(t, false);
                w.localPosition = new Vector3(x, 0f, z);
                float hgt = WinTop - WinBottom;
                Off(Prim(PrimitiveType.Quad, "Panes", w, new Vector3(0f, (WinBottom + WinTop) * 0.5f, -0.02f), new Vector3(WinWidth, hgt, 1f), pane, new Vector3(0f, 180f, 0f)));
                for (int c = 0; c <= 3; c++)
                    Prim(PrimitiveType.Cube, "Mullion", w, new Vector3(-WinWidth * 0.5f + c * WinWidth / 3f, (WinBottom + WinTop) * 0.5f, 0.04f), new Vector3(0.1f, hgt, 0.12f), frame);
                for (int r = 0; r <= 4; r++)
                    Prim(PrimitiveType.Cube, "Transom", w, new Vector3(0f, WinBottom + r * hgt / 4f, 0.04f), new Vector3(WinWidth, 0.09f, 0.12f), frame);
            }
        }

        static void Roof()
        {
            var t = Group("Roof");
            var roof = Lit("M_WS_Roof", new Color(0.12f, 0.12f, 0.125f), 0.2f, 0.3f);
            Prim(PrimitiveType.Cube, "Roof", t, new Vector3(0f, H + 0.6f, 0f), new Vector3(2f * HX + 0.6f, 0.2f, 2f * HZ + 0.6f), roof);
            // Warren trusses across the hall.
            for (float z = -HZ + 3f; z < HZ; z += 6f)
            {
                var tr = new GameObject("Truss").transform;
                tr.SetParent(t, false);
                tr.localPosition = new Vector3(0f, 0f, z);
                Off(Prim(PrimitiveType.Cube, "Top Chord", tr, new Vector3(0f, H + 0.35f, 0f), new Vector3(2f * HX, 0.22f, 0.22f), steelMat));
                Off(Prim(PrimitiveType.Cube, "Bottom Chord", tr, new Vector3(0f, H - 0.75f, 0f), new Vector3(2f * HX, 0.18f, 0.18f), steelMat));
                const float bay = 2.4f;
                for (float x = -HX + bay * 0.5f; x < HX; x += bay)
                {
                    float lean = (Mathf.RoundToInt((x + HX) / bay) % 2 == 0) ? 45f : -45f;
                    Off(Prim(PrimitiveType.Cube, "Web", tr, new Vector3(x, H - 0.2f, 0f), new Vector3(0.08f, 1.55f, 0.08f), steelMat, new Vector3(0f, 0f, lean)));
                }
            }
            // Two rows of strip lights hanging under the trusses.
            var tube = Emissive("M_WS_Tube", new Color(1f, 0.98f, 0.94f) * 1.6f);
            var housing = Lit("M_WS_Housing", new Color(0.55f, 0.56f, 0.57f), 0.4f, 0.4f);
            foreach (var x in new[] { -16f, -8f, 8f, 16f })
                for (float z = -18f; z <= 18f; z += 6f)
                {
                    Off(Prim(PrimitiveType.Cube, "Housing", t, new Vector3(x, H - 1.75f, z), new Vector3(0.28f, 0.1f, 2.2f), housing));
                    Off(Prim(PrimitiveType.Cube, "Tube", t, new Vector3(x, H - 1.81f, z), new Vector3(0.12f, 0.04f, 2.1f), tube));
                    Off(Prim(PrimitiveType.Cylinder, "Chain", t, new Vector3(x, H - 1f, z), new Vector3(0.015f, 0.75f, 0.015f), steelMat));
                }
        }

        // ---------------------------------------------------------------- light

        static Light Lights()
        {
            var t = Group("Lights");
            // The sun through the back windows: the main light, soft shadows, the window frames striped on the floor.
            var sun = AddLight(t, "Workshop Sun", LightType.Directional, Vector3.zero, SunEuler, new Color(1f, 0.9f, 0.76f), 2.6f, 0f, 0f);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.95f;
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.4f;
            // A soft key from the camera's side so the car's face and paint read, never in silhouette.
            var keyPos = new Vector3(6.5f, 5.5f, 9f);
            AddLight(t, "Car Key", LightType.Spot, keyPos, Aim(keyPos, new Vector3(0f, 0.6f, 0f)), new Color(1f, 0.96f, 0.9f), 70f, 18f, 42f);
            // Strip-light fill from above, and a cool bounce from the floor's sunlit patch onto the car's flank.
            AddLight(t, "Overhead Fill", LightType.Spot, new Vector3(0f, 8f, 0f), new Vector3(90f, 0f, 0f), new Color(1f, 0.98f, 0.94f), 70f, 14f, 80f);
            var bouncePos = new Vector3(-5f, 1.2f, -3f);
            AddLight(t, "Bounce", LightType.Spot, bouncePos, Aim(bouncePos, new Vector3(0f, 0.7f, 0f)), new Color(1f, 0.92f, 0.82f), 18f, 10f, 70f);
            // Soft warm washes on the walls so the shelving and chests read in the shade.
            var washL = new Vector3(-10f, 8f, 2f);
            AddLight(t, "Wall Wash Left", LightType.Spot, washL, Aim(washL, new Vector3(-HX, 1.8f, -2f)), new Color(1f, 0.9f, 0.78f), 110f, 26f, 75f);
            var washB = new Vector3(0f, 8f, -8f);
            AddLight(t, "Wall Wash Back", LightType.Spot, washB, Aim(washB, new Vector3(0f, 1.5f, -HZ)), new Color(1f, 0.9f, 0.78f), 90f, 26f, 90f);
            var washR = new Vector3(10f, 8f, -2f);
            AddLight(t, "Wall Wash Right", LightType.Spot, washR, Aim(washR, new Vector3(HX, 1.8f, -6f)), new Color(1f, 0.9f, 0.78f), 110f, 26f, 75f);
            return sun;
        }

        static Vector3 Aim(Vector3 from, Vector3 to) { return Quaternion.LookRotation(to - from).eulerAngles; }

        /// <summary>Soft shafts of light from each window along the sun's path: crossed additive sheets.</summary>
        static void SunShafts()
        {
            var t = Group("Sun Shafts");
            var tex = MakeTex(Dir + "T_SunShaft.png", 256, (u, v) =>
            {
                float edge = Mathf.Clamp01(1f - Mathf.Pow(Mathf.Abs(u - 0.5f) * 2f, 3f));
                float along = Mathf.SmoothStep(0f, 0.3f, v) * Mathf.SmoothStep(1f, 0.7f, v);
                return new Color(1f, 1f, 1f, edge * along);
            }, TextureWrapMode.Clamp);
            var m = Additive("M_WS_SunShaft", tex, new Color(1f, 0.9f, 0.75f, 0.06f));
            Vector3 dir = Quaternion.Euler(SunEuler) * Vector3.forward;
            foreach (var x in WinX)
            {
                Vector3 from = new Vector3(x, (WinBottom + WinTop) * 0.5f, -HZ + 0.2f);
                float len = from.y / Mathf.Max(0.1f, -dir.y);
                Vector3 to = from + dir * len;
                var g = new GameObject("Shaft").transform;
                g.SetParent(t, false);
                g.localPosition = (from + to) * 0.5f;
                g.localRotation = Quaternion.FromToRotation(Vector3.up, (from - to).normalized);
                for (int k = 0; k < 2; k++)
                {
                    var q = Prim(PrimitiveType.Quad, "Sheet", g, Vector3.zero, new Vector3(WinWidth * 0.9f, len, 1f), m, new Vector3(0f, k * 90f, 0f));
                    var r = q.GetComponent<Renderer>();
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
            }
        }

        static void Dust()
        {
            var tex = MakeTex(Dir + "T_Mote.png", 64, (u, v) =>
            {
                float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
                float a = Mathf.Clamp01(1f - d);
                return new Color(1f, 1f, 1f, a * a);
            }, TextureWrapMode.Clamp);
            var m = Additive("M_WS_Dust", tex, new Color(1f, 0.93f, 0.82f, 0.45f));
            var go = new GameObject("Dust");
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(0f, 3.5f, -6f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.prewarm = true;
            main.startLifetime = 10f; main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.04f);
            main.maxParticles = 500; main.useUnscaledTime = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 45f;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(28f, 6f, 14f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.1f; noise.frequency = 0.2f; noise.scrollSpeed = 0.08f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
        }

        // ---------------------------------------------------------------- props

        static Material Mat(string name, Color c, float smooth = 0.35f, float metal = 0f) { return Lit(name, c, smooth, metal); }

        static void Shelving()
        {
            var t = Group("Shelving");
            var upright = Mat("M_WS_Rack", new Color(0.16f, 0.2f, 0.26f), 0.4f, 0.5f);
            var board = Mat("M_WS_RackBoard", new Color(0.35f, 0.33f, 0.3f), 0.3f, 0.2f);
            var card = Mat("M_WS_Cardboard", new Color(0.5f, 0.38f, 0.24f), 0.15f);
            var card2 = Mat("M_WS_Cardboard2", new Color(0.42f, 0.32f, 0.21f), 0.15f);
            var rubber = Mat("M_WS_Rubber", new Color(0.035f, 0.035f, 0.035f), 0.3f);
            var cans = new[] { Mat("M_WS_CanRed", new Color(0.6f, 0.1f, 0.08f), 0.5f, 0.6f), Mat("M_WS_CanBlue", new Color(0.12f, 0.25f, 0.55f), 0.5f, 0.6f), Mat("M_WS_CanCream", Cream * 0.8f, 0.5f, 0.6f) };
            // Left wall racks, plus two on the back wall either side of the stream screen.
            var spots = new List<(Vector3, float)>
            {
                (new Vector3(-HX + 0.6f, 0f, -16f), 90f), (new Vector3(-HX + 0.6f, 0f, -10f), 90f), (new Vector3(-HX + 0.6f, 0f, -4f), 90f),
                (new Vector3(-HX + 0.6f, 0f, 2f), 90f), (new Vector3(-HX + 0.6f, 0f, 8f), 90f),
                (new Vector3(12f, 0f, -HZ + 0.6f), 0f),
            };
            foreach (var (pos, yaw) in spots)
            {
                var g = new GameObject("Rack").transform;
                g.SetParent(t, false);
                g.localPosition = pos;
                g.localRotation = Quaternion.Euler(0f, yaw, 0f);
                const float w = 2.6f, d = 0.8f, h = 3.2f;
                foreach (var sx in new[] { -1f, 1f })
                    foreach (var sz in new[] { -1f, 1f })
                        Prim(PrimitiveType.Cube, "Upright", g, new Vector3(sx * w * 0.5f, h * 0.5f, sz * d * 0.5f), new Vector3(0.07f, h, 0.07f), upright);
                for (int s = 0; s < 4; s++)
                {
                    float y = 0.15f + s * 0.95f;
                    Prim(PrimitiveType.Cube, "Shelf", g, new Vector3(0f, y, 0f), new Vector3(w, 0.04f, d), board);
                    if (s == 3 && rng.NextDouble() < 0.3) continue;
                    // Fill the shelf: boxes, tyres lying flat, or paint cans.
                    float x = -w * 0.5f + 0.1f;
                    while (x < w * 0.5f - 0.35f)
                    {
                        double kind = rng.NextDouble();
                        if (kind < 0.55)
                        {
                            float bw = 0.35f + (float)rng.NextDouble() * 0.5f, bh = 0.25f + (float)rng.NextDouble() * 0.45f;
                            if (x + bw > w * 0.5f - 0.05f) break;
                            Prim(PrimitiveType.Cube, "Box", g, new Vector3(x + bw * 0.5f, y + 0.02f + bh * 0.5f, (float)(rng.NextDouble() - 0.5) * 0.15f), new Vector3(bw, bh, 0.55f), rng.NextDouble() < 0.5 ? card : card2, new Vector3(0f, (float)(rng.NextDouble() - 0.5) * 10f, 0f));
                            x += bw + 0.05f;
                        }
                        else if (kind < 0.8)
                        {
                            for (int k = 0; k < 2; k++)
                                Prim(PrimitiveType.Cylinder, "Tyre", g, new Vector3(x + 0.33f, y + 0.12f + k * 0.21f, 0f), new Vector3(0.64f, 0.1f, 0.64f), rubber);
                            x += 0.7f;
                        }
                        else
                        {
                            for (int k = 0; k < 3 && x < w * 0.5f - 0.2f; k++)
                            {
                                Prim(PrimitiveType.Cylinder, "Can", g, new Vector3(x + 0.1f, y + 0.16f, 0f), new Vector3(0.18f, 0.14f, 0.18f), cans[rng.Next(cans.Length)]);
                                x += 0.22f;
                            }
                            x += 0.08f;
                        }
                    }
                }
            }
        }

        static void TyreRack()
        {
            var t = Group("Tyre Rack");
            var rubber = Mat("M_WS_Rubber", new Color(0.035f, 0.035f, 0.035f), 0.3f);
            var rim = Mat("M_WS_Rim", new Color(0.55f, 0.56f, 0.58f), 0.7f, 0.9f);
            var bar = Mat("M_WS_Rack", new Color(0.16f, 0.2f, 0.26f), 0.4f, 0.5f);
            var g = new GameObject("Rack").transform;
            g.SetParent(t, false);
            g.localPosition = new Vector3(HX - 0.6f, 0f, -12f);
            for (int row = 0; row < 3; row++)
            {
                float y = 0.5f + row * 1.05f;
                Prim(PrimitiveType.Cube, "Bar", g, new Vector3(0f, y - 0.42f, 0f), new Vector3(0.6f, 0.05f, 6.2f), bar);
                for (int k = 0; k < 9; k++)
                {
                    float z = -2.8f + k * 0.7f;
                    Prim(PrimitiveType.Cylinder, "Tyre", g, new Vector3(0f, y, z), new Vector3(0.78f, 0.12f, 0.78f), rubber, new Vector3(0f, 0f, 90f));
                    if ((k + row) % 3 == 0) Off(Prim(PrimitiveType.Cylinder, "Rim", g, new Vector3(-0.01f, y, z), new Vector3(0.48f, 0.125f, 0.48f), rim, new Vector3(0f, 0f, 90f)));
                }
            }
            foreach (var z in new[] { -3.1f, 3.1f })
                Prim(PrimitiveType.Cube, "Post", g, new Vector3(0f, 1.6f, z), new Vector3(0.08f, 3.2f, 0.08f), bar);
        }

        static void Chests()
        {
            var t = Group("Tool Chests");
            var paint = Mat("M_WS_Chest", ChestOrange, 0.55f, 0.35f);
            var handle = Mat("M_WS_Chrome", new Color(0.7f, 0.7f, 0.72f), 0.85f, 1f);
            var black = Mat("M_WS_Black", new Color(0.03f, 0.03f, 0.03f), 0.3f);
            // Along the back wall, either side of the stream screen, and a pair on the right wall.
            var spots = new (Vector3 pos, float yaw)[]
            {
                (new Vector3(-18f, 0f, -HZ + 0.55f), 0f), (new Vector3(-2f, 0f, -HZ + 0.55f), 0f), (new Vector3(2.2f, 0f, -HZ + 0.55f), 0f),
                (new Vector3(6.4f, 0f, -HZ + 0.55f), 0f), (new Vector3(18f, 0f, -HZ + 0.55f), 0f),
                (new Vector3(HX - 0.55f, 0f, 12f), -90f),
            };
            foreach (var (pos, yaw) in spots)
            {
                var g = new GameObject("Chest").transform;
                g.SetParent(t, false);
                g.localPosition = pos;
                g.localRotation = Quaternion.Euler(0f, yaw, 0f);
                g.localScale = Vector3.one * 0.82f; // real chest size, well under the car's height
                Prim(PrimitiveType.Cube, "Base", g, new Vector3(0f, 0.6f, 0f), new Vector3(1.9f, 1f, 0.7f), paint);
                Prim(PrimitiveType.Cube, "Top Box", g, new Vector3(0f, 1.42f, -0.05f), new Vector3(1.85f, 0.6f, 0.55f), paint);
                Off(Prim(PrimitiveType.Cube, "Worktop", g, new Vector3(0f, 1.11f, 0f), new Vector3(1.94f, 0.03f, 0.74f), black));
                for (int k = 0; k < 4; k++) Off(Prim(PrimitiveType.Cube, "Handle", g, new Vector3(0f, 0.3f + k * 0.21f, 0.36f), new Vector3(1.4f, 0.02f, 0.02f), handle));
                for (int k = 0; k < 2; k++) Off(Prim(PrimitiveType.Cube, "Handle", g, new Vector3(0f, 1.3f + k * 0.18f, 0.23f), new Vector3(1.3f, 0.02f, 0.02f), handle));
                foreach (var sx in new[] { -0.8f, 0.8f })
                    Off(Prim(PrimitiveType.Cylinder, "Caster", g, new Vector3(sx, 0.05f, 0.2f), new Vector3(0.1f, 0.03f, 0.1f), black, new Vector3(0f, 0f, 90f)));
            }
        }

        static void Workbench()
        {
            var t = Group("Workbench");
            var wood = Mat("M_WS_Wood", new Color(0.42f, 0.3f, 0.19f), 0.25f);
            var peg = Mat("M_WS_Pegboard", new Color(0.55f, 0.5f, 0.42f), 0.15f);
            var tool = Mat("M_WS_Tool", new Color(0.12f, 0.12f, 0.13f), 0.6f, 0.8f);
            var g = new GameObject("Bench").transform;
            g.SetParent(t, false);
            g.localPosition = new Vector3(-HX + 0.55f, 0f, HZ - 6f);
            g.localRotation = Quaternion.Euler(0f, 90f, 0f);
            Prim(PrimitiveType.Cube, "Top", g, new Vector3(0f, 0.95f, 0f), new Vector3(3.2f, 0.08f, 0.8f), wood);
            foreach (var sx in new[] { -1.5f, 1.5f })
                foreach (var sz in new[] { -0.33f, 0.33f })
                    Prim(PrimitiveType.Cube, "Leg", g, new Vector3(sx, 0.46f, sz), new Vector3(0.08f, 0.92f, 0.08f), steelMat);
            Off(Prim(PrimitiveType.Cube, "Pegboard", g, new Vector3(0f, 1.9f, -0.38f), new Vector3(3.2f, 1.6f, 0.03f), peg));
            for (int k = 0; k < 14; k++)
            {
                float x = -1.4f + (float)rng.NextDouble() * 2.8f, y = 1.3f + (float)rng.NextDouble() * 1.1f;
                Off(Prim(PrimitiveType.Cube, "Tool", g, new Vector3(x, y, -0.35f), new Vector3(0.04f + (float)rng.NextDouble() * 0.06f, 0.2f + (float)rng.NextDouble() * 0.3f, 0.03f), tool, new Vector3(0f, 0f, (float)(rng.NextDouble() - 0.5) * 40f)));
            }
            Prim(PrimitiveType.Cube, "Vice", g, new Vector3(1.1f, 1.08f, 0.25f), new Vector3(0.25f, 0.18f, 0.2f), tool);
        }

        static void Lift()
        {
            var t = Group("Car Lift");
            var post = Mat("M_WS_LiftPost", new Color(0.24f, 0.25f, 0.27f), 0.45f, 0.6f);
            var arm = Mat("M_WS_LiftArm", Coral * 0.75f, 0.5f, 0.3f);
            var g = new GameObject("Two Post Lift").transform;
            g.SetParent(t, false);
            g.localPosition = new Vector3(-17f, 0f, -14f);
            g.localRotation = Quaternion.Euler(0f, 20f, 0f);
            foreach (var sx in new[] { -1.6f, 1.6f })
            {
                Prim(PrimitiveType.Cube, "Post", g, new Vector3(sx, 1.9f, 0f), new Vector3(0.32f, 3.8f, 0.36f), post);
                Prim(PrimitiveType.Cube, "Base Plate", g, new Vector3(sx, 0.02f, 0f), new Vector3(0.7f, 0.04f, 0.7f), post);
                Prim(PrimitiveType.Cube, "Arm A", g, new Vector3(sx * 0.7f, 0.25f, 0.45f), new Vector3(1.2f, 0.09f, 0.14f), arm, new Vector3(0f, sx > 0 ? -25f : 25f, 0f));
                Prim(PrimitiveType.Cube, "Arm B", g, new Vector3(sx * 0.7f, 0.25f, -0.45f), new Vector3(1.2f, 0.09f, 0.14f), arm, new Vector3(0f, sx > 0 ? 25f : -25f, 0f));
            }
            Prim(PrimitiveType.Cube, "Top Beam", g, new Vector3(0f, 3.85f, 0f), new Vector3(3.6f, 0.2f, 0.25f), post);
        }

        static void Clutter()
        {
            var t = Group("Clutter");
            var drumA = Mat("M_WS_DrumBlue", new Color(0.1f, 0.22f, 0.45f), 0.45f, 0.5f);
            var drumB = Mat("M_WS_DrumRed", new Color(0.55f, 0.1f, 0.08f), 0.45f, 0.5f);
            var tank = Mat("M_WS_Compressor", new Color(0.14f, 0.32f, 0.62f), 0.5f, 0.5f);
            var rubber = Mat("M_WS_Rubber", new Color(0.035f, 0.035f, 0.035f), 0.3f);
            // Oil drums by the front left corner.
            var drums = new[] { new Vector3(-HX + 2.2f, 0f, HZ - 3.4f), new Vector3(-HX + 3.1f, 0f, HZ - 2.7f), new Vector3(-HX + 1.9f, 0f, HZ - 2.3f), new Vector3(-HX + 2.8f, 0f, HZ - 4.4f) };
            for (int i = 0; i < drums.Length; i++)
                Prim(PrimitiveType.Cylinder, "Drum", t, drums[i] + Vector3.up * 0.45f, new Vector3(0.6f, 0.45f, 0.6f), i % 2 == 0 ? drumA : drumB);
            // Compressor tank on the right, by the tyre rack.
            Prim(PrimitiveType.Cylinder, "Compressor", t, new Vector3(HX - 1.2f, 0.55f, -HZ + 2.2f), new Vector3(0.7f, 0.8f, 0.7f), tank, new Vector3(0f, 0f, 90f));
            Prim(PrimitiveType.Cube, "Motor", t, new Vector3(HX - 1.2f, 1.05f, -HZ + 2.2f), new Vector3(0.45f, 0.3f, 0.4f), steelMat);
            // Tyre stacks.
            foreach (var p in new[] { new Vector3(HX - 1.6f, 0f, -4f), new Vector3(-HX + 1.7f, 0f, 13f), new Vector3(HX - 3f, 0f, HZ - 2.5f), new Vector3(-8f, 0f, -HZ + 1.5f) })
                for (int k = 0; k < 4; k++)
                    Prim(PrimitiveType.Cylinder, "Tyre", t, p + Vector3.up * (0.13f + k * 0.26f), new Vector3(1.2f, 0.12f, 1.2f), rubber);
            // A project car under a dust cover in the back corner: tells you the crew builds cars here.
            var cloth = Mat("M_WS_Cover", new Color(0.36f, 0.34f, 0.31f), 0.15f);
            var cover = new GameObject("Covered Car").transform;
            cover.SetParent(t, false);
            cover.localPosition = new Vector3(14f, 0f, -HZ + 5f);
            cover.localRotation = Quaternion.Euler(0f, -18f, 0f);
            Prim(PrimitiveType.Cube, "Body", cover, new Vector3(0f, 0.55f, 0f), new Vector3(1.95f, 0.8f, 4.5f), cloth);
            Prim(PrimitiveType.Sphere, "Cabin", cover, new Vector3(0f, 1.0f, -0.2f), new Vector3(1.7f, 0.75f, 2.4f), cloth);
            foreach (var sx in new[] { -0.98f, 0.98f }) foreach (var sz in new[] { -1.45f, 1.45f })
                Prim(PrimitiveType.Cylinder, "Wheel", cover, new Vector3(sx, 0.33f, sz), new Vector3(0.66f, 0.12f, 0.66f), rubber, new Vector3(0f, 0f, 90f));
            // A ladder leaning on the right wall.
            var g = new GameObject("Ladder").transform;
            g.SetParent(t, false);
            g.localPosition = new Vector3(HX - 0.9f, 0f, 10f);
            g.localRotation = Quaternion.Euler(0f, 0f, 14f);
            var alu = Mat("M_WS_Alu", new Color(0.6f, 0.61f, 0.62f), 0.6f, 0.9f);
            foreach (var sz in new[] { -0.25f, 0.25f }) Prim(PrimitiveType.Cube, "Rail", g, new Vector3(0f, 1.8f, sz), new Vector3(0.05f, 3.6f, 0.07f), alu);
            for (float y = 0.3f; y < 3.5f; y += 0.3f) Off(Prim(PrimitiveType.Cube, "Rung", g, new Vector3(0f, y, 0f), new Vector3(0.04f, 0.04f, 0.5f), alu));
        }

        /// <summary>Faded crew lettering painted high on the right wall.</summary>
        static void Stencil()
        {
            if (font == null) return;
            var g = new GameObject("Stencil", typeof(RectTransform)).AddComponent<TextMeshPro>();
            g.transform.SetParent(root, false);
            g.transform.localPosition = new Vector3(HX - 0.2f, 8f, -4f);
            g.transform.localRotation = Quaternion.Euler(0f, 90f, 0f); // reads from the room
            g.rectTransform.sizeDelta = new Vector2(22f, 2.2f);
            g.font = font;
            g.text = "CHANNEL 13  CREW GARAGE";
            g.enableAutoSizing = true; g.fontSizeMin = 4f; g.fontSizeMax = 20f;
            g.characterSpacing = 10f;
            g.alignment = TextAlignmentOptions.Center;
            g.color = new Color(Cream.r, Cream.g, Cream.b, 0.55f);
            g.textWrappingMode = TextWrappingModes.NoWrap;
        }

        /// <summary>
        /// The selected car's name on a low show-floor placard beside the car, angled to the garage camera (floor
        /// lettering reads squashed from the camera's low angle). StudioSet fills in the name.
        /// </summary>
        static TextMeshPro CarNameDecal()
        {
            var g = new GameObject("Car Name Placard").transform;
            g.SetParent(root, false);
            g.localPosition = new Vector3(2.55f, 0f, -2.9f);           // left of the car from the garage camera, a touch behind
            g.localRotation = Quaternion.Euler(0f, 205f, 0f);            // back to the camera's view line, face to the camera
            var board = new GameObject("Board").transform;
            board.SetParent(g, false);
            board.localPosition = new Vector3(0f, 0.78f, 0f);
            board.localRotation = Quaternion.Euler(22f, 0f, 0f);         // top leans back, like a show stand
            var panel = Lit("M_WS_PlacardPanel", new Color(0.09f, 0.075f, 0.07f), 0.45f, 0.3f);
            var edge = Lit("M_WS_BayPaint", Coral * 0.85f, 0.4f, 0f);
            Prim(PrimitiveType.Cube, "Panel", board, new Vector3(0f, 0f, 0.04f), new Vector3(2.9f, 0.74f, 0.06f), panel);
            Off(Prim(PrimitiveType.Cube, "Edge", board, new Vector3(0f, 0.4f, 0.03f), new Vector3(2.9f, 0.06f, 0.07f), edge));
            foreach (var sx in new[] { -1.2f, 1.2f })
                Prim(PrimitiveType.Cylinder, "Leg", g, new Vector3(sx, 0.36f, 0.12f), new Vector3(0.05f, 0.36f, 0.05f), steelMat);
            if (font == null) return null;
            var t = new GameObject("Car Name", typeof(RectTransform)).AddComponent<TextMeshPro>();
            t.transform.SetParent(board, false);
            t.transform.localPosition = new Vector3(0f, -0.03f, 0f);   // TextMeshPro reads from its -Z side: the camera side
            t.rectTransform.sizeDelta = new Vector2(2.65f, 0.56f);
            t.font = font;
            t.text = "CHANNEL 13";
            t.enableAutoSizing = true; t.fontSizeMin = 2f; t.fontSizeMax = 7f;
            t.fontStyle = FontStyles.Italic;
            t.characterSpacing = 4f;
            t.alignment = TextAlignmentOptions.Center;
            t.color = Cream;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }

        /// <summary>
        /// The game logo painted big on the back wall behind the car: the name for now. Drop the real logo on the
        /// Workshop Set's StudioSet (Logo Texture) and it replaces the lettering, no rebuild needed.
        /// </summary>
        static TextMeshPro Logo(out Renderer image)
        {
            var g = new GameObject("Game Logo").transform;
            g.SetParent(root, false);
            g.localPosition = new Vector3(-9f, 2.2f, -HZ + 0.2f);
            g.localRotation = Quaternion.Euler(0f, 180f, 0f); // facing into the hall
            var m = Emissive("M_WS_Logo", Color.white);
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f); m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = (int)RenderQueue.Transparent;
            var q = Off(Prim(PrimitiveType.Quad, "Logo Image", g, new Vector3(0f, 0f, 0.02f), new Vector3(10f, 3.2f, 1f), m, new Vector3(0f, 180f, 0f)));
            image = q.GetComponent<Renderer>();
            q.SetActive(false);
            if (font == null) return null;
            var t = new GameObject("Logo Text", typeof(RectTransform)).AddComponent<TextMeshPro>();
            t.transform.SetParent(g, false);
            t.rectTransform.sizeDelta = new Vector2(11f, 3f);
            t.font = font;
            t.text = "GRIP PRO";
            t.enableAutoSizing = true; t.fontSizeMin = 6f; t.fontSizeMax = 40f;
            t.fontStyle = FontStyles.Italic;
            t.characterSpacing = 4f;
            t.alignment = TextAlignmentOptions.Center;
            t.color = new Color(Cream.r, Cream.g, Cream.b, 0.88f);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }

        /// <summary>A soft dark patch under the car so it sits on the floor (the car stands still, so it always lines up).</summary>
        static void ContactShadow()
        {
            var tex = MakeTex(Dir + "T_ContactShadow.png", 128, (u, v) =>
            {
                float x = (u - 0.5f) * 2f, y = (v - 0.5f) * 2f;
                float d = Mathf.Sqrt(x * x * 0.85f + y * y);
                float a = Mathf.Clamp01(1f - d);
                return new Color(0f, 0f, 0f, a * a * 0.85f);
            }, TextureWrapMode.Clamp);
            var m = Emissive("M_WS_ContactShadow", Color.black);
            m.SetTexture("_BaseMap", tex);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent - 10;
            var q = Off(Prim(PrimitiveType.Quad, "Contact Shadow", root, new Vector3(0f, 0.004f, 0f), new Vector3(2.6f, 5.4f, 1f), m, new Vector3(90f, CarYaw, 0f)));
            q.GetComponent<Renderer>().receiveShadows = false;
        }

        // ---------------------------------------------------------------- reflections

        /// <summary>
        /// Shiny SSR (paid, git-ignored) adds real reflections to the floor. Reached by type name so the project still
        /// compiles without it. Its renderer feature sits on the PC renderer but only runs where a volume turns it on,
        /// and only this set's volume does: races never pay for it. The same volume holds the workshop's grade.
        /// </summary>
        static bool Reflections()
        {
            const string vpPath = Dir + "VP_Workshop.asset";
            AssetDatabase.DeleteAsset(vpPath);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, vpPath);
            var ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.5f); ca.contrast.Override(8f); ca.saturation.Override(4f);
            var wb = profile.Add<WhiteBalance>(true); wb.temperature.Override(14f); wb.tint.Override(3f);
            var bloom = profile.Add<Bloom>(true); bloom.intensity.Override(0.6f); bloom.threshold.Override(1.05f); bloom.scatter.Override(0.6f);
            var vig = profile.Add<Vignette>(true); vig.intensity.Override(0.2f); vig.smoothness.Override(0.45f);
            // The menu's own look tints shadows blue and fringes edges: neutral shadows, warm highlights, clean edges here.
            var split = profile.Add<SplitToning>(true); split.shadows.Override(new Color(0.5f, 0.5f, 0.5f)); split.highlights.Override(new Color(0.56f, 0.5f, 0.44f)); split.balance.Override(0f);
            var chroma = profile.Add<ChromaticAberration>(true); chroma.intensity.Override(0.04f);

            var featureType = System.Type.GetType("ShinySSRR.ShinySSRR, ShinySSRR");
            var volumeType = System.Type.GetType("ShinySSRR.ShinyScreenSpaceRaytracedReflections, ShinySSRR");
            bool ssr = featureType != null && volumeType != null;
            if (ssr)
            {
                var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
                if (data != null && !data.rendererFeatures.Exists(f => f != null && f.GetType() == featureType))
                {
                    var feature = (ScriptableRendererFeature)ScriptableObject.CreateInstance(featureType);
                    feature.name = "Shiny SSR";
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
                }
                var comp = profile.Add(volumeType, true);
                Set(comp, "reflectionsMultiplier", 0.8f);
                Set(comp, "reflectionsMaxIntensity", 0.8f);
                Set(comp, "sampleCount", 16);
                Set(comp, "maxRayLength", 30f);
                Set(comp, "thickness", 0.4f);
                Set(comp, "smoothnessThreshold", 0.4f);
                Set(comp, "fresnel", 0.6f);
                Set(comp, "decay", 1.8f);
                Set(comp, "temporalFilter", true);
                Set(comp, "jitter", 0.4f);
            }
            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            AssetDatabase.SaveAssets();

            var vol = new GameObject("Workshop Look").AddComponent<Volume>();
            vol.transform.SetParent(root, false);
            vol.isGlobal = true;
            vol.priority = 5f;
            vol.sharedProfile = profile;
            return ssr;
        }

        static void Set(VolumeComponent comp, string field, object value)
        {
            var f = comp.GetType().GetField(field);
            if (f == null) { Debug.LogWarning("[Workshop] Shiny SSR has no setting " + field); return; }
            var p = f.GetValue(comp) as VolumeParameter;
            var m = p != null ? p.GetType().GetMethod("Override") : null;
            if (m != null) m.Invoke(p, new[] { value });
        }

        /// <summary>Shiny SSR in forward rendering only mirrors on surfaces that carry its Reflections component.</summary>
        static void Receive(GameObject g)
        {
            var type = System.Type.GetType("ShinySSRR.Reflections, ShinySSRR");
            if (type != null && g.GetComponent(type) == null) g.AddComponent(type);
        }

        static Texture Probe(Showroom showroom, StudioSet set)
        {
            var go = new GameObject("Workshop Probe");
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            var probe = go.AddComponent<ReflectionProbe>();
            probe.size = new Vector3(2f * HX, H + 1f, 2f * HZ);
            probe.center = new Vector3(0f, H * 0.5f - 1.6f, 0f);
            probe.boxProjection = true;
            probe.resolution = 256;
            probe.hdr = true;
            probe.importance = 2;
            probe.mode = ReflectionProbeMode.Baked;
            string path = Dir + "Cube_Workshop.exr";
            var turntable = showroom.transform.Find("Turntable");
            bool wasOn = turntable != null && turntable.gameObject.activeSelf;
            if (wasOn) turntable.gameObject.SetActive(false);
            // Bake under the hall's own air, not the airstrip's night fog.
            var fog = RenderSettings.fogColor; float density = RenderSettings.fogDensity;
            var ambient = RenderSettings.ambientLight; var ambientMode = RenderSettings.ambientMode;
            RenderSettings.fogColor = set.fog; RenderSettings.fogDensity = set.fogDensity;
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = set.ambient;
            bool baked = Lightmapping.BakeReflectionProbe(probe, path);
            RenderSettings.fogColor = fog; RenderSettings.fogDensity = density;
            RenderSettings.ambientMode = ambientMode; RenderSettings.ambientLight = ambient;
            if (wasOn) turntable.gameObject.SetActive(true);
            if (!baked) return null;
            AssetDatabase.ImportAsset(path);
            probe.mode = ReflectionProbeMode.Custom;
            var cube = AssetDatabase.LoadAssetAtPath<Texture>(path);
            probe.customBakedTexture = cube;
            return cube;
        }

        // ---------------------------------------------------------------- helpers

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
            // Unlit with an HDR colour: glows through bloom without relying on the emission keyword.
            string path = Dir + name + ".mat";
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(unlit); AssetDatabase.CreateAsset(m, path); }
            m.shader = unlit;
            m.SetColor("_BaseColor", hdr);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Additive(string name, Texture tex, Color tint)
        {
            string path = Dir + name + ".mat";
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 2f); // additive
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Texture2D MakeTex(string path, int size, System.Func<float, float, Color> pixel, TextureWrapMode wrap = TextureWrapMode.Repeat)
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
            imp.wrapMode = wrap;
            imp.anisoLevel = 8;
            imp.alphaIsTransparency = true;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static float Hash(int x, int y, int period)
        {
            x = ((x % period) + period) % period; y = ((y % period) + period) % period;
            uint h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return (h ^ (h >> 16)) / (float)uint.MaxValue;
        }

        static float ValueNoise(float u, float v, int period)
        {
            float x = u * period, y = v * period;
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            float a = Hash(xi, yi, period), b = Hash(xi + 1, yi, period), c = Hash(xi, yi + 1, period), d = Hash(xi + 1, yi + 1, period);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Fbm(float u, float v, int period, int octaves)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int o = 0; o < octaves; o++) { sum += ValueNoise(u, v, period) * amp; norm += amp; amp *= 0.5f; period *= 2; }
            return sum / norm;
        }
    }
}
