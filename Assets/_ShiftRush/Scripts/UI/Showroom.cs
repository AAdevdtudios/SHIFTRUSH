using System.Collections.Generic;
using ShiftRush.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace ShiftRush.UI
{
    /// <summary>
    /// The live car behind the menu: sits on a slowly turning plinth while the camera drifts around it.
    /// Menu actions "kick" the camera (a quick FOV punch and nudge) so shifting gears feels physical.
    /// Drivable RCC prefabs are shown with their physics and scripts stripped, so nothing drives or makes noise.
    /// </summary>
    public class Showroom : MonoBehaviour
    {
        [SerializeField] Transform turntable;
        [SerializeField] Camera cam;
        [Tooltip("Optional: the shot this rig moves instead of the camera itself. Set by SHIFT RUSH → Garage Set → Use Cinemachine Camera: a Cinemachine camera then follows it and keeps it clear of the set.")]
        [SerializeField] Transform shot;
        [Tooltip("How much wider the lens opens for the spoiler shot (1 = same as the garage).")]
        [SerializeField] float spoilerLensScale = 1.5f;
        [Tooltip("Spoiler shot: how far the car sits left of screen centre, as a fraction of the screen width, so the info card on the right never covers it. 0 = dead centre.")]
        [Range(-0.3f, 0.3f)] [SerializeField] float spoilerScreenShift = 0.11f;
        [Tooltip("The camera orbits this point.")]
        [SerializeField] Transform orbitPivot;
        [SerializeField] float turntableSpeed = 9f;
        [Tooltip("With the driver on stage the turntable stops and holds them facing the camera, turned this far (degrees) for a three-quarter look.")]
        [SerializeField] float driverFacing = -14f;
        [SerializeField] float orbitSway = 14f;
        [SerializeField] float orbitPeriod = 22f;
        [SerializeField] float kickFov = 5f;
        [Tooltip("Handheld camera drift, degrees (0 = locked off).")]
        [SerializeField] float handheld = 0.35f;
        [Tooltip("How quickly the handheld drift wanders.")]
        [SerializeField] float handheldSpeed = 0.35f;
        [Header("Look around")]
        [Header("Part close-ups (garage)")]
        [Tooltip("How far back the camera sits for the tyre close-up. 1 = the old tight shot, bigger = further away.")]
        [Range(0.6f, 3f)] [SerializeField] float tyreViewDistance = 1.7f;
        [Tooltip("How far back the camera sits for the spoiler close-up. 1 = the old tight shot, bigger = further away.")]
        [Range(0.6f, 3f)] [SerializeField] float spoilerViewDistance = 1.6f;

        [Tooltip("Drag with the mouse (on empty screen, not on a button) or push the right stick to orbit the car.")]
        [SerializeField] bool userOrbit = true;
        [Tooltip("Degrees of orbit per pixel dragged.")]
        [SerializeField] float dragSensitivity = 0.25f;
        [Tooltip("Degrees a second at full right stick.")]
        [SerializeField] float stickSpeed = 90f;
        [Tooltip("Lowest and highest camera tilt the player can drag to, degrees.")]
        [SerializeField] Vector2 pitchLimits = new Vector2(1f, 32f);
        [Tooltip("How far free look swings each way from the screen's framing, degrees (x one way, y the other). The garage view starts off to one side of the car's nose, so the range is lopsided to even it out round the car. 0, 0 = all the way round.")]
        [SerializeField] Vector2 yawRange = new Vector2(-100f, 70f);
        [Tooltip("The camera never goes lower than this, metres above the ground (the tarmac is at 0).")]
        [SerializeField] float minCameraHeight = 0.6f;
        [Tooltip("Seconds after letting go before the camera drifts back to its framing.")]
        [SerializeField] float returnDelay = 5f;
        [Header("Car size")]
        [Tooltip("A car this long (m) uses the screen's distance as set. Longer cars, like trucks, push the camera back.")]
        [SerializeField] float referenceLength = 4.6f;
        [Header("Home")]
        [Tooltip("Camera framing on Home. X more negative = car further right, Y more negative = car higher.")]
        [SerializeField] Vector3 homeOffset = new Vector3(-1.4f, 0f, 0f);
        [Tooltip("Home only: orbit this many degrees round the car (positive = the camera moves to its left), so the stream screen behind the car comes into the shot.")]
        [SerializeField] float homeYaw = 9f;
        [Header("Drop in (car settling on its tyres)")]
        [Tooltip("Height a new car drops from, metres.")]
        [SerializeField] float dropHeight = 0.35f;
        [Tooltip("Small hop when tyres or a spoiler change, metres.")]
        [SerializeField] float partHop = 0.08f;
        [Tooltip("Spring stiffness of the landing. Higher = quicker, harder.")]
        [SerializeField] float dropSpring = 90f;
        [Tooltip("Damping of the landing. Lower = more bounce.")]
        [SerializeField] float dropDamping = 11f;

        [Tooltip("Camera distance from the car on Home (bigger = smaller car).")]
        [SerializeField] float homeDistance = 13f;
        [Header("Garage")]
        [Tooltip("Camera framing on Garage. X more negative = car further right, Y more negative = car higher.")]
        [SerializeField] Vector3 garageOffset = new Vector3(0f, 0f, 0f);
        [Tooltip("Camera distance from the car on Garage (bigger = smaller car).")]
        [SerializeField] float garageDistance = 13f;
        [Tooltip("Camera tilt on Garage, degrees down. Higher = looking down on the car.")]
        [SerializeField] float garagePitch = 13f;
        [Tooltip("Camera tilt on Home, degrees down.")]
        [SerializeField] float homePitch = 4f;
        [Header("Track select pose")]
        [Tooltip("Track select: where the camera frames the posed car (right of the text, above the cards).")]
        [SerializeField] Vector3 tracksOffset = new Vector3(-3.8f, -0.2f, 0f);
        [Tooltip("Camera distance from the car on track select (bigger = smaller car).")]
        [SerializeField] float tracksDistance = 9f;
        [Tooltip("Car heading relative to the camera on track select: 90 / -90 = side on, 180 = nose to camera.")]
        [SerializeField] float tracksYaw = -90f;
        [Tooltip("Hidden on track select (the car too: that screen shows a picture of it instead).")]
        [SerializeField] GameObject[] hideWhenPosed;
        [Header("Driver (garage Driver tab)")]
        [Tooltip("Pivot offset for the driver. The camera sits 1.1 m above its pivot, so this frames the whole body above the garage's piece row.")]
        [SerializeField] Vector3 driverOffset = new Vector3(0f, -0.3f, 0f);
        [SerializeField] float driverDistance = 6.6f;
        [SerializeField] float driverPitch = 5f;
        [Tooltip("Brightness of the soft light in front of the driver.")]
        [SerializeField] float driverFill = 2.2f;

        GameObject current;
        RaceCatalog.Car shownCar;
        float modelHeight = ReferenceHeight;
        const float ReferenceHeight = 1.3f; // a typical sports car: the garage framing was tuned on one
        RaceCatalog.ShowroomCamera CarCam => shownCar?.showroomCamera;
        GameObject driverHolder;
        bool driverMode;
        int detailSlot = -1;
        MeshRenderer detailRenderer;

        /// <summary>The driver model on the stage (null unless the garage's Driver tab is open).</summary>
        public GameObject ShownDriver { get; private set; }

        /// <summary>The car on the turntable and its model, for previewing parts in the garage.</summary>
        public RaceCatalog.Car ShownCar { get { return shownCar; } }
        public GameObject ShownModel { get { return current != null && current.transform.childCount > 0 ? current.transform.GetChild(0).gameObject : null; } }
        public float PreviewLensScale { get; set; } = 1f;
        /// <summary>
        /// Moves the part close-up's subject up the screen (fraction of screen height, 0 = centred), so it sits in
        /// the clear stage above the garage drawer. While set, the spoiler shot also stays centred left to right.
        /// </summary>
        public float CloseUpLift { get; set; }
        /// <summary>
        /// Moves the car across the normal (not close-up) shot, as a fraction of the screen: x positive = right,
        /// y positive = up. The garage uses it to sit the car in the space its panels leave clear.
        /// </summary>
        public Vector2 ScreenShift { get; set; }
        Vector2 screenShiftNow;
        float baseFov, kick, baseYaw;
        Vector2 cameraLocalOffset;
        Vector3 framing, framingTarget;
        enum MenuScreen { Home, Garage, Tracks }
        MenuScreen screen = MenuScreen.Home;
        bool posed => screen == MenuScreen.Tracks;
        float pose;       // 0 = turning showroom, 1 = posed close-up (eased)
        float distance;
        float pitch, userYaw, userPitch, idle = 99f, sizeScale = 1f, screenYaw;
        bool dragging;
        Vector2 lastMouse;

        void Awake()
        {
            if (cam == null) cam = Camera.main;
            baseFov = cam != null ? cam.fieldOfView : 40f;
            if (cam != null) cameraLocalOffset = CamT.localPosition;
            baseYaw = orbitPivot != null ? orbitPivot.eulerAngles.y : 0f;
            if (turntable != null) restRotation = turntable.rotation; // a still car (spin 0) comes back to this angle
            framing = framingTarget = homeOffset;
            distance = homeDistance;
            pitch = homePitch;
        }

        // The menu holds an "Unlimited" frame rate to 60 while the garage is up (see DisplaySettings.MenuCap).
        void OnEnable() { Core.DisplaySettings.MenuCap = true; Core.DisplaySettings.Apply(); }
        void OnDisable() { Core.DisplaySettings.MenuCap = false; Core.DisplaySettings.Apply(); }

        void Start()
        {
            var car = RaceSession.Car;
            if (car != null) Show(car);
        }

        /// <summary>The car on the plinth right now (null between cars).</summary>
        public GameObject CurrentCar { get { return current; } }

        public void FrameHome() { SetScreen(MenuScreen.Home); }
        public void FrameGarage() { SetScreen(MenuScreen.Garage); }
        public void FramePart(int slot)
        {
            if (slot != detailSlot) { userYaw = 0f; userPitch = 0f; idle = 0f; } // back from a close-up: the normal framing
            detailSlot = slot;
            FindDetail();
        }

        float nextDetailSearch;

        /// <summary>
        /// Finds the part the close-up aims at. Fitting a part removes the old one a moment later, so the close-up
        /// looks again whenever its target has gone (otherwise it drifts off the part).
        /// </summary>
        void FindDetail() => detailRenderer = PartRenderer(detailSlot);

        internal MeshRenderer PartRenderer(int slot)
        {
            if (slot < 0 || ShownModel == null) return null;
            var model = ShownModel.transform;
            MeshRenderer target = null;
            float best = float.NegativeInfinity;
            foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
            {
                bool match = slot == 0
                    ? renderer.name.IndexOf("wheel", System.StringComparison.OrdinalIgnoreCase) >= 0
                    : renderer.enabled && renderer.gameObject.activeInHierarchy && IsSpoiler(renderer.transform, model);
                if (!match) continue;
                Vector3 fromCentre = renderer.bounds.center - model.position;
                float rank = slot == 0 ? -Vector3.Dot(fromCentre, model.forward) + Vector3.Dot(fromCentre, model.right) * .2f
                    : renderer.bounds.size.sqrMagnitude;
                if (rank <= best) continue;
                best = rank;
                target = renderer;
            }
            return target;
        }

        internal bool PartViewportPoint(Renderer part, bool spoiler, out Vector2 point)
        {
            point = default;
            if (cam == null || ShownModel == null) return false;
            var model = ShownModel.transform;
            Vector3 world = part != null ? part.bounds.center :
                model.position - model.forward * (spoiler ? 1.45f : 1f) + model.up * (spoiler ? .9f : .35f);
            Vector3 viewport = cam.WorldToViewportPoint(world);
            if (viewport.z <= 0f) return false;
            point = new Vector2(viewport.x, 1f - viewport.y);
            return true;
        }

        internal enum Anchor { FrontWheel, RearWheel, Spoiler, Cabin }

        /// <summary>
        /// Where a part of the shown car is on screen (0..1, top-left origin), for the garage Body Map pins.
        /// Wheels are the ones on the camera's side of the car, so a pin never points through the body.
        /// Falls back to the car's bounds when a model has no named wheel or wing.
        /// </summary>
        internal bool AnchorPoint(Anchor anchor, out Vector2 point)
        {
            point = default;
            if (cam == null || ShownModel == null) return false;
            var model = ShownModel.transform;
            Bounds body = default; bool any = false;
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (any) body.Encapsulate(r.bounds); else { body = r.bounds; any = true; }
            }
            if (!any) return false;
            Vector3 world;
            Vector3 fwd = model.forward, up = model.up;
            float halfLength = Mathf.Abs(Vector3.Dot(body.extents, new Vector3(Mathf.Abs(fwd.x), Mathf.Abs(fwd.y), Mathf.Abs(fwd.z))));
            float halfHeight = body.extents.y;
            switch (anchor)
            {
                case Anchor.FrontWheel:
                case Anchor.RearWheel:
                {
                    bool front = anchor == Anchor.FrontWheel;
                    MeshRenderer pick = null; float best = float.PositiveInfinity;
                    foreach (var r in model.GetComponentsInChildren<MeshRenderer>())
                    {
                        if (r.name.IndexOf("wheel", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                        float along = Vector3.Dot(r.bounds.center - body.center, fwd);
                        if (front != along > 0f) continue;
                        float d = (r.bounds.center - cam.transform.position).sqrMagnitude;
                        if (d < best) { best = d; pick = r; }
                    }
                    if (pick != null) world = pick.bounds.center;
                    else
                    {
                        Vector3 side = model.right * Mathf.Sign(Vector3.Dot(cam.transform.position - body.center, model.right));
                        world = body.center + fwd * (front ? .62f : -.62f) * halfLength + side * body.extents.x * .8f - up * halfHeight * .45f;
                    }
                    break;
                }
                case Anchor.Spoiler:
                {
                    var wing = PartRenderer(1);
                    world = wing != null ? wing.bounds.center : body.center - fwd * halfLength * .85f + up * halfHeight * .55f;
                    break;
                }
                default: // the cabin: roof line, a little behind the middle
                    world = body.center - fwd * halfLength * .08f + up * halfHeight * .55f;
                    break;
            }
            Vector3 viewport = cam.WorldToViewportPoint(world);
            if (viewport.z <= 0f) return false;
            point = new Vector2(viewport.x, 1f - viewport.y);
            return true;
        }

        /// <summary>A fitted spoiler sits under a "Part Spoiler" object (its meshes can be nested deep); a car's own wing is named so.</summary>
        static bool IsSpoiler(Transform t, Transform model)
        {
            for (var p = t; p != null && p != model; p = p.parent)
            {
                if (p.name == "Part Spoiler") return true;
                if (p.name.IndexOf("spoiler", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
                if (p.name.IndexOf("wing", System.StringComparison.OrdinalIgnoreCase) >= 0 && p.name.IndexOf("mirror", System.StringComparison.OrdinalIgnoreCase) < 0) return true;
            }
            return false;
        }

        /// <summary>Track select: the turntable eases to a fixed side-on angle and stops, the camera moves in close
        /// and stops swaying, and the floor, plinth, ring and car itself disappear. Any other screen undoes it.</summary>
        public void FrameTracks() { SetScreen(MenuScreen.Tracks); }

        void SetScreen(MenuScreen s)
        {
            // Every screen starts from its own framing; free look picks up from there.
            if (s != screen) { userYaw = 0f; userPitch = 0f; idle = 0f; }
            screen = s;
            if (s != MenuScreen.Garage) { ScreenShift = Vector2.zero; CloseUpLift = 0f; } // garage-only framing
            FramePart(-1);
            if (s != MenuScreen.Garage && driverMode) HideDriver();
            if (hideWhenPosed != null) foreach (var g in hideWhenPosed) if (g != null) g.SetActive(!posed && VFX.GarageRooms.Allows(g));
            if (current != null) current.SetActive(!posed && !driverMode); // track select shows a picture of the car instead
        }

        /// <summary>
        /// Mouse drag on empty screen (not on a button or the chat) or the right stick orbits the camera around the
        /// car. A while after you let go it drifts back to the screen's own framing.
        /// </summary>
        void LookAround(float dt)
        {
            // No orbiting on track select or while a tyre or spoiler close-up holds the shot.
            if (!userOrbit || posed || PartCloseUp) { dragging = false; return; }
            var mouse = Mouse.current;
            bool moved = false;
            if (mouse != null)
            {
                Vector2 pos = mouse.position.ReadValue();
                if (mouse.leftButton.wasPressedThisFrame && !OverUi(pos)) { dragging = true; lastMouse = pos; }
                if (!mouse.leftButton.isPressed) dragging = false;
                if (dragging)
                {
                    Vector2 d = pos - lastMouse;
                    lastMouse = pos;
                    userYaw += d.x * dragSensitivity;
                    userPitch -= d.y * dragSensitivity * 0.6f;
                    moved = d.sqrMagnitude > 0f;
                }
            }
            var pad = Gamepad.current;
            if (pad != null)
            {
                Vector2 st = pad.rightStick.ReadValue();
                if (st.sqrMagnitude > 0.04f)
                {
                    userYaw += st.x * stickSpeed * dt;
                    userPitch -= st.y * stickSpeed * 0.5f * dt;
                    moved = true;
                }
            }
            userPitch = Mathf.Clamp(userPitch, pitchLimits.x - pitch, pitchLimits.y - pitch);
            if (yawRange != Vector2.zero) userYaw = Mathf.Clamp(userYaw, yawRange.x, yawRange.y); // a side-to-side swing, not a full lap
            idle = moved || dragging ? 0f : idle + dt;
            if (idle > returnDelay)
            {
                float k = 1f - Mathf.Exp(-dt * 0.8f);
                userYaw = Mathf.Lerp(userYaw, 0f, k);
                userPitch = Mathf.Lerp(userPitch, 0f, k);
            }
        }

        /// <summary>True when the pointer is on something you can click (a button, menu panel or the chat).</summary>
        static bool OverUi(Vector2 screenPos)
        {
            // The menu's UI Toolkit cards (the garage's empty space lets clicks through to the camera).
            foreach (var doc in Object.FindObjectsByType<UnityEngine.UIElements.UIDocument>(FindObjectsSortMode.None))
            {
                var panel = doc.rootVisualElement?.panel;
                if (panel == null) continue;
                var p = UnityEngine.UIElements.RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screenPos.x, Screen.height - screenPos.y));
                if (panel.Pick(p) != null) return true;
            }
            var es = EventSystem.current;
            if (es == null) return false;
            var data = new PointerEventData(es) { position = screenPos };
            var hits = new List<RaycastResult>();
            es.RaycastAll(data, hits);
            foreach (var h in hits)
            {
                if (h.gameObject == null) continue;
                if (h.gameObject.GetComponentInParent<UnityEngine.UI.Selectable>() != null) return true;
                if (h.gameObject.GetComponentInParent<BroadcastMenuItem>() != null) return true;
                if (h.gameObject.GetComponentInParent<TheFeed>() != null) return true;
            }
            return false;
        }

        public void Kick(float amount) { kick = Mathf.Max(kick, amount); }

        public void Show(RaceCatalog.Car car)
        {
            if (current != null) Destroy(current);
            if (car == null) return;
            GameObject source = car.showroomPrefab != null ? car.showroomPrefab : car.prefab;
            if (source == null) return;

            // Instantiate under an inactive holder: no Awake/OnEnable runs until the scripts are gone.
            var holder = new GameObject("Showroom Car");
            holder.SetActive(false);
            holder.transform.SetParent(turntable, false);
            var model = Instantiate(source, holder.transform);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            if (car.showroomPrefab == null) Strip(model);
            holder.SetActive(true); // bounds are only valid on active renderers

            // Sit the car on the plinth, centred on its visual bounds.
            var renderers = model.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                var b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                Vector3 offset = turntable.position - new Vector3(b.center.x, b.min.y, b.center.z);
                model.transform.position += offset;
                // Big cars (trucks) get a camera that stands further back.
                float length = Mathf.Max(b.size.x, b.size.z);
                // Tall ones (monster trucks) too: height counts as well as length.
                modelHeight = b.size.y;
                sizeScale = Mathf.Clamp(Mathf.Max(length / Mathf.Max(0.5f, referenceLength), modelHeight / ReferenceHeight * .9f), 1f, 2.2f);
            }
            current = holder;
            shownCar = car;
            Vehicles.CarLoadout.ApplyFitted(model, car, false); // the parts fitted in the garage, looks only
            settleModel = model.transform;
            restLocal = model.transform.localPosition;
            dropOffset = 0f; dropVelocity = 0f;
            Settle();
            pendingSettle = 2;
            Drop(dropHeight);
            current.SetActive(!posed && !driverMode);
            Kick(1f);
        }

        /// <summary>
        /// Sets the car down so its lowest point (normally the tyres) rests on the floor. Call after fitting parts:
        /// bigger tyres would otherwise sink into the floor, smaller ones leave the car floating.
        /// </summary>
        public void SitOnFloor()
        {
            Settle();
            pendingSettle = 2; // and again once the old parts are really gone (they're removed at the end of the frame)
            Drop(partHop);
        }

        Transform settleModel;
        Vector3 restLocal;
        float dropOffset, dropVelocity;

        /// <summary>Lifts the car and lets it land on its tyres with a short damped bounce.</summary>
        void Drop(float height)
        {
            if (GameSettings.ReducedMotion) return;
            dropOffset = Mathf.Max(dropOffset, height);
            dropVelocity = 0f;
        }

        void UpdateDrop(float dt)
        {
            if (settleModel == null) return;
            if (Mathf.Abs(dropOffset) > 0.0005f || Mathf.Abs(dropVelocity) > 0.001f)
            {
                // A spring and damper: falls, squats a touch, settles. Steps kept small so it's stable at any frame rate.
                dt = Mathf.Min(dt, 1f / 30f); // a loading hitch must not blow the spring up
                int steps = Mathf.Clamp(Mathf.CeilToInt(dt / 0.008f), 1, 8);
                float h = dt / steps;
                for (int i = 0; i < steps; i++)
                {
                    float a = -dropSpring * dropOffset - dropDamping * dropVelocity;
                    dropVelocity += a * h;
                    dropOffset += dropVelocity * h;
                }
            }
            else { dropOffset = 0f; dropVelocity = 0f; }
            if (float.IsNaN(dropOffset) || Mathf.Abs(dropOffset) > 2f) { dropOffset = 0f; dropVelocity = 0f; } // safety net
            settleModel.localPosition = restLocal + Vector3.up * dropOffset;
            // The body dips its nose as it lands and lifts it as it rebounds.
            settleModel.localRotation = Quaternion.Euler(Mathf.Clamp(-dropVelocity * 2.2f, -4f, 4f), 0f, 0f);
        }

        int pendingSettle;

        /// <summary>Sets the car's resting height so its tyres (not a low bumper or exhaust) touch the floor.</summary>
        void Settle()
        {
            var model = ShownModel;
            if (model == null || turntable == null) return;
            if (settleModel != model.transform) { settleModel = model.transform; restLocal = settleModel.localPosition; }
            bool wasActive = current.activeSelf;
            if (!wasActive) current.SetActive(true); // bounds are only valid on active renderers
            var keepPos = settleModel.localPosition; var keepRot = settleModel.localRotation;
            settleModel.localPosition = restLocal; settleModel.localRotation = Quaternion.identity;
            float wheels = float.PositiveInfinity, any = float.PositiveInfinity;
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r is ParticleSystemRenderer || r is TrailRenderer) continue;
                float y = r.bounds.min.y;
                any = Mathf.Min(any, y);
                if (IsWheel(r.transform, model.transform)) wheels = Mathf.Min(wheels, WheelBottom(r));
            }
            float min = !float.IsInfinity(wheels) ? wheels : any;
            if (!float.IsInfinity(min)) restLocal += settleModel.parent.InverseTransformVector(Vector3.up * (turntable.position.y - min));
            settleModel.localPosition = keepPos; settleModel.localRotation = keepRot;
            if (!wasActive) current.SetActive(false);
        }

        /// <summary>
        /// The real lowest point of a wheel. A renderer's box grows when the wheel is turned round its axle (at 45° it
        /// hangs ~40% of the radius below the tyre), which left cars floating. A wheel is a disc: its lowest point is
        /// its centre minus its radius, tilted by how the axle leans.
        /// </summary>
        static float WheelBottom(Renderer r)
        {
            var mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return r.bounds.min.y;
            var b = mf.sharedMesh.bounds;
            var t = r.transform;
            // The axle is the mesh's thinnest axis; the other two span the disc.
            var size = Vector3.Scale(b.size, t.lossyScale);
            size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
            int axle = size.x <= size.y && size.x <= size.z ? 0 : size.y <= size.z ? 1 : 2;
            float radius = 0.25f * (size.x + size.y + size.z - size[axle]);
            var axis = t.TransformDirection(axle == 0 ? Vector3.right : axle == 1 ? Vector3.up : Vector3.forward).normalized;
            float centre = t.TransformPoint(b.center).y;
            return centre - radius * Mathf.Sqrt(Mathf.Max(0f, 1f - axis.y * axis.y));
        }

        static bool IsWheel(Transform t, Transform model)
        {
            for (var p = t; p != null && p != model; p = p.parent)
            {
                string n = p.name;
                if (n == "Part Tyre" || n.IndexOf("wheel", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("tyre", System.StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("tire", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        /// <summary>Puts a driver body on the stage in place of the car and frames it at person height.</summary>
        public GameObject ShowDriver(GameObject prefab)
        {
            if (driverHolder != null) Destroy(driverHolder);
            ShownDriver = null;
            if (prefab == null) return null;
            driverHolder = new GameObject("Showroom Driver");
            driverHolder.SetActive(false);
            driverHolder.transform.SetParent(turntable, false);
            var model = Instantiate(prefab, driverHolder.transform);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            // The pack's own customisation script would reset the outfit in its Start: strip every script first.
            foreach (var mb in model.GetComponentsInChildren<MonoBehaviour>(true)) if (mb != null) DestroyImmediate(mb);
            model.AddComponent<DriverIdle>();
            // A soft front light that turns with the driver, so clothes read against the night set.
            var fill = new GameObject("Driver Fill").AddComponent<Light>();
            fill.transform.SetParent(driverHolder.transform, false);
            fill.transform.localPosition = new Vector3(0.4f, 1.7f, 1.6f);
            fill.type = LightType.Point;
            fill.range = 4.5f;
            fill.intensity = driverFill;
            fill.color = new Color(1f, 0.94f, 0.9f);
            fill.shadows = LightShadows.None;
            driverHolder.SetActive(true);
            var renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                var b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                model.transform.position += new Vector3(turntable.position.x - b.center.x, turntable.position.y - b.min.y, turntable.position.z - b.center.z);
            }
            if (!driverMode) ShowPlacard(false); // the car's name board has nothing to say about the driver
            driverMode = true;
            if (current != null) current.SetActive(false);
            ShownDriver = model;
            Kick(0.6f);
            return model;
        }

        readonly List<GameObject> placards = new();
        readonly List<bool> placardWasOn = new();
        // Every garage room has its own car name board: hide them all for the driver, then put each back as it was.
        void ShowPlacard(bool on)
        {
            if (!on)
            {
                placards.Clear();
                placardWasOn.Clear();
                foreach (var t in GetComponentsInChildren<Transform>(true))
                    if (t.name == "Car Name Placard") { placards.Add(t.gameObject); placardWasOn.Add(t.gameObject.activeSelf); t.gameObject.SetActive(false); }
                return;
            }
            for (int i = 0; i < placards.Count; i++) if (placards[i] != null) placards[i].SetActive(placardWasOn[i]);
            placards.Clear();
            placardWasOn.Clear();
        }

        /// <summary>Back to the car.</summary>
        public void HideDriver()
        {
            if (driverHolder != null) Destroy(driverHolder);
            driverHolder = null;
            ShownDriver = null;
            if (!driverMode) return;
            driverMode = false;
            ShowPlacard(true);
            if (current != null) current.SetActive(!posed);
            Kick(0.6f);
        }

        /// <summary>Removes everything but visuals, scripts first (others may depend on what they require).</summary>
        public static void Strip(GameObject root)
        {
            // Newest first on each object: a script added later usually [RequireComponent]s an earlier one.
            for (int pass = 0; pass < 4; pass++)
            {
                bool any = false;
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    var list = t.GetComponents<MonoBehaviour>();
                    for (int i = list.Length - 1; i >= 0; i--)
                        if (list[i] != null) { DestroyImmediate(list[i]); any = true; }
                }
                if (!any) break;
            }
            var kill = new List<Component>();
            foreach (var c in root.GetComponentsInChildren<Component>(true))
            {
                if (c == null || c is Transform || c is MeshFilter || c is MeshRenderer || c is SkinnedMeshRenderer || c is LODGroup) continue;
                kill.Add(c);
            }
            // Joints before bodies, colliders and audio after.
            kill.Sort((a, b) => Rank(a).CompareTo(Rank(b)));
            foreach (var c in kill) if (c != null) DestroyImmediate(c);
        }

        static int Rank(Component c)
        {
            if (c is Joint) return 0;
            if (c is Collider) return 1;
            if (c is Rigidbody) return 2;
            return 3;
        }

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            if (pendingSettle > 0 && --pendingSettle == 0) Settle();
            UpdateDrop(dt);
            // Read every frame so Inspector edits in Play mode show straight away.
            framingTarget = driverMode ? driverOffset : screen == MenuScreen.Tracks ? tracksOffset : screen == MenuScreen.Garage ? garageOffset : homeOffset;
            float targetDistance = driverMode ? driverDistance : (screen == MenuScreen.Tracks ? tracksDistance : screen == MenuScreen.Garage ? garageDistance : homeDistance) * sizeScale;
            if (!driverMode && screen == MenuScreen.Garage)
            {
                // Aim at the middle of whatever car is up: a tall truck or a flat racer frames like the reference car.
                framingTarget += Vector3.up * ((modelHeight - ReferenceHeight) * .5f + (CarCam?.lookHeight ?? 0f));
                targetDistance *= RaceCatalog.ShowroomCamera.Scale(CarCam?.distance ?? 1f);
            }
            distance = Mathf.Lerp(distance, targetDistance, 1f - Mathf.Exp(-dt * 3f));
            float targetPitch = driverMode ? driverPitch : screen == MenuScreen.Garage ? garagePitch + (CarCam?.pitch ?? 0f) : homePitch;
            pitch = Mathf.Lerp(pitch, targetPitch, 1f - Mathf.Exp(-dt * 3f));
            LookAround(dt);
            pose = Mathf.MoveTowards(pose, posed ? 1f : 0f, dt * 1.6f);
            float ease = pose * pose * (3f - 2f * pose);
            if (turntable != null)
            {
                if (posed)
                {
                    // Glide to the pose and hold it.
                    var target = Quaternion.Euler(0f, baseYaw + tracksYaw, 0f);
                    turntable.rotation = Quaternion.Slerp(turntable.rotation, target, 1f - Mathf.Exp(-dt * 4f));
                }
                else if (driverMode)
                {
                    // The driver doesn't spin: the stage turns them to face the camera and holds while they idle.
                    var target = Quaternion.Euler(0f, baseYaw + 180f + driverFacing, 0f);
                    turntable.rotation = Quaternion.Slerp(turntable.rotation, target, 1f - Mathf.Exp(-dt * 3f));
                }
                else if (turntableSpeed == 0f) turntable.rotation = Quaternion.Slerp(turntable.rotation, restRotation, 1f - Mathf.Exp(-dt * 3f)); // standing still: back to its set angle
                else if (detailSlot < 0 && !dragging) turntable.Rotate(0f, turntableSpeed * (1f - ease) * dt, 0f, Space.World);
            }

            kick = Mathf.MoveTowards(kick, 0f, dt * 2.5f);
            framing = Vector3.Lerp(framing, framingTarget, 1f - Mathf.Exp(-dt * 3f));

            if (orbitPivot != null)
            {
                screenYaw = Mathf.Lerp(screenYaw, screen == MenuScreen.Home && !driverMode ? homeYaw : 0f, 1f - Mathf.Exp(-dt * 3f));
                float yaw = baseYaw + screenYaw * (1f - ease) + Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / orbitPeriod) * orbitSway * (1f - ease) + userYaw * (1f - ease);
                float tilt = Mathf.Clamp(pitch + userPitch * (1f - ease), pitchLimits.x, pitchLimits.y);
                orbitPivot.rotation = Quaternion.Euler(tilt, yaw, 0f);
                orbitPivot.position = turntable.position + orbitPivot.rotation * framing;
            }
            if (cam != null)
            {
                float k = kick * kick;
                ShotFov = baseFov * PreviewLensScale + k * kickFov;
                // The spoiler shot opens the lens up: the whole tail and the neon behind it.
                if (detailSlot == 1) ShotFov *= Mathf.Lerp(1f, spoilerLensScale, detailBlend);
                if (shot == null) cam.fieldOfView = ShotFov;
                var ct = CamT;
                // A slow handheld drift so the shot reads as a live camera, not a turntable render.
                float tt = Time.unscaledTime * handheldSpeed;
                float hx = (Mathf.PerlinNoise(tt, 1.7f) - 0.5f) * 2f * handheld;
                float hy = (Mathf.PerlinNoise(4.3f, tt) - 0.5f) * 2f * handheld;
                float hz = (Mathf.PerlinNoise(tt * 0.7f, 9.1f) - 0.5f) * 2f * handheld * 0.6f;
                ct.localRotation = Quaternion.Euler(-k * 0.6f + hx, hy, hz);
                ct.localPosition = new Vector3(cameraLocalOffset.x, cameraLocalOffset.y, -distance);
                screenShiftNow = Vector2.Lerp(screenShiftNow, ScreenShift, 1f - Mathf.Exp(-dt * 4f));
                if (screenShiftNow.sqrMagnitude > 1e-6f)
                {
                    // Slide the lens sideways and down so the car moves the other way on screen, same angle.
                    float tanV = Mathf.Tan(ShotFov * 0.5f * Mathf.Deg2Rad);
                    ct.position -= ct.right * (screenShiftNow.x * 2f * distance * tanV * cam.aspect)
                        + ct.up * (screenShiftNow.y * 2f * distance * tanV);
                }
                // Keep the lens above the tarmac however far the player drags: lift it and aim back at the car.
                var wp = ct.position;
                if (wp.y < minCameraHeight)
                {
                    var rot = ct.rotation;
                    var aim = turntable != null ? turntable.position + Vector3.up * 0.8f : wp + ct.forward;
                    ct.position = new Vector3(wp.x, minCameraHeight, wp.z);
                    var look = Quaternion.LookRotation(aim - ct.position);
                    ct.rotation = Quaternion.Slerp(rot, look, 0.6f);
                }
            }
            FocusPart(dt);
        }

        float detailBlend;

        /// <summary>What the rig moves: the Cinemachine shot when there is one, else the camera itself.</summary>
        Transform CamT { get { return shot != null ? shot : cam.transform; } }
        /// <summary>The lens the rig wants this frame (Cinemachine copies it).</summary>
        public float ShotFov { get; private set; } = 40f;
        /// <summary>The car's middle, for the camera to keep in sight.</summary>
        public Vector3 Focus { get { return turntable != null ? turntable.position + Vector3.up * 0.8f : transform.position; } }
        Quaternion restRotation = Quaternion.identity;

        /// <summary>True while the garage camera is framing a tyre or spoiler (the player can't orbit then).</summary>
        public bool PartCloseUp { get { return detailSlot >= 0 && screen == MenuScreen.Garage && !driverMode; } }
        /// <summary>Track select pose: the car and stage are hidden.</summary>
        public bool Posed { get { return posed; } }

        void FocusPart(float dt)
        {
            bool detail = detailSlot >= 0 && screen == MenuScreen.Garage && !driverMode && ShownModel != null && cam != null;
            detailBlend = Mathf.MoveTowards(detailBlend, detail ? 1f : 0f, dt * 4f);
            if (!detail || detailBlend <= 0f) return;
            if (detailRenderer == null && Time.unscaledTime >= nextDetailSearch) { nextDetailSearch = Time.unscaledTime + 0.2f; FindDetail(); }
            var model = ShownModel.transform;
            Vector3 place = model.position + model.up * .7f - model.forward * 1.55f;
            Vector3 side = model.right;
            if (detailRenderer != null)
            {
                place = detailRenderer.bounds.center;
                Vector3 fromCentre = place - model.position;
                side = Vector3.Dot(fromCentre, model.right) >= 0f ? model.right : -model.right;
            }
            Vector3 position;
            if (detailSlot == 1)
            {
                // Spoilers: dead behind the car, centred, at rear-deck height, the whole tail square in frame.
                // "Behind" is the end the spoiler sits on (car models don't all face the same way).
                float along = Vector3.Dot(place - model.position, model.forward);
                Vector3 behind = along >= 0f ? model.forward : -model.forward;
                float back = Mathf.Max(0.5f, Mathf.Abs(along));
                float lift = place.y - model.position.y;
                float s = spoilerViewDistance / 1.6f * Mathf.Sqrt(sizeScale) * RaceCatalog.ShowroomCamera.Scale(CarCam?.spoilerDistance ?? 1f);
                position = model.position + behind * (back + 2.7f * s) + Vector3.up * (lift + 0.05f); // close enough to stay clear of the back-wall kit
                // Aimed at the middle of the tail, on the car's centre line: the car sits dead centre in the frame.
                place = model.position + behind * back * 0.5f + Vector3.up * Mathf.Max(0.2f, lift * 0.55f);
                // Slide the whole shot sideways (still square-on) so the car sits centred in the clear space beside
                // the info card instead of under it. Screen fraction: 0 = centre, positive = car moves left.
                if (spoilerScreenShift != 0f && CloseUpLift <= 0f && cam != null)
                {
                    var view = place - position;
                    float tanH = Mathf.Tan(ShotFov * 0.5f * Mathf.Deg2Rad) * cam.aspect;
                    var right = Vector3.Cross(Vector3.up, view.normalized).normalized;
                    var slide = right * (spoilerScreenShift * 2f * view.magnitude * tanH);
                    position += slide; place += slide;
                }
            }
            else
            {
                Vector3 toCamera = side * 2.25f - model.forward * .47f + Vector3.up * .68f;
                position = place + toCamera * tyreViewDistance * Mathf.Sqrt(sizeScale) * RaceCatalog.ShowroomCamera.Scale(CarCam?.tyreDistance ?? 1f);
            }
            if (detailSlot == 1) position += Vector3.up * ((CarCam?.spoilerHeight ?? 0f) + (CloseUpLift > 0f ? .45f : 0f) * Mathf.Sqrt(sizeScale));
            if (CloseUpLift > 0f && cam != null)
            {
                var view = place - position;
                var up = Vector3.Cross(view.normalized, Vector3.Cross(Vector3.up, view.normalized)).normalized;
                var drop = -up * (CloseUpLift * 2f * view.magnitude * Mathf.Tan(ShotFov * 0.5f * Mathf.Deg2Rad));
                // Tyres: slide camera and aim down together, so the wheel rises on screen at the same angle.
                // Spoilers: keep the camera up at wing height (sliding it down showed the bumper) and tilt the aim down.
                if (detailSlot != 1) position += drop;
                place += drop;
            }
            float blend = GameSettings.ReducedMotion ? 1f : Mathf.SmoothStep(0f, 1f, detailBlend);
            var ct = CamT;
            ct.SetPositionAndRotation(Vector3.Lerp(ct.position, position, blend),
                Quaternion.Slerp(ct.rotation, Quaternion.LookRotation(place - position, Vector3.up), blend));
        }
    }
}
