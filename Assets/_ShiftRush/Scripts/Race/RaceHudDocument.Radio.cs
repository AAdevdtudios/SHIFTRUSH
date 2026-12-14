using ShiftRush.Core;
using ShiftRush.Race.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace ShiftRush.Race
{
    /// <summary>
    /// Street Frequency radio card: Slim's calls slide in from the left, beside the map.
    /// A Shunt locked on to the player takes the card over, keeps it shaking and flashes the screen edges red
    /// until the shot lands or misses. Anything can post a call with <see cref="Radio"/>.
    /// </summary>
    public sealed partial class RaceHudDocument
    {
        public enum RadioKind { Normal, Good, Danger }

        struct RadioCall
        {
            public string host, step, title, voice, key, action;
            public RadioKind kind;
            public float until;
            public int id;
        }

        static RadioCall radioCall;
        static int radioRevision;
        int radioShown = -1;
        bool alarmShowing;
        bool dareShowing;
        string lastMessage;

        /// <summary>Put a radio call on the race HUD. A newer call replaces the one showing.</summary>
        public static void Radio(string host, string step, string title, string voice = null, string key = null,
            string action = null, RadioKind kind = RadioKind.Normal, float seconds = 2.6f)
        {
            radioCall = new RadioCall
            {
                host = host, step = step, title = title, voice = voice, key = key, action = action, kind = kind,
                until = Time.unscaledTime + seconds, id = ++radioRevision
            };
        }

        /// <summary>A roll took the player out of an attack. Called by <see cref="SkillUser.Evaded"/>.</summary>
        internal static void Dodged(bool perfect)
        {
            if (!Active) return;
            Radio("SLIM / RADIO", perfect ? "PERFECT DODGE" : "DODGE CLEARED", perfect ? "PERFECT DODGE" : "CLEAN DODGE",
                perfect ? "“Last second. The Feed loved that.”" : "“That’s how you keep the feed live.”",
                kind: RadioKind.Good, seconds: 2.2f);
        }

        void RouteMessage(string message)
        {
            if (string.IsNullOrEmpty(message) || message == "FINISH") return;
            if (message == "FINAL LAP")
                Radio("SLIM / RADIO", "LAP UPDATE", "FINAL LAP", "“One more. Make it count.”", seconds: 2.8f);
            else if (message.StartsWith("NEW BEST LAP"))
                Radio("SLIM / RADIO", "LAP UPDATE", "NEW BEST LAP", message.Substring(12).Trim(), kind: RadioKind.Good);
            else if (message.StartsWith("LAP"))
                Radio("SLIM / RADIO", "LAP UPDATE", "LAP TIME", message.Substring(3).Trim());
            else
                Radio("SLIM / RADIO", "CH 13", message);
        }

        void DrawRadio(RaceManager.Racer player, bool racing)
        {
            string message = source.Message;
            if (message != lastMessage)
            {
                lastMessage = message;
                RouteMessage(message);
            }

            var card = views["radio"];
            var shot = racing && playerSkill != null ? Projectile.IncomingShunt(playerSkill) : null;
            if (shot != null && player?.vehicle != null)
            {
                var t = player.vehicle.Transform;
                Vector3 to = shot.transform.position - t.position;
                bool behind = Vector3.Dot(to, t.forward) < 0f;
                if (!alarmShowing)
                {
                    FillRadio(new RadioCall
                    {
                        host = "SLIM / WARNING", title = "SHUNT INCOMING",
                        voice = behind ? "“Behind you, rookie.”" : "“Incoming, dead ahead.”",
                        key = "Q OR E / LB OR RB", action = "Roll to either side.", kind = RadioKind.Danger
                    });
                    Enter(card, "sf-radio-stamp");
                    alarmShowing = true;
                }
                float dist = to.magnitude;
                Text("radio-step", (behind ? "REAR LOCK" : "FRONT LOCK") + "  " + Mathf.RoundToInt(dist) + " M");
                float close = Mathf.Clamp01(1f - dist / 120f);
                float time = Time.unscaledTime;
                bool calm = GameSettings.ReducedMotion;
                // Always shaking while the lock is on, harder as the shot closes in.
                float amp = calm ? 0f : 3f + 7f * close;
                card.style.translate = new Translate(Mathf.Sin(time * 61f) * amp, Mathf.Cos(time * 47f) * amp * .45f, 0f);
                float rate = Mathf.Lerp(2.5f, 12f, close);
                bool on = Mathf.Repeat(time * rate, 1f) < .55f;
                Show("threat", true);
                views["threat"].style.opacity = on ? 1f : calm ? .6f : .18f;
                return;
            }

            if (alarmShowing)
            {
                alarmShowing = false;
                Show("threat", false);
                card.style.translate = StyleKeyword.Null;
                radioShown = -1;
                if (Time.unscaledTime >= radioCall.until) Show("radio", false);
            }

            bool live = racing && radioCall.title != null && Time.unscaledTime < radioCall.until;
            if (!live)
            {
                if (radioShown != -2) { Show("radio", false); radioShown = -2; }
                return;
            }
            if (radioCall.id == radioShown) return;
            radioShown = radioCall.id;
            FillRadio(radioCall);
            Enter(card, radioCall.kind == RadioKind.Danger ? "sf-radio-stamp" : "sf-radio-enter");
        }

        void FillRadio(RadioCall call)
        {
            Text("radio-host", call.host);
            Text("radio-step", call.step);
            Text("radio-title", call.title);
            Text("radio-voice", call.voice);
            Show("radio-voice", !string.IsNullOrEmpty(call.voice));
            Text("radio-key", call.key);
            Show("radio-key", !string.IsNullOrEmpty(call.key));
            Text("radio-action", call.action);
            Show("radio-command", !string.IsNullOrEmpty(call.action));
            var card = views["radio"];
            card.EnableInClassList("sf-radio-danger", call.kind == RadioKind.Danger);
            card.EnableInClassList("sf-radio-good", call.kind == RadioKind.Good);
        }

        /// <summary>Show the card from its entry state, then let the USS transition carry it in.</summary>
        void Enter(VisualElement card, string entryClass)
        {
            Display(card, true);
            if (GameSettings.ReducedMotion) return;
            card.AddToClassList(entryClass);
            card.schedule.Execute(() => card.RemoveFromClassList(entryClass)).ExecuteLater(34);
        }
    }
}
