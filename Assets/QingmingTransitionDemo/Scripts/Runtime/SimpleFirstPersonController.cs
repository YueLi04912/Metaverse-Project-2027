using System.Collections;
using UnityEngine;

namespace QingmingTransitionDemo
{
    /// <summary>
    /// Simple CharacterController-based first-person walker with smooth damped mouse look,
    /// comfortable slope climbing on the Rainbow Bridge, temporary Alt cursor unlock,
    /// subtle optional head bob, arrival forward-push feel, and smooth NPC gaze focusing.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class SimpleFirstPersonController : MonoBehaviour
    {
        private const float MaxFrameDt = 1f / 30f;

        [Header("相机引用")]
        [SerializeField] private Transform cameraPivot;
        [SerializeField] private Camera playerCamera;

        [Header("移动与平滑视角参数")]
        [SerializeField] private float moveSpeed = 4.2f;
        [SerializeField] private float mouseSensitivity = 0.14f;
        [SerializeField] private bool smoothMouseLook = true;
        [SerializeField] private float lookSmoothSpeed = 22f;
        [SerializeField] private float gravity = -18f;
        [SerializeField] private float eyeHeight = 1.6f;
        [SerializeField] private float minPitch = -70f;
        [SerializeField] private float maxPitch = 75f;
        [SerializeField] private float controllerSkinWidth = 0.02f;
        [SerializeField] private int mouseLookIgnoreFramesAfterEnable = 3;

        [Header("轻微呼吸脚步起伏（可开关）")]
        [SerializeField] private bool enableHeadBob = true;
        [SerializeField] private float headBobAmplitude = 0.032f;
        [SerializeField] private float headBobFrequency = 8.5f;
        [SerializeField] private bool enableIdleBreathing = true;
        [SerializeField] private float idleBreathAmplitude = 0.012f;
        [SerializeField] private float idleBreathSpeed = 1.45f;

        private CharacterController characterController;
        private bool controlEnabled;
        private bool isCursorLocked;
        private bool temporaryCursorUnlock;
        private bool cursorStateInitialized;
        private int skipMouseLookFrames;
        private float currentYaw;
        private float currentPitch;
        private float targetYaw;
        private float targetPitch;
        private float verticalVelocity;
        private float headBobTimer;
        private float baseFov = 58f;

        public bool IsCursorLocked => isCursorLocked;
        public bool IsEffectiveCursorLocked => isCursorLocked && !temporaryCursorUnlock;
        public Camera PlayerCamera => playerCamera;

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
            characterController.slopeLimit = 50f;
            characterController.stepOffset = 0.45f;
            characterController.skinWidth = Mathf.Clamp(controllerSkinWidth, 0.01f, Mathf.Max(0.01f, characterController.radius * 0.1f));

            if (cameraPivot != null)
            {
                cameraPivot.localPosition = new Vector3(0f, eyeHeight, 0f);
            }
            if (playerCamera != null)
            {
                baseFov = playerCamera.fieldOfView;
                playerCamera.transform.localPosition = Vector3.zero;
                playerCamera.transform.localRotation = Quaternion.identity;
            }
        }

        private void Update()
        {
            if (!controlEnabled)
            {
                return;
            }

            if (IsEffectiveCursorLocked)
            {
                UpdateMouseLook();
            }

            UpdateMovement();
        }

        private void UpdateMouseLook()
        {
            if (skipMouseLookFrames > 0)
            {
                skipMouseLookFrames--;
                return;
            }

            Vector2 delta = QingmingInputBridge.GetMouseDelta() * mouseSensitivity;
            targetYaw += delta.x;
            targetPitch = Mathf.Clamp(targetPitch - delta.y, minPitch, maxPitch);

            if (smoothMouseLook)
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, MaxFrameDt);
                float lerp = 1f - Mathf.Exp(-lookSmoothSpeed * dt);
                currentYaw = Mathf.LerpAngle(currentYaw, targetYaw, lerp);
                currentPitch = Mathf.Lerp(currentPitch, targetPitch, lerp);
            }
            else
            {
                currentYaw = targetYaw;
                currentPitch = targetPitch;
            }

            transform.rotation = Quaternion.Euler(0f, currentYaw, 0f);
            if (cameraPivot != null)
            {
                cameraPivot.localRotation = Quaternion.Euler(currentPitch, 0f, 0f);
            }
        }

        private void UpdateMovement()
        {
            Vector2 input = QingmingInputBridge.GetMoveWASD();
            Vector3 move = (transform.right * input.x + transform.forward * input.y) * moveSpeed;

            if (characterController.isGrounded && verticalVelocity < 0f)
            {
                verticalVelocity = -2.5f;
            }
            verticalVelocity += gravity * Time.deltaTime;
            move.y = verticalVelocity;

            characterController.Move(move * Time.deltaTime);

            if (cameraPivot != null)
            {
                float targetY = eyeHeight;
                if (enableHeadBob && characterController.isGrounded && input.sqrMagnitude > 0.01f)
                {
                    headBobTimer += Time.deltaTime * headBobFrequency;
                    targetY += Mathf.Sin(headBobTimer) * headBobAmplitude;
                }
                else
                {
                    headBobTimer = 0f;
                    if (enableIdleBreathing && characterController.isGrounded)
                    {
                        targetY += Mathf.Sin(Time.time * idleBreathSpeed) * idleBreathAmplitude;
                    }
                }

                Vector3 lp = cameraPivot.localPosition;
                lp.y = Mathf.Lerp(lp.y, targetY, 1f - Mathf.Exp(-10f * Time.deltaTime));
                cameraPivot.localPosition = lp;
            }
        }

        public void TeleportAndAim(Transform spawnPoint, Transform lookAtTarget)
        {
            if (characterController == null)
            {
                characterController = GetComponent<CharacterController>();
            }

            bool prevEnabled = characterController.enabled;
            characterController.enabled = false;

            if (spawnPoint != null)
            {
                Vector3 spawnPos = spawnPoint.position;
                float r = Mathf.Max(0.05f, characterController.radius);
                float skin = Mathf.Max(0.01f, characterController.skinWidth);
                float castRadius = r + skin;
                // Place bottom hemisphere exact at PhysX resting height (flat ground AND sloped bridge deck seams)
                // so the first CharacterController.Move() frame produces zero upward snap.
                Vector3 castOrigin = new Vector3(spawnPos.x, spawnPos.y + castRadius + 0.5f, spawnPos.z);
                if (Physics.SphereCast(castOrigin, castRadius, Vector3.down, out RaycastHit hit, 1.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    && hit.normal.y > 0.5f)
                {
                    float restingCenterY = castOrigin.y - hit.distance;
                    float bottomOffset = characterController.center.y - characterController.height * 0.5f + r;
                    spawnPos.y = restingCenterY - bottomOffset;
                }
                else
                {
                    spawnPos.y += skin;
                }
                transform.position = spawnPos;
                targetYaw = spawnPoint.eulerAngles.y;
                targetPitch = 0f;
            }

            if (lookAtTarget != null)
            {
                Vector3 eyePos = transform.position + Vector3.up * eyeHeight;
                Vector3 dir = lookAtTarget.position - eyePos;
                if (dir.sqrMagnitude > 0.0001f)
                {
                    Quaternion lookRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
                    targetYaw = lookRot.eulerAngles.y;
                    float rawPitch = lookRot.eulerAngles.x;
                    if (rawPitch > 180f) rawPitch -= 360f;
                    targetPitch = Mathf.Clamp(rawPitch, minPitch, maxPitch);
                }
            }

            currentYaw = targetYaw;
            currentPitch = targetPitch;

            transform.rotation = Quaternion.Euler(0f, currentYaw, 0f);
            if (cameraPivot != null)
            {
                cameraPivot.localPosition = new Vector3(0f, eyeHeight, 0f);
                cameraPivot.localRotation = Quaternion.Euler(currentPitch, 0f, 0f);
            }
            if (playerCamera != null)
            {
                playerCamera.transform.localPosition = Vector3.zero;
                playerCamera.transform.localRotation = Quaternion.identity;
            }

            verticalVelocity = 0f;
            headBobTimer = 0f;
            skipMouseLookFrames = mouseLookIgnoreFramesAfterEnable;
            Physics.SyncTransforms();
            characterController.enabled = prevEnabled;
        }

        public IEnumerator PlayArrivalPushCoroutine(float duration, float pushDistance, float pitchUpDegrees, AnimationCurve curve, float startFovOffset = 0f, float startRollDegrees = 0f)
        {
            if (playerCamera == null)
            {
                yield break;
            }

            float safeDuration = Mathf.Max(0.05f, duration);
            Vector3 startPos = new Vector3(0f, 0f, -Mathf.Abs(pushDistance));
            Quaternion startRot = Quaternion.Euler(Mathf.Abs(pitchUpDegrees), 0f, startRollDegrees);
            float startFov = baseFov + startFovOffset;

            playerCamera.transform.localPosition = startPos;
            playerCamera.transform.localRotation = startRot;
            playerCamera.fieldOfView = startFov;

            float elapsed = 0f;
            while (elapsed < safeDuration)
            {
                elapsed += Mathf.Min(Time.unscaledDeltaTime, MaxFrameDt);
                float t = Mathf.Clamp01(elapsed / safeDuration);
                // Smooth exponential ease-out gives AAA dolly-camera weight without abrupt stops
                float eased = curve != null ? curve.Evaluate(t) : (1f - Mathf.Pow(1f - t, 3.0f));

                playerCamera.transform.localPosition = Vector3.LerpUnclamped(startPos, Vector3.zero, eased);
                playerCamera.transform.localRotation = Quaternion.SlerpUnclamped(startRot, Quaternion.identity, eased);
                playerCamera.fieldOfView = Mathf.LerpUnclamped(startFov, baseFov, eased);
                yield return null;
            }

            playerCamera.transform.localPosition = Vector3.zero;
            playerCamera.transform.localRotation = Quaternion.identity;
            playerCamera.fieldOfView = baseFov;
        }

        public IEnumerator PlayExitPullBackCoroutine(float duration, float pullDistance, float fovOffset)
        {
            if (playerCamera == null)
            {
                yield break;
            }

            float safeDuration = Mathf.Max(0.05f, duration);
            Vector3 startPos = playerCamera.transform.localPosition;
            Vector3 endPos = new Vector3(0f, 0f, -Mathf.Abs(pullDistance));
            float startFov = playerCamera.fieldOfView;
            float endFov = baseFov + fovOffset;

            float elapsed = 0f;
            while (elapsed < safeDuration)
            {
                elapsed += Mathf.Min(Time.unscaledDeltaTime, MaxFrameDt);
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / safeDuration));
                playerCamera.transform.localPosition = Vector3.Lerp(startPos, endPos, t);
                playerCamera.fieldOfView = Mathf.Lerp(startFov, endFov, t);
                yield return null;
            }

            playerCamera.transform.localPosition = endPos;
            playerCamera.fieldOfView = endFov;
        }

        public void ResetCameraOffsets()
        {
            if (playerCamera != null)
            {
                playerCamera.transform.localPosition = Vector3.zero;
                playerCamera.transform.localRotation = Quaternion.identity;
                playerCamera.fieldOfView = baseFov;
            }
        }

        public IEnumerator SmoothFocusWorldPoint(Vector3 worldPoint, float duration = 0.42f)
        {
            Vector3 eyePos = transform.position + Vector3.up * eyeHeight;
            Vector3 dir = worldPoint - eyePos;
            if (dir.sqrMagnitude < 0.0001f)
            {
                yield break;
            }

            Quaternion lookRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
            float goalYaw = lookRot.eulerAngles.y;
            float goalPitch = lookRot.eulerAngles.x;
            if (goalPitch > 180f) goalPitch -= 360f;
            goalPitch = Mathf.Clamp(goalPitch, minPitch, maxPitch);

            float startYaw = currentYaw;
            float startPitch = currentPitch;
            float safeDuration = Mathf.Max(0.05f, duration);
            float elapsed = 0f;

            while (elapsed < safeDuration)
            {
                elapsed += Mathf.Min(Time.unscaledDeltaTime, MaxFrameDt);
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / safeDuration));
                currentYaw = Mathf.LerpAngle(startYaw, goalYaw, t);
                currentPitch = Mathf.Lerp(startPitch, goalPitch, t);
                transform.rotation = Quaternion.Euler(0f, currentYaw, 0f);
                if (cameraPivot != null)
                {
                    cameraPivot.localRotation = Quaternion.Euler(currentPitch, 0f, 0f);
                }
                yield return null;
            }

            currentYaw = targetYaw = goalYaw;
            currentPitch = targetPitch = goalPitch;
            transform.rotation = Quaternion.Euler(0f, currentYaw, 0f);
            if (cameraPivot != null)
            {
                cameraPivot.localRotation = Quaternion.Euler(currentPitch, 0f, 0f);
            }
        }

        public void SetControlEnabled(bool enabledState)
        {
            if (characterController == null)
            {
                characterController = GetComponent<CharacterController>();
            }
            bool wasEnabled = controlEnabled;
            controlEnabled = enabledState;
            if (enabledState && !wasEnabled)
            {
                skipMouseLookFrames = Mathf.Max(skipMouseLookFrames, mouseLookIgnoreFramesAfterEnable);
                verticalVelocity = 0f;
                headBobTimer = 0f;
            }
            else if (!enabledState)
            {
                verticalVelocity = 0f;
                headBobTimer = 0f;
            }
        }

        public void SetTemporaryCursorUnlock(bool unlocked)
        {
            if (temporaryCursorUnlock == unlocked)
            {
                return;
            }
            temporaryCursorUnlock = unlocked;
            if (!unlocked && isCursorLocked)
            {
                skipMouseLookFrames = Mathf.Max(skipMouseLookFrames, mouseLookIgnoreFramesAfterEnable);
            }
            ApplyCursorState();
        }

        public void SetCursorLocked(bool locked)
        {
            if (cursorStateInitialized && isCursorLocked == locked && !temporaryCursorUnlock)
            {
                return;
            }
            bool lockingNow = locked && (!isCursorLocked || temporaryCursorUnlock);
            isCursorLocked = locked;
            temporaryCursorUnlock = false;
            cursorStateInitialized = true;
            if (lockingNow)
            {
                skipMouseLookFrames = Mathf.Max(skipMouseLookFrames, mouseLookIgnoreFramesAfterEnable);
            }
            ApplyCursorState();
        }

        public void ToggleCursorLock()
        {
            SetCursorLocked(!isCursorLocked);
        }

        private void ApplyCursorState()
        {
            bool effectiveLock = isCursorLocked && !temporaryCursorUnlock;
            Cursor.lockState = effectiveLock ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !effectiveLock;
        }
    }
}
