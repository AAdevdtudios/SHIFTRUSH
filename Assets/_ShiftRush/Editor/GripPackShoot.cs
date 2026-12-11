using System;
using System.IO;
using ShiftRush.Core;
using ShiftRush.Race;
using ShiftRush.Race.Skills;
using ShiftRush.Vehicles;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace ShiftRush.EditorTools
{
    /// <summary>Records the garage car and the rival pack with race AI and aerial cameras.</summary>
    [InitializeOnLoad]
    static class GripPackShoot
    {
        const string Folder = "/tmp/grip-aerial-shoot";
        const string WeatherPref = "SR_QuickWeather";
        const string HudPref = "Switch_" + GameSettings.RaceHudKey;
        const string DifficultyPref = "HorizontalSelector_" + Difficulty.Key;
        static readonly string[] Tracks = { "Track_DryCreek", "Track_MeridianSix", "Track_GlacierValley" };
        static readonly string[] Weather = { "day", "dusk", "goldenhour" };
        static RecorderController recorder;
        static RaceManager race;
        static RaceManager.Racer hero;
        static Camera camera;
        static float start, nextReport;
        static int framed, frames, blocked;
        static Vector3 eye, focus, stableHeading;
        static int take, currentShot;
        static bool active, failed, driving, pathReady, rolling;
        static string savedWeather, savedHud;
        static int savedDifficulty;

        static GripPackShoot()
        {
            EditorApplication.update += Update;
            Application.logMessageReceived += RecorderLog;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.ExitingPlayMode && active) End();
            };
        }

        static void RecorderLog(string message, string trace, LogType type)
        {
            if (recorder == null || failed) return;
            if (!message.Contains("Unable to encode video frame") && !message.Contains("AVAssetWriter")) return;
            failed = true;
            Log(message);
        }

        static void Update()
        {
            try
            {
                if (!active && File.Exists(Folder + "/start"))
                {
                    if (!EditorApplication.isPlaying)
                    {
                        if (!EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.isPlaying = true;
                        return;
                    }
                    File.Delete(Folder + "/start");
                    savedWeather = PlayerPrefs.GetString(WeatherPref, null);
                    savedHud = PlayerPrefs.GetString(HudPref, null);
                    savedDifficulty = PlayerPrefs.GetInt(DifficultyPref, -1);
                    PlayerPrefs.SetInt("HorizontalSelector_" + GameSettings.SpeedFxKey, 0);
                    PlayerPrefs.Save();
                    active = true;
                    BeginTake();
                    return;
                }

                if (!active || SceneManager.GetActiveScene().name != Tracks[take]) return;
                if (race == null) race = RaceManager.Current;
                if (race == null || race.Player == null || race.Racers.Count < 2) return;
                if (hero == null) SetUpAi();

                if (camera == null && Camera.main != null)
                {
                    var original = Camera.main;
                    foreach (var listener in Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
                        listener.enabled = false;
                    camera = new GameObject("Aerial race camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
                    camera.CopyFrom(original);
                    camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
                    camera.targetTexture = null;
                    camera.nearClipPlane = .1f;
                    camera.tag = "MainCamera";
                    original.tag = "Untagged";
                    original.enabled = false;
                    camera.gameObject.AddComponent<GripAerialCamera>().PositionShot = PositionShot;
                    var volume = camera.gameObject.AddComponent<Volume>();
                    volume.isGlobal = true;
                    volume.priority = 90f;
                    volume.sharedProfile = ScriptableObject.CreateInstance<VolumeProfile>();
                    var bloom = volume.sharedProfile.Add<Bloom>(false);
                    bloom.intensity.Override(.12f);
                    bloom.threshold.Override(1.15f);
                    var grading = volume.sharedProfile.Add<ColorAdjustments>(false);
                    grading.postExposure.Override(take == 0 ? 0f : -.12f);
                    grading.saturation.Override(take == 1 ? -12f : -3f);
                }
                if (camera == null) return;
                foreach (var hud in Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
                    if (hud.enabled) hud.enabled = false;
                foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                    if (canvas.enabled) canvas.enabled = false;

                if (!rolling && race.CurrentState == RaceManager.State.Countdown && race.CountdownNumber == 1)
                {
                    race.StartNow();
                    foreach (var racer in race.Racers)
                    {
                        var body = racer.vehicle.Body;
                        if (body != null) body.linearVelocity = racer.vehicle.Transform.forward * 26f;
                    }
                    rolling = true;
                }
                if (race.CurrentState != RaceManager.State.Racing) return;
                if (!driving)
                {
                    driving = true;
                    
                }
                if (recorder == null)
                {
                    if (race.RaceTime < .32f) return;
                    start = Time.time;
                    StartRecording();
                    return;
                }
                float elapsed = Time.time - start;
                if (elapsed >= nextReport)
                {
                    Log(Tracks[take] + " " + hero.vehicle.Transform.name + " " + Mathf.RoundToInt(hero.vehicle.SpeedKmh) + " km/h at " + elapsed.ToString("0.0") + "s");
                    nextReport = elapsed + 4f;
                }
                if (elapsed < 8.75f && !failed) return;
                recorder.StopRecording();
                recorder = null;
                Log("Closed " + Tracks[take] + " | all six framed " + framed + "/" + frames + " | obstruction frames " + blocked);
                if (failed || ++take >= Tracks.Length) End();
                else BeginTake();
            }
            catch (Exception error)
            {
                Log(error.ToString());
                if (active) End();
            }
        }

        static void SetUpAi()
        {
            hero = race.Player;
            var car = hero.vehicle.Transform;
            if (!(hero.vehicle is IDriverInput)) throw new InvalidOperationException("Selected car has no AI input interface");
            var reset = car.GetComponent<VehicleReset>();
            if (reset != null) reset.listenForInput = false;
            if (car.TryGetComponent<PlayerSkills>(out var manualSkills)) manualSkills.enabled = false;
            if (car.TryGetComponent<SkillUser>(out _) && !car.TryGetComponent<RivalSkills>(out _))
                car.gameObject.AddComponent<RivalSkills>();
            var field = Object.Instantiate(RivalField.Load());
            field.trafficCaution = .65f;
            field.nitroPerSecond = .02f;
            var profile = new RivalField.Rival
            {
                name = "Fireburst camera car",
                grip = 1.33f,
                topSpeedKmh = 235f,
                aggression = .62f,
                driftSkill = .85f,
                shortcutChance = 0f
            };
            int index = race.Line.Nearest(car.position);
            car.gameObject.AddComponent<RivalDriver>().Init(race, hero, profile, field, race.Line.Lateral(car.position, index));
            Log("AI drives " + car.name + " with " + race.Racers.Count + " racers");
        }

        static void BeginTake()
        {
            PlayerPrefs.SetString(HudPref, "false");
            PlayerPrefs.SetString(WeatherPref, Weather[take]);
            Difficulty.Chosen = 0;
            var scene = Tracks[take];
            QuickRaceRules.Set(scene, 3, 5);
            race = null;
            hero = null;
            camera = null;
            currentShot = -1;
            pathReady = false;
            driving = false;
            rolling = false;
            nextReport = 1f;
            framed = frames = blocked = 0;
            EditorSceneManager.LoadSceneInPlayMode("Assets/_ShiftRush/Scenes/" + scene + ".unity", new LoadSceneParameters(LoadSceneMode.Single));
            Log("Staging " + scene + " in " + Weather[take]);
        }

        static void StartRecording()
        {
            var config = ScriptableObject.CreateInstance<RecorderControllerSettings>();
            config.FrameRate = 30f;
            config.FrameRatePlayback = FrameRatePlayback.Constant;
            config.CapFrameRate = true;
            config.SetRecordModeToManual();
            var movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
            movie.name = "Pack aerial camera";
            movie.Enabled = true;
            movie.CaptureAudio = true;
            movie.EncoderSettings = new CoreEncoderSettings
            {
                Codec = CoreEncoderSettings.OutputCodec.MP4,
                EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High
            };
            movie.ImageInputSettings = new GameViewInputSettings { OutputWidth = 1920, OutputHeight = 1080 };
            movie.OutputFile = Folder + "/" + Tracks[take] + "-CloserPack";
            config.AddRecorderSettings(movie);
            recorder = new RecorderController(config);
            recorder.PrepareRecording();
            if (!recorder.StartRecording()) throw new InvalidOperationException("Recorder failed to start");
        }

        static void PositionShot()
        {
            if (camera == null || hero?.vehicle?.Transform == null) return;
            var transform = hero.vehicle.Transform;
            var line = race.Line;
            int nearest = line.Nearest(transform.position);
            var heading = line.Direction(nearest);
            if (!pathReady)
            {
                stableHeading = heading;
                pathReady = true;
            }
            stableHeading = Vector3.Slerp(stableHeading, heading, 1f - Mathf.Exp(-Time.deltaTime * 5f));
            var right = Vector3.Cross(Vector3.up, stableHeading);
            var min = transform.position;
            var max = transform.position;
            foreach (var racer in race.Racers)
            {
                var point = racer.vehicle.Transform.position;
                min = Vector3.Min(min, point);
                max = Vector3.Max(max, point);
            }

            var centre = (min + max) * .5f + Vector3.up * .55f;
            float time = recorder == null ? 0f : Time.time - start;
            int shot = time < 4.2f ? 0 : 1;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(shot == 0 ? 0f : 4.2f, shot == 0 ? 4.2f : 8.75f, time));
            Vector3 forward = (-Vector3.up + right * (shot == 0 ? Mathf.Lerp(.55f, .37f, t) : -Mathf.Lerp(.23f, .40f, t))).normalized;
            Vector3 screenRight = Quaternion.AngleAxis(shot == 0 ? Mathf.Lerp(-12f, 7f, t) : Mathf.Lerp(14f, -5f, t), Vector3.up) * stableHeading;
            var rotation = Quaternion.LookRotation(forward, Vector3.Cross(forward, screenRight));
            float lens = Mathf.Lerp(46f, 49f, t);
            var viewRight = rotation * Vector3.right;
            var viewUp = rotation * Vector3.up;
            if (currentShot != shot || recorder == null) focus = centre;
            else
            {
                var carry = hero.vehicle.Body != null ? hero.vehicle.Body.linearVelocity * Time.deltaTime : Vector3.zero;
                focus = Vector3.Lerp(focus + carry, centre, 1f - Mathf.Exp(-Time.deltaTime * 9f));
            }

            float halfVertical = Mathf.Tan(lens * Mathf.Deg2Rad * .5f) * .89f;
            float halfHorizontal = halfVertical * (16f / 9f);
            float required = 15f;
            foreach (var racer in race.Racers)
            {
                var local = racer.vehicle.Transform.position - focus;
                float depth = Vector3.Dot(local, forward);
                float x = (Mathf.Abs(Vector3.Dot(local, viewRight)) + 2.7f) / halfHorizontal - depth;
                float y = (Mathf.Abs(Vector3.Dot(local, viewUp)) + 2.1f) / halfVertical - depth;
                required = Mathf.Max(required, Mathf.Max(x, y));
            }

            float previousDistance = Vector3.Distance(eye, focus);
            float smoothDistance = currentShot == shot && recorder != null
                ? Mathf.Max(required, Mathf.Lerp(previousDistance, required, 1f - Mathf.Exp(-Time.deltaTime * 4f)))
                : required;
            eye = focus - forward * smoothDistance;
            currentShot = shot;
            camera.aspect = 16f / 9f;
            camera.fieldOfView = lens;
            camera.transform.SetPositionAndRotation(eye, rotation);

            if (recorder == null) return;
            frames++;
            bool complete = race.Racers.Count == 6;
            bool obstruction = false;
            foreach (var racer in race.Racers)
            {
                var car = racer.vehicle.Transform.position + Vector3.up * .8f;
                var screen = camera.WorldToViewportPoint(car);
                complete &= screen.z > 0 && screen.x > .04f && screen.x < .96f && screen.y > .04f && screen.y < .96f;
                if (Physics.Linecast(eye, car, out var hit, ~0, QueryTriggerInteraction.Ignore) &&
                    hit.rigidbody == null && hit.distance < Vector3.Distance(eye, car) - 2.0f) obstruction = true;
            }
            if (complete) framed++;
            if (obstruction) blocked++;
            File.AppendAllText(Folder + "/" + Tracks[take] + "-visibility.csv", frames + "," + complete + "," + obstruction + "\n");
        }

        static void End()
        {
            if (recorder != null) recorder.StopRecording();
            recorder = null;
            active = false;
            Restore(WeatherPref, savedWeather);
            Restore(HudPref, savedHud);
            if (savedDifficulty >= 0) PlayerPrefs.SetInt(DifficultyPref, savedDifficulty);
            else PlayerPrefs.DeleteKey(DifficultyPref);
            PlayerPrefs.Save();
            if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
            Log("Finished aerial shoot");
        }

        static void Restore(string key, string value)
        {
            if (value == null) PlayerPrefs.DeleteKey(key);
            else PlayerPrefs.SetString(key, value);
        }

        static void Log(string message) => File.AppendAllText(Folder + "/shoot.log", message + "\n");
    }

    /// <summary>Updates the aerial camera after the race cameras and cars have moved.</summary>
    [DefaultExecutionOrder(500)]
    sealed class GripAerialCamera : MonoBehaviour
    {
        public Action PositionShot;
        void LateUpdate() => PositionShot?.Invoke();
    }
}
