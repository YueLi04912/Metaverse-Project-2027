using System.Collections;
using UnityEngine;

namespace QingmingTransitionDemo
{
    /// <summary>
    /// Simple CharacterController-based first-person walker using QingmingInputBridge
    /// (fully compatible with the New Input System), supporting smooth slope climbing on the Rainbow Bridge,
    /// subtle optional head bob, cursor lock toggling, and arrival forward-push feel.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class SimpleFirstPersonController : MonoBehaviour
    {
        [Header("相机引用")]
        [SerializeField] private Transform cameraPivot;
        [SerializeField] private Camera playerCamera;

        [Header("移动与视角参数")]
        [SerializeField] private float moveSpeed = 4.2f;
        [SerializeField] private float mouseSensitivity = 0.14f;
        [SerializeField] private float gravity = -18f;
        [SerializeField] private float eyeHeight = 1.6f;
        [SerializeField] private float minPitch = -70f;
        [SerializeField] private float maxPitch = 75f;

        [Header("轻微呼吸脚步起伏（可开关）")]
        [SerializeField] private bool enableHeadBob = true;
        [SerializeField] private float headBobAmplitude = 0.032f;
        [SerializeField] private float headBobFrequency = 8.5f;

        private CharacterController characterController;
        private bool controlEnabled;
        private bool isCursorLocked;
        private float yaw;
        private float pitch;
        private float verticalVelocity;
        private float headBobTimer;

        public bool IsCursorLocked => isCursorLocked;
        public Camera PlayerCamera => playerCamera;

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
            characterController.slopeLimit = 50f;
            characterController.stepOffset = 0.45f;

            if (cameraPivot != null)
            {
                cameraPivot.localPosition = new Vector3(0f, eyeHeight, 0f);
            }
            if (playerCamera != null)
            {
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

            if (isCursorLocked)
            {
                UpdateMouseLook();
            }

            UpdateMovement();
        }

        private void UpdateMouseLook()
        {
            Vector2 delta = QingmingInputBridge.GetMouseDelta() * mouseSensitivity;
            yaw += delta.x;
            pitch = Mathf.Clamp(pitch - delta.y, minPitch, maxPitch);

            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (cameraPivot != null)
            {
                cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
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

            // Subtle breathing head-bob when moving on ground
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
                transform.position = spawnPoint.position;
                yaw = spawnPoint.eulerAngles.y;
                pitch = 0f;
            }

            if (lookAtTarget != null)
            {
                Vector3 eyePos = transform.position + Vector3.up * eyeHeight;
                Vector3 dir = lookAtTarget.position - eyePos;
                if (dir.sqrMagnitude > 0.0001f)
                {
                    Quaternion lookRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
                    yaw = lookRot.eulerAngles.y;
                    float rawPitch = lookRot.eulerAngles.x;
                    if (rawPitch > 180f) rawPitch -= 360f;
                    pitch = Mathf.Clamp(rawPitch, minPitch, maxPitch);
                }
            }

            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (cameraPivot != null)
            {
                cameraPivot.localPosition = new Vector3(0f, eyeHeight, 0f);
                cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }
            if (playerCamera != null)
            {
                playerCamera.transform.localPosition = Vector3.zero;
                playerCamera.transform.localRotation = Quaternion.identity;
            }

            verticalVelocity = 0f;
            headBobTimer = 0f;
            characterController.enabled = prevEnabled;
        }

        public IEnumerator PlayArrivalPushCoroutine(float duration, float pushDistance, float pitchUpDegrees, AnimationCurve curve)
        {
            if (playerCamera == null)
            {
                yield break;
            }

            float safeDuration = Mathf.Max(0.05f, duration);
            Vector3 startPos = new Vector3(0f, 0f, -Mathf.Abs(pushDistance));
            Quaternion startRot = Quaternion.Euler(Mathf.Abs(pitchUpDegrees), 0f, 0f);

            playerCamera.transform.localPosition = startPos;
            playerCamera.transform.localRotation = startRot;

            float elapsed = 0f;
            while (elapsed < safeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / safeDuration);
                float eased = curve != null ? curve.Evaluate(t) : Mathf.SmoothStep(0f, 1f, t);

                playerCamera.transform.localPosition = Vector3.LerpUnclamped(startPos, Vector3.zero, eased);
                playerCamera.transform.localRotation = Quaternion.SlerpUnclamped(startRot, Quaternion.identity, eased);
                yield return null;
            }

            playerCamera.transform.localPosition = Vector3.zero;
            playerCamera.transform.localRotation = Quaternion.identity;
        }

        public void SetControlEnabled(bool enabledState)
        {
            controlEnabled = enabledState;
            if (!enabledState)
            {
                verticalVelocity = 0f;
            }
        }

        public void SetCursorLocked(bool locked)
        {
            isCursorLocked = locked;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        public void ToggleCursorLock()
        {
            SetCursorLocked(!isCursorLocked);
        }
    }
}
