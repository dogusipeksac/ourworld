using System;
using System.Collections;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Vehicle;
using UnityEngine;

namespace OurWorld.Parking
{
    /// <summary>Plans a path around everything solid near the bay and drives the car along it with steering, throttle and brakes.</summary>
    public sealed class ParkingAssist : MonoBehaviour
    {
        public enum Phase { Idle, Planning, Driving, Waiting, Done, Failed }
        public Phase State { get; private set; } = Phase.Idle;
        public ParkingBay Bay { get; private set; }
        public string Reason { get; private set; } = "";
        /// <summary>What the last plan or drive ran into, for the playtests.</summary>
        public string Detail { get; private set; } = "";
        public int PathLength { get; private set; }
        public bool Active => State == Phase.Planning || State == Phase.Driving || State == Phase.Waiting;
        public event Action<bool> OnEnded;

        private const float Cell = .15f, HalfArea = 19.5f; private const int Side = 260;
        private SedanVehicleController _car; private ParkingSensors _sense; private PathFollower _follow; private readonly bool[] _solid = new bool[Side * Side]; private readonly bool[] _kerb = new bool[Side * Side];
        private Vector3 _origin; private float _blocked, _stuck; private Vector3 _lastAt; private readonly Collider[] _near = new Collider[8];
        private static bool En => LocalizationService.IsEnglish;

        public static ParkingAssist On(SedanVehicleController car) { ParkingAssist a = car.GetComponent<ParkingAssist>(); if (a == null) { a = car.gameObject.AddComponent<ParkingAssist>(); a._car = car; } a._sense = ParkingSensors.On(car); return a; }

        public void Begin(ParkingBay bay, ParkMode mode)
        {
            Stop(null); Bay = bay; State = Phase.Planning; Reason = Detail = ""; _mode = mode; Replans = 0; MaxCross = 0f; Trace = "";
            StartCoroutine(Plan(mode));
        }

        public void Stop(string reason)
        {
            StopAllCoroutines(); _car.ClearExternalControl(); _follow = null;
            if (Active) { State = Phase.Failed; Reason = reason ?? ""; OnEnded?.Invoke(false); }
        }

        /// <summary>Something new stands in the way: look around again and find another way in, three times at most.</summary>
        private bool Replan(string why)
        {
            if (Replans >= 3) return false; Replans++; Detail += why + "; "; _follow = null; State = Phase.Planning; StartCoroutine(Plan(_mode)); return true;
        }

        private ParkMode _mode; public int Replans { get; private set; } public float MaxCross { get; private set; } public float Margin { get; private set; } public string Trace = ""; private float _trace;

        private void Fail(string tr, string en) => Stop(En ? en : tr);

        private IEnumerator Plan(ParkMode mode)
        {
            _car.SetExternalControl(0f, 0f, 1f, true);
            _origin = (_car.transform.position + Bay.Centre) * .5f;
            float y = Bay.Slope > 0f ? Bay.Centre.y + .7f : Bay.Centre.y + .72f;
            if (Vector3.Distance(_car.transform.position, Bay.Centre) > 24f) { yield return null; Fail("Yere biraz daha yaklaş", "Get a little closer to the space"); yield break; }
            // Obstacle grid: what a body between bumper and roof height would touch, plus low kerbs.
            var half = new Vector3(Cell * .5f, .42f, Cell * .5f);
            float kerbY = Bay.Centre.y + .08f;
            var kerbs = new List<BoxCollider>();
            if (Bay.Slope <= 0f)
            {
                foreach (Collider c in Physics.OverlapBox(new Vector3(_origin.x, kerbY, _origin.z), new Vector3(HalfArea, .25f, HalfArea), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                    if (c is BoxCollider bc && bc.name.StartsWith("Kerb")) kerbs.Add(bc);
            }
            int done = 0;
            for (int iz = 0; iz < Side; iz++)
                for (int ix = 0; ix < Side; ix++)
                {
                    var p = new Vector3(_origin.x - HalfArea + (ix + .5f) * Cell, y, _origin.z - HalfArea + (iz + .5f) * Cell);
                    int n = Physics.OverlapBoxNonAlloc(p, half, _near, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore); bool hit = false;
                    for (int i = 0; i < n && !hit; i++) hit = !_near[i].transform.IsChildOf(_car.transform) && !_near[i].name.StartsWith("Ramp") && ParkingHitSensor.Kind(_near[i]) != BumpKind.Pedestrian;
                    bool kerbHit = false;
                    if (!hit && kerbs.Count > 0)
                    {
                        var kp = new Vector3(p.x, kerbY, p.z);
                        for (int k = 0; k < kerbs.Count && !kerbHit; k++)
                        {
                            BoxCollider bc = kerbs[k];
                            if (bc == null) continue;
                            Vector3 lp = bc.transform.InverseTransformPoint(kp) - bc.center;
                            Vector3 hs = bc.size * .5f;
                            Vector3 lossy = bc.transform.lossyScale;
                            float padX = Cell * .5f / Mathf.Max(.01f, Mathf.Abs(lossy.x));
                            float padZ = Cell * .5f / Mathf.Max(.01f, Mathf.Abs(lossy.z));
                            kerbHit = Mathf.Abs(lp.x) <= hs.x + padX && Mathf.Abs(lp.z) <= hs.z + padZ;
                        }
                    }
                    int cellIdx = iz * Side + ix;
                    _solid[cellIdx] = hit;
                    _kerb[cellIdx] = kerbHit;
                    if (++done % 9000 == 0) yield return null;
                }
            float fromRear = _sense.CentreZ - _sense.RearAxleZ;
            PathPoint Pose(Vector3 bodyCentre, float yawDeg) { float h = yawDeg * Mathf.Deg2Rad; return new PathPoint { X = bodyCentre.x - Mathf.Sin(h) * fromRear, Z = bodyCentre.z - Mathf.Cos(h) * fromRear, H = h }; }
            PathPoint start = Pose(_car.transform.TransformPoint(new Vector3(0f, 0f, _sense.CentreZ)), _car.transform.eulerAngles.y);
            bool noseIn = Bay.Kind == BayKind.Parallel || mode == ParkMode.Forward || (mode != ParkMode.Reverse && Bay.Kind == BayKind.Angled);
            // Tyres of a parallel car belong close to the kerb, not in the middle of the space.
            Vector3 target = Bay.Centre + (Bay.Kind == BayKind.Parallel ? Bay.Rotation * Vector3.right * (Bay.Width * .5f - _sense.Half.x - .2f) : Vector3.zero);
            if (kerbs.Count > 0)
            {
                if (TouchesKerb(start.X, start.Z, start.H, .18f, fromRear)) ExemptKerbAround(start, fromRear, .35f);
                PathPoint goalCheck = Pose(target, Bay.Yaw + (noseIn ? 0f : 180f));
                if (TouchesKerb(goalCheck.X, goalCheck.Z, goalCheck.H, .18f, fromRear)) ExemptKerbAround(goalCheck, fromRear, .25f);
            }
            float radius = Mathf.Max(3.9f, _car.Wheelbase / Mathf.Tan(Mathf.Min(33f, _car.MaxSteerAngle * .9f) * Mathf.Deg2Rad));
            List<PathPoint> path = null;
            // Pass 0: avoid kerbs completely (except exempted start/goal footprints).
            // Pass 1: if no kerb-free route exists, treat kerbs as high-cost cells so start/tight bays never lock out.
            // Pass 2: final fallback on the kerb-free obstacle grid alone.
            int passes = kerbs.Count > 0 ? 3 : 1;
            for (int pass = 0; pass < passes && path == null; pass++)
            {
                bool hardKerb = pass == 0 && kerbs.Count > 0;
                bool softKerb = pass == 1;
                foreach (bool nose in new[] { noseIn, !noseIn })
                {
                    if (nose != noseIn && (Bay.Kind == BayKind.Parallel || mode == ParkMode.Forward || mode == ParkMode.Reverse)) break;
                    foreach (float margin in new[] { .16f, .12f, .09f, .06f, .03f })
                    {
                        Func<float, float, float, float> pen = softKerb ? (x, z, h) => TouchesKerb(x, z, h, margin, fromRear) ? 1.5f : 0f : (Func<float, float, float, float>)null;
                        var plan = new ParkingPlanner(start, Pose(target, Bay.Yaw + (nose ? 0f : 180f)), radius, (x, z, h) => Fits(x, z, h, margin, fromRear, hardKerb), pen);
                        while (!plan.Work(2200)) { _car.SetExternalControl(0f, 0f, 1f, true); yield return null; }
                        path = plan.Path; Margin = margin; if (path != null) break;
                    }
                    if (path != null) break;
                }
            }
            if (path == null) { PathPoint g = Pose(target, Bay.Yaw + (noseIn ? 0f : 180f)); Detail += $"start free {Fits(start.X, start.Z, start.H, .02f, fromRear, false)}, bay free {Fits(g.X, g.Z, g.H, .02f, fromRear, false)}, near bay: {Names(new Vector3(Bay.Centre.x, y, Bay.Centre.z), Bay.Rotation)}, near car: {Names(new Vector3(_car.transform.position.x, y, _car.transform.position.z), _car.transform.rotation)}"; Fail("Buraya giden bir yol bulunamadı", "No way into this space from here"); yield break; }
            PathLength = path.Count; _follow = new PathFollower(path, _car.Wheelbase); State = Phase.Driving; _blocked = _stuck = 0f; _lastAt = _car.transform.position;
        }

        private string Names(Vector3 at, Quaternion q)
        {
            string s = ""; int n = Physics.OverlapBoxNonAlloc(at, new Vector3(_sense.Half.x, .42f, _sense.Half.z), _near, q, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (!_near[i].transform.IsChildOf(_car.transform)) s += _near[i].name + " "; return s;
        }

        private string Ahead(bool back) => Names(_car.transform.TransformPoint(new Vector3(0f, .7f, _sense.CentreZ + (back ? -.5f : .5f))), _car.transform.rotation);

        private bool Fits(float x, float z, float h, float margin, float fromRear, bool avoidKerbs = true)
        {
            float s = Mathf.Sin(h), c = Mathf.Cos(h), hw = _sense.Half.x + margin, hl = _sense.Half.z + margin; float cx = x + s * fromRear, cz = z + c * fromRear;
            bool Hit(float lx, float lz)
            {
                int ix = (int)((cx + lx * c + lz * s - _origin.x + HalfArea) / Cell), iz = (int)((cz - lx * s + lz * c - _origin.z + HalfArea) / Cell);
                if (ix < 0 || iz < 0 || ix >= Side || iz >= Side) return true;
                int idx = iz * Side + ix;
                return _solid[idx] || (avoidKerbs && _kerb[idx]);
            }
            for (float t = -hl; t <= hl; t += .24f) if (Hit(-hw, t) || Hit(hw, t) || Hit(0f, t)) return false;
            for (float t = -hw; t <= hw; t += .22f) if (Hit(t, -hl) || Hit(t, hl)) return false;
            return !Hit(hw, hl) && !Hit(-hw, hl);
        }

        private bool TouchesKerb(float x, float z, float h, float margin, float fromRear)
        {
            float s = Mathf.Sin(h), c = Mathf.Cos(h), hw = _sense.Half.x + margin, hl = _sense.Half.z + margin; float cx = x + s * fromRear, cz = z + c * fromRear;
            bool Hit(float lx, float lz)
            {
                int ix = (int)((cx + lx * c + lz * s - _origin.x + HalfArea) / Cell), iz = (int)((cz - lx * s + lz * c - _origin.z + HalfArea) / Cell);
                return ix >= 0 && iz >= 0 && ix < Side && iz < Side && _kerb[iz * Side + ix];
            }
            for (float t = -hl; t <= hl; t += .24f) if (Hit(-hw, t) || Hit(hw, t) || Hit(0f, t)) return true;
            for (float t = -hw; t <= hw; t += .22f) if (Hit(t, -hl) || Hit(t, hl)) return true;
            return Hit(hw, hl) || Hit(-hw, hl);
        }

        private void ExemptKerbAround(PathPoint pose, float fromRear, float pad)
        {
            float s = Mathf.Sin(pose.H), c = Mathf.Cos(pose.H);
            float hw = _sense.Half.x + pad, hl = _sense.Half.z + pad;
            float cx = pose.X + s * fromRear, cz = pose.Z + c * fromRear;
            for (float lz = -hl; lz <= hl; lz += Cell * .75f)
                for (float lx = -hw; lx <= hw; lx += Cell * .75f)
                {
                    int ix = (int)((cx + lx * c + lz * s - _origin.x + HalfArea) / Cell);
                    int iz = (int)((cz - lx * s + lz * c - _origin.z + HalfArea) / Cell);
                    if (ix >= 0 && iz >= 0 && ix < Side && iz < Side) _kerb[iz * Side + ix] = false;
                }
        }

        private void FixedUpdate()
        {
            if (_follow == null || (State != Phase.Driving && State != Phase.Waiting)) return;
            float dt = Time.fixedDeltaTime, v = _car.ForwardSpeedMs; Transform t = _car.transform;
            Vector3 axle = t.TransformPoint(new Vector3(0f, 0f, _sense.RearAxleZ));
            _follow.Tick(axle.x, axle.z, t.eulerAngles.y * Mathf.Deg2Rad, v, _car.SteerAngle, dt, out float steer, out float want);
            if (_follow.Finished) { _car.SetExternalControl(0f, 0f, 1f, true); _follow = null; State = Phase.Done; StartCoroutine(HoldThenRelease()); OnEnded?.Invoke(true); return; }
            if (_follow.CrossError > MaxCross) MaxCross = _follow.CrossError; if ((_trace -= dt) <= 0f && Trace.Length < 1500) { _trace = .8f; Trace += $"[{axle.x:0.0} {axle.z:0.0} y{axle.y:0.00} {t.eulerAngles.y:0} v{v:0.0} s{steer:0}/{_car.SteerAngle:0} e{_follow.CrossError:0.00}{(_follow.Reverse ? "R" : "")}] "; }
            if (_follow.CrossError > .9f) { if (Replan($"off the path near {Ahead(false)}{Ahead(true)}{Trace}")) return; Fail("Araç rotadan çıktı", "The car left the planned path"); return; }
            // People and moving cars: stop, wait, go on when it is clear.
            float gap = want < 0f ? _sense.Rear : _sense.Front; bool person = Person(want < 0f);
            if (want != 0f && (gap < .1f || person)) { want = 0f; _blocked += dt; State = Phase.Waiting; if (!person && _blocked > 6f && Replan("blocked by " + Ahead(_follow.Reverse))) return; if (_blocked > 25f) { Fail("Yol kapalı kaldı", "The way stayed blocked"); return; } }
            else if (State == Phase.Waiting) { _blocked = 0f; State = Phase.Driving; }
            if (want != 0f) { if ((t.position - _lastAt).sqrMagnitude > .04f) { _lastAt = t.position; _stuck = 0f; } else if ((_stuck += dt) > 1.6f && _follow.LastLeg && _follow.Left < .55f) { _follow.Finish(); } // resting against the wheel stop
                else if (_stuck > 3f && Replan("stuck at " + Ahead(want < 0f))) return; else if (_stuck > 9f) { Detail += $"want {want:0.00} v {v:0.00} steer {steer:0}/{_car.SteerAngle:0} left {_follow.Left:0.00} last {_follow.LastLeg} rev {_follow.Reverse} gap {gap:0.0} at {t.position:0.0} touching low {Names(t.position + Vector3.up * .3f, t.rotation)} {Names(t.position + Vector3.up * .72f, t.rotation)}"; Fail("Araç ilerleyemiyor", "The car cannot move on"); return; } }
            float throttle = 0f, brake = 0f, err = want - v;
            if (want == 0f) brake = 1f;
            else if (want > 0f) { if (err > 0f) throttle = Mathf.Clamp(.16f + err * .55f, 0f, .6f); else if (err < -.12f) brake = Mathf.Clamp01(-err * .8f); }
            else { if (err < 0f) throttle = Mathf.Clamp(-.16f + err * .55f, -.6f, 0f); else if (err > .12f) brake = Mathf.Clamp01(err * .8f); }
            _car.SetExternalControl(steer, throttle, brake);
        }

        /// <summary>Stays on the brake while the result is measured, also on a slope.</summary>
        private IEnumerator HoldThenRelease() { for (float t = 0f; t < 1.3f; t += Time.deltaTime) { _car.SetExternalControl(0f, 0f, 1f, true); yield return null; } _car.ClearExternalControl(); }

        private bool Person(bool back)
        {
            Transform t = _car.transform; int n = Physics.OverlapBoxNonAlloc(t.TransformPoint(new Vector3(0f, .9f, _sense.CentreZ + (back ? -1f : 1f) * (_sense.Half.z + 1f))), new Vector3(_sense.Half.x + .3f, .6f, 1f), _near, t.rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (ParkingHitSensor.Kind(_near[i]) == BumpKind.Pedestrian || _near[i].GetComponentInParent<OurWorld.Player.PlayerFootController>() != null) return true;
            return false;
        }

        private void OnDisable() => Stop(null);
    }
}
