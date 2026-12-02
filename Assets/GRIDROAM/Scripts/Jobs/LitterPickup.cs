using System.Collections;
using OurWorld.Core;
using OurWorld.Player;
using UnityEngine;

namespace OurWorld.Jobs
{
    /// <summary>
    /// Grounded street litter item (knotted trash pouch, crushed can, folded carton) spawned during Street Cleanup.
    /// Rests naturally on the sidewalk (no arcade mid-air spinning) with a subtle ground marker pulse;
    /// walking up on foot triggers Deniz's snappy tongs-and-sack grab choreography.
    /// </summary>
    [RequireComponent(typeof(SphereCollider))]
    public class LitterPickup : MonoBehaviour
    {
        private JobManager _owner;
        private Transform _ringTransform;
        private bool _collected;
        private Vector3 _basePos;
        private Vector3 _baseScale;
        private float _phaseOffset;

        public bool IsCollected => _collected;

        public void Initialize(JobManager manager, Transform groundRing = null)
        {
            _owner = manager;
            _ringTransform = groundRing;
            _basePos = transform.position;
            _baseScale = transform.localScale;
            _phaseOffset = Random.Range(0f, Mathf.PI * 2f);

            SphereCollider sc = GetComponent<SphereCollider>();
            if (sc != null)
            {
                sc.isTrigger = true;
                sc.radius = 1.20f;
            }
        }

        private void Update()
        {
            if (_collected) return;

            // Keep litter physically grounded on pavement; only pulse the flat ground marker ring subtly
            if (_ringTransform != null)
            {
                float s = 0.62f + Mathf.Sin(Time.time * 3.2f + _phaseOffset) * 0.06f;
                _ringTransform.localScale = new Vector3(s, 0.012f, s);
            }

            PlayerModeController mode = PlayerModeController.Instance;
            if (mode != null && mode.CurrentMode == ControlMode.OnFoot && mode.FootController != null)
            {
                Vector3 diff = mode.FootController.transform.position - _basePos;
                diff.y = 0f;
                if (diff.sqrMagnitude <= 1.85f)
                {
                    Collect();
                }
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_collected || other == null) return;
            PlayerFootController foot = other.GetComponentInParent<PlayerFootController>();
            if (foot != null && PlayerModeController.Instance != null && PlayerModeController.Instance.CurrentMode == ControlMode.OnFoot)
            {
                Collect();
            }
        }

        private void Collect()
        {
            if (_collected) return;
            _collected = true;

            PlayerModeController mode = PlayerModeController.Instance;
            if (mode != null && mode.CurrentMode == ControlMode.OnFoot && !PlayerActionAnimator.IsBusyOn(mode))
            {
                PlayerActionAnimator.Play(mode, transform, PlayerActionKind.QuickGrabLitter);
            }
            else
            {
                GameFeelAudio.PlayTrashBagRustle();
            }

            VisualEffectsManager.SpawnFootDust(_basePos, heavyLanding: false);

            if (_owner != null)
            {
                _owner.NotifyLitterCollected(this);
            }

            StartCoroutine(SweepIntoBagAndDestroyRoutine());
        }

        private IEnumerator SweepIntoBagAndDestroyRoutine()
        {
            const float duration = 0.20f;
            float elapsed = 0f;
            Vector3 targetLift = _basePos + Vector3.up * 0.55f;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode != null && mode.FootController != null)
            {
                targetLift = Vector3.Lerp(_basePos, mode.FootController.transform.position + Vector3.up * 0.78f, 0.65f);
            }

            if (_ringTransform != null)
            {
                _ringTransform.gameObject.SetActive(false);
            }

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float ease = 1f - Mathf.Pow(1f - t, 2f);
                transform.position = Vector3.Lerp(_basePos, targetLift, ease);
                transform.localScale = _baseScale * Mathf.Lerp(1f, 0.08f, ease);
                yield return null;
            }

            Destroy(gameObject);
        }
    }
}
