using System.Collections.Generic;
using ShiftRush.Core;
using UnityEngine;

namespace ShiftRush.Weather
{
    /// <summary>Every weather a player can pick (Resources/SR_Weather). The first choice in menus is always "Track default".</summary>
    [CreateAssetMenu(menuName = "SHIFT RUSH/Weather Catalog", fileName = "SR_Weather")]
    public sealed class WeatherCatalog : ScriptableObject
    {
        public List<WeatherPreset> presets = new();

        static WeatherCatalog instance;
        public static WeatherCatalog Instance { get { if (instance == null) instance = Resources.Load<WeatherCatalog>("SR_Weather"); return instance; } }

        public WeatherPreset Find(string id) => string.IsNullOrEmpty(id) ? null : presets.Find(p => p != null && p.id == id);
    }

    /// <summary>Which weather the next race uses: the story episode's, else the quick race pick, else the track's own.</summary>
    public static class WeatherChoice
    {
        const string QuickKey = "SR_QuickWeather";

        /// <summary>The quick race pick. Empty = the track's own weather.</summary>
        public static string Quick
        {
            get => PlayerPrefs.GetString(QuickKey, "");
            set { PlayerPrefs.SetString(QuickKey, value ?? ""); PlayerPrefs.Save(); }
        }

        /// <summary>Steps the quick race pick on: Track default, then each preset in turn.</summary>
        public static void CycleQuick()
        {
            var cat = WeatherCatalog.Instance;
            if (cat == null || cat.presets.Count == 0) { Quick = ""; return; }
            int i = cat.presets.FindIndex(p => p != null && p.id == Quick);
            Quick = i + 1 < cat.presets.Count ? cat.presets[i + 1].id : "";
        }

        public static string QuickLabel { get { var p = WeatherCatalog.Instance?.Find(Quick); return p != null ? p.displayName : "Track default"; } }

        /// <summary>The story episode's weather, else the quick race pick, else the track's default, else none (scene lighting).</summary>
        public static WeatherPreset ForNextRace(RaceCatalog.Track track = null)
        {
            var cat = WeatherCatalog.Instance;
            if (cat == null) return null;
            var e = StoryProgress.ActiveEpisode;
            var pick = e != null ? cat.Find(e.weather) : cat.Find(Quick);
            if (e == null && (ShiftRush.Core.QuickRaceRules.EventNow == ShiftRush.Core.RaceEventType.PowerCut || ShiftRush.Core.QuickRaceRules.HasNow(ShiftRush.Core.RaceModifier.PowerCut))) pick = cat.Find("night") ?? pick; // Power Cut is a night race
            if (pick == null && track != null) pick = cat.Find(track.defaultWeather);
            return pick;
        }
    }
}
