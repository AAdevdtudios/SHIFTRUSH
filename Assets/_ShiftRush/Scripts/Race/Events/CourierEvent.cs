using UnityEngine;

namespace ShiftRush.Race
{
    /// <summary>Fragile cargo, no pickups. Every hard hit cracks it (a 10 m/s hit costs about 18%). Delivery pays 2500 x what's left, more on the podium.</summary>
    public class CourierEvent : RaceEventBase
    {
        const int Delivery = 2500;
        float cargo = 1f;
        internal override Reading Hud => new(Mathf.RoundToInt(cargo * 100f) + "%", "Hard hits cut the delivery payout.", cargo);

        protected override void Begin()
        {
            ImpactWatch.On(Car(Player)).Hit += OnHit;
            race.PlayerVehicleChanged += (was, now) => ImpactWatch.On(now.Transform.gameObject).Hit += OnHit; // Relay hand-over
            Intro("COURIER", "FRAGILE CARGO. EVERY HIT COSTS YOU.");
        }

        void OnHit(float dv)
        {
            if (!Racing || cargo <= 0f) return;
            float loss = Mathf.Clamp01((dv - 1.5f) * 0.021f);
            if (loss < 0.01f) return;
            cargo = Mathf.Max(0f, cargo - loss);
            Stamp(cargo <= 0f ? "CARGO WRECKED" : "CARGO " + Mathf.RoundToInt(cargo * 100f) + "%", cargo <= 0f ? "NOTHING LEFT TO DELIVER" : "-" + Mathf.RoundToInt(loss * 100f) + "%  //  EASY", 1.6f);
        }

        protected override void PlayerDone(RaceManager.Racer r)
        {
            if (r.eliminated) return;
            int place = race.PositionOf(r);
            float podium = place == 1 ? 1.3f : place <= 3 ? 1.1f : 1f;
            int pay = Mathf.RoundToInt(Delivery * cargo * podium);
            Pay(pay);
            Report(cargo > 0f ? "CARGO DELIVERED" : "CARGO WRECKED", Hud.value + " intact", pay);
            Stamp(cargo >= 0.95f ? "DELIVERED. NOT A SCRATCH" : "DELIVERED  " + Mathf.RoundToInt(cargo * 100f) + "%", "+" + pay + " HYPE", 6f);
        }
    }
}
