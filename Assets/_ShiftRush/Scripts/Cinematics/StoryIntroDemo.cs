using System;
using Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Playables;

namespace ShiftRush.Cinematics
{
    [DisallowMultipleComponent]
    public sealed class StoryIntroDemo : MonoBehaviour
    {
        public enum Frame { Full, Horizontal, Diagonal }

        [Serializable]
        public class Shot
        {
            public Camera composition;
            [Min(.1f)] public float seconds = 2f;
            public Frame framing;
            [Tooltip("Override the shared matte thickness. Zero uses the default.")]
            [Range(0f, .32f)] public float frameThickness;
            public bool showHelicopter;
            [Tooltip("Renderers that can cross the black borders. Add just the tyre for the close-up.")]
            public Renderer[] foreground;
        }

        public static bool Active { get; private set; }

        [Header("Editable shot cameras")]
        [SerializeField] Camera output;
        [SerializeField] StoryIntroFrame frame;
        [SerializeField] Shot[] shots;
        [SerializeField] bool loop;

        [Header("Garage door")]
        [SerializeField] Transform shutter;
        [SerializeField] Transform shutterOpen;
        [SerializeField, Min(0f)] float doorDelay = .4f;
        [SerializeField, Min(.1f)] float doorSeconds = 4.1f;
        [Tooltip("Minimum door lift in metres before the car starts. Zero leaves the timing entirely to Car Delay.")]
        [SerializeField, Min(0f)] float clearanceBeforeRoll;

        [Header("Picture car")]
        [SerializeField] Transform car;
        [SerializeField] Transform carFinish;
        [SerializeField] Transform[] wheels;
        [SerializeField, Min(.01f)] float wheelRadius = .35f;
        [SerializeField, Min(0f)] float carDelay = 3.35f;
        [SerializeField, Min(.1f)] float carSeconds = 9.5f;
        [SerializeField] StoryIntroEngine engine;

        [Header("Helicopter")]
        [SerializeField] Transform helicopter;
        [SerializeField] Transform[] rotors;
        [SerializeField] float rotorDegreesPerSecond = 560f;
        [SerializeField, Min(0f)] float hoverMetres = .15f;

        [Header("Timeline cut (leave empty to use the shot list above)")]
        [Tooltip("The intro Timeline. When set, it drives cameras, the door, the car and the revs.")]
        [SerializeField] PlayableDirector timeline;
        [SerializeField] CinemachineBrain brain;
        [Tooltip("Rear tyre smoke that puffs when the car launches.")]
        [SerializeField] ParticleSystem[] wheelSmoke;
        [SerializeField, Min(0f)] float smokePerAccel = 9f;

        [Header("Timeline cut sound")]
        [SerializeField] AudioSource doorMotor;
        [SerializeField, Range(0f, 1f)] float doorMotorVolume = .55f;
        [SerializeField] AudioClip doorStartClunk;
        [SerializeField] AudioClip doorTopClunk;
        [SerializeField] ParticleSystem doorDust;
        [Tooltip("A low loop pulsed into rotor thumps, placed at the helicopter.")]
        [SerializeField] AudioSource rotorSound;
        [SerializeField, Range(0f, 1f)] float rotorVolume = .8f;
        [SerializeField, Min(.5f)] float rotorBeatsPerSecond = 4.6f;

        Vector3 doorStart, carStart, hoverCentre;
        float lastTime, lastTravel, lastSpeed, lastOpened, rock;
        CinemachineVirtualCameraBase liveCam;
        Quaternion carRest;
        Quaternion[] wheelRest, rotorRest;

        /// <summary>Swaps the wheels the film spins (when the player's own car replaces the picture car).</summary>
        internal void UseWheels(Transform[] newWheels, float radius)
        {
            wheels = newWheels;
            wheelRadius = Mathf.Max(.05f, radius);
            wheelRest = RestRotations(wheels);
        }
        float elapsed, duration, rollStart;
        int currentShot = -1;

        void Awake()
        {
            Active = true;
            if (shutter != null) doorStart = shutter.position;
            if (car != null)
            {
                carStart = car.position;
                carRest = car.rotation;
            }
            if (helicopter != null) hoverCentre = helicopter.position;
            wheelRest = RestRotations(wheels);
            rotorRest = RestRotations(rotors);
            if (shots != null)
                foreach (var shot in shots) duration += Mathf.Max(.1f, shot.seconds);
        }

        void OnDestroy() => Active = false;

        void Start() => Restart();

        void Update()
        {
            if (Keyboard.current?.rKey.wasPressedThisFrame == true) Restart();
            if (timeline != null)
            {
                Live();
                return;
            }
            elapsed += Mathf.Min(.1f, Time.unscaledDeltaTime);
            float time = loop && duration > 0f ? Mathf.Repeat(elapsed, duration) : Mathf.Min(elapsed, duration);
            Animate(time, elapsed);
        }

        void Restart()
        {
            if (timeline != null)
            {
                elapsed = lastTime = lastTravel = lastSpeed = lastOpened = 0f;
                liveCam = null;
                if (engine != null) engine.ResetLive();
                timeline.time = 0;
                timeline.Evaluate();
                timeline.Play();
                return;
            }
            elapsed = 0f;
            currentShot = -1;
            rollStart = RollStart();
            Animate(0f, 0f);
        }

        void Animate(float time, float elapsed)
        {
            if (shutter != null && shutterOpen != null)
                shutter.position = Vector3.Lerp(doorStart, shutterOpen.position, Ease(time, doorDelay, doorSeconds));
            if (car != null && carFinish != null)
            {
                float roll = Ease(time, rollStart, carSeconds);
                car.position = Vector3.Lerp(carStart, carFinish.position, roll);
                float angle = Vector3.Distance(carStart, car.position) / Mathf.Max(.01f, wheelRadius) * Mathf.Rad2Deg;
                Rotate(wheels, wheelRest, Vector3.right, angle);
                if (engine != null)
                {
                    float rock = engine.UpdateCue(time, doorDelay, rollStart, roll);
                    car.rotation = carRest * Quaternion.AngleAxis(rock, Vector3.forward);
                }
            }
            if (helicopter != null)
            {
                helicopter.position = hoverCentre + Vector3.up * (Mathf.Sin(elapsed * 1.45f) * hoverMetres);
                Rotate(rotors, rotorRest, Vector3.up, elapsed * rotorDegreesPerSecond);
            }
            ApplyShot(time);
        }

        void Live()
        {
            float dt = Time.deltaTime;
            float time = (float)timeline.time;
            float step = time - lastTime;
            lastTime = time;
            elapsed += dt;
            bool forward = step > 0f && dt > 0f;

            float travel = 0f, speed = lastSpeed;
            if (car != null)
            {
                travel = Vector3.Dot(car.position - carStart, carRest * Vector3.forward);
                Rotate(wheels, wheelRest, Vector3.right, travel / Mathf.Max(.01f, wheelRadius) * Mathf.Rad2Deg);
                if (forward) speed = (travel - lastTravel) / step;
                float accel = forward ? (speed - lastSpeed) / step : 0f;
                if (wheelSmoke != null)
                    foreach (var s in wheelSmoke)
                    {
                        if (s == null) continue;
                        var e = s.emission;
                        e.rateOverTime = Mathf.Clamp(accel - 2f, 0f, 12f) * smokePerAccel;
                    }
            }
            lastTravel = travel;
            lastSpeed = speed;

            float opened = 0f;
            if (shutter != null && shutterOpen != null)
            {
                Vector3 lift = shutterOpen.position - doorStart;
                opened = Mathf.Clamp01(Vector3.Dot(shutter.position - doorStart, lift) / Mathf.Max(.001f, lift.sqrMagnitude));
            }
            DoorSound(opened, forward ? step : 0f);

            bool outside = false;
            var listener = brain != null ? brain.transform : output != null ? output.transform : null;
            if (listener != null && shutter != null)
                outside = Vector3.Dot(listener.position - doorStart, carRest * Vector3.forward) > 0f;
            if (engine != null)
                rock = engine.UpdateLive(time, forward ? step : 0f, opened, outside, Mathf.Abs(speed) < .3f);

            if (helicopter != null)
            {
                helicopter.position = hoverCentre + Vector3.up * (Mathf.Sin(elapsed * 1.45f) * hoverMetres);
                Rotate(rotors, rotorRest, Vector3.up, elapsed * rotorDegreesPerSecond);
            }
            if (rotorSound != null)
            {
                float beat = Mathf.Pow(Mathf.Abs(Mathf.Sin(Mathf.PI * rotorBeatsPerSecond * elapsed)), 4f);
                rotorSound.volume = rotorVolume * (.45f + .55f * beat);
                if (!rotorSound.isPlaying) rotorSound.Play();
            }
            LiveShot();
        }

        void LateUpdate()
        {
            if (timeline != null && car != null) car.rotation = carRest * Quaternion.AngleAxis(rock, Vector3.forward);
        }

        void DoorSound(float opened, float step)
        {
            if (doorMotor != null)
            {
                float speed = step > 0f ? Mathf.Abs(opened - lastOpened) / step : 0f;
                float target = Mathf.Clamp01(speed * 6f) * doorMotorVolume;
                doorMotor.volume = Mathf.MoveTowards(doorMotor.volume, target, Time.deltaTime * 3f);
                doorMotor.pitch = .85f + Mathf.Clamp01(speed * 5f) * .3f;
                if (!doorMotor.isPlaying) doorMotor.Play();
                if (step > 0f && lastOpened < .01f && opened >= .01f)
                {
                    if (doorStartClunk != null) doorMotor.PlayOneShot(doorStartClunk, 1f);
                    if (doorDust != null) doorDust.Play();
                }
                if (step > 0f && lastOpened < .985f && opened >= .985f && doorTopClunk != null)
                    doorMotor.PlayOneShot(doorTopClunk, .9f);
            }
            lastOpened = opened;
        }

        void LiveShot()
        {
            if (brain == null) return;
            var live = brain.ActiveVirtualCamera as CinemachineVirtualCameraBase;
            if (live == liveCam) return;
            liveCam = live;
            var shot = live != null ? live.GetComponentInParent<StoryIntroShot>() : null;
            if (shot == null) return;
            if (helicopter != null) helicopter.gameObject.SetActive(shot.showHelicopter);
            if (frame != null) frame.SetShot(shot.framing, shot.foreground, shot.frameThickness);
        }

        float RollStart()
        {
            if (clearanceBeforeRoll <= 0f || shutter == null || shutterOpen == null) return carDelay;
            float lift = shutterOpen.position.y - doorStart.y;
            if (lift < clearanceBeforeRoll) return float.PositiveInfinity;
            float threshold = clearanceBeforeRoll / lift;
            if (threshold >= 1f) return Mathf.Max(carDelay, doorDelay + doorSeconds);
            float low = 0f, high = 1f;
            for (int i = 0; i < 12; i++)
            {
                float middle = (low + high) * .5f;
                if (Mathf.SmoothStep(0f, 1f, middle) < threshold) low = middle;
                else high = middle;
            }
            return Mathf.Max(carDelay, doorDelay + high * doorSeconds);
        }

        void ApplyShot(float time)
        {
            if (shots == null || shots.Length == 0 || output == null) return;
            int index = 0;
            while (index < shots.Length - 1 && time >= Mathf.Max(.1f, shots[index].seconds))
                time -= Mathf.Max(.1f, shots[index++].seconds);
            var shot = shots[index];
            if (shot.composition == null) return;
            var lens = shot.composition;
            output.transform.SetPositionAndRotation(lens.transform.position, lens.transform.rotation);
            output.fieldOfView = lens.fieldOfView;
            output.nearClipPlane = lens.nearClipPlane;
            if (index == currentShot) return;
            currentShot = index;
            if (helicopter != null) helicopter.gameObject.SetActive(shot.showHelicopter);
            if (frame != null) frame.SetShot(shot.framing, shot.foreground, shot.frameThickness);
        }

        static Quaternion[] RestRotations(Transform[] objects)
        {
            var rotations = new Quaternion[objects?.Length ?? 0];
            for (int i = 0; i < rotations.Length; i++)
                if (objects[i] != null) rotations[i] = objects[i].localRotation;
            return rotations;
        }

        static void Rotate(Transform[] objects, Quaternion[] rest, Vector3 axis, float degrees)
        {
            for (int i = 0; i < rest.Length; i++)
                if (objects[i] != null) objects[i].localRotation = rest[i] * Quaternion.AngleAxis(degrees, axis);
        }

        static float Ease(float time, float delay, float seconds)
        {
            float t = Mathf.Clamp01((time - delay) / Mathf.Max(.1f, seconds));
            return t * t * (3f - 2f * t);
        }
    }
}
