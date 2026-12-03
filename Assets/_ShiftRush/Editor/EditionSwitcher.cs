using System.Collections.Generic;
using System.IO;
using ShiftRush.Core;
using UnityEditor;
using UnityEngine;

namespace ShiftRush.EditorTools
{
    /// <summary>
    /// Switches the project between the Full game and the itch Demo (see Scripts/Core/GameEdition.cs).
    /// SHIFT RUSH → Edition → Demo (itch): Quick Race and the build keep only the demo tracks, the story stops after
    /// the demo episodes. SHIFT RUSH → Edition → Full: everything back. Then build as usual (File → Build Profiles).
    /// Tune what the Demo holds on Resources/SR_Edition.
    /// </summary>
    public static class EditionSwitcher
    {
        const string AssetPath = "Assets/_ShiftRush/Resources/SR_Edition.asset";

        [MenuItem("SHIFT RUSH/Edition/Demo (itch)")]
        public static void Demo() { Set(GameEdition.Kind.Demo); }

        [MenuItem("SHIFT RUSH/Edition/Full")]
        public static void Full() { Set(GameEdition.Kind.Full); }

        [MenuItem("SHIFT RUSH/Edition/Demo (itch)", true)]
        static bool DemoCheck() { Menu.SetChecked("SHIFT RUSH/Edition/Demo (itch)", Edition().kind == GameEdition.Kind.Demo); return true; }

        [MenuItem("SHIFT RUSH/Edition/Full", true)]
        static bool FullCheck() { Menu.SetChecked("SHIFT RUSH/Edition/Full", Edition().kind == GameEdition.Kind.Full); return true; }

        static GameEdition Edition()
        {
            var e = AssetDatabase.LoadAssetAtPath<GameEdition>(AssetPath);
            if (e != null) return e;
            e = ScriptableObject.CreateInstance<GameEdition>();
            // Episode 1 normally runs on Alpine Pass, which isn't in the Demo: it runs on County Line there.
            e.demoOverrides.Add(new GameEdition.EpisodeOverride
            {
                episodeId = "ep01",
                trackId = "countyline",
                synopsis = "Night one on County Line. Five names already on the Channel 13 board, and you're the sixth.",
                kowalNote = "Unregistered aircraft over the county line again.",
            });
            AssetDatabase.CreateAsset(e, AssetPath);
            AssetDatabase.SaveAssets();
            return e;
        }

        static void Set(GameEdition.Kind kind)
        {
            var e = Edition();
            e.kind = kind;
            EditorUtility.SetDirty(e);
            AssetDatabase.SaveAssets();

            // Build scenes: in the Demo, track scenes that aren't demo tracks stay out of the build (smaller download).
            var catalog = AssetDatabase.LoadAssetAtPath<RaceCatalog>("Assets/_ShiftRush/Resources/RaceCatalog.asset");
            var dropped = new HashSet<string>();
            if (kind == GameEdition.Kind.Demo && catalog != null)
                foreach (var t in catalog.tracks)
                    if (System.Array.IndexOf(e.demoTracks, t.id) < 0) dropped.Add(t.scene);
            var scenes = EditorBuildSettings.scenes;
            var off = new List<string>();
            foreach (var s in scenes)
            {
                string name = Path.GetFileNameWithoutExtension(s.path);
                bool isTrack = catalog != null && catalog.tracks.Exists(t => t.scene == name);
                if (!isTrack) continue;
                s.enabled = !dropped.Contains(name);
                if (!s.enabled) off.Add(name);
            }
            EditorBuildSettings.scenes = scenes;
            Debug.Log("[Edition] Now " + kind + (off.Count > 0 ? ". Left out of the build: " + string.Join(", ", off) : ". All track scenes in the build.") +
                " If a Build Profile has its own scene list, set the same there.");
        }
    }
}
