using OurWorld.Core;
using OurWorld.Vehicle;
using UnityEngine;

namespace OurWorld.World
{
    public sealed class TransportShift
    {
        public float Km { get; private set; }
        public float WaitingSeconds { get; private set; }
        public float Rating { get; private set; } = 5f;
        public int Gross { get; private set; }
        public int FuelCost { get; private set; }
        public int Net => Gross - FuelCost;
        public bool Active { get; private set; }
        private float _previousSpeed;
        private float _lastFuel, _fuelConsumed;
        private int _fuelSettled;
        private SedanVehicleController _vehicle;
        private Vector3 _previousPosition;
        private System.Collections.Generic.IReadOnlyList<TrafficStopLine> _signals;

        public static int TaxiFare(float km, float waitingSeconds, float hour)
        {
            float multiplier = Mathf.Repeat(hour, 24f) < 6f ? 1.25f : 1f;
            return Mathf.RoundToInt((55f + Mathf.Max(0f, km) * 65f +
                Mathf.Max(0f, waitingSeconds) * 0.35f) * multiplier);
        }

        public void Begin(Vector3 position, SedanVehicleController vehicle = null)
        {
            EndTracking();
            Km = WaitingSeconds = 0f;
            Gross = FuelCost = _fuelSettled = 0;
            Rating = 5f;
            _previousPosition = position;
            _signals = AmbientTrafficManager.Instance?.StopLines;
            _previousSpeed = 0f;
            _vehicle = vehicle;
            _lastFuel = vehicle != null ? vehicle.Fuel : 0f;
            _fuelConsumed = 0f;
            if (vehicle != null) vehicle.OnCollisionImpulse += OnCollision;
            Active = true;
        }

        private void OnCollision(SedanVehicleController vehicle, float impulse)
        {
            if (impulse > 6000f) RecordCrash();
        }

        public void RecordCrash() => AdjustRating(-0.85f);
        public void AdjustRating(float delta) => Rating = Mathf.Clamp(Rating + delta, 1f, 5f);

        public void Sample(Vector3 position, float speedKmh, float dt)
        {
            if (!Active || dt <= 0f) return;
            if (_vehicle != null)
            {
                float fuel = _vehicle.Fuel;
                _fuelConsumed += Mathf.Max(0f, _lastFuel - fuel);
                _lastFuel = fuel;
            }
            Vector3 delta = position - _previousPosition;
            delta.y = 0f;
            // Ignore respawns and teleportation.
            if (delta.magnitude <= Mathf.Max(8f, speedKmh / 3.6f * dt + 3f))
            {
                Km += delta.magnitude / 1000f;
                if (delta.sqrMagnitude > 0.001f && _signals != null)
                {
                    for (int i = 0; i < _signals.Count; i++)
                    {
                        var line = _signals[i];
                        if (line == null || line.trafficLight == null || !line.trafficLight.IsRed) continue;
                        Vector3 relative = position - line.stopPosition;
                        Vector3 direction = line.approachDirection;
                        if (Mathf.Abs(Vector3.Dot(relative, new Vector3(-direction.z, 0f, direction.x))) > 4.4f) continue;
                        if (Vector3.Dot(relative - delta, direction) <= 0.6f &&
                            Vector3.Dot(relative, direction) > 0.6f && Vector3.Dot(delta, direction) > 0f)
                            AdjustRating(-0.6f);
                    }
                }
            }
            _previousPosition = position;
            if (speedKmh < 2f) WaitingSeconds += dt;
            if (speedKmh > 55f) AdjustRating(-0.035f * dt);
            if (Mathf.Abs(speedKmh - _previousSpeed) / dt > 25f)
                AdjustRating(-0.08f * dt);
            _previousSpeed = speedKmh;
        }

        public int CalculateFuel(float costPerKm)
        {
            float distanceCost = Km * costPerKm;
            // Normalized fuel consumption is a second measure of fuel usage, including idling.
            float measured = _fuelConsumed * 1800f;
            return Mathf.RoundToInt(Mathf.Max(distanceCost, measured));
        }

        public int SettleLeg(string career, int gross, float costPerKm)
        {
            Gross += CareerSystem.Pay(career, Mathf.Max(0, gross));
            SettleFuel(costPerKm);
            return Net;
        }

        public void RecordGross(int actualGross) => Gross += Mathf.Max(0, actualGross);

        public void SettleFuel(float costPerKm)
        {
            int due = Mathf.Max(0, CalculateFuel(costPerKm) - _fuelSettled);
            var sm = SaveManager.Instance;
            if (sm != null && sm.Data != null)
            {
                int paid = Mathf.Min(due, Mathf.Max(0, sm.Data.money));
                if (paid > 0 && sm.TrySpend(paid)) FuelCost += paid;
            }
            _fuelSettled += due;
        }

        public static float Review(float previous, int count, float rating)
        {
            return Mathf.Lerp(count == 0 ? 4f : Mathf.Clamp(previous, 1f, 5f),
                Mathf.Clamp(rating, 1f, 5f), 1f / Mathf.Min(20, count + 2));
        }

        public string Finish(string career, float costPerKm)
        {
            if (Active)
            {
                SettleFuel(costPerKm);
                EndTracking();
                var sm = SaveManager.Instance;
                if (sm != null && sm.Data != null)
                {
                    var d = sm.Data;
                    if (Gross > 0)
                    {
                        if (career == CareerSystem.Taxi)
                            d.transportTaxiRating = Review(d.transportTaxiRating, d.transportTaxiShifts++, Rating);
                        else if (career == CareerSystem.Bus)
                            d.transportBusRating = Review(d.transportBusRating, d.transportBusShifts++, Rating);
                        else if (career == CareerSystem.Dolmus)
                            d.transportDolmusRating = Review(d.transportDolmusRating, d.transportDolmusShifts++, Rating);
                    }
                    d.transportGrossTotal += Gross;
                    d.transportFuelTotal += FuelCost;
                    d.transportLastGross = Gross;
                    d.transportLastFuel = FuelCost;
                    d.transportLastNet = Net;
                    d.transportLastRating = Rating;
                    sm.Save();
                }
            }
            return LocalizationService.IsEnglish
                ? $"Gross {Gross} ₺ · Fuel -{FuelCost} ₺ · Net {Net} ₺ · ★{Rating:0.0}"
                : $"Brüt {Gross} ₺ · Yakıt -{FuelCost} ₺ · Net {Net} ₺ · ★{Rating:0.0}";
        }

        public void EndTracking()
        {
            if (_vehicle != null) _vehicle.OnCollisionImpulse -= OnCollision;
            _vehicle = null;
            Active = false;
        }
    }
}
