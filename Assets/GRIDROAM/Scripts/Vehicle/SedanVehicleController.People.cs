using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Vehicle
{
    public partial class SedanVehicleController
    {
        private const float PersonMass = 75f;
        private struct PassedPerson { public Collider Body; public float Since; }
        private readonly List<PassedPerson> _passed = new List<PassedPerson>(8);
        private Collider[] _ownColliders;

        /// <summary>
        /// The bodies of people are moved by script, and to the physics such a thing weighs infinitely much: a car stopped at them like at a wall.
        /// From walking speed on they no longer count as solid for this car; it loses only the speed that a real person takes from it.
        /// </summary>
        private void PassThrough(Collider person)
        {
            for (int i = 0; i < _passed.Count; i++) if (_passed[i].Body == person) { _passed[i] = new PassedPerson { Body = person, Since = Time.time }; return; }
            SetIgnored(person, true);
            _passed.Add(new PassedPerson { Body = person, Since = Time.time });
        }

        private void SetIgnored(Collider person, bool ignored)
        {
            _ownColliders ??= GetComponentsInChildren<Collider>(true);
            foreach (Collider own in _ownColliders)
                if (own != null && own != person && !own.isTrigger) Physics.IgnoreCollision(own, person, ignored);
        }

        /// <summary>People are solid again once the car is well past them.</summary>
        private void RestorePassed()
        {
            for (int i = _passed.Count - 1; i >= 0; i--)
            {
                PassedPerson p = _passed[i];
                if (p.Body != null)
                {
                    if (Time.time - p.Since < 1.5f || (p.Body.bounds.center - transform.position).sqrMagnitude < 3.4f * 3.4f) continue;
                    SetIgnored(p.Body, false);
                }
                _passed.RemoveAt(i);
            }
        }

        /// <summary>Takes from the car what it gives to the person, and nothing more.</summary>
        private void LoseSpeedToPerson() => _rb.linearVelocity *= _rb.mass / (_rb.mass + PersonMass);

        /// <summary>Everybody who has no reaction of their own to a car: the crowd, people on the squares, on the beach, at their stands.</summary>
        private bool StrikeAnybody(Collider col, float speedKmh)
        {
            ProceduralHumanoid body = col.GetComponentInParent<ProceduralHumanoid>();
            if (body == null) return false;
            Transform who = body.transform;
            bool walker = who.name.StartsWith("CityLife_Crowd") || who.name.StartsWith("IstanbulCitizen");
            if (StruckPerson.Throw(who, body, transform.position, _rb.linearVelocity, speedKmh, walksHome: !walker) <= 0f) return false;
            if (!_isPlayerDriving) return true;
            bool en = LocalizationService.IsEnglish;
            string name = en ? "Neighbor" : "Mahalleli";
            NpcSpeechBubbleManager.Say(who, name, en ? "Watch the road!!" : "Önüne baksana!!", 3.2f, NpcBubbleMood.Alert, 2.08f);
            NpcWorldAwareness.NotifyViolence(who.position, transform.position, null);
            NeighborhoodConsequenceSystem.EnsureInstance().ReportOffense(NeighborhoodOffenseKind.HitPedestrianWithCar, who.position, name, repPenalty: 18, immediateFineTl: 75, heatDelta: 1.75f);
            return true;
        }
    }
}
