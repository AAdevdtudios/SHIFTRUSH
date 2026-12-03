using System.Collections.Generic;
using UnityEngine;

namespace ShiftRush.Core
{
    /// <summary>
    /// Which version of the game this is: the Full game, or the short Demo for friends on itch. One project, two
    /// builds. Switch with SHIFT RUSH → Edition → Demo (itch) or → Full (Editor/EditionSwitcher.cs), which also sets
    /// which track scenes go in the build. Lives at Resources/SR_Edition. No asset means Full.
    ///
    /// In the Demo, while playing (never in the editor outside play mode, so builders still see everything):
    /// Quick Race only lists <see cref="demoTracks"/>, the story stops after <see cref="demoEpisodes"/> episodes
    /// (later ones show as still filming), and <see cref="demoOverrides"/> can move an episode to a demo track.
    /// </summary>
    [CreateAssetMenu(menuName = "SHIFT RUSH/Game Edition", fileName = "SR_Edition")]
    public class GameEdition : ScriptableObject
    {
        public enum Kind { Full, Demo }

        [System.Serializable]
        public class EpisodeOverride
        {
            public string episodeId = "ep01";
            [Tooltip("Track id the episode runs on in the Demo. Empty = unchanged.")]
            public string trackId = "";
            [Tooltip("Synopsis in the Demo. Empty = unchanged.")]
            [TextArea] public string synopsis = "";
            [Tooltip("Kowal's note in the Demo. Empty = unchanged.")]
            public string kowalNote = "";
        }

        public Kind kind = Kind.Full;
        [Header("Demo")]
        [Tooltip("Track ids Quick Race lists in the Demo, in this order.")]
        public string[] demoTracks = { "countyline", "valley" };
        [Tooltip("Story episodes playable in the Demo, from the first.")]
        [Min(1)] public int demoEpisodes = 2;
        public List<EpisodeOverride> demoOverrides = new List<EpisodeOverride>();
        [Tooltip("Where the Demo sends players to give feedback (empty until the form exists).")]
        public string feedbackUrl = "";

        static GameEdition instance;
        static bool looked;

        public static GameEdition Instance
        {
            get
            {
                if (!looked) { instance = Resources.Load<GameEdition>("SR_Edition"); looked = true; }
                return instance;
            }
        }

        /// <summary>True only while the Demo is actually running (a build, or play mode in the editor).</summary>
        public static bool IsDemo { get { var e = Instance; return e != null && e.kind == Kind.Demo && Application.isPlaying; } }

        /// <summary>A play-time copy of the race catalogue with only the demo tracks. The asset is never changed.</summary>
        public RaceCatalog TrimmedCatalog(RaceCatalog source)
        {
            var copy = Object.Instantiate(source);
            copy.name = source.name;
            var keep = new List<RaceCatalog.Track>();
            foreach (var id in demoTracks)
            {
                var t = copy.tracks.Find(x => x.id == id);
                if (t != null) keep.Add(t);
            }
            if (keep.Count > 0) copy.tracks = keep;
            return copy;
        }

        /// <summary>A play-time copy of the story: episodes past the demo show as still filming, overrides applied.</summary>
        public StoryCatalog TrimmedStory(StoryCatalog source)
        {
            var copy = Object.Instantiate(source);
            copy.name = source.name;
            for (int i = 0; i < copy.episodes.Count; i++)
            {
                var e = copy.episodes[i];
                if (i >= demoEpisodes) e.playable = false;
                var o = demoOverrides.Find(x => x.episodeId == e.id);
                if (o == null) continue;
                if (!string.IsNullOrEmpty(o.trackId)) e.trackId = o.trackId;
                if (!string.IsNullOrEmpty(o.synopsis)) e.synopsis = o.synopsis;
                if (!string.IsNullOrEmpty(o.kowalNote)) e.kowalNote = o.kowalNote;
            }
            return copy;
        }
    }
}
