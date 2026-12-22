using UnityEngine;

namespace OurWorld.Player
{
    public partial class ProceduralHumanoid
    {
        private bool _diving;
        private float _divePitch, _diveEffort, _divePhase;
        private Vector3? _diveAim;

        /// <param name="pitchDeg">Body tilt from level: positive head-down, negative head-up.</param>
        public void SetDiving(bool diving, float pitchDeg, float effort01, Vector3? aim)
        {
            _diving = diving;
            _divePitch = pitchDeg;
            _diveEffort = effort01;
            _diveAim = aim;
        }

        /// <summary>Streamlined body with a slow, long fin kick from the hips; the trailing arm lies along the side.</summary>
        private void ApplyDivingPose(ref FramePose p)
        {
            _divePhase += p.dt * Mathf.Lerp(1.7f, 6.2f, _diveEffort);
            float kick = Mathf.Sin(_divePhase), late = Mathf.Sin(_divePhase - .95f), size = Mathf.Lerp(9f, 27f, _diveEffort);
            float tilt = 80f + _divePitch;
            p.targetHipsPos = new Vector3(0f, .9f + Mathf.Sin(_divePhase * .5f) * .015f, 0f);
            p.targetHipsRot = new Vector3(tilt, 0f, Mathf.Sin(_divePhase) * 2.5f * _diveEffort);
            p.targetSpineRot = new Vector3(-6f, 0f, 0f);
            // Eyes stay on the way ahead whatever the body does.
            float look = Mathf.Clamp(tilt * .72f, 0f, 78f);
            p.targetNeckRot = new Vector3(-look * .55f, 0f, 0f);
            p.targetHeadRot = new Vector3(-look * .45f, 0f, 0f);
            p.targetLShoulderRot = new Vector3(14f + kick * 4f, 0f, -13f);
            p.targetLElbowRot = new Vector3(-20f, 0f, 0f);
            p.targetRShoulderRot = new Vector3(-120f, 0f, 14f);
            p.targetRElbowRot = new Vector3(-24f, 0f, 0f);
            p.targetLHipRot = new Vector3(2f + kick * size, 0f, -3f);
            p.targetRHipRot = new Vector3(2f - kick * size, 0f, 3f);
            p.targetLKneeRot = new Vector3(11f + Mathf.Max(0f, late) * size * 1.15f, 0f, 0f);
            p.targetRKneeRot = new Vector3(11f + Mathf.Max(0f, -late) * size * 1.15f, 0f, 0f);
            p.targetLAnkleRot = new Vector3(56f - late * 14f, 0f, 0f);
            p.targetRAnkleRot = new Vector3(56f + late * 14f, 0f, 0f);
        }

        private void AimDiver()
        {
            if (!_diveAim.HasValue || rShoulder == null || rElbow == null) return;
            Vector3 dir = (_diveAim.Value - rShoulder.position).normalized;
            AimHand(rShoulder, rElbow, rShoulder.position + (dir * .5f - Vector3.up * .06f) * transform.lossyScale.y, transform.right, 1f);
        }
    }
}
