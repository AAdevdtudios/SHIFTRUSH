using UnityEngine;

namespace ShiftRush.Core
{
    /// <summary>One quick race setup and its retries. Track-authored values still apply when no override is picked.</summary>
    public static class QuickRaceRules
    {
        static string trackScene;
        static int laps;
        static int rivals;

        public static void Set(string scene, int lapCount, int rivalCount)
        {
            trackScene = scene;
            laps = lapCount;
            rivals = rivalCount;
        }

        static bool UsesSetup(string scene) => !string.IsNullOrEmpty(scene) &&
            scene == trackScene && StoryProgress.ActiveEpisode == null;

        public static int Laps(string scene, int authored) => UsesSetup(scene) && laps > 0 ? Mathf.Clamp(laps, 1, 10) : authored;
        public static int Rivals(string scene, int authored) => UsesSetup(scene) && rivals > 0 ? Mathf.Clamp(rivals, 1, authored) : authored;
    }
}
