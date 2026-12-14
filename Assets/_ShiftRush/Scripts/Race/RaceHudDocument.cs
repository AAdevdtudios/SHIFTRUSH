using System.Collections.Generic;
using ShiftRush.Core;
using ShiftRush.Race.Skills;
using ShiftRush.UI;
using ShiftRush.Vehicles;
using UnityEngine;
using UnityEngine.UIElements;

namespace ShiftRush.Race
{
    /// <summary>Displays race, combat and broadcast state in the Illegal Print UI Toolkit layout.</summary>
    [DefaultExecutionOrder(500)]
    [RequireComponent(typeof(UIDocument))]
    public sealed partial class RaceHudDocument : MonoBehaviour
    {
        static RaceHudDocument current;
        internal static bool Active => current != null;
        // Theme colours. Defaults match SFTheme.uss and are replaced by its --sf-lime / --sf-pink / --sf-amber on load.
        static Color Mint = new Color32(219, 251, 86, 255);
        static Color Coral = new Color32(255, 46, 136, 255);
        static Color Amber = new Color32(255, 196, 116, 255);
        static readonly CustomStyleProperty<Color> ThemeLime = new("--sf-lime");
        static readonly CustomStyleProperty<Color> ThemePink = new("--sf-pink");
        static readonly CustomStyleProperty<Color> ThemeAmber = new("--sf-amber");
        static readonly Color Idle = new Color32(40, 37, 52, 255);

        readonly Dictionary<string, VisualElement> views = new();
        readonly List<(VisualElement root, Label rank, Label name, Label gap)> standings = new();
        readonly List<VisualElement> countPips = new();
        readonly List<VisualElement> shiftPips = new();
        RaceHUD source;
        RaceManager race;
        StreamHud stream;
        VisualElement root;
        Battery playerBattery;
        SkillUser playerSkill;
        GripMoves grip;
        DriftMoves drift;
        RenderTexture mirrorTexture;
        string venue;
        Button again, leave;
        int resultChoice;
        bool resultsDrawn;
        RaceNoticeStamp riskStamp, rewardStamp;
        bool riskShowing;
        int lastNotice;

        internal static bool Attach(RaceHUD source)
        {
            if (source.Race == null) return false;
            var asset = Resources.Load<VisualTreeAsset>("IllegalPrint/RaceHud");
            var panel = Resources.Load<PanelSettings>("IllegalPrint/PanelSettings");
            if (asset == null || panel == null) return false;

            var host = new GameObject("Illegal Print Race HUD");
            host.SetActive(false);
            host.transform.SetParent(source.transform, false);
            var doc = host.AddComponent<UIDocument>();
            doc.panelSettings = panel;
            doc.visualTreeAsset = asset;
            doc.sortingOrder = 10;
            var controller = host.AddComponent<RaceHudDocument>();
            host.SetActive(true);
            if (controller.Initialize(source, doc.rootVisualElement)) return true;
            Destroy(host);
            return false;
        }

        bool Initialize(RaceHUD hud, VisualElement document)
        {
            root = document.Q("race-hud");
            if (root == null) return false;
            source = hud;
            race = hud.Race;
            root.RegisterCallback<CustomStyleResolvedEvent>(ReadTheme);
            eventRace = StoryProgress.ActiveEpisode == null;
            eventType = QuickRaceRules.EventNow;
            regularRace = eventRace && eventType == RaceEventType.Race;
            stream = hud.GetComponent<StreamHud>();
            if (stream == null) stream = hud.GetComponentInChildren<StreamHud>(true);
            string scene = race.gameObject.scene.name;
            venue = RaceCatalog.Instance?.tracks.Find(track => track.scene == scene)?.displayName ?? scene;
            document.pickingMode = PickingMode.Ignore;
            root.Query<VisualElement>().ForEach(element =>
            {
                if (!string.IsNullOrEmpty(element.name)) views[element.name] = element;
                if (element is not Button) element.pickingMode = PickingMode.Ignore;
            });
            root.Q<ScrollView>("report-detail-scroll").pickingMode = PickingMode.Position;
            playerBattery = new Battery(views["battery"]);
            var leftStack = views["standings-stack"];
            var liveLayer = views["live"];
            var map = views["map"];
            void FitMap(GeometryChangedEvent evt)
            {
                float available = liveLayer.layout.height - map.resolvedStyle.bottom - leftStack.layout.yMax;
                if (float.IsFinite(available)) map.style.maxHeight = Mathf.Max(0f, available - 10f);
            }
            leftStack.RegisterCallback<GeometryChangedEvent>(FitMap);
            liveLayer.RegisterCallback<GeometryChangedEvent>(FitMap);
            riskStamp = new RaceNoticeStamp(views["risk-notice"]);
            rewardStamp = new RaceNoticeStamp(views["reward-notice"]);
            for (int i = 0; i < 3; i++) countPips.Add(Element(views["count-pips"], "pip"));
            again = (Button)views["again"];
            leave = (Button)views["leave"];
            again.clicked += RaceHUD.RaceAgain;
            leave.clicked += LeaveReport;
            ((Button)views["details-toggle"]).clicked += ToggleReportDetails;
            ((Button)views["pause"]).clicked += PauseRace;
            root.RegisterCallback<NavigationMoveEvent>(evt => evt.StopImmediatePropagation(), TrickleDown.TrickleDown);
            root.RegisterCallback<NavigationSubmitEvent>(evt => evt.StopImmediatePropagation(), TrickleDown.TrickleDown);
            Text("venue", venue.ToUpperInvariant());
            Text("count-venue", venue.ToUpperInvariant() + " / STARTING GRID");
            Show("score", !eventRace);
            Show("race-status", false);
            Show("report-event-detail", false);
            Show("report-event-bonus", false);
            BuildCards();
            Show("results", false);
            Show("live", false);
            Show("cue", false);
            Show("count", false);
            Show("shift", false);
            current = this;
            return true;
        }

        void OnDestroy()
        {
            if (current == this) current = null;
        }

        void LateUpdate()
        {
            if (root == null || source == null || race == null) return;
            bool paused = PauseMenu.IsPaused || SceneLoader.IsLoading;
            root.style.display = paused ? DisplayStyle.None : DisplayStyle.Flex;
            if (paused) return;

            if (source.ResultsReady && !HoldFinishPosition)
            {
                Show("live", false);
                Show("cue", false);
                Show("count", false);
                Show("shift", false);
                Show("results", true);
                if (!resultsDrawn) DrawResults();
                HandleResultsInput();
                return;
            }

            var player = race.Player;
            bool storyDrop = race.HoldStart;
            bool visible = GameSettings.RaceHudVisible && player != null && !storyDrop;
            var shift = Shift.ShiftHUD.Current;
            bool timing = shift != null && shift.TimingVisible;
            bool live = visible && !player.suspended;
            Show("live", live);
            if (eventRace && player != null && !storyDrop) DrawRaceStatus(player);
            if (live)
            {
                views["live"].style.opacity = HoldFinishPosition ? 1f : Mathf.Lerp(1f, .2f, CinematicMoment.Strength);
                if (!eventRace) DrawStandings(player);
                DrawSpeed(player);
                DrawBroadcast();
                DrawRaceNotices(!timing && race.CurrentState == RaceManager.State.Racing);
                DrawRadio(player, !timing && race.CurrentState == RaceManager.State.Racing);
                DrawMirror();
                DrawMap(player);
                DrawRivals(!timing && race.CurrentState == RaceManager.State.Racing);
                DrawSkillCards();
                Text("hint", timing ? "SHIFT / TIMING WINDOW" : "ESC / MENU  PAUSE   ·   WHEEL / D-PAD  SWITCH SKILL");
                Show("pause", !timing && UnityEngine.Cursor.visible);
            }

            bool countdown = visible && !timing && ((race.CountdownNumber >= 1 && race.CountdownNumber <= 3 && race.CurrentState == RaceManager.State.Countdown) || race.ShowGo);
            Show("count", countdown);
            if (countdown)
            {
                int n = race.CountdownNumber;
                Text("count-number", n > 0 && !race.ShowGo ? n.ToString() : "GO");
                for (int i = 0; i < countPips.Count; i++)
                    countPips[i].style.backgroundColor = race.ShowGo ? Mint : i < 4 - n ? Coral : Idle;
            }

            string cue = source.Message;
            // Lap calls go to the radio card (RaceHudDocument.Radio). Only the finish stays a big centre cue.
            Show("cue", visible && !timing && !countdown && cue == "FINISH");
            Text("cue-title", cue);
            Show("shift", timing);
            if (timing) DrawShift(shift);
        }

        void DrawStandings(RaceManager.Racer player)
        {
            Text("position", race.PositionOf(player).ToString("00"));
            Text("field", "/" + race.Racers.Count.ToString("00"));
            Text("lap", Mathf.Min(player.lap, race.TotalLaps) + " / " + race.TotalLaps);
            Text("time", RaceManager.FormatTime(race.RaceTime));
            Text("best", race.BestLap > 0f ? RaceManager.FormatTime(race.BestLap) : "PENDING");
            while (standings.Count < race.Racers.Count)
            {
                var row = Element(views["standings"], "line standing");
                standings.Add((row, AddLabel(row, "", "standing-rank"), AddLabel(row, "", "standing-name"), AddLabel(row, "", "standing-gap")));
            }
            var leader = race.Racers.Count > 0 ? race.Racers[0] : null;
            for (int i = 0; i < standings.Count; i++)
            {
                var row = standings[i];
                bool active = i < race.Racers.Count;
                Display(row.root, active);
                if (!active) continue;
                var racer = race.Racers[i];
                Set(row.rank, (i + 1).ToString());
                Set(row.name, racer.isPlayer ? "YOU" : racer.name.ToUpperInvariant());
                Set(row.gap, race.CurrentState == RaceManager.State.Countdown ? "GRID" : source.Gap(racer, leader));
                row.root.EnableInClassList("player", racer.isPlayer);
            }
        }

        void DrawSpeed(RaceManager.Racer player)
        {
            var vehicle = player.vehicle;
            if (vehicle == null || vehicle.Transform == null) return;
            if (playerSkill == null || playerSkill.Vehicle != vehicle) playerSkill = SkillUser.Of(vehicle);
            if (grip == null || grip.transform != vehicle.Transform) grip = vehicle.Transform.GetComponent<GripMoves>();
            if (drift == null || drift.transform != vehicle.Transform) drift = vehicle.Transform.GetComponent<DriftMoves>();
            var dash = vehicle as IVehicleDash ?? source.Dash;
            Text("speed", Mathf.RoundToInt(source.DisplaySpeed).ToString("000"));
            Text("units", GameSettings.SpeedUnit);
            Text("gear", dash != null ? "GEAR " + dash.GearLabel : "");
            Fill("rpm", dash?.Rpm01 ?? 0f);
            float nitro = dash?.Nitro01 ?? -1f;
            Show("nitro-group", nitro >= 0f);
            Fill("nitro", nitro);

            Show("health", playerSkill != null);
            if (playerSkill != null) playerBattery.Set(1f - playerSkill.Damage01);
            float charge = grip != null ? grip.LeapReady01 : 1f;
            string roll = grip != null && grip.Leaping ? "AIR" : charge >= .999f ? "READY"
                : ((1f - charge) * grip.leapCooldown).ToString("0.0") + " S";
            Text("roll", roll);
            Text("forward-roll", roll);
            Text("drift-ready", drift != null && drift.Drifting ? "TIER " + drift.Tier : "READY");
            LabelValue("roll").style.color = charge >= .999f ? Mint : Amber;
            LabelValue("forward-roll").style.color = charge >= .999f ? Mint : Amber;
        }

        void DrawBroadcast()
        {
            Show("feed", stream != null);
            if (stream == null) return;
            Text("viewers", (stream.Viewers / 1000f).ToString("0.0") + "K WATCHING");
            Text("hype", "+" + stream.RunHype.ToString("N0") + " HYPE");
            Text("streak", "×" + stream.Streak.ToString("0.0") + " STREAK");
            Fill("streak-fill", (stream.Streak - 1f) / (StreamHud.StreakCap - 1f));
            string chat = stream.LatestChat;
            Show("chat", chat.Length > 0);
            Text("chat", chat);

            string outcome = stream.DareOutcome;
            bool dare = stream.DareActive;
            bool dareUp = dare || outcome != null;
            Show("dare", dareUp);
            if (dareUp && !dareShowing) Enter(views["dare"], "sf-radio-enter"); // slides in from the left, like the radio card
            dareShowing = dareUp;
            if (dareUp)
            {
                bool won = outcome == "DONE";
                Text("dare-state", dare ? "THE FEED / FAN DARE" : won ? "DARE COMPLETE" : "DARE MISSED");
                Text("dare-time", dare ? "0:" + stream.DareSeconds.ToString("00") : "");
                Text("dare-source", dare ? stream.DareRequester + " dares you" : "");
                Text("dare-goal", stream.DareGoal);
                Text("dare-progress", dare ? stream.DareProgress : "");
                Text("dare-reward", dare || won ? "+" + stream.DareReward.ToString("N0") + " HYPE" : "NO HYPE CHANGE");
                Show("dare-time", dare);
                Show("dare-source", dare);
                Show("dare-meter", dare);
                Fill("dare-fill", stream.DareTime01);
                LabelValue("dare-state").style.color = won ? Mint : Coral;
            }
            bool sliding = drift != null && drift.Drifting && !dare && outcome == null;
            Show("drift", sliding);
            if (sliding)
            {
                Text("drift-tier", drift.Tier > 0 ? "TIER " + drift.Tier + " DRIFT" : "DRIFT");
                Text("drift-angle", Mathf.RoundToInt(drift.SlipAngle) + "° ANGLE");
                Fill("drift-fill", drift.NextTier01);
            }
        }

        static (string title, string detail, int revision) eventNotice;
        static float eventNoticeUntil;

        /// <summary>Stamp a notice from an event (Time Trial splits, medals) on the race HUD.</summary>
        public static void EventNotice(string title, string detail, float seconds = 1.8f)
        {
            eventNotice = (title, detail, eventNotice.revision + 1);
            eventNoticeUntil = Time.unscaledTime + seconds;
        }

        void DrawRaceNotices(bool racing)
        {
            bool nitro = racing && Traffic.PlayerWrongWay;
            bool wrongWay = racing && (nitro || race.WrongWay);
            var (title, detail, revision) = stream != null ? stream.RaceNotice : default;
            // Event notices (Time Trial splits and medals) win while they are fresh, and show after the finish too.
            bool evt = Time.unscaledTime < eventNoticeUntil;
            if (evt) { title = eventNotice.title; detail = eventNotice.detail; revision = 100000 + eventNotice.revision; }
            riskStamp.Draw(wrongWay, !riskShowing, "WRONG WAY", nitro ? "+ NITRO" : null);
            rewardStamp.Draw((racing || evt) && title != null, revision != lastNotice, title, detail);
            riskShowing = wrongWay;
            lastNotice = revision;
        }

        void DrawMirror()
        {
            var texture = CameraFX.RearViews.HudMirror;
            Show("mirror", texture != null);
            if (texture == mirrorTexture) return;
            mirrorTexture = texture;
            views["mirror-image"].style.backgroundImage = texture != null
                ? new StyleBackground(Background.FromRenderTexture(texture)) : new StyleBackground(StyleKeyword.None);
        }

        void DrawShift(Shift.ShiftHUD shift)
        {
            views["shift-outer"].style.scale = new Scale(Vector3.one * shift.DiamondScale);
            var colour = shift.DiamondInWindow ? Mint : Coral;
            var outer = views["shift-outer"].style;
            outer.borderTopColor = outer.borderRightColor = outer.borderBottomColor = outer.borderLeftColor = colour;
            while (shiftPips.Count < shift.PipStates.Length) shiftPips.Add(Element(views["shift-pips"], "pip"));
            for (int i = 0; i < shiftPips.Count; i++)
            {
                Display(shiftPips[i], i < shift.PipStates.Length);
                if (i >= shift.PipStates.Length) continue;
                int result = shift.PipStates[i];
                shiftPips[i].style.backgroundColor = result > 0 ? Mint : result < 0 ? Coral : Idle;
            }
        }

        static void PauseRace()
        {
            var menu = FindFirstObjectByType<PauseMenu>();
            if (menu != null && !PauseMenu.Blocked) menu.Pause();
        }

        static void ReadTheme(CustomStyleResolvedEvent evt)
        {
            var style = evt.customStyle;
            if (style.TryGetValue(ThemeLime, out var lime)) Mint = lime;
            if (style.TryGetValue(ThemePink, out var pink)) Coral = pink;
            if (style.TryGetValue(ThemeAmber, out var amber)) Amber = amber;
        }

        Label LabelValue(string key) => (Label)views[key];
        void Text(string key, string value) => Set(LabelValue(key), value);
        void Show(string key, bool visible) => Display(views[key], visible);
        void Fill(string key, float fraction) => views[key].style.width = Length.Percent(Mathf.Clamp01(fraction) * 100f);
        static void Set(Label label, string value)
        {
            value ??= "";
            if (label.text != value) label.text = value;
        }
        static void Display(VisualElement element, bool visible)
        {
            var display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (element.style.display.value != display || element.style.display.keyword != StyleKeyword.Undefined)
                element.style.display = display;
        }
        static VisualElement Element(VisualElement parent, string classes)
        {
            var node = new VisualElement { pickingMode = PickingMode.Ignore };
            foreach (var cls in classes.Split(' ')) node.AddToClassList(cls);
            parent.Add(node);
            return node;
        }
        static Label AddLabel(VisualElement parent, string text, string classes)
        {
            var node = new Label(text) { pickingMode = PickingMode.Ignore };
            foreach (var cls in classes.Split(' ')) node.AddToClassList(cls);
            parent.Add(node);
            return node;
        }

        sealed class Battery
        {
            readonly VisualElement[] fills = new VisualElement[5];
            float previous = -1f;

            public Battery(VisualElement shell)
            {
                for (int i = 0; i < fills.Length; i++)
                    fills[i] = Element(Element(shell, "battery-cell"), "battery-fill");
                Element(shell, "battery-terminal");
            }

            public void Set(float health)
            {
                health = Mathf.Clamp01(health);
                if (Mathf.Approximately(previous, health)) return;
                previous = health;
                Color colour = health <= .25f ? Coral : health <= .55f ? Amber : Mint;
                for (int i = 0; i < fills.Length; i++)
                {
                    fills[i].style.backgroundColor = colour;
                    fills[i].style.width = Length.Percent(Mathf.Clamp01(health * fills.Length - i) * 100f);
                }
            }
        }
    }
}
