using ShiftRush.Core;
using UnityEditor;
using UnityEngine;

namespace ShiftRush.EditorTools
{
    /// <summary>
    /// SHIFT RUSH → Save → Reset Progress (keep settings). Wipes story, cars, hype, driver, parts, paint, best laps,
    /// tutorial and the first-launch intro flag, so the game plays like a fresh install (comic, then the yard film).
    /// Graphics, audio, controls and other settings stay. Edit > Clear All PlayerPrefs wipes everything instead.
    /// </summary>
    public static class ResetProgressMenu
    {
        static readonly string[] Keys =
        {
            "CharacterCustomization", "GripPro.Cars", "GripPro.Driver.Body", "GripPro.Driver.Owned", "GripPro.Hype",
            "GripPro.IntroSeen", "GripPro.MenuTime", "GripPro.Started", "GripPro.Story.Active", "GripPro.Story.Done",
            "GripPro.Story.Gloss", "GripPro.Story.Grit", "GripPro.Story.ReturnToBoard", "SR_LastCar", "SR_LastTrack",
            "SR_RacedOnce", "SR_TutorialProgress", "SR_TutorialRaces",
        };
        static readonly string[] Bodies = { "BodyA", "BodyB" };
        static readonly string[] Wear = { "Gloves", "Hair", "Hat", "Mask", "Pants", "Torso", "Helmet", "Shoes", "Jacket", "Glasses" };
        static readonly string[] FitSlots = { "Tyres", "Spoiler", "Rims", "Bumper", "Exhaust", "Hood", "Skirts", "Wrap" };

        [MenuItem("SHIFT RUSH/Save/Reset Progress (keep settings)")]
        public static void ResetMenu()
        {
            if (!EditorUtility.DisplayDialog("Reset progress?", "Story, cars, hype, driver, parts, paint, best laps, tutorial and the intro are wiped. Settings stay.", "Reset", "Cancel")) return;
            Debug.Log("[Save] Progress reset, " + Wipe() + " keys cleared. Press Play in MainMenu for the first-launch comic and film.");
        }

        public static int Wipe()
        {
            int n = 0;
            void Del(string k) { if (PlayerPrefs.HasKey(k)) { PlayerPrefs.DeleteKey(k); n++; } }
            foreach (var k in Keys) Del(k);
            foreach (var b in Bodies) foreach (var w in Wear) Del("GripPro.Driver.Wear." + b + "." + w);
            var cat = AssetDatabase.LoadAssetAtPath<RaceCatalog>("Assets/_ShiftRush/Resources/RaceCatalog.asset");
            if (cat != null)
            {
                foreach (var c in cat.cars)
                {
                    Del("GripPro.Parts." + c.id);
                    Del("SR_CarPaint_" + c.id);
                    foreach (var s in FitSlots) Del("GripPro.Fit." + c.id + "." + s);
                }
                foreach (var t in cat.tracks) Del("SR_BestLap_" + t.scene);
            }
            PlayerPrefs.Save();
            return n;
        }
    }
}
