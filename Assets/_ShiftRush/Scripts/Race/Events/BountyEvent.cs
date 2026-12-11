using ShiftRush.Vehicles;
using UnityEngine;

namespace ShiftRush.Race
{
    /// <summary>
    /// One car carries the Channel 13 bounty (a beam of light over it). Knock the holder or pass them to take it.
    /// While you hold it, whoever knocks you or passes you takes it back. Hold it at the finish: +1500 hype,
    /// plus 10 hype for every second you held it.
    /// </summary>
    public class BountyEvent : RaceEventBase
    {
        const int Cash = 1500; const float PerSecond = 10f, Cooldown = 3f;
        RaceManager.Racer holder;
        Transform beam;
        float lastSwap, held;
        int playerPosWas;
        internal override Reading Hud => new(holder == null ? "—" : holder.isPlayer ? "YOU" : holder.name.ToUpperInvariant(),
            holder != null && holder.isPlayer ? "Held for " + Mathf.FloorToInt(held) + " s" : "Pass or knock the holder.");

        protected override void Begin()
        {
            RaceManager.Racer pick = null;
            foreach (var r in race.Racers) if (!r.isPlayer && (pick == null || Random.value < 0.35f)) pick = r;
            BuildBeam();
            Give(pick ?? Player, false);
            playerPosWas = race.PositionOf(Player);
            KnockTumble.Knocked += OnKnock;
            Stamp("BOUNTY", holder.isPlayer ? "YOU CARRY IT. KEEP IT." : holder.name.ToUpperInvariant() + " CARRIES IT. TAKE IT.", 3.5f);
        }

        protected override void OnDestroy() { base.OnDestroy(); KnockTumble.Knocked -= OnKnock; }

        void BuildBeam()
        {
            beam = new GameObject("Bounty Beam").transform; beam.SetParent(transform, false);
            var b = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(b.GetComponent<Collider>());
            b.transform.SetParent(beam, false); b.transform.localPosition = Vector3.up * 14f; b.transform.localScale = new Vector3(0.7f, 12f, 0.7f);
            var kit = Core.SpectacleKit.Instance;
            var m = kit != null && kit.additive != null ? new Material(kit.additive) : new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            m.color = new Color(1f, 0.55f, 0.1f, 0.6f);
            b.GetComponent<Renderer>().sharedMaterial = m;
            var light = beam.gameObject.AddComponent<Light>(); light.type = LightType.Point; light.color = new Color(1f, 0.55f, 0.15f); light.range = 14f; light.intensity = 6f;
        }

        void Give(RaceManager.Racer to, bool announce)
        {
            if (to == null || to == holder) return;
            var from = holder; holder = to; lastSwap = Time.time;
            if (!announce) return;
            if (to.isPlayer) Stamp("BOUNTY TAKEN", "HOLD IT TO THE FINISH", 2.2f);
            else if (from != null && from.isPlayer) Stamp("BOUNTY LOST", to.name.ToUpperInvariant() + " HAS IT. GET IT BACK", 2.2f);
            else Stamp("BOUNTY MOVES", to.name.ToUpperInvariant() + " HAS IT", 1.8f);
        }

        void OnKnock(GameObject attacker, GameObject victim, float dmg, int chain)
        {
            if (!Racing || Time.time - lastSwap < Cooldown || holder == null || !Is(holder, victim)) return;
            foreach (var r in race.Racers) if (!r.finished && Is(r, attacker)) { Give(r, true); return; }
        }

        void Update()
        {
            if (holder == null) return;
            if (holder.finished && !holder.isPlayer && Racing)
            {
                // The holder crossed the line first: the bounty is gone with them.
            }
            var car = Car(holder);
            if (car != null && car.activeInHierarchy) beam.position = car.transform.position;
            if (!Racing || Player == null) return;
            if (holder.isPlayer) held += Time.deltaTime;
            int pos = race.PositionOf(Player);
            if (Time.time - lastSwap >= Cooldown)
            {
                if (!holder.isPlayer && !holder.finished && pos < race.PositionOf(holder) && playerPosWas > race.PositionOf(holder)) Give(Player, true);
                else if (holder.isPlayer && pos > playerPosWas && pos >= 2) { var ahead = race.Racers[pos - 2]; if (!ahead.finished) Give(ahead, true); }
            }
            playerPosWas = pos;
        }

        protected override void PlayerDone(RaceManager.Racer r)
        {
            if (holder == Player)
            {
                int pay = Cash + Mathf.RoundToInt(held * PerSecond);
                Pay(pay);
                Report("BOUNTY CASHED", "Held at the finish", pay);
                Stamp("BOUNTY CASHED", "+" + pay + " HYPE", 6f);
            }
            else
            {
                string detail = holder != null ? holder.name.ToUpperInvariant() + " KEPT IT" : "";
                Report("NO BOUNTY", detail);
                Stamp("NO BOUNTY", detail, 6f);
            }
        }
    }
}
