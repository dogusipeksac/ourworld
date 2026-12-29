using OurWorld.Core;
using UnityEngine;

namespace OurWorld.Fishing
{
    /// <summary>Lead, bait and line in the air: gravity, quadratic drag and wind.</summary>
    public struct CastProjectile
    {
        public Vector3 Pos, Vel;

        /// <summary>Launch velocity that would reach <paramref name="distance"/> on the flat in still air without drag.</summary>
        public static Vector3 Launch(Vector3 dir, float distance, float height, float gravity)
        {
            const float angle = 42f * Mathf.Deg2Rad;
            float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
            float d = Mathf.Max(1f, distance);
            float v = Mathf.Sqrt(gravity * d * d / (2f * c * c * (d * s / c + Mathf.Max(0f, height))));
            dir.y = 0f;
            return dir.normalized * (v * c) + Vector3.up * (v * s);
        }

        public void Step(float dt, Vector3 wind, float weightG, FishingTuning t)
        {
            float light = Mathf.Lerp(1.8f, .6f, Mathf.InverseLerp(4f, 100f, weightG));
            Vector3 rel = Vel - wind * t.windPush * 10f * light * .4f;
            Vector3 acc = Vector3.down * t.gravity - rel * (rel.magnitude * t.airDrag * light);
            Vel += acc * dt;
            Pos += Vel * dt;
        }
    }

    public enum FightEnd { None, LineBroke, RodOverloaded, HookPulled, Spooled, Netted }

    /// <summary>
    /// A hooked fish against rod, line and reel. Forces are newtons and distances metres. The line and rod act as
    /// springs in series; the reel drag slips when the pull exceeds it; the fish spends stamina to swim.
    /// Local space matches <see cref="FishPopulation"/>: x lateral, y depth (down), z away from the angler.
    /// </summary>
    public sealed class FightModel
    {
        public const float Step = 1f / 120f;

        public readonly FishAgent Fish;
        public readonly FishingRig Rig;
        public float LineOut, Tension, Stamina = 1f, RodLoad, Elapsed;
        public float HookQuality;        // 0..1 how well it is set
        public float LineWear;
        public bool Bursting, Jumping, DragSlipping, Snagged;
        public float SlipSpeed;
        public FightEnd End { get; private set; }

        // Player input
        public float Drag01 = .45f, Reel01, Side;
        public bool Relaxed;

        public System.Action Jumped, BurstStarted;

        private readonly LocationDef _loc;
        private readonly System.Random _rng;
        private readonly float _tipHeight, _hookedAt;
        private float _phase, _overload, _accum, _jumpClock, _jumpVy, _depthAtJump;
        private Vector3 _dir = Vector3.forward;

        public float StrengthN => Mathf.Min(Rig.Line.strengthKg, Rig.Swivel.ratedKg) * FishingRig.G * (1f - .75f * Mathf.Clamp01(LineWear)) * (OurWorldIapManager.HasSimFishingSonar ? 1.60f : 1f);
        public float HoldN => Rig.HookHoldN * Mathf.Lerp(.35f, 1f, HookQuality);
        public float DragN => Mathf.Lerp(.04f, 1f, Drag01) * Rig.MaxDragN;
        public float Tension01 => Tension / Mathf.Max(1f, Mathf.Min(StrengthN, Rig.RodRatedN * 1.3f));
        public float Distance => new Vector2(Fish.Pos.x, Fish.Pos.z).magnitude;
        public float BurstForceN { get; }

        public FightModel(FishAgent fish, FishingRig rig, LocationDef loc, float hookQuality, float tipHeight, int seed)
        {
            FishingTuning t = FishingCatalog.Tuning;
            Fish = fish; Rig = rig; _loc = loc; HookQuality = Mathf.Clamp01(hookQuality); _tipHeight = tipHeight;
            _rng = new System.Random(seed);
            LineWear = rig.LineWear;
            LineOut = TipVector().magnitude + .15f;
            _hookedAt = fish.Pos.z;
            BurstForceN = t.powerBase * Mathf.Pow(fish.Kg, t.powerExponent) * fish.Species.power;
            StartBurst();
        }

        private float Rand => (float)_rng.NextDouble();
        private float Between(float[] r) => Mathf.Lerp(r[0], r[1], Rand);
        private Vector3 TipVector() => new Vector3(Fish.Pos.x, Fish.Pos.y + _tipHeight, Fish.Pos.z);

        public float MaxDragFor(FishingTuning t) => Mathf.Min(StrengthN, HoldN, Rig.RodRatedN) * t.relaxedDrag;

        public void Tick(float dt)
        {
            if (End != FightEnd.None) return;
            Elapsed += dt;
            FishingTuning t = FishingCatalog.Tuning;
            if (Relaxed) Drag01 = Mathf.Clamp01(Mathf.InverseLerp(.04f, 1f, MaxDragFor(t) / Rig.MaxDragN));
            _phase -= dt;
            if (_phase <= 0f) { if (Bursting) StartGlide(); else StartBurst(); }
            TickJump(dt);
            _accum += dt;
            int guard = 0;
            while (_accum >= Step && End == FightEnd.None && guard++ < 40) { _accum -= Step; Substep(Step, t); }
            if (guard >= 40) _accum = 0f;
            if (End == FightEnd.None) CheckSlackAndHook(dt, t);
        }

        private void StartBurst()
        {
            FishingTuning t = FishingCatalog.Tuning;
            Bursting = Stamina > .08f;
            _phase = Between(t.burstSeconds) * Mathf.Lerp(.4f, 1.2f, Stamina);
            float dive = Fish.Species.dive;
            // Runs go away from the angler, bent sideways; structure fish bore straight down.
            _dir = new Vector3((Rand - .5f) * 2.2f, dive * (.4f + Rand) - (Rand < Fish.Species.jump * .5f ? .7f : 0f), Mathf.Lerp(.25f, 1.2f, Stamina) + Rand * .4f).normalized;
            if (Bursting) BurstStarted?.Invoke();
            float jumpChance = Fish.Species.jump * Stamina;
            _jumpClock = Rand < jumpChance ? _phase * Mathf.Lerp(.3f, .9f, Rand) : -1f;
        }

        private void StartGlide()
        {
            FishingTuning t = FishingCatalog.Tuning;
            Bursting = false;
            _phase = Between(t.burstEverySeconds) * Mathf.Lerp(1.8f, .7f, Stamina);
            _dir = new Vector3((Rand - .5f) * 1.6f, Fish.Species.dive * .3f, .5f * Stamina + .1f).normalized;
        }

        private void TickJump(float dt)
        {
            if (Jumping)
            {
                _jumpVy -= FishingCatalog.Tuning.gravity * dt;
                Fish.Pos.y -= _jumpVy * dt;
                if (Fish.Pos.y >= .05f) { Fish.Pos.y = .1f; Jumping = false; }
                return;
            }
            if (_jumpClock <= 0f) return;
            _jumpClock -= dt;
            if (_jumpClock > 0f) { if (_jumpClock < .6f) _dir = Vector3.Lerp(_dir, new Vector3(_dir.x, -1.2f, _dir.z), dt * 4f); return; }
            if (Fish.Pos.y > 1.4f) return;
            Jumping = true;
            _jumpVy = Mathf.Lerp(2.6f, 4.2f, Rand) * Mathf.Lerp(.7f, 1f, Stamina);
            Fish.Pos.y = 0f;
            Jumped?.Invoke();
            FishingTuning t = FishingCatalog.Tuning;
            // Shaking its head in the air against a tight line is how a fish throws the hook.
            float tight = Mathf.Clamp01(Tension / Mathf.Max(1f, DragN));
            if (Rand < t.jumpThrow * Mathf.Lerp(.25f, 1.4f, tight) * (1.4f - HookQuality) * (Relaxed ? .3f : 1f)) End = FightEnd.HookPulled;
        }

        private void Substep(float dt, FishingTuning t)
        {
            float mass = Mathf.Max(t.minFishMass, Fish.Kg * 1.25f);
            Vector3 d = TipVector();
            float dist = Mathf.Max(.05f, d.magnitude);
            Vector3 toTip = -d / dist;

            // Rod and line in series.
            float kLine = Rig.Line.strengthKg * FishingRig.G / (Mathf.Max(.01f, Rig.Line.stretch) * Mathf.Max(2f, LineOut));
            float kRod = Rig.RodRatedN / Mathf.Max(.2f, Rig.Rod.flex * Rig.Rod.lengthM * .8f);
            float k = 1f / (1f / kLine + 1f / kRod);

            float effort = Bursting ? 1f : t.sustain;
            float power = Mathf.Lerp(.12f, 1f, Stamina) * effort;
            // Side pressure against the run turns the head and tires the fish faster.
            float counter = Mathf.Clamp(-Side * Mathf.Sign(_dir.x), -1f, 1f) * Mathf.Abs(Side);
            Vector3 heading = (_dir + new Vector3(Side * .55f * Mathf.Clamp01(Tension / Mathf.Max(1f, BurstForceN)), 0f, 0f)).normalized;
            Vector3 thrust = heading * (BurstForceN * power);

            float outward = Vector3.Dot(Fish.Vel, -toTip);
            float ext = dist - LineOut;
            float pull = ext > 0f ? ext * k + Mathf.Max(0f, outward) * k * .02f : 0f;

            // Reel: winding shortens the line but stalls as load approaches the drag setting.
            float drag = DragN;
            float proReel = OurWorldIapManager.HasSimFishingSonar ? 1.50f : 1f;
            float wind = Rig.Reel.retrieve * t.reelPower * proReel * Reel01 * Mathf.Clamp01(1.05f - pull / Mathf.Max(1f, drag));
            LineOut = Mathf.Max(.8f, LineOut - wind * dt);

            // Drag: a rough reel sticks before it slips.
            float breakaway = drag * (DragSlipping ? 1f : 1f + (1f - Rig.Reel.smooth) * .3f);
            float before = LineOut;
            if (pull > breakaway)
            {
                float give = (pull - drag * t.dragCreep) / k;
                LineOut += give * Mathf.Min(1f, dt * 60f);
                DragSlipping = true;
                pull = Mathf.Lerp(pull, drag, .5f);
            }
            else if (pull < drag * .97f) DragSlipping = false;
            SlipSpeed = Mathf.Lerp(SlipSpeed, Mathf.Max(0f, LineOut - before) / dt, .08f);
            Tension = Mathf.Lerp(Tension, pull, .35f);
            RodLoad = Mathf.Clamp01(Tension / Rig.RodRatedN);

            if (!Jumping)
            {
                float vmax = Fish.Species.speed * Mathf.Lerp(.35f, 1f, Stamina);
                float c = BurstForceN / Mathf.Max(.2f, vmax * vmax);
                Vector3 v = Fish.Vel + (thrust + toTip * pull) / mass * dt;
                v /= 1f + c * v.magnitude / mass * dt;
                Fish.Vel = v;
                Fish.Pos += v * dt;
                float bed = _loc.DepthAt(Fish.Pos.z);
                if (Fish.Pos.y > bed - .05f) { Fish.Pos.y = bed - .05f; Fish.Vel.y = Mathf.Min(0f, Fish.Vel.y); }
                if (Fish.Pos.y < .06f) { Fish.Pos.y = .06f; Fish.Vel.y = Mathf.Max(0f, Fish.Vel.y); }
                Fish.Pos.z = Mathf.Max(.6f, Fish.Pos.z);
            }
            float flat = Fish.Vel.x * Fish.Vel.x + Fish.Vel.z * Fish.Vel.z;
            // A beaten fish is led by the head; a fighting one points where it swims.
            Vector3 face = Vector3.Lerp(toTip, heading, Mathf.Clamp01(Stamina * 1.6f));
            if (flat > .0001f || Stamina < .3f) Fish.Yaw = Mathf.LerpAngle(Fish.Yaw * Mathf.Rad2Deg, Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg, 5f * dt) * Mathf.Deg2Rad;

            // Stamina: own effort plus the work done against the line.
            float size = Fish.Species.stamina * Mathf.Pow(Mathf.Max(.2f, Fish.Kg), t.sizeStamina);
            float loadRatio = Mathf.Min(2.5f, Tension / Mathf.Max(.4f, BurstForceN * t.sustain));
            float drain = t.staminaDrain * (t.exertDrain * effort + t.tensionDrain * loadRatio * (1f + t.sideDrain * Mathf.Max(0f, counter))) / size;
            float regen = Tension < BurstForceN * .08f ? t.staminaRegen / size : 0f;
            Stamina = Mathf.Clamp01(Stamina - (drain - regen) * dt);

            if (!OurWorldIapManager.HasSimFishingSonar) Wear(dt, t, before);
            Check(dt, t);
        }

        private void Wear(float dt, FishingTuning t, float before)
        {
            float resist = 1f / Mathf.Max(.2f, Rig.Line.abrasion);
            float slipped = Mathf.Max(0f, LineOut - before);
            float add = Tension / Mathf.Max(1f, Rig.Line.strengthKg * FishingRig.G) * slipped * t.wearPerSlipMetre * (1f - Rig.Reel.smooth * .5f);
            // Teeth of ambush predators.
            if (Fish.Species.aggression >= 1f) add += t.toothWear * resist * Mathf.Clamp01(Tension / Mathf.Max(1f, BurstForceN)) * dt;
            // Rocks, weed and pilings when a diving fish is allowed to run along the bottom.
            Snagged = Bursting && Fish.Pos.y > _loc.DepthAt(Fish.Pos.z) - .5f && Fish.Pos.z > _hookedAt + 2f && Fish.Species.dive > .2f;
            if (Snagged) add += t.snagWear * _loc.snag * 10f * Fish.Species.dive * resist * dt * (Relaxed ? .5f : 1f);
            LineWear = Mathf.Min(1f, LineWear + add);
        }

        private void Check(float dt, FishingTuning t)
        {
            float shock = Jumping ? 1.15f : 1f;
            if (Tension * shock > StrengthN) { End = FightEnd.LineBroke; return; }
            _overload = Tension > Rig.RodRatedN * 1.3f ? _overload + dt : Mathf.Max(0f, _overload - dt);
            if (_overload > t.overloadBreakSeconds) { End = FightEnd.RodOverloaded; return; }
            if (Tension > HoldN && Rand < 3f * dt * (Tension / HoldN)) { End = FightEnd.HookPulled; return; }
            if (LineOut > Rig.Reel.capacityM) End = FightEnd.Spooled;
        }

        private void CheckSlackAndHook(float dt, FishingTuning t)
        {
            // The hook wears its hole wider the harder and longer it is pulled.
            float strain = Mathf.Clamp01(Tension / HoldN);
            HookQuality = Mathf.Max(.02f, HookQuality - t.hookGrowPerSecond * strain * strain * dt * (Relaxed ? .4f : 1f));
            if (Relaxed || Jumping || Tension > .06f * BurstForceN || LineOut - TipVector().magnitude < .35f) return;
            if (Rand < t.slackThrowPerSecond * (1.15f - HookQuality) * dt) End = FightEnd.HookPulled;
        }

        public bool InNetRange(FishingTuning t) => Distance <= t.netRange + Rig.Net.reachM && Fish.Pos.y < 1.6f && !Jumping;
        public bool Beaten(FishingTuning t) => Stamina <= t.netStamina;

        /// <summary>One attempt with the net (or bare hands). A missed fish surges away again.</summary>
        public bool TryNet(FishingTuning t)
        {
            float room = Mathf.Clamp01(1.35f - Fish.Kg / Mathf.Max(.1f, Rig.Net.ratedKg));
            float calm = Mathf.Clamp01(1.25f - Stamina / Mathf.Max(.05f, t.netStamina));
            float chance = Mathf.Clamp01(Mathf.Max(.07f, room) * Mathf.Lerp(.35f, 1.1f, calm) + (Relaxed ? .25f : 0f));
            if (Rand < chance) { End = FightEnd.Netted; return true; }
            Stamina = Mathf.Min(1f, Stamina + .12f);
            StartBurst();
            Bursting = true;
            _phase = t.netRetryBurst;
            _dir = new Vector3((Rand - .5f) * 1.5f, .3f, 1f).normalized;
            HookQuality = Mathf.Max(.02f, HookQuality - .04f);
            return false;
        }

        public void Abort(FightEnd end) { if (End == FightEnd.None) End = end; }
    }

    /// <summary>Verlet fishing line for rendering: sags in the air, drags through water, straightens under load.</summary>
    public sealed class LineRope
    {
        public readonly Vector3[] Nodes;
        private readonly Vector3[] _prev;
        private bool _ready;

        public LineRope(int count) { Nodes = new Vector3[count]; _prev = new Vector3[count]; }
        public void Reset() => _ready = false;

        public void Simulate(Vector3 a, Vector3 b, float slack, float tension01, float waterY, Vector3 wind, float dt)
        {
            int n = Nodes.Length;
            if (!_ready || (Nodes[0] - a).sqrMagnitude > 25f)
            {
                for (int i = 0; i < n; i++) _prev[i] = Nodes[i] = Vector3.Lerp(a, b, i / (n - 1f));
                _ready = true;
            }
            dt = Mathf.Min(dt, 1f / 30f);
            float rest = (Vector3.Distance(a, b) + slack) / (n - 1);
            float gravity = Mathf.Lerp(4.5f, .6f, tension01);
            for (int i = 1; i < n - 1; i++)
            {
                bool wet = Nodes[i].y < waterY + .01f;
                Vector3 v = (Nodes[i] - _prev[i]) * (wet ? .8f : .965f);
                _prev[i] = Nodes[i];
                Vector3 f = wet ? Vector3.down * .25f : Vector3.down * gravity + wind * (1.6f * (1f - tension01));
                Nodes[i] += v + f * (dt * dt);
            }
            // Nylon has some stiffness: without it a landing cast folds the slack into sharp kinks.
            for (int i = 1; i < n - 1; i++) Nodes[i] = Vector3.Lerp(Nodes[i], (Nodes[i - 1] + Nodes[i + 1]) * .5f, .3f);
            for (int it = 0; it < 14; it++)
            {
                Nodes[0] = a; Nodes[n - 1] = b;
                for (int i = 0; i < n - 1; i++)
                {
                    Vector3 d = Nodes[i + 1] - Nodes[i];
                    float len = d.magnitude;
                    if (len <= rest || len < 1e-5f) continue;
                    d *= (len - rest) / len;
                    if (i == 0) Nodes[1] -= d;
                    else if (i == n - 2) Nodes[i] += d;
                    else { Nodes[i] += d * .5f; Nodes[i + 1] -= d * .5f; }
                }
            }
        }
    }
}
