using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ShiftRush.EditorTools
{
    /// <summary>
    /// Release builds with the size savings baked in: textures capped at <see cref="MaxTexture"/> for the build only
    /// (the project's import settings never change, so the editor still shows full detail), and LZ4HC compression on
    /// the game data. Burst debug folders are moved out of Builds/ into Builds/_DoNotShip so they never reach itch.
    /// SHIFT RUSH → Release → Build Mac + Windows.
    /// </summary>
    public static class ReleaseBuilder
    {
        /// <summary>Largest texture side in a release build. 2048 looks the same from the chase camera as 4096 at a quarter of the size.</summary>
        public const int MaxTexture = 2048;

        [MenuItem("SHIFT RUSH/Release/Build Mac + Windows")]
        public static void BuildBoth()
        {
            if (Build(BuildTarget.StandaloneOSX)) Build(BuildTarget.StandaloneWindows64);
        }

        [MenuItem("SHIFT RUSH/Release/Build Mac")]
        public static void BuildMac() => Build(BuildTarget.StandaloneOSX);

        [MenuItem("SHIFT RUSH/Release/Build Windows")]
        public static void BuildWindows() => Build(BuildTarget.StandaloneWindows64);

        public static bool Build(BuildTarget target)
        {
            bool mac = target == BuildTarget.StandaloneOSX;
            string folder = mac ? "Builds/macOS" : "Builds/Windows";
            var options = new BuildPlayerOptions
            {
                scenes = Scenes(),
                locationPathName = folder + (mac ? "/GripPro.app" : "/GripPro.exe"),
                target = target,
                options = BuildOptions.CompressWithLz4HC,
            };
            int before = EditorUserBuildSettings.overrideMaxTextureSize;
            BuildReport report;
            try
            {
                EditorUserBuildSettings.overrideMaxTextureSize = MaxTexture;
                report = BuildPipeline.BuildPlayer(options);
            }
            finally { EditorUserBuildSettings.overrideMaxTextureSize = before; }

            MoveDoNotShip(folder);
            var s = report.summary;
            Debug.Log($"[Release] {target}: {s.result}, {s.totalSize / 1048576} MB, {s.totalTime:mm\\:ss}");
            return s.result == BuildResult.Succeeded;
        }

        /// <summary>
        /// The enabled scenes, plus every track scene in the race catalogue even if it's switched off in the list, so a
        /// track that shows in the menu can never be missing from the game.
        /// </summary>
        static string[] Scenes()
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToList();
            var catalog = Resources.Load<ShiftRush.Core.RaceCatalog>("RaceCatalog");
            if (catalog != null)
                foreach (var t in catalog.tracks)
                {
                    if (string.IsNullOrEmpty(t.scene)) continue;
                    string path = AssetDatabase.FindAssets("t:Scene " + t.scene).Select(AssetDatabase.GUIDToAssetPath)
                        .FirstOrDefault(p => Path.GetFileNameWithoutExtension(p) == t.scene);
                    if (path == null) Debug.LogWarning($"[Release] Track scene '{t.scene}' ({t.displayName}) not found.");
                    else if (!scenes.Contains(path)) { scenes.Add(path); Debug.Log($"[Release] Added track scene {path}"); }
                }
            return scenes.ToArray();
        }

        static void MoveDoNotShip(string folder)
        {
            if (!Directory.Exists(folder)) return;
            Directory.CreateDirectory("Builds/_DoNotShip");
            foreach (var dir in Directory.GetDirectories(folder, "*_DoNotShip"))
            {
                string to = Path.Combine("Builds/_DoNotShip", Path.GetFileName(dir));
                if (Directory.Exists(to)) Directory.Delete(to, true);
                Directory.Move(dir, to);
            }
        }
    }
}
