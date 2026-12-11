using System.Collections.Generic;
using UnityEngine;

namespace ShiftRush.Cinematics
{
    /// <summary>
    /// The radio talk over an intro. Each beat fires at a time on the intro Timeline and picks one random line from
    /// its pool, so every play sounds a little different. Words in braces are filled in by the intro:
    /// {TRACK}, {RIVAL}, {CAR}. Add a Voice clip to a line when a real voice is recorded, and it plays over the radio.
    /// </summary>
    [CreateAssetMenu(menuName = "SHIFT RUSH/Intro Talk", fileName = "IntroTalk")]
    public sealed class IntroTalk : ScriptableObject
    {
        [System.Serializable]
        public class Line
        {
            public string speaker = "SLIM";
            [TextArea(1, 3)] public string text = "";
            [Tooltip("Optional recorded voice for this line.")]
            public AudioClip voice;
        }

        [System.Serializable]
        public class Beat
        {
            [Tooltip("Only for you, so you know what this beat is for.")]
            public string note = "";
            [Tooltip("Seconds on the intro Timeline when the line keys in.")]
            public float at;
            [Tooltip("Seconds the line stays up after it has typed out.")]
            public float hold = 2.6f;
            public List<Line> pool = new();
        }

        public List<Beat> beats = new();
    }
}
