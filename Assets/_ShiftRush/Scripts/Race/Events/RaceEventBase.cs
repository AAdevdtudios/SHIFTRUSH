using System.Collections;
using ShiftRush.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ShiftRush.Race
{
    /// <summary>
    /// Base for the quick race events (QuickRaceRules.RaceEventType). Each event is a small component that waits
    /// for the race, hooks RaceManager and gameplay events, and stamps on the race HUD. Rivals, traffic and pickups
    /// for each event are set in QuickRaceRules.Rules. To add an event: add it to the enum and Rules, write a
    /// component like these, and add it to <see cref="RaceEventsBoot"/>.
    /// </summary>
    public abstract class RaceEventBase : MonoBehaviour
    {
        internal readonly struct Reading
        {
            internal readonly string value, detail;
            internal readonly float? fraction;
            internal readonly bool sticky, urgent;

            internal Reading(string value, string detail = null, float? fraction = null, bool sticky = false, bool urgent = false)
            {
                this.value = value;
                this.detail = detail;
                this.fraction = fraction;
                this.sticky = sticky;
                this.urgent = urgent;
            }
        }

        internal virtual Reading Hud => default;

        /// <summary>True when this component runs as a modifier on top of another event (RaceModifier).</summary>
        internal bool modifier;

        protected void Report(string title, string detail, int bonus = 0)
        {
            RaceHudDocument.EventResult(title, detail, bonus, modifier);
        }

        /// <summary>The opening stamp. A modifier stays quiet so the core event's stamp reads clearly.</summary>
        protected void Intro(string title, string detail) { if (!modifier) Stamp(title, detail, 3.5f); }

        protected RaceManager race;
        protected RaceManager.Racer Player => race != null ? race.Player : null;
        protected bool Racing => race != null && race.CurrentState == RaceManager.State.Racing;

        IEnumerator Start()
        {
            while ((race = RaceManager.Current) == null || race.Player == null) yield return null;
            race.Finished += OnRaceFinished;
            Begin();
        }

        protected virtual void OnDestroy() { if (race != null) race.Finished -= OnRaceFinished; }

        void OnRaceFinished(RaceManager.Racer r) { if (r != null && r.isPlayer) PlayerDone(r); }

        protected abstract void Begin();
        protected virtual void PlayerDone(RaceManager.Racer r) { }

        protected static void Stamp(string title, string detail, float seconds = 2f) { RaceHudDocument.EventNotice(title, detail, seconds); }
        protected static void Pay(int hype) { if (hype > 0) PlayerProfile.AddHype(hype); }
        protected static GameObject Car(RaceManager.Racer r) { return r != null && r.vehicle != null ? r.vehicle.Transform.gameObject : null; }
        protected static bool Is(RaceManager.Racer r, GameObject go) { var c = Car(r); return c != null && go != null && (go == c || go.transform.IsChildOf(c.transform)); }
        protected static string Ord(int n) { return n + (n % 100 / 10 == 1 ? "TH" : n % 10 == 1 ? "ST" : n % 10 == 2 ? "ND" : n % 10 == 3 ? "RD" : "TH"); }
        protected static float Kmh(RaceManager.Racer r) { return r.vehicle.Body != null ? r.vehicle.Body.linearVelocity.magnitude * 3.6f : 0f; }
    }

    /// <summary>Adds the picked event's component (and Chat Decides when it turns up) to a race scene.</summary>
    public static class RaceEventsBoot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded += (s, m) => { if (m == LoadSceneMode.Single) TryStart(); };
            TryStart();
        }

        static void TryStart()
        {
            if (Object.FindFirstObjectByType<RaceLine>() == null || GameObject.Find("Race Event") != null) return;
            var go = new GameObject("Race Event");
            switch (QuickRaceRules.EventNow)
            {
                case RaceEventType.SignalLoss: go.AddComponent<SignalLoss>(); break;
                case RaceEventType.SmokeShow: go.AddComponent<SmokeShow>(); break;
                case RaceEventType.Analog: go.AddComponent<AnalogEvent>(); break;
                case RaceEventType.RatingsWar: go.AddComponent<RatingsWar>(); break;
                case RaceEventType.Bounty: go.AddComponent<BountyEvent>(); break;
                case RaceEventType.Courier: go.AddComponent<CourierEvent>(); break;
                case RaceEventType.HeatRun: go.AddComponent<HeatRunEvent>(); break;
                case RaceEventType.ShadowDuel: go.AddComponent<ShadowDuel>(); break;
                case RaceEventType.PowerCut: go.AddComponent<PowerCut>(); break;
                case RaceEventType.ReverseGrid: go.AddComponent<ReverseGridEvent>(); break;
                case RaceEventType.Relay: go.AddComponent<RelayEvent>(); break;
            }
            if (QuickRaceRules.ChatDecidesNow) go.AddComponent<ChatDecides>();
            // Modifiers sit on their own object so the HUD still finds the core event on "Race Event".
            var mods = QuickRaceRules.ModifiersNow;
            if (mods == RaceModifier.None) return;
            var modGo = new GameObject("Race Modifiers");
            void Add<T>(RaceModifier m) where T : RaceEventBase
            {
                if ((mods & m) != 0 && go.GetComponent<T>() == null) modGo.AddComponent<T>().modifier = true;
            }
            Add<AnalogEvent>(RaceModifier.Analog);
            Add<PowerCut>(RaceModifier.PowerCut);
            Add<ReverseGridEvent>(RaceModifier.ReverseGrid);
            Add<CourierEvent>(RaceModifier.Cargo);
        }
    }

    /// <summary>Reports hard hits on the car it sits on (Courier cargo, Chat Decides clean sector).</summary>
    public class ImpactWatch : MonoBehaviour
    {
        public event System.Action<float> Hit; // change in speed, m/s
        float last;
        void OnCollisionEnter(Collision c)
        {
            var body = GetComponent<Rigidbody>();
            if (body == null || Time.time - last < 0.25f) return;
            float dv = c.impulse.magnitude / Mathf.Max(1f, body.mass);
            if (dv < 1.5f) return;
            last = Time.time;
            Hit?.Invoke(dv);
        }
        public static ImpactWatch On(GameObject car) { var w = car.GetComponent<ImpactWatch>(); return w != null ? w : car.AddComponent<ImpactWatch>(); }
    }
}
