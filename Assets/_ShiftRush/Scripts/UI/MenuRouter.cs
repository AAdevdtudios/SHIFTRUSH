using Michsky.UI.Heat;
using ShiftRush.Core;
using UnityEngine;

namespace ShiftRush.UI
{
    /// <summary>
    /// Moves between the menu's screens on top of Heat's PanelManager: Home → Garage → Tracks, plus Settings
    /// and Credits. Back (Esc / B) goes one screen up; on Home it asks to quit. Also tells the showroom
    /// camera how to frame the car for each screen.
    /// </summary>
    public class MenuRouter : MonoBehaviour
    {
        public const string Home = "Home", Garage = "Garage", Tracks = "Tracks", Settings = "Settings", Story = "Story", Briefing = "Briefing";

        [SerializeField] PanelManager panels;
        [SerializeField] Showroom showroom;
        [SerializeField] CreditsManager credits;
        [SerializeField] ModalWindowManager quitWindow;

        string current = Home;
        string garageBackTo = Home;
        string tracksBackTo = Garage;
        IllegalPrintMenu print;

        public string CurrentPanel => current;
        public Showroom Stage => showroom;

        /// <summary>The episode the briefing shows.</summary>
        public string BriefingEpisode { get; private set; }

        void Awake()
        {
            // So Settings → Controls shows the keys a race will actually use.
            ShiftRush.Vehicles.ControlBindings.Apply();
            print = IllegalPrintMenu.Attach(this);
        }

        System.Collections.IEnumerator Start()
        {
            // Back from a story race: straight to the case board.
            if (!ShiftRush.Core.StoryProgress.TakeReturnToBoard()) yield break;
            yield return null;
            OpenStory();
        }

        public void OpenHome() { Open(Home); }
        public void OpenGarage() { garageBackTo = current == Briefing ? Briefing : Home; Open(Garage); }
        public void OpenStory() { Open(Story); }

        /// <summary>The briefing for one episode.</summary>
        public void OpenBriefing(string episodeId)
        {
            BriefingEpisode = episodeId;
            if (current == Briefing) { var b = FindFirstObjectByType<BriefingPanel>(); if (b != null) b.Show(); return; }
            Open(Briefing);
        }
        public void OpenTracks() { tracksBackTo = current == Home ? Home : Garage; Open(Tracks); }
        public void OpenSettings() { Open(Settings); }

        public void Open(string panel)
        {
            if (panel == current) return;
            current = panel;
            panels.OpenPanel(panel);
            if (showroom != null)
            {
                if (panel == Garage) showroom.FrameGarage();
                else if (panel == Tracks || panel == Story || panel == Briefing) showroom.FrameTracks(); // full-screen boards: the set rests
                else showroom.FrameHome();
            }
            if (print != null) print.ScreenChanged(panel);
        }

        /// <summary>Straight into a race: the car and track picked last time.</summary>
        public void QuickRace()
        {
            if (ShiftRush.Core.RaceSession.Track == null) { OpenGarage(); return; }
            StartQuickRace(0, 0);
        }

        static bool returnToEventBoard;

        internal static void OpenEventBoard()
        {
            if (SceneLoader.IsLoading) return;
            returnToEventBoard = true;
            SceneLoader.Load("MainMenu", "EVENT BOARD", "CHANNEL 13", "");
        }

        internal static bool TakeReturnToEventBoard()
        {
            bool requested = returnToEventBoard;
            returnToEventBoard = false;
            return requested;
        }

        public static void StartQuickRace(int laps, int rivals)
        {
            // Only a car you own goes on the grid.
            if (!ShiftRush.Core.PlayerProfile.OwnsCar(ShiftRush.Core.RaceSession.Car))
                ShiftRush.Core.RaceSession.CarIndex = ShiftRush.Core.PlayerProfile.FirstOwnedIndex();
            var track = ShiftRush.Core.RaceSession.Track;
            if (track == null) return;
            ShiftRush.Core.StoryProgress.Active = ""; // a quick race: no story drop, no episode result
            QuickRaceRules.Set(track.scene, laps, rivals, QuickRaceRules.QuickEvent, RaceRoute.Random, track.sprint,
                QuickRaceRules.ModifiersFor(QuickRaceRules.QuickEvent));
            ShiftRush.Core.SceneLoader.LoadTrack(track);
        }

        /// <summary>
        /// Free Roam is coming soon: a world to explore, travelling from place to place (by road, and by ship).
        /// Until then the tile says so and pressing it posts a teaser to the Feed instead of loading anything.
        /// The practice yard is still there for testing: hold Shift while pressing it.
        /// </summary>
        public void FreeRoam()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.shiftKey.isPressed)
            {
                ShiftRush.Core.SceneLoader.Load("MovesLab", "Free Roam", "THE YARD  //  NO CAMERAS, NO RULES",
                    "Q and E roll you sideways. Hold Space through a corner to drift, let go to boost.");
                return;
            }
            MenuSounds.Back();
            var feed = FindFirstObjectByType<TheFeed>();
            if (feed != null) feed.PostSystem("FREE ROAM is coming soon. The whole map, every district, town to town, even by ship.");
        }

        public void OpenCredits()
        {
            if (print != null) { print.OpenCredits(); return; }
            if (credits != null) credits.OpenPanel();
        }

        public void AskQuit()
        {
#if UNITY_WEBGL
            return;
#else
            if (print != null) { print.OpenQuit(); return; }
            if (quitWindow != null) quitWindow.OpenWindow();
            else Quit();
#endif
        }

        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>Wired to each screen's Back hotkey.</summary>
        public void Back()
        {
            if (BindingRow.IsListening) return;
            if (print != null && print.HandleBack()) return;
            MenuSounds.Back();
            switch (current)
            {
                case Tracks: Open(tracksBackTo); break;
                case Garage: Open(garageBackTo); garageBackTo = Home; break;
                case Briefing: Open(Story); break;
                case Story:
                case Settings: Open(Home); break;
                default: AskQuit(); break;
            }
        }
    }
}
