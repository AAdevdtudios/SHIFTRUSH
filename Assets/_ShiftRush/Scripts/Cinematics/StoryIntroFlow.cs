using ShiftRush.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Playables;

namespace ShiftRush.Cinematics
{
    /// <summary>
    /// The opening film in the game. After the first-launch comic, <see cref="PlayOpeningFilm"/> loads the Haldane yard
    /// scene, the cut plays once, and when it ends (or any key skips it) the game goes back to the main menu.
    /// Opening the scene on its own in the editor does none of this, so you can still edit and replay it with R.
    /// </summary>
    public sealed class StoryIntroFlow : MonoBehaviour
    {
        public const string FilmScene = "StoryIntroDemo";
        public const string MenuScene = "MainMenu";

        static bool fromGame;

        public static void PlayOpeningFilm()
        {
            fromGame = true;
            SceneLoader.Load(FilmScene, "CHANNEL 13", "COUNTY LINE DOCKS  //  YARD 13", "Any key skips the film.");
        }

        [SerializeField] PlayableDirector director;
        float shown;
        bool leaving;

        void Awake()
        {
            if (director == null) director = GetComponent<PlayableDirector>();
        }

        void Update()
        {
            if (!fromGame || leaving || director == null) return;
            shown += Time.unscaledDeltaTime;
            bool ended = director.time >= director.duration - .05f;
            if (ended || (shown > 1.5f && SkipPressed())) Leave();
        }

        void Leave()
        {
            leaving = true;
            fromGame = false;
            // Straight into the first story race. It runs at the same docks at dusk, so the film flows into play.
            var story = StoryCatalog.Instance;
            var first = story != null && story.episodes.Count > 0 ? story.episodes[0] : null;
            if (first == null || !StoryProgress.Play(first))
                SceneLoader.Load(MenuScene, "GRIP PRO", "CHANNEL 13", "Story mode starts on the STORY page.");
        }

        static bool SkipPressed()
        {
            var k = Keyboard.current;
            if (k != null && k.anyKey.wasPressedThisFrame) return true;
            var m = Mouse.current;
            if (m != null && m.leftButton.wasPressedThisFrame) return true;
            var p = Gamepad.current;
            return p != null && (p.buttonSouth.wasPressedThisFrame || p.buttonEast.wasPressedThisFrame || p.startButton.wasPressedThisFrame);
        }
    }
}
