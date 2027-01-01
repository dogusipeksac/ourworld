using OurWorld.Player;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// A tool a citizen works with. It grows into the hands that already took their place and leaves them before they drop, so nothing
    /// waits in the air; cut short, it goes away by itself (a phone travels back to the pocket) while the owner does something else.
    /// </summary>
    [DisallowMultipleComponent]
    internal sealed class HandTool : MonoBehaviour
    {
        private const float GoneIn = 0.12f;
        private Transform[] _parts;
        private Vector3[] _at, _size;
        private Vector3 _pivot;
        private float _amount, _fade, _stow, _elapsed;
        private bool _seated, _photo;
        private ProceduralHumanoid _hum;
        private Transform _body;
        private Vector3 _subject;
        private int _stamp, _stowed;

        /// <summary>Call after the parts are built.</summary>
        public static HandTool On(Transform prop)
        {
            if (prop.TryGetComponent(out HandTool tool)) return tool;
            tool = prop.gameObject.AddComponent<HandTool>();
            MeshRenderer[] parts = prop.GetComponentsInChildren<MeshRenderer>(true);
            tool._parts = new Transform[parts.Length];
            tool._at = new Vector3[parts.Length];
            tool._size = new Vector3[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                tool._parts[i] = parts[i].transform;
                tool._at[i] = tool._parts[i].localPosition;
                tool._size[i] = tool._parts[i].localScale;
            }
            tool._amount = 1f;
            tool.Show(0f, Vector3.zero);
            return tool;
        }

        /// <summary>0 = not there, 1 = whole; it grows round <paramref name="pivot"/> (own space), which is where the hands are.</summary>
        public void Show(float amount, Vector3 pivot)
        {
            EndStow();
            _fade = 0f;
            Draw(amount, pivot);
        }

        /// <summary>The owner leads it again: forget any put-away still running.</summary>
        public void Hold() { EndStow(); _fade = 0f; }

        /// <summary>As <see cref="Show"/>, without ending a put-away.</summary>
        internal void Draw(float amount, Vector3 pivot)
        {
            amount = amount < 0.03f ? 0f : amount > 0.99f ? 1f : amount;
            _pivot = pivot;
            bool on = amount > 0f;
            if (gameObject.activeSelf != on) gameObject.SetActive(on);
            if (amount == _amount) return;
            _amount = amount;
            for (int i = 0; i < _parts.Length; i++)
            {
                if (_parts[i] == null) continue;
                _parts[i].localPosition = pivot + (_at[i] - pivot) * amount;
                _parts[i].localScale = _size[i] * Mathf.Max(amount, 0.001f);
            }
        }

        public void Hide() => Show(0f, _pivot);

        /// <summary>The work was cut short.</summary>
        public void LetGo()
        {
            EndStow();
            if (!gameObject.activeInHierarchy) { Hide(); return; }
            if (_fade <= 0f) _fade = GoneIn * _amount;
        }

        /// <summary>Puts a phone back where it came from, from whatever point it had reached.</summary>
        public void StowPhone(ProceduralHumanoid hum, Transform body, float elapsed, float remaining, bool seated, bool photo, Vector3 subject)
        {
            if (!gameObject.activeInHierarchy || hum == null || !hum.isActiveAndEnabled)
            {
                Hide();
                if (hum != null) hum.ReleaseHands();
                return;
            }
            _hum = hum; _body = body; _elapsed = elapsed; _seated = seated; _photo = photo; _subject = subject;
            _stow = Mathf.Clamp(remaining, 0.02f, photo ? NpcDailyMind.PhotoDown : NpcDailyMind.PhoneDown);
            _stamp = hum.DualStamp; _stowed = 0;
            hum.PuttingAway = true;
        }

        private void EndStow()
        {
            _stow = 0f;
            if (_hum == null) return;
            _hum.PuttingAway = false;
            _hum = null;
        }

        private void Update()
        {
            if (_stow > 0f)
            {
                if (_hum == null || !_hum.isActiveAndEnabled || _hum.DualStamp != _stamp) { LetGo(); return; }   // the arms have another job now
                // A start or a stumble threw the arm elsewhere: nothing travels to the pocket without a hand round it.
                HandGripLayer grip = _hum.Grip;
                if (_stowed++ > 1 && grip != null && grip.Ready && (grip.Palm(false) - transform.position).sqrMagnitude > .0081f)
                {
                    _hum.PuttingAway = false;
                    _hum.ReleaseHands(0.16f);
                    LetGo();
                    return;
                }
                _stow -= Time.deltaTime * (_photo ? 1.7f : 1.4f);
                ProceduralHumanoid hum = _hum;
                if (_stow <= 0f) { Hide(); hum.ReleaseHands(0.1f); return; }
                NpcDailyMind.PosePhone(hum, _body, this, _elapsed, _stow, _seated, _photo, _subject, false);
                _stamp = hum.DualStamp;
                if (!gameObject.activeSelf) hum.ReleaseHands(0.1f);                // back in the pocket
            }
            else if (_fade > 0f)
            {
                _fade -= Time.deltaTime;
                Draw(Mathf.Clamp01(_fade / GoneIn), _pivot);
            }
        }

        private void OnDisable()
        {
            // Switched off together with the body: it must not be there when the body comes back.
            if (_stow > 0f) EndStow();
            _fade = 0f;
        }
    }

    /// <summary>The strip one person sweeps without walking, and the two-handed broom over it. One broom for everybody who sweeps.</summary>
    internal sealed class SweepLane
    {
        private const int Points = 17;
        private const float From = -0.42f, Step = 0.06f, HalfBrush = 0.155f, Shaft = 1.38f;
        public static readonly Vector3 High = Vector3.up * 1.24f, Low = Vector3.up * 0.90f;
        private static readonly RaycastHit[] Hits = new RaycastHit[8];
        private readonly float[] _ground = new float[Points];
        private Vector3 _mid;
        private float _centre, _reach, _scale;

        public static Transform Broom(Transform body, string name)
        {
            Transform broom = new GameObject(name).transform;
            broom.SetParent(body, false);
            ShopPropFactory.WorkPart(broom, "Handle", Vector3.up * (Shaft * 0.5f), new Vector3(0.029f, Shaft, 0.029f), new Color(0.56f, 0.32f, 0.15f));
            ShopPropFactory.WorkPart(broom, "Brush", Vector3.zero, new Vector3(HalfBrush * 2f, 0.095f, 0.075f), new Color(0.82f, 0.60f, 0.24f));
            return broom;
        }

        /// <summary>Measures the ground once. Nobody sweeps through a kerb: the stroke ends where the ground steps. False when no stroke is left.</summary>
        public bool Measure(Transform body, Vector3 facing, float scale)
        {
            facing.y = 0f;
            facing = facing.sqrMagnitude > 0.0001f ? facing.normalized : body.forward;
            Vector3 right = Vector3.Cross(Vector3.up, facing);
            _scale = scale;
            _mid = body.position + facing * (0.58f * scale);
            for (int i = 0; i < Points; i++) _ground[i] = GroundUnder(body, _mid + right * ((From + Step * i) * scale));
            int start = 7, lo = start, hi = start;
            float step = 0.035f * scale;
            while (lo > 0 && Mathf.Abs(_ground[lo - 1] - _ground[lo]) < step) lo--;
            while (hi < Points - 1 && Mathf.Abs(_ground[hi + 1] - _ground[hi]) < step) hi++;
            float half = HalfBrush + 0.01f;
            float left = Mathf.Max(-0.21f, From + Step * lo + half), end = Mathf.Min(0.37f, From + Step * hi - half);
            _centre = (left + end) * 0.5f;
            _reach = (end - left) * 0.5f;
            return _reach > 0.07f;
        }

        public static float GroundUnder(Transform body, Vector3 p)
        {
            float best = float.MaxValue, y = body.position.y;
            int n = Physics.RaycastNonAlloc(p + Vector3.up * 0.45f, Vector3.down, Hits, 0.9f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (Hits[i].distance >= best || Hits[i].normal.y < 0.6f || Hits[i].transform.IsChildOf(body)) continue;
                best = Hits[i].distance;
                y = Hits[i].point.y;
            }
            return y;
        }

        private float Ground(float side)
        {
            float f = Mathf.Clamp((side - From) / Step, 0f, Points - 1.001f);
            int i = (int)f;
            return Mathf.Lerp(_ground[i], _ground[i + 1], f - i);
        }

        // Slow loaded stroke along the ground, quicker return with the bristles lifted.
        public static void Sample(float seconds, out float wave, out float lift)
        {
            float cycle = Mathf.Repeat(seconds / 1.84f, 1f);
            bool returning = cycle > .61f;
            float t = returning ? (cycle - .61f) / .39f : cycle / .61f;
            wave = returning ? Mathf.SmoothStep(1f, -1f, t) : Mathf.SmoothStep(-1f, 1f, t);
            float arc = 4f * t * (1f - t);
            lift = returning ? .034f * arc * arc : 0f;
        }

        /// <summary>Pivots about the brush; the shaft stays rigid and the bristles follow the ground.</summary>
        private void SweepAt(Transform body, float clock, out Vector3 at, out Quaternion turn, out Quaternion bristles)
        {
            Vector3 fwd = body.forward, right = body.right;
            Sample(clock, out float wave, out float lift);
            float side = _centre + wave * _reach;
            float l = Ground(side - HalfBrush), r = Ground(side + HalfBrush);
            at = _mid + right * (side * _scale);
            // The bristles rest on the highest spot under them.
            at.y = Mathf.Max((l + r) * 0.5f, Ground(side)) + (.0475f + lift) * Size(_scale);
            Vector3 slope = (right * (HalfBrush * 2f * _scale) + Vector3.up * (r - l)).normalized;
            Vector3 shaft = (Vector3.up - fwd * 0.26f - right * (wave * (_reach / 0.29f) * 0.20f + 0.04f + (_centre - 0.08f) * 0.5f)).normalized;
            turn = Quaternion.LookRotation(Vector3.ProjectOnPlane(fwd, shaft), shaft);
            bristles = Quaternion.LookRotation(Vector3.Cross(slope, Vector3.up), Vector3.Cross(fwd, slope));
        }

        // Broom length follows the body; the upper fist stays at breastbone height, clear of the chin.
        private static float Size(float scale) => Mathf.Clamp(scale, .7f, 1.08f) * .95f;

        private static void Fit(Transform broom, float scale) =>
            broom.localScale = Vector3.one * (Size(scale) / Mathf.Max(0.01f, broom.parent != null ? broom.parent.lossyScale.y : 1f));

        /// <summary>One job on the spot: the broom comes into the hands over the work and leaves them there.</summary>
        public void Pose(ProceduralHumanoid hum, Transform body, HandTool tool, float clock, float ready, float shown)
        {
            Transform broom = tool.transform;
            SweepAt(body, clock, out Vector3 at, out Quaternion turn, out Quaternion bristles);
            Fit(broom, _scale);
            broom.SetPositionAndRotation(at, turn);
            tool.Show(shown, Vector3.up * 1.07f);
            broom.GetChild(1).rotation = bristles;
            hum.SetDualHandAction(true, broom.TransformPoint(High), broom.TransformPoint(Low), ready, ready, 13f, 16f, 0.035f);
            hum.Grip?.Hold(true, HandHold.Rod(broom, High, Vector3.up, 0.0145f));
            hum.Grip?.Hold(false, HandHold.Rod(broom, Low, Vector3.up, 0.0145f, 0.14f));
            hum.SetLookAtPoint(true, at);
        }

        private float _mix, _out, _clock;

        /// <summary>Empties the hands of somebody who owns a broom all day.</summary>
        public void Drop(ProceduralHumanoid hum, HandTool tool)
        {
            if (_out <= 0f) return;
            _out = _mix = 0f;
            tool.LetGo();
            if (hum != null) hum.ReleaseHands();
        }

        /// <summary>A sweeper on the round: broom upright in the right hand while walking, both hands on it over the work. Call every frame.</summary>
        public void Round(ProceduralHumanoid hum, Transform body, HandTool tool, bool sweep, float dt)
        {
            float s = Mathf.Max(.3f, hum.transform.lossyScale.y);
            if (sweep && _mix <= 0f) { _clock = 0f; sweep = Measure(body, body.forward, s); }
            _mix = Mathf.MoveTowards(_mix, sweep ? 1f : 0f, dt / .5f);
            _out = Mathf.Min(1f, _out + dt / .5f);
            if (_mix >= 1f) _clock += dt;
            float mix = Mathf.SmoothStep(0f, 1f, _mix), ready = Mathf.SmoothStep(0f, 1f, _out / .7f), hold = Mathf.Lerp(.80f, .90f, mix);

            Transform broom = tool.transform;
            Fit(broom, s);
            Vector3 shaft = body.rotation * new Vector3(.05f, 1f, -.16f).normalized;
            Vector3 at = body.position + body.rotation * (new Vector3(.27f, .90f, .17f) * s) - shaft * (.80f * Size(s));
            Quaternion turn = Quaternion.LookRotation(Vector3.ProjectOnPlane(body.forward, shaft), shaft), bristles = turn;
            if (mix > 0f)
            {
                SweepAt(body, _clock, out Vector3 workAt, out Quaternion workTurn, out Quaternion flat);
                at = Vector3.Lerp(at, workAt, mix);
                turn = Quaternion.Slerp(turn, workTurn, mix);
                bristles = Quaternion.Slerp(turn, flat, mix);
            }
            broom.SetPositionAndRotation(at, turn);
            Vector3 right = Vector3.up * hold;
            tool.Show((_out - .7f) / .3f, right);
            broom.GetChild(1).rotation = bristles;
            hum.SetDualHandAction(true, broom.TransformPoint(High), broom.TransformPoint(right), mix, ready, 13f * mix, 16f * mix, 0f);
            HandHold grip = HandHold.Rod(broom, right, Vector3.up, 0.0145f, 0.14f * mix, mix < .5f ? 1 : 0);
            hum.Grip?.Hold(false, mix < .5f ? grip.Carried() : grip);
            if (mix > .01f) hum.Grip?.Hold(true, HandHold.Rod(broom, High, Vector3.up, 0.0145f));
            if (mix > .5f) hum.SetLookAtPoint(true, at);
        }
    }

    /// <summary>Things a citizen carries on the round, held where hands hold them.</summary>
    internal static class CarriedGoods
    {
        /// <summary>A crate against the belly, one hand on either side. <paramref name="width"/> is the crate's own.</summary>
        public static void Crate(ProceduralHumanoid hum, Transform body, HandTool tool, float width, float ready)
        {
            float s = Mathf.Max(.3f, hum.transform.lossyScale.y);
            Transform box = tool.transform;
            box.SetPositionAndRotation(body.position + body.rotation * (new Vector3(0f, 1.02f, .36f) * s), body.rotation * Quaternion.Euler(-5f, 0f, 0f));
            tool.Show((ready - .7f) / .3f, Vector3.zero);
            Vector3 l = new Vector3(-width * .5f, -.05f, .0f), r = new Vector3(width * .5f, -.05f, .0f);
            float w = Mathf.SmoothStep(0f, 1f, ready / .7f);
            hum.SetDualHandAction(true, box.TransformPoint(l), box.TransformPoint(r), w, w, -4f * w);
            hum.Grip?.Hold(true, HandHold.Face(box, l, Vector3.left));
            hum.Grip?.Hold(false, HandHold.Face(box, r, Vector3.right));
        }

        /// <summary>A torch in the right hand, lighting the way a few steps ahead.</summary>
        public static void Torch(ProceduralHumanoid hum, Transform body, HandTool tool, float ready)
        {
            float s = Mathf.Max(.3f, hum.transform.lossyScale.y);
            Transform torch = tool.transform;
            torch.SetPositionAndRotation(body.position + body.rotation * (new Vector3(.24f, 1.02f, .30f) * s), body.rotation * Quaternion.Euler(12f, -4f, 0f));
            tool.Show((ready - .7f) / .3f, Vector3.zero);
            Vector3 grip = Vector3.back * .03f;
            hum.SetDualHandAction(true, Vector3.zero, torch.TransformPoint(grip), 0f, Mathf.SmoothStep(0f, 1f, ready / .7f));
            hum.Grip?.Hold(false, HandHold.Rod(torch, grip, Vector3.forward, .025f, .02f, 1).Carried());
        }
    }
}
