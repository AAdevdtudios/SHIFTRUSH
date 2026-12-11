using Cinemachine;
using ShiftRush.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ShiftRush.EditorTools
{
    /// <summary>
    /// SHIFT RUSH → Garage Set → Use Cinemachine Camera: puts the garage camera through Cinemachine (see
    /// <see cref="ShowroomCinemachine"/>) and makes it obstacle aware: every room gets "Camera Blockers", plain box
    /// colliders on their own CameraBlock layer that only the camera sees (no physics touches them). Run it again
    /// after adding props, or just rebuild the room: both room builders refresh the blockers on their own.
    /// </summary>
    public static class ShowroomCameraSetup
    {
        public const string Layer = "CameraBlock";

        [MenuItem("SHIFT RUSH/Garage Set/Use Cinemachine Camera")]
        public static void Setup()
        {
            var showroom = Object.FindFirstObjectByType<Showroom>();
            if (showroom == null) { Debug.LogError("[Garage Camera] Open the MainMenu scene first."); return; }
            int layer = EnsureLayer();
            var so = new SerializedObject(showroom);
            var cam = so.FindProperty("cam").objectReferenceValue as Camera;
            var pivot = so.FindProperty("orbitPivot").objectReferenceValue as Transform;
            if (cam == null || pivot == null) { Debug.LogError("[Garage Camera] The Showroom needs its camera and orbit pivot set."); return; }

            // The shot the rig moves: where the camera sits in the rig today.
            var shot = pivot.Find("Shot");
            if (shot == null)
            {
                shot = new GameObject("Shot").transform;
                shot.SetParent(pivot, false);
                shot.localPosition = cam.transform.localPosition;
                shot.localRotation = cam.transform.localRotation;
            }
            so.FindProperty("shot").objectReferenceValue = shot;
            so.ApplyModifiedPropertiesWithoutUndo();

            var focus = showroom.transform.Find("Camera Focus");
            if (focus == null) { focus = new GameObject("Camera Focus").transform; focus.SetParent(showroom.transform, false); }
            focus.position = showroom.Focus;

            // The brain on the real camera, updated by hand right after the rig (no lag, no blends: the rig smooths).
            var brain = cam.GetComponent<CinemachineBrain>();
            if (brain == null) brain = cam.gameObject.AddComponent<CinemachineBrain>();
            brain.m_UpdateMethod = CinemachineBrain.UpdateMethod.ManualUpdate;
            brain.m_BlendUpdateMethod = CinemachineBrain.BrainUpdateMethod.LateUpdate;
            brain.m_DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Style.Cut, 0f);

            var vgo = showroom.transform.Find("CM Garage Cam");
            if (vgo == null) { vgo = new GameObject("CM Garage Cam").transform; vgo.SetParent(showroom.transform, false); }
            var vcam = vgo.GetComponent<CinemachineVirtualCamera>();
            if (vcam == null) vcam = vgo.gameObject.AddComponent<CinemachineVirtualCamera>();
            vcam.Follow = shot;
            vcam.LookAt = focus;
            vcam.m_Lens = LensSettings.FromCamera(cam);
            vcam.Priority = 20;
            vcam.DestroyCinemachineComponent<CinemachineComponentBase>();
            vcam.AddCinemachineComponent<CinemachineHardLockToTarget>();
            vcam.AddCinemachineComponent<CinemachineSameAsFollowTarget>();

            var col = vgo.GetComponent<CinemachineCollider>();
            if (col == null) col = vgo.gameObject.AddComponent<CinemachineCollider>();
            col.m_CollideAgainst = 1 << layer;
            col.m_AvoidObstacles = true;
            col.m_Strategy = CinemachineCollider.ResolutionStrategy.PullCameraForward;
            col.m_CameraRadius = 0.25f;
            col.m_MinimumDistanceFromTarget = 2.2f;
            col.m_SmoothingTime = 0.5f;
            col.m_MinimumOcclusionTime = 0.25f; // a brief brush past an edge is ignored: no twitching
            col.m_Damping = 1f;
            col.m_DampingWhenOccluded = 0.5f;
            col.m_MaximumEffort = 4;

            var link = showroom.GetComponent<ShowroomCinemachine>();
            if (link == null) link = showroom.gameObject.AddComponent<ShowroomCinemachine>();
            link.showroom = showroom; link.brain = brain; link.vcam = vcam; link.focus = focus;

            // Blockers: every room, and the stream screen (a separate box beside it: the screen itself is untouched).
            foreach (var room in new[] { "Workshop Set", NightGarageBuilder.SetName })
            {
                var set = showroom.transform.Find(room);
                if (set != null) Blockers(set);
            }
            var screen = showroom.transform.Find("Showcase Set/Stream Screen");
            if (screen != null) SharedBlocker(showroom.transform, screen, layer);

            EditorUtility.SetDirty(showroom);
            EditorSceneManager.MarkSceneDirty(showroom.gameObject.scene);
            EditorSceneManager.SaveScene(showroom.gameObject.scene);
            Debug.Log("[Garage Camera] The garage camera now runs through Cinemachine and keeps clear of the set.");
        }

        /// <summary>The CameraBlock layer: made once, and set to touch nothing in physics.</summary>
        public static int EnsureLayer()
        {
            int l = LayerMask.NameToLayer(Layer);
            if (l < 0)
            {
                var tags = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
                var layers = tags.FindProperty("layers");
                for (int i = 8; i < 32; i++)
                {
                    var p = layers.GetArrayElementAtIndex(i);
                    if (string.IsNullOrEmpty(p.stringValue)) { p.stringValue = Layer; l = i; break; }
                }
                tags.ApplyModifiedPropertiesWithoutUndo();
            }
            if (l >= 0) for (int i = 0; i < 32; i++) Physics.IgnoreLayerCollision(l, i, true);
            return l;
        }

        /// <summary>
        /// Rebuilds a room's "Camera Blockers": a box for every solid thing big enough to get in the shot (walls,
        /// ceiling, shelving, cabinets, chests, the name board), none for the floor, paint lines, glow and text.
        /// </summary>
        public static void Blockers(Transform set)
        {
            int layer = EnsureLayer();
            if (layer < 0) return;
            var old = set.Find("Camera Blockers");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var group = new GameObject("Camera Blockers").transform;
            group.SetParent(set, false);
            group.gameObject.layer = layer;
            foreach (var r in set.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r.GetComponent<TMP_Text>() != null) continue;
                if (Skip(r.transform, set) || !Structural(r.transform, set)) continue;
                var b = r.bounds;
                float big = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                if (big < 0.6f) continue;
                var size = b.size;
                // Flat sheets (walls, ceiling) get some thickness.
                size = new Vector3(Mathf.Max(size.x, 0.4f), Mathf.Max(size.y, 0.4f), Mathf.Max(size.z, 0.4f));
                var g = new GameObject("Block " + r.name);
                g.layer = layer;
                g.transform.SetParent(group, true);
                g.transform.position = b.center;
                var box = g.AddComponent<BoxCollider>();
                box.size = size;
            }
        }

        /// <summary>
        /// Only the room itself blocks the camera: walls and the ceiling slab. Props stay out of it: they sit low by the
        /// walls, and the camera's gentle sway brushing past their edges made it pull in and let go over and over.
        /// </summary>
        static bool Structural(Transform t, Transform set)
        {
            if (t.name == "Ceiling" || t.name == "Roof") return true;
            for (var p = t.parent; p != null && p != set; p = p.parent)
                if (p.name == "Walls" || p.name == "Back Wall") return true;
            return false;
        }

        static bool Skip(Transform t, Transform set)
        {
            for (var p = t; p != null && p != set; p = p.parent)
            {
                string n = p.name;
                if (n == "Floor" || n == "Wall Front" || n == "Neon Rig" || n.Contains("OilSpill") || n.Contains("Mat") || n.Contains("Line") || n.Contains("Shadow") || n.Contains("Dust") || n.Contains("Shaft")
                    || n.Contains("Neon") || n.Contains("Strip") || n.Contains("Tube") || n.Contains("Slit") || n == "Lights" || n.Contains("Probe")
                    || n.Contains("Look") || n.Contains("Panel") || n.Contains("Glow") || n.Contains("Camera Blockers") || n.Contains("Paint")
                    || n.Contains("Mural") && p.parent != null && p.parent.name == "Murals") return true;
            }
            return false;
        }

        static void SharedBlocker(Transform showroom, Transform screen, int layer)
        {
            var old = showroom.Find("Camera Blockers (Shared)");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var rs = screen.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return;
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            var g = new GameObject("Camera Blockers (Shared)");
            g.layer = layer;
            g.transform.SetParent(showroom, true);
            var holder = new GameObject("Block Stream Screen");
            holder.layer = layer;
            holder.transform.SetParent(g.transform, true);
            // A box turned like the screen (no scale), sized to its renderers in that frame.
            holder.transform.SetPositionAndRotation(screen.position, screen.rotation);
            var inv = Matrix4x4.TRS(screen.position, screen.rotation, Vector3.one).inverse;
            var local = new Bounds(inv.MultiplyPoint3x4(rs[0].bounds.center), Vector3.zero);
            foreach (var r in rs)
            {
                var rb = r.bounds;
                for (int k = 0; k < 8; k++)
                    local.Encapsulate(inv.MultiplyPoint3x4(rb.center + Vector3.Scale(rb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1))));
            }
            var box = holder.AddComponent<BoxCollider>();
            box.center = local.center;
            box.size = local.size;
        }
    }
}
