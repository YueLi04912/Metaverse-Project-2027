using System.Collections.Generic;
using UnityEngine;

namespace QingmingTransitionDemo
{
    /// <summary>
    /// Adds subtle living motion to the 3D Rainbow Bridge scene (rocking barge, swaying shop banners,
    /// drifting river ripple glints) so the moment the ink portal opens feels alive and cinematic.
    /// </summary>
    public class QingmingWorldAnimator : MonoBehaviour
    {
        [Header("1. 漕船摇曳")]
        [SerializeField] private Transform boatTransform;
        [SerializeField] private float boatBobAmplitude = 0.065f;
        [SerializeField] private float boatRollDegrees = 2.6f;
        [SerializeField] private float boatPitchDegrees = 1.4f;
        [SerializeField] private float boatMotionSpeed = 1.15f;

        [Header("2. 店铺招幌随风微摆")]
        [SerializeField] private List<Transform> bannerTransforms = new List<Transform>();
        [SerializeField] private float bannerSwayDegrees = 6.5f;
        [SerializeField] private float bannerSwaySpeed = 1.8f;

        [Header("3. 汴河水纹缓慢流动")]
        [SerializeField] private List<Transform> riverRipples = new List<Transform>();
        [SerializeField] private float rippleFlowSpeed = 0.85f;
        [SerializeField] private float rippleLoopHalfLength = 56f;

        private Vector3 boatBasePos;
        private Quaternion boatBaseRot;
        private Quaternion[] bannerBaseRots;
        private Vector3[] rippleBasePositions;

        private void Awake()
        {
            if (boatTransform != null)
            {
                boatBasePos = boatTransform.localPosition;
                boatBaseRot = boatTransform.localRotation;
            }

            bannerBaseRots = new Quaternion[bannerTransforms.Count];
            for (int i = 0; i < bannerTransforms.Count; i++)
            {
                bannerBaseRots[i] = bannerTransforms[i] != null ? bannerTransforms[i].localRotation : Quaternion.identity;
            }

            rippleBasePositions = new Vector3[riverRipples.Count];
            for (int i = 0; i < riverRipples.Count; i++)
            {
                rippleBasePositions[i] = riverRipples[i] != null ? riverRipples[i].localPosition : Vector3.zero;
            }
        }

        public void ResetPoseImmediate()
        {
            if (boatTransform != null)
            {
                boatTransform.localPosition = boatBasePos;
                boatTransform.localRotation = boatBaseRot;
            }

            if (bannerBaseRots != null)
            {
                for (int i = 0; i < bannerTransforms.Count && i < bannerBaseRots.Length; i++)
                {
                    if (bannerTransforms[i] != null)
                    {
                        bannerTransforms[i].localRotation = bannerBaseRots[i];
                    }
                }
            }

            if (rippleBasePositions != null)
            {
                for (int i = 0; i < riverRipples.Count && i < rippleBasePositions.Length; i++)
                {
                    if (riverRipples[i] != null)
                    {
                        riverRipples[i].localPosition = rippleBasePositions[i];
                    }
                }
            }
        }

        private void Update()
        {
            float t = Time.time;

            if (boatTransform != null)
            {
                float bob = Mathf.Sin(t * boatMotionSpeed) * boatBobAmplitude;
                float roll = Mathf.Sin(t * boatMotionSpeed * 0.82f + 0.7f) * boatRollDegrees;
                float pitch = Mathf.Cos(t * boatMotionSpeed * 0.65f) * boatPitchDegrees;
                boatTransform.localPosition = boatBasePos + Vector3.up * bob;
                boatTransform.localRotation = boatBaseRot * Quaternion.Euler(pitch, 0f, roll);
            }

            for (int i = 0; i < bannerTransforms.Count; i++)
            {
                Transform b = bannerTransforms[i];
                if (b == null) continue;
                float sway = Mathf.Sin(t * bannerSwaySpeed + i * 1.4f) * bannerSwayDegrees;
                b.localRotation = bannerBaseRots[i] * Quaternion.Euler(sway * 0.25f, 0f, sway);
            }

            for (int i = 0; i < riverRipples.Count; i++)
            {
                Transform r = riverRipples[i];
                if (r == null) continue;
                Vector3 p = r.localPosition;
                p.z += rippleFlowSpeed * Time.deltaTime;
                if (p.z > rippleLoopHalfLength)
                {
                    p.z -= rippleLoopHalfLength * 2f;
                }
                r.localPosition = p;
            }
        }
    }
}
