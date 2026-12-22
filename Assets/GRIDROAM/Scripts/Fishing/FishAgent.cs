using System;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Fishing
{
    public enum FishState { Cruise, Forage, Chase, Approach, Inspect, Nibble, Take, Refuse, Flee, Rest, Leaving, Hooked }

    /// <summary>What the angler currently offers, as fish perceive it.</summary>
    public struct BaitPresentation
    {
        public bool InWater;
        public BaitDef Bait;
        public Vector3 Pos;           // (lateral m, depth m, forward m)
        public float Speed;           // retrieve speed, m/s
        public float Freshness;       // 1 new .. 0 washed out
        public float LineVisibility;  // 0 invisible .. 1 obvious
        public float Attract;         // feeder cloud
        public int HookSize;
    }

    /// <summary>One autonomous fish. Plain C#; owned and ticked by <see cref="FishPopulation"/>.</summary>
    public sealed class FishAgent
    {
        public FishSpeciesDef Species;
        public int Id, School;
        public float Kg, LengthCm;
        public bool Golden;
        public int Quality;

        public Vector3 Pos, Vel;      // (lateral, depth, forward)
        public float Yaw;             // visual heading, radians
        public FishState State;
        public float StateTime, StateDuration;
        public float Hunger, Energy = 1f, Fear, LifeLeft;
        public float Boldness;        // individual variation around the species average
        public Vector3 Target;
        public FishAgent Prey;
        public int NibblesLeft;
        public float NextThink;

        private string _ignoredBait;
        private float _ignoreLeft;
        private bool _impulsive;

        public bool Busy => State == FishState.Take || State == FishState.Hooked;
        public bool Interested => State == FishState.Approach || State == FishState.Inspect || State == FishState.Nibble || State == FishState.Take;

        public void Enter(FishState s, float duration = 0f) { State = s; StateTime = 0f; StateDuration = duration; }

        public void IgnoreBait(string baitId, float seconds) { _ignoredBait = baitId; _ignoreLeft = seconds; }

        public void Think(FishPopulation pop, float dt)
        {
            FishingTuning t = FishingCatalog.Tuning;
            if (_ignoreLeft > 0f) _ignoreLeft -= dt;
            Hunger = Mathf.Min(1f, Hunger + t.hungerPerMinute / 60f * dt);
            LifeLeft -= dt;
            if (State == FishState.Hooked) return;

            bool rushing = State == FishState.Flee || State == FishState.Chase;
            Energy = Mathf.Clamp01(Energy + (rushing ? -.05f / Species.stamina : .025f) * dt);
            Fear = Mathf.Max(0f, Fear - .05f * dt);
            pop.SenseDanger(this, dt);
            if (Fear > .75f && State != FishState.Flee && State != FishState.Take) { Flee(pop); return; }

            switch (State)
            {
                case FishState.Cruise:
                case FishState.Forage:
                    if (LifeLeft <= 0f) { Leave(pop); return; }
                    if (Energy < .25f) { Enter(FishState.Rest, pop.Range(4f, 10f)); return; }
                    if (TryNoticeBait(pop, dt)) return;
                    if (Species.predator && Hunger > .45f && pop.TryFindPrey(this, out Prey)) { Enter(FishState.Chase, pop.Range(2f, 5f)); return; }
                    if (StateTime > StateDuration || Close(Target, .8f)) Wander(pop);
                    break;
                case FishState.Rest:
                    if (StateTime > StateDuration) Wander(pop);
                    else TryNoticeBait(pop, dt * .3f);
                    break;
                case FishState.Chase:
                    if (Prey == null || !pop.Contains(Prey) || Prey.State == FishState.Hooked || StateTime > StateDuration) { Prey = null; Wander(pop); return; }
                    Target = Prey.Pos;
                    if (Close(Target, .45f)) { pop.Eat(this, Prey); Prey = null; Wander(pop); }
                    break;
                case FishState.Approach: Approach(pop, dt); break;
                case FishState.Inspect: Inspect(pop); break;
                case FishState.Nibble: Nibble(pop); break;
                case FishState.Take:
                    if (StateTime > StateDuration) pop.Spit(this);
                    break;
                case FishState.Refuse:
                    if (StateTime > StateDuration) Wander(pop);
                    break;
                case FishState.Flee:
                    if (StateTime > StateDuration) { Fear *= .5f; Wander(pop); }
                    break;
            }
        }

        // --- Decisions ------------------------------------------------------

        private void Wander(FishPopulation pop)
        {
            bool forage = pop.Value < Hunger;
            Enter(forage ? FishState.Forage : FishState.Cruise, pop.Range(3f, 10f));
            Target = pop.WanderPoint(this, forage);
        }

        private void Leave(FishPopulation pop)
        {
            Enter(FishState.Leaving, 25f);
            Target = pop.ExitPoint(this);
        }

        public void Flee(FishPopulation pop)
        {
            Enter(FishState.Flee, pop.Range(1.6f, 4.5f));
            Target = pop.EscapePoint(this);
            Prey = null;
        }

        private bool TryNoticeBait(FishPopulation pop, float dt)
        {
            ref BaitPresentation b = ref pop.Bait;
            if (!b.InWater || pop.TakenBy != null || (_ignoreLeft > 0f && _ignoredBait == b.Bait.id)) return false;
            float reach = pop.DetectionRange(this);
            float dist = pop.Separation(Pos, b.Pos);
            if (dist > reach) return false;
            float interest = Interest(pop);
            // Fish that would never eat this bait simply swim past it.
            if (interest < .02f) return false;
            float rate = interest * FishingCatalog.Tuning.baseInterest * (b.Bait.IsLure ? .45f : 1f) * Mathf.Lerp(1f, .35f, dist / reach);
            if (pop.Value > 1f - Mathf.Exp(-rate * dt)) return false;
            Enter(FishState.Approach, pop.Range(7f, 16f));
            Target = b.Pos;
            // Decided once per approach: does this one charge in without thinking?
            _impulsive = pop.Value < FishingCatalog.Tuning.impulseChance * Species.aggression * Boldness * (.5f + Hunger);
            return true;
        }

        /// <summary>Overall appetite for the current bait: preference, conditions, presentation and mood.</summary>
        public float Interest(FishPopulation pop)
        {
            ref BaitPresentation b = ref pop.Bait;
            if (b.Bait == null) return 0f;
            float v = Species.BaitAffinity(b.Bait.id);
            if (v <= 0f) return 0f;
            v *= pop.ActivityOf(this) * (.35f + Hunger * (1f + FishingCatalog.Tuning.starveBoost)) * Boldness * (1f - Fear * .8f);
            // Mouth size against bait size.
            float mouthKg = Mathf.Lerp(.02f, 14f, b.Bait.size * b.Bait.size);
            if (Kg < mouthKg * .12f) v *= Mathf.Clamp01(Kg / (mouthKg * .12f));
            // Position in the water column.
            float wrongDepth = Mathf.Max(0f, Mathf.Abs(b.Pos.y - pop.PreferredDepth(this, b.Pos.z)) - 1.2f);
            v *= Mathf.Exp(-wrongDepth * .28f / (1f + pop.Location.farDepth * .06f));
            // Wary fish notice thick line in clear, bright water.
            float seen = b.LineVisibility * pop.Conditions.Clarity * (.35f + .65f * pop.Conditions.Light);
            v *= 1f - Mathf.Clamp01(seen * Species.fear * .9f);
            if (b.Bait.IsLure)
            {
                float mid = (b.Bait.vMin + b.Bait.vMax) * .5f, half = (b.Bait.vMax - b.Bait.vMin) * .5f;
                float off = Mathf.Abs(b.Speed - mid) / half;
                v *= b.Speed < .08f ? 0f : off <= 1f ? 1.6f : Mathf.Max(0f, 1.6f - (off - 1f) * 1.4f);
            }
            else v *= Mathf.Lerp(.15f, 1f, b.Freshness) * (b.Speed > .35f ? .4f : 1f) * (1f + b.Attract);
            return v;
        }

        private void Approach(FishPopulation pop, float dt)
        {
            ref BaitPresentation b = ref pop.Bait;
            if (!b.InWater || pop.TakenBy != null || StateTime > StateDuration) { Refuse(pop, false); return; }
            Target = b.Pos;
            float dist = Vector3.Distance(Pos, b.Pos);
            FishingTuning t = FishingCatalog.Tuning;
            if (_impulsive && dist < .9f) { pop.Take(this); return; }
            if (dist < .55f)
            {
                if (b.Bait.IsLure)
                {
                    // A moving lure gives no time to think: strike or turn away.
                    if (pop.Value < Mathf.Clamp01(Interest(pop) * .4f)) pop.Take(this); else if (pop.Value < .55f) Refuse(pop, true);
                    return;
                }
                float slow = Mathf.Lerp(t.inspectSeconds[0], t.inspectSeconds[1], Mathf.Clamp01(Species.fear / Boldness * pop.Value * 1.6f));
                Enter(FishState.Inspect, slow);
                pop.RaiseInspect(this);
            }
        }

        private void Inspect(FishPopulation pop)
        {
            if (!pop.Bait.InWater || pop.TakenBy != null) { Refuse(pop, false); return; }
            Target = pop.Bait.Pos;
            if (StateTime < StateDuration) return;
            float interest = Interest(pop);
            float refuse = Mathf.Clamp01(FishingCatalog.Tuning.wariness * (.5f + Species.fear) / Mathf.Max(.25f, interest * 1.4f));
            float roll = pop.Value;
            if (roll < refuse) { Refuse(pop, true); return; }
            // Bold or hungry fish take cleanly, timid ones pluck at it first.
            if (pop.Value < FishingCatalog.Tuning.takeBase * Mathf.Clamp01(.35f + interest * .6f) * (1.25f - Species.fear)) { pop.Take(this); return; }
            NibblesLeft = 1 + Mathf.FloorToInt(pop.Value * (1.5f + Species.fear * 4.5f));
            Enter(FishState.Nibble, pop.Range(.25f, 1.1f));
        }

        private void Nibble(FishPopulation pop)
        {
            if (!pop.Bait.InWater || pop.TakenBy != null) { Refuse(pop, false); return; }
            Target = pop.Bait.Pos;
            if (StateTime < StateDuration) return;
            pop.RaiseNibble(this, Mathf.Clamp01(.25f + Kg * .12f));
            if (State != FishState.Nibble) return;   // the nibble stole the bait
            if (--NibblesLeft > 0) { Enter(FishState.Nibble, pop.Range(.3f, 2.2f)); return; }
            if (pop.Value < Mathf.Clamp01(.45f + Interest(pop) * .35f)) pop.Take(this); else Refuse(pop, true);
        }

        public void Refuse(FishPopulation pop, bool remember)
        {
            if (remember && pop.Bait.Bait != null) IgnoreBait(pop.Bait.Bait.id, pop.Range(20f, 75f));
            Enter(FishState.Refuse, pop.Range(1.5f, 4f));
            Target = pop.WanderPoint(this, false);
            if (remember) pop.RaiseRefuse(this);
        }

        // --- Motion ----------------------------------------------------------

        public void Move(FishPopulation pop, float dt)
        {
            StateTime += dt;
            if (State == FishState.Hooked) return;   // the fight model moves it
            float cruise = Species.speed * .32f, max = Species.speed;
            float want;
            switch (State)
            {
                case FishState.Flee: want = max; break;
                case FishState.Chase: want = max * .9f; break;
                case FishState.Leaving: want = cruise * 1.4f; break;
                case FishState.Rest: want = cruise * .12f; break;
                case FishState.Inspect:
                case FishState.Nibble: want = .16f; break;
                case FishState.Approach:
                    float d = Vector3.Distance(Pos, Target);
                    want = pop.Bait.Bait != null && pop.Bait.Bait.IsLure
                        ? Mathf.Max(cruise * 1.6f, pop.Bait.Speed + .9f)
                        : Mathf.Lerp(.22f, cruise * 1.2f, Mathf.InverseLerp(.5f, 4f, d));
                    break;
                case FishState.Take: want = Mathf.Lerp(.35f, max * .45f, Species.aggression * .7f); break;
                default: want = cruise; break;
            }
            Vector3 to = Target - Pos;
            if (State == FishState.Inspect)
            {
                // Hang just off the bait and circle it.
                float a = StateTime * .9f + Id;
                to = Target + new Vector3(Mathf.Cos(a) * .4f, .05f, Mathf.Sin(a) * .4f) - Pos;
            }
            Vector3 desired = to.sqrMagnitude > .0004f ? to.normalized * Mathf.Min(want, to.magnitude * 2.5f) : Vector3.zero;
            Vel = Vector3.Lerp(Vel, desired, 1f - Mathf.Exp(-(State == FishState.Flee || State == FishState.Chase ? 6f : 2.2f) * dt));
            Pos = pop.Clamp(Pos + Vel * dt, State == FishState.Leaving);
            if (Vel.x * Vel.x + Vel.z * Vel.z > .002f)
            {
                float yaw = Mathf.Atan2(Vel.x, Vel.z);
                Yaw = Mathf.LerpAngle(Yaw * Mathf.Rad2Deg, yaw * Mathf.Rad2Deg, 1f - Mathf.Exp(-5f * dt)) * Mathf.Deg2Rad;
            }
        }

        private bool Close(Vector3 p, float r) => (Pos - p).sqrMagnitude < r * r;
    }
}
