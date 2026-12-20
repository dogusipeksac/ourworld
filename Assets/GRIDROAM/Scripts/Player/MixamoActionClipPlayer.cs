using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Experimental.Animations;
using UnityEngine.Playables;

namespace OurWorld.Player
{
    /// <summary>
    /// Plays one-shot mocap action clips (football kick, goalkeeper dive, slide tackle, dodge roll...) on a Mixamo
    /// Humanoid Animator through a small PlayableGraph whose output is layered over the Animator's own controller
    /// (stream source = previous inputs) and faded by weight, so locomotion resumes seamlessly after the clip.
    /// While a clip plays, <see cref="ProceduralHumanoid"/> stops forcing the procedural retarget for that action.
    /// Root motion is never applied: gameplay code keeps moving the character, the clip only poses the body.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MixamoActionClipPlayer : MonoBehaviour
    {
        private Animator _anim;
        private PlayableGraph _graph;
        private AnimationPlayableOutput _output;
        private AnimationClipPlayable _clipPlayable;
        private float _clipLength;
        private float _elapsed;
        private float _total;
        private float _fadeIn;
        private float _fadeOut;
        private float _startWeight;
        private bool _stopping;
        private float _stopStartElapsed;
        private float _stopStartWeight;
        private float _weight;
        private bool _playing;

        /// <summary>True while a clip is visible (including its fade-out).</summary>
        public bool IsPlaying => _playing;

        /// <summary>Current visible weight of the clip over the Animator's own controller (0 when idle).</summary>
        public float Weight => _playing ? _weight : 0f;

        public static MixamoActionClipPlayer Attach(GameObject host, Animator anim)
        {
            if (host == null || anim == null || !anim.isHuman) return null;
            MixamoActionClipPlayer p = host.GetComponent<MixamoActionClipPlayer>();
            if (p == null) p = host.AddComponent<MixamoActionClipPlayer>();
            p._anim = anim;
            return p;
        }

        /// <summary>True when a mocap clip exists for this key (no playback).</summary>
        public static bool HasClip(string key)
        {
            MixamoActionClipLibrary lib = MixamoActionClipLibrary.Instance;
            return lib != null && lib.Find(key) != null;
        }

        /// <summary>
        /// Starts the clip for <paramref name="key"/> fitted to the gameplay <paramref name="duration"/> (speed is
        /// clamped to the entry's range; a slower clip keeps playing past the duration, a faster one holds its last
        /// frame until the duration ends). Returns false when no clip exists, so the caller keeps its procedural pose.
        /// </summary>
        public bool TryPlay(string key, float duration, float sideSign = 1f)
        {
            if (!isActiveAndEnabled || _anim == null || !_anim.isHuman || !_anim.isActiveAndEnabled) return false;
            MixamoActionClipLibrary lib = MixamoActionClipLibrary.Instance;
            MixamoActionClipLibrary.Entry e = lib != null ? lib.Find(key) : null;
            if (e == null) return false;

            AnimationClip clip = sideSign < 0f && e.mirrored != null ? e.mirrored : e.clip;
            if (clip == null || clip.length < 0.05f) return false;

            duration = Mathf.Max(0.1f, duration);
            float minSpeed = Mathf.Max(0.1f, e.minSpeed);
            float maxSpeed = Mathf.Max(minSpeed, e.maxSpeed);
            float speed = Mathf.Clamp(clip.length / duration, minSpeed, maxSpeed);

            if (!_graph.IsValid())
            {
                _graph = PlayableGraph.Create(name + "_MixamoActionClip");
                _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
                _output = AnimationPlayableOutput.Create(_graph, "Action", _anim);
                _output.SetAnimationStreamSource(AnimationStreamSource.PreviousInputs);
                _output.SetSortingOrder(100);
                _weight = 0f;
            }
            if (_clipPlayable.IsValid()) _clipPlayable.Destroy();

            _clipPlayable = AnimationClipPlayable.Create(_graph, clip);
            _clipPlayable.SetApplyFootIK(true);
            _clipPlayable.SetApplyPlayableIK(false);
            _clipPlayable.SetTime(0.0);
            _clipPlayable.SetSpeed(speed);
            _output.SetSourcePlayable(_clipPlayable);

            _clipLength = clip.length;
            _elapsed = 0f;
            _total = Mathf.Max(duration, clip.length / speed);
            _fadeIn = Mathf.Max(0.01f, e.fadeIn);
            _fadeOut = Mathf.Clamp(e.fadeOut, 0.01f, _total * 0.5f);
            _startWeight = _weight;
            _stopping = false;
            _playing = true;
            _output.SetWeight(_weight);
            if (!_graph.IsPlaying()) _graph.Play();
            return true;
        }

        public void Stop()
        {
            if (!_playing || _stopping) return;
            // Fade out cleanly from the current weight (never pop upward if stopped mid fade-in!)
            _stopping = true;
            _stopStartElapsed = _elapsed;
            _stopStartWeight = _weight;
            _total = Mathf.Min(_total, _elapsed + _fadeOut);
        }

        private void Update()
        {
            if (!_playing) return;
            _elapsed += Time.deltaTime;

            // Non-looping clips hold their last frame while the gameplay action is still running
            if (_clipPlayable.IsValid() && _clipPlayable.GetTime() >= _clipLength)
            {
                _clipPlayable.SetSpeed(0.0);
                _clipPlayable.SetTime(_clipLength);
            }

            if (_stopping)
            {
                float sNorm = Mathf.Clamp01((_elapsed - _stopStartElapsed) / Mathf.Max(0.01f, _fadeOut));
                _weight = Mathf.Lerp(_stopStartWeight, 0f, Mathf.SmoothStep(0f, 1f, sNorm));
            }
            else
            {
                float fin = Mathf.Lerp(_startWeight, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_elapsed / _fadeIn)));
                float fout = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_total - _elapsed) / _fadeOut));
                _weight = Mathf.Min(fin, fout);
            }
            if (_output.IsOutputValid()) _output.SetWeight(_weight);

            if (_elapsed >= _total)
            {
                _playing = false;
                _weight = 0f;
                DestroyGraph();
            }
        }

        private void DestroyGraph()
        {
            if (_graph.IsValid()) _graph.Destroy();
            _clipPlayable = default;
            _output = default;
        }

        private void OnDisable()
        {
            _playing = false;
            _weight = 0f;
            DestroyGraph();
        }

        private void OnDestroy()
        {
            DestroyGraph();
        }
    }
}
