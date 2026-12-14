using System.Collections;
using System.Collections.Generic;
using ShiftRush.Core;
using ShiftRush.Vehicles;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ShiftRush.Race
{
    /// <summary>
    /// Relay: three of the player's cars, one lap each (a sprint swaps at each third of the distance). At the line
    /// the next car takes over at the same speed and line: the old car dissolves away as the new one dissolves in
    /// (<see cref="RelayDissolve"/>). Skills and nitro carry over, the new car starts undamaged, and for a moment nobody can hit you.
    /// Rivals on RUSH and OVERDRIVE drive cars from the lineup's top tier (<see cref="RaceGrid"/>).
    /// </summary>
    public class RelayEvent : RaceEventBase
    {
        const float Grace = 0.9f;
        List<RaceCatalog.Car> lineup;
        int leg;

        RaceCatalog.Car Now => lineup != null && lineup.Count > 0 ? lineup[leg % lineup.Count] : null;
        RaceCatalog.Car Next => lineup != null && lineup.Count > 0 ? lineup[(leg + 1) % lineup.Count] : null;

        int Legs => race != null ? Mathf.Max(RelayGarage.Legs, race.TotalLaps) : RelayGarage.Legs;
        bool LastLeg => leg + 1 >= Legs;
        // Short value (long car names wrap in the HUD's big type): the leg count, then the car in the detail line.
        internal override Reading Hud => new("LEG " + (leg + 1) + " / " + Legs,
            (Now?.displayName ?? "") + (Player != null && Player.finished ? ". Relay done." : LastLeg ? ". Bring it home." : ". Next: " + (Next?.displayName ?? "")),
            (float)(leg + 1) / Legs);

        protected override void Begin()
        {
            lineup = RelayGarage.Lineup();
            race.LapCompleted += OnLap;
            Intro("RELAY", "LAP 1: " + (Now?.displayName ?? "").ToUpperInvariant() + ". THEN " + (Next?.displayName ?? "").ToUpperInvariant());
        }

        protected override void OnDestroy() { base.OnDestroy(); if (race != null) race.LapCompleted -= OnLap; }

        void OnLap(RaceManager.Racer r, float time, bool best)
        {
            // Fires before the lap counter moves on: r.lap is the lap just finished.
            if (r == null || !r.isPlayer || r.finished || r.lap >= race.TotalLaps) return;
            HandOver(r.lap);
        }

        void Update()
        {
            // Sprints have one lap: hand over at each third of the course instead.
            if (!Racing || Player == null || Player.finished || race.TotalLaps > 1 || race.Line == null) return;
            float done = Player.progress / Mathf.Max(1f, race.Line.length);
            int due = Mathf.Clamp(Mathf.FloorToInt(done * RelayGarage.Legs), 0, RelayGarage.Legs - 1);
            if (due > leg) HandOver(due);
        }

        void HandOver(int toLeg)
        {
            if (lineup == null || lineup.Count == 0 || toLeg == leg) return;
            var car = lineup[toLeg % lineup.Count];
            leg = toLeg;
            if (Swap(car)) Stamp("HAND OVER", car.displayName.ToUpperInvariant() + (LastLeg ? "  ·  BRING IT HOME" : "  ·  NEXT " + Next.displayName.ToUpperInvariant()), 2.4f);
        }

        /// <summary>Spawns <paramref name="car"/> where the player's car is, at its speed, and hands everything over.</summary>
        bool Swap(RaceCatalog.Car car)
        {
            var old = Player?.vehicle;
            if (old == null || car == null || car.prefab == null) return false;
            var oldGo = old.Transform.gameObject;
            if (RaceCatalog.Instance?.FindCar(oldGo) == car) return false;
            var pos = oldGo.transform.position;
            var rot = oldGo.transform.rotation;
            var body = old.Body;
            Vector3 vel = body != null ? body.linearVelocity : Vector3.zero, spin = body != null ? body.angularVelocity : Vector3.zero;
            float nitro = old is INitroTank tank ? tank.Nitro01 : -1f;
            var skills = oldGo.GetComponent<Skills.SkillUser>();

            // Off the road first so the new car doesn't spawn into it.
            foreach (var c in oldGo.GetComponentsInChildren<Collider>()) c.enabled = false;
            // Sit on the road like a grid slot does (cars differ in ride height: copying the old car's height
            // drops a low car into the tarmac and it pops into the air).
            if (old.AnyWheelGrounded)
            {
                float ground = float.MinValue;
                foreach (var hit in Physics.RaycastAll(pos + Vector3.up * 2.5f, Vector3.down, 8f, ~0, QueryTriggerInteraction.Ignore))
                    if (hit.rigidbody == null && hit.point.y > ground) ground = hit.point.y;
                if (ground > float.MinValue) pos.y = ground + 0.6f;
            }
            var v = VehicleSpawn.Player(car.prefab, pos, rot);
            if (v == null) { foreach (var c in oldGo.GetComponentsInChildren<Collider>()) c.enabled = true; return false; }
            var go = v.Transform.gameObject;
            go.name = car.prefab.name;
            SceneManager.MoveGameObjectToScene(go, gameObject.scene);
            CarLoadout.ApplyFitted(go, car, true);
            CarPaint.Apply(go, car);
            if (v.Body != null) { v.Body.linearVelocity = vel; v.Body.angularVelocity = spin; }
            if (v is INitroTank fresh) { fresh.SetRegeneration(false); if (nitro >= 0f) fresh.SetNitro(nitro); }
            v.SetControllable(Racing);

            if (skills != null)
            {
                race.ReplacePlayerVehicle(v); // the racer now points at the new car
                var user = go.AddComponent<Skills.SkillUser>();
                user.Init(race, Player);
                user.TakeOver(skills, Grace);
                go.AddComponent<Skills.PlayerSkills>();
            }
            else race.ReplacePlayerVehicle(v);

            RelayDissolve.Play(oldGo, go);
            StartCoroutine(NoHits(go));
            oldGo.SetActive(false);
            Destroy(oldGo);
            return true;
        }

        /// <summary>A moment where rivals pass through the new car, so nobody is wrecked mid-swap.</summary>
        IEnumerator NoHits(GameObject car)
        {
            var mine = car.GetComponentsInChildren<Collider>();
            var theirs = new List<Collider>();
            foreach (var r in race.Racers)
                if (!r.isPlayer && r.vehicle != null) theirs.AddRange(r.vehicle.Transform.GetComponentsInChildren<Collider>());
            void Set(bool ignore)
            {
                foreach (var a in mine) foreach (var b in theirs) if (a != null && b != null) Physics.IgnoreCollision(a, b, ignore);
            }
            Set(true);
            yield return new WaitForSeconds(Grace);
            if (car != null) Set(false);
        }

        protected override void PlayerDone(RaceManager.Racer r)
        {
            if (lineup == null) return;
            Report("RELAY", string.Join(" / ", lineup.ConvertAll(c => c.displayName.ToUpperInvariant())));
        }
    }
}
