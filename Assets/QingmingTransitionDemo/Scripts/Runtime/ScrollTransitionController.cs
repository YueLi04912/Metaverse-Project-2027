using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace QingmingTransitionDemo
{
    public enum TransitionDemoState
    {
        Mode2D,
        Entering3D,
        Mode3D,
        ExitingTo2D
    }

    /// <summary>
    /// Bidirectional "One-Shot Into the Painting" single-scene transition state machine.
    /// Zero scene loads, zero third-party tween plugins — all transitions use Coroutine + AnimationCurve + unscaledDeltaTime.
    /// </summary>
    public class ScrollTransitionController : MonoBehaviour
    {
        private static readonly int ProgressId = Shader.PropertyToID("_Progress");
        private static readonly int OriginUVId = Shader.PropertyToID("_OriginUV");
        private static readonly int AspectRatioId = Shader.PropertyToID("_AspectRatio");

        [Header("1. 可替换美术素材槽位")]
        [SerializeField] private Sprite scrollMapSprite;
        [SerializeField] private Texture2D silkGrainTexture;
        [Range(0f, 0.35f)] [SerializeField] private float silkGrainAlpha = 0.08f;
        [SerializeField] private Font customChineseFont;

        [Header("2. 场景与 UI 核心引用")]
        [SerializeField] private ScrollMapViewer scrollMapViewer;
        [SerializeField] private List<ScrollHotspotItem> hotspots = new List<ScrollHotspotItem>();
        [SerializeField] private Canvas scrollCanvas;
        [SerializeField] private Canvas hud3DCanvas;
        [SerializeField] private Canvas inkOverlayCanvas;
        [SerializeField] private UnityEngine.UI.RawImage inkOverlayImage;
        [SerializeField] private Material inkMaterialTemplate;
        [SerializeField] private UnityEngine.UI.RawImage silkGrainOverlayImage;
        [SerializeField] private Camera camera3D;
        [SerializeField] private AudioListener listener3D;
        [SerializeField] private Camera scrollBackdropCamera;
        [SerializeField] private AudioListener listener2D;
        [SerializeField] private SimpleFirstPersonController playerController;
        [SerializeField] private AudioCrossfadeController audioController;
        [SerializeField] private ChineseSafeFontApplier fontApplier;

        [Header("3. 2D 悬浮信息卡控件")]
        [SerializeField] private GameObject infoCardRoot;
        [SerializeField] private UnityEngine.UI.Text cardTitleText;
        [SerializeField] private UnityEngine.UI.Text cardSubtitleText;
        [SerializeField] private UnityEngine.UI.Text cardDescText;
        [SerializeField] private UnityEngine.UI.Button enterButton;
        [SerializeField] private UnityEngine.UI.Button closeCardButton;

        [Header("4. 3D HUD 控件")]
        [SerializeField] private CanvasGroup arrivalCaptionGroup;
        [SerializeField] private UnityEngine.UI.Text arrivalCaptionText;
        [SerializeField] private UnityEngine.UI.Button resolveAndExitButton;
        [SerializeField] private UnityEngine.UI.Button exitTo2DButton;
        [SerializeField] private UnityEngine.UI.Text hudHintText;

        [Header("5. 入画时间轴参数（默认总时长 3.8s）")]
        [SerializeField] private float enterDiveDuration = 1.5f;
        [SerializeField] private float enterTargetZoom = 3.5f;
        [SerializeField] private float enterInkCoverDuration = 0.65f;
        [SerializeField] private float enterInkHoldDuration = 0.35f;
        [SerializeField] private float enterInkRevealDuration = 1.3f;
        [SerializeField] private float arrivalPushDuration = 1.0f;
        [SerializeField] private float arrivalPushDistance = 0.8f;
        [SerializeField] private float arrivalPitchUpDegrees = 3.0f;
        [SerializeField] private float captionHoldDuration = 2.5f;

        [Header("6. 退卷时间轴参数（默认总时长 ~3.0s）")]
        [SerializeField] private float exitInkCoverDuration = 0.85f;
        [SerializeField] private float exitInkHoldDuration = 0.25f;
        [SerializeField] private float exitInkRevealDuration = 1.15f;
        [SerializeField] private float exitZoomOutDuration = 0.75f;
        [SerializeField] private float exitOverviewZoom = 1.35f;
        [SerializeField] private float peacefulRippleDuration = 1.2f;

        [Header("7. 缓动曲线")]
        [SerializeField] private AnimationCurve zoomDiveCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        [SerializeField] private AnimationCurve inkInCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        [SerializeField] private AnimationCurve inkOutCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        [SerializeField] private AnimationCurve cameraPushCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        private Material runtimeInkMat;
        private TransitionDemoState currentState = TransitionDemoState.Mode2D;
        private ScrollHotspotItem selectedHotspot;
        private ScrollHotspotItem activeHotspot;
        private bool pendingResolveCurrentHotspot;
        private Coroutine transitionRoutine;
        private Coroutine captionRoutine;

        public TransitionDemoState CurrentState => currentState;
        public List<ScrollHotspotItem> Hotspots => hotspots;

        private void Awake()
        {
            SetupInkMaterial();
            ApplySilkGrainOverlay();
            ApplyScrollSpriteIfSet();

            if (fontApplier != null && customChineseFont != null)
            {
                fontApplier.Apply(customChineseFont);
            }

            WireUIListeners();
            ApplyInitialMode2DState();
        }

        private void OnValidate()
        {
            ApplySilkGrainOverlay();
            ApplyScrollSpriteIfSet();
        }

        private void OnDestroy()
        {
            UnwireUIListeners();
            if (runtimeInkMat != null)
            {
                Destroy(runtimeInkMat);
                runtimeInkMat = null;
            }
        }

        private void Update()
        {
            if (QingmingInputBridge.WasResetPressed())
            {
                ResetDemo();
                return;
            }

            if (currentState != TransitionDemoState.Mode3D)
            {
                return;
            }

            if (QingmingInputBridge.WasToggleCursorPressed())
            {
                if (playerController != null)
                {
                    playerController.ToggleCursorLock();
                    RefreshHudHint();
                }
            }
            else if (QingmingInputBridge.WasResolvePressed())
            {
                TriggerResolveAndExit();
            }
            else if (QingmingInputBridge.WasExitPressed())
            {
                TriggerExitTo2D();
            }
        }

        private void SetupInkMaterial()
        {
            if (inkOverlayImage == null)
            {
                return;
            }

            if (inkMaterialTemplate != null)
            {
                runtimeInkMat = new Material(inkMaterialTemplate);
            }
            else
            {
                Shader shader = Shader.Find("UI/InkWashTransition");
                if (shader != null)
                {
                    runtimeInkMat = new Material(shader);
                }
            }

            if (runtimeInkMat != null)
            {
                inkOverlayImage.material = runtimeInkMat;
                runtimeInkMat.SetFloat(ProgressId, 0f);
                runtimeInkMat.SetVector(OriginUVId, new Vector4(0.5f, 0.5f, 0f, 0f));
                UpdateInkAspectRatio();
            }

            inkOverlayImage.raycastTarget = false;
            inkOverlayImage.color = Color.white;
            if (inkOverlayCanvas != null)
            {
                inkOverlayCanvas.gameObject.SetActive(true);
            }
        }

        private void UpdateInkAspectRatio()
        {
            if (runtimeInkMat != null && Screen.height > 0)
            {
                runtimeInkMat.SetFloat(AspectRatioId, (float)Screen.width / Screen.height);
            }
        }

        private void ApplySilkGrainOverlay()
        {
            if (silkGrainOverlayImage == null)
            {
                return;
            }

            if (silkGrainTexture != null)
            {
                silkGrainOverlayImage.texture = silkGrainTexture;
            }
            Color c = silkGrainOverlayImage.color;
            c.r = 1f;
            c.g = 1f;
            c.b = 1f;
            c.a = silkGrainAlpha;
            silkGrainOverlayImage.color = c;
            silkGrainOverlayImage.raycastTarget = false;
        }

        private void ApplyScrollSpriteIfSet()
        {
            if (scrollMapViewer != null && scrollMapSprite != null)
            {
                scrollMapViewer.ApplyScrollSprite(scrollMapSprite);
            }
        }

        private void WireUIListeners()
        {
            for (int i = 0; i < hotspots.Count; i++)
            {
                if (hotspots[i] != null)
                {
                    hotspots[i].Clicked += SelectHotspot;
                }
            }

            if (scrollMapViewer != null)
            {
                scrollMapViewer.BackgroundClicked += CloseInfoCard;
            }
            if (enterButton != null)
            {
                enterButton.onClick.AddListener(HandleEnterButtonClicked);
            }
            if (closeCardButton != null)
            {
                closeCardButton.onClick.AddListener(CloseInfoCard);
            }
            if (resolveAndExitButton != null)
            {
                resolveAndExitButton.onClick.AddListener(TriggerResolveAndExit);
            }
            if (exitTo2DButton != null)
            {
                exitTo2DButton.onClick.AddListener(TriggerExitTo2D);
            }
        }

        private void UnwireUIListeners()
        {
            for (int i = 0; i < hotspots.Count; i++)
            {
                if (hotspots[i] != null)
                {
                    hotspots[i].Clicked -= SelectHotspot;
                }
            }

            if (scrollMapViewer != null)
            {
                scrollMapViewer.BackgroundClicked -= CloseInfoCard;
            }
            if (enterButton != null)
            {
                enterButton.onClick.RemoveListener(HandleEnterButtonClicked);
            }
            if (closeCardButton != null)
            {
                closeCardButton.onClick.RemoveListener(CloseInfoCard);
            }
            if (resolveAndExitButton != null)
            {
                resolveAndExitButton.onClick.RemoveListener(TriggerResolveAndExit);
            }
            if (exitTo2DButton != null)
            {
                exitTo2DButton.onClick.RemoveListener(TriggerExitTo2D);
            }
        }

        private void ApplyInitialMode2DState()
        {
            currentState = TransitionDemoState.Mode2D;
            pendingResolveCurrentHotspot = false;
            SetInkProgress(0f);
            SetInkRaycastBlock(false);

            if (scrollCanvas != null) scrollCanvas.gameObject.SetActive(true);
            if (hud3DCanvas != null) hud3DCanvas.gameObject.SetActive(false);
            if (infoCardRoot != null) infoCardRoot.SetActive(false);
            SetCaptionAlpha(0f);

            SwitchCameraRig(use3D: false);

            if (playerController != null)
            {
                playerController.SetControlEnabled(false);
                playerController.SetCursorLocked(false);
            }

            if (scrollMapViewer != null)
            {
                scrollMapViewer.SetInteractionEnabled(true);
                scrollMapViewer.ResetViewImmediate();
            }

            if (audioController != null)
            {
                audioController.ResetTo2DState();
            }
        }

        public void SelectHotspot(ScrollHotspotItem hotspot)
        {
            if (currentState != TransitionDemoState.Mode2D || hotspot == null)
            {
                return;
            }

            selectedHotspot = hotspot;
            if (infoCardRoot != null)
            {
                infoCardRoot.SetActive(true);
            }
            if (cardTitleText != null)
            {
                cardTitleText.text = hotspot.IsResolved ? $"{hotspot.Title}（已安）" : hotspot.Title;
            }
            if (cardSubtitleText != null)
            {
                cardSubtitleText.text = hotspot.Subtitle;
            }
            if (cardDescText != null)
            {
                cardDescText.text = hotspot.IsResolved ? hotspot.PeacefulDescription : hotspot.CrisisDescription;
            }
        }

        public void CloseInfoCard()
        {
            selectedHotspot = null;
            if (infoCardRoot != null)
            {
                infoCardRoot.SetActive(false);
            }
        }

        private void HandleEnterButtonClicked()
        {
            if (selectedHotspot != null && currentState == TransitionDemoState.Mode2D)
            {
                StartEnterTransition(selectedHotspot);
            }
        }

        public void TestEnterHotspotByIndex(int index)
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[QingmingDemo] 请先进入 Play 模式再使用快速测试按钮。");
                return;
            }

            if (index < 0 || index >= hotspots.Count || hotspots[index] == null)
            {
                return;
            }

            if (currentState == TransitionDemoState.Mode2D)
            {
                SelectHotspot(hotspots[index]);
                StartEnterTransition(hotspots[index]);
            }
            else if (currentState == TransitionDemoState.Mode3D && playerController != null)
            {
                activeHotspot = hotspots[index];
                playerController.TeleportAndAim(activeHotspot.SpawnPoint, activeHotspot.LookAtTarget);
                ShowArrivalCaption(activeHotspot);
            }
        }

        public void StartEnterTransition(ScrollHotspotItem hotspot)
        {
            if (hotspot == null || currentState != TransitionDemoState.Mode2D)
            {
                return;
            }

            if (transitionRoutine != null)
            {
                StopCoroutine(transitionRoutine);
            }
            activeHotspot = hotspot;
            pendingResolveCurrentHotspot = false;
            transitionRoutine = StartCoroutine(Enter3DRoutine(hotspot));
        }

        public void TriggerResolveAndExit()
        {
            if (currentState != TransitionDemoState.Mode3D)
            {
                return;
            }

            pendingResolveCurrentHotspot = true;
            StartExitTransition();
        }

        public void TriggerExitTo2D()
        {
            if (currentState != TransitionDemoState.Mode3D)
            {
                return;
            }

            StartExitTransition();
        }

        private void StartExitTransition()
        {
            if (transitionRoutine != null)
            {
                StopCoroutine(transitionRoutine);
            }
            transitionRoutine = StartCoroutine(ExitTo2DRoutine());
        }

        public void ResetDemo()
        {
            if (transitionRoutine != null)
            {
                StopCoroutine(transitionRoutine);
                transitionRoutine = null;
            }
            if (captionRoutine != null)
            {
                StopCoroutine(captionRoutine);
                captionRoutine = null;
            }

            selectedHotspot = null;
            activeHotspot = null;
            pendingResolveCurrentHotspot = false;

            for (int i = 0; i < hotspots.Count; i++)
            {
                if (hotspots[i] != null)
                {
                    hotspots[i].ResetState();
                }
            }

            ApplyInitialMode2DState();
        }

        private IEnumerator Enter3DRoutine(ScrollHotspotItem hotspot)
        {
            currentState = TransitionDemoState.Entering3D;
            SetInkRaycastBlock(true);
            CloseInfoCard();

            if (scrollMapViewer != null)
            {
                scrollMapViewer.SetInteractionEnabled(false);
            }

            // Phase 1 (0.0 – 1.5s): Rapid dive zoom centered on hotspot + "sound before picture"
            if (audioController != null)
            {
                audioController.PlayBrushDip();
                audioController.Fade3DAmbience(0.6f, Mathf.Max(0.2f, enterDiveDuration));
                audioController.FadeScrollBgm(0.18f, Mathf.Max(0.2f, enterDiveDuration));
            }

            Vector2 startPos = scrollMapViewer != null ? scrollMapViewer.CurrentAnchoredPosition : Vector2.zero;
            float startScale = scrollMapViewer != null ? scrollMapViewer.CurrentScale : 1f;
            float targetScale = enterTargetZoom;
            Vector2 targetPos = scrollMapViewer != null
                ? scrollMapViewer.ComputeCenteredAnchoredPosition(hotspot.FocusRect, targetScale)
                : Vector2.zero;

            float diveElapsed = 0f;
            while (diveElapsed < enterDiveDuration)
            {
                diveElapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(diveElapsed / Mathf.Max(0.01f, enterDiveDuration));
                float eased = zoomDiveCurve != null ? zoomDiveCurve.Evaluate(t) : t;
                if (scrollMapViewer != null)
                {
                    scrollMapViewer.SetTransformImmediate(
                        Vector2.LerpUnclamped(startPos, targetPos, eased),
                        Mathf.LerpUnclamped(startScale, targetScale, eased));
                }
                yield return null;
            }

            if (scrollMapViewer != null)
            {
                scrollMapViewer.SetTransformImmediate(targetPos, targetScale);
            }

            // Compute exact normalized screen UV of the clicked hotspot so ink spreads directly from it
            UpdateInkAspectRatio();
            Vector2 originUV = scrollMapViewer != null
                ? scrollMapViewer.GetTargetScreenUV(hotspot.FocusRect)
                : new Vector2(0.5f, 0.5f);
            SetInkOrigin(originUV);

            // Phase 2 (1.5 – 2.15s): Procedural ink washes across the entire screen
            float coverElapsed = 0f;
            while (coverElapsed < enterInkCoverDuration)
            {
                coverElapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(coverElapsed / Mathf.Max(0.01f, enterInkCoverDuration));
                float eased = inkInCurve != null ? inkInCurve.Evaluate(t) : t;
                SetInkProgress(eased);
                yield return null;
            }
            SetInkProgress(1f);

            // Single-scene zero-hitch swap while screen is 100% covered in ink
            if (scrollCanvas != null) scrollCanvas.gameObject.SetActive(false);
            if (hud3DCanvas != null) hud3DCanvas.gameObject.SetActive(true);
            SwitchCameraRig(use3D: true);

            if (playerController != null)
            {
                playerController.SetControlEnabled(false);
                playerController.TeleportAndAim(hotspot.SpawnPoint, hotspot.LookAtTarget);
                playerController.SetCursorLocked(true);
            }
            RefreshHudHint();

            if (enterInkHoldDuration > 0f)
            {
                yield return new WaitForSecondsRealtime(enterInkHoldDuration);
            }

            // Phase 3 (2.5 – 3.8s): Ink dissipates while camera gently pushes forward (+0.8m, +3° tilt)
            if (audioController != null)
            {
                audioController.Fade3DAmbience(1.0f, Mathf.Max(0.2f, enterInkRevealDuration));
            }

            Coroutine pushCoroutine = null;
            if (playerController != null)
            {
                pushCoroutine = StartCoroutine(playerController.PlayArrivalPushCoroutine(
                    arrivalPushDuration, arrivalPushDistance, arrivalPitchUpDegrees, cameraPushCurve));
            }

            ShowArrivalCaption(hotspot);

            float revealElapsed = 0f;
            while (revealElapsed < enterInkRevealDuration)
            {
                revealElapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(revealElapsed / Mathf.Max(0.01f, enterInkRevealDuration));
                float eased = inkOutCurve != null ? inkOutCurve.Evaluate(t) : t;
                SetInkProgress(1f - eased);
                yield return null;
            }
            SetInkProgress(0f);

            if (pushCoroutine != null)
            {
                yield return pushCoroutine;
            }

            SetInkRaycastBlock(false);
            if (playerController != null)
            {
                playerController.SetControlEnabled(true);
            }

            currentState = TransitionDemoState.Mode3D;
            transitionRoutine = null;
        }

        private IEnumerator ExitTo2DRoutine()
        {
            currentState = TransitionDemoState.ExitingTo2D;
            SetInkRaycastBlock(true);

            if (captionRoutine != null)
            {
                StopCoroutine(captionRoutine);
                captionRoutine = null;
            }
            SetCaptionAlpha(0f);

            if (playerController != null)
            {
                playerController.SetControlEnabled(false);
            }

            if (audioController != null)
            {
                audioController.PlayBrushDip();
                audioController.Fade3DAmbience(0f, Mathf.Max(0.2f, exitInkCoverDuration));
                audioController.FadeScrollBgm(1f, Mathf.Max(0.2f, exitInkCoverDuration + exitInkRevealDuration));
            }

            UpdateInkAspectRatio();
            SetInkOrigin(new Vector2(0.5f, 0.5f));

            // 1. Ink covers 3D view
            float coverElapsed = 0f;
            while (coverElapsed < exitInkCoverDuration)
            {
                coverElapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(coverElapsed / Mathf.Max(0.01f, exitInkCoverDuration));
                float eased = inkInCurve != null ? inkInCurve.Evaluate(t) : t;
                SetInkProgress(eased);
                yield return null;
            }
            SetInkProgress(1f);

            // 2. Zero-hitch switch back to 2D scroll centered on the active hotspot
            if (hud3DCanvas != null) hud3DCanvas.gameObject.SetActive(false);
            if (scrollCanvas != null) scrollCanvas.gameObject.SetActive(true);
            SwitchCameraRig(use3D: false);

            if (playerController != null)
            {
                playerController.SetCursorLocked(false);
            }

            Vector2 zoomedPos = Vector2.zero;
            float zoomedScale = enterTargetZoom;
            Vector2 overviewPos = Vector2.zero;
            float overviewScale = Mathf.Max(
                scrollMapViewer != null ? scrollMapViewer.EffectiveMinZoom : 1f,
                exitOverviewZoom);

            if (scrollMapViewer != null && activeHotspot != null)
            {
                zoomedPos = scrollMapViewer.ComputeCenteredAnchoredPosition(activeHotspot.FocusRect, zoomedScale);
                overviewPos = scrollMapViewer.ComputeCenteredAnchoredPosition(activeHotspot.FocusRect, overviewScale);
                scrollMapViewer.SetTransformImmediate(zoomedPos, zoomedScale);

                Vector2 hotspotUV = scrollMapViewer.GetTargetScreenUV(activeHotspot.FocusRect);
                SetInkOrigin(hotspotUV);
            }

            if (exitInkHoldDuration > 0f)
            {
                yield return new WaitForSecondsRealtime(exitInkHoldDuration);
            }

            // 3. Ink dissipates back into the 2D scroll while pulling gently back to overview zoom
            float revealElapsed = 0f;
            while (revealElapsed < exitInkRevealDuration)
            {
                revealElapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(revealElapsed / Mathf.Max(0.01f, exitInkRevealDuration));
                float easedInk = inkOutCurve != null ? inkOutCurve.Evaluate(t) : t;
                SetInkProgress(1f - easedInk);

                if (scrollMapViewer != null && activeHotspot != null)
                {
                    float zt = Mathf.Clamp01(revealElapsed / Mathf.Max(0.01f, exitZoomOutDuration));
                    float easedZ = zoomDiveCurve != null ? zoomDiveCurve.Evaluate(zt) : zt;
                    scrollMapViewer.SetTransformImmediate(
                        Vector2.LerpUnclamped(zoomedPos, overviewPos, easedZ),
                        Mathf.LerpUnclamped(zoomedScale, overviewScale, easedZ));
                }
                yield return null;
            }
            SetInkProgress(0f);

            // 4. If player pressed E ("模拟化解"), play the 1.2s ink-ripple peaceful layer swap + vermilion "安" stamp
            if (pendingResolveCurrentHotspot && activeHotspot != null)
            {
                pendingResolveCurrentHotspot = false;
                yield return activeHotspot.PlayPeacefulReveal(peacefulRippleDuration, () =>
                {
                    if (audioController != null)
                    {
                        audioController.PlayResolveSeal();
                    }
                });
            }

            if (scrollMapViewer != null)
            {
                scrollMapViewer.SetInteractionEnabled(true);
            }

            SetInkRaycastBlock(false);
            currentState = TransitionDemoState.Mode2D;
            transitionRoutine = null;
        }

        private void SwitchCameraRig(bool use3D)
        {
            if (camera3D != null) camera3D.enabled = use3D;
            if (listener3D != null) listener3D.enabled = use3D;
            if (scrollBackdropCamera != null) scrollBackdropCamera.enabled = !use3D;
            if (listener2D != null) listener2D.enabled = !use3D;
        }

        private void SetInkProgress(float value)
        {
            if (runtimeInkMat != null)
            {
                runtimeInkMat.SetFloat(ProgressId, Mathf.Clamp01(value));
            }
        }

        private void SetInkOrigin(Vector2 uv)
        {
            if (runtimeInkMat != null)
            {
                runtimeInkMat.SetVector(OriginUVId, new Vector4(Mathf.Clamp01(uv.x), Mathf.Clamp01(uv.y), 0f, 0f));
            }
        }

        private void SetInkRaycastBlock(bool block)
        {
            if (inkOverlayImage != null)
            {
                inkOverlayImage.raycastTarget = block;
            }
        }

        private void ShowArrivalCaption(ScrollHotspotItem hotspot)
        {
            if (arrivalCaptionText != null && hotspot != null)
            {
                string desc = hotspot.IsResolved ? hotspot.PeacefulDescription : hotspot.CrisisDescription;
                arrivalCaptionText.text = $"{hotspot.Title} · {hotspot.Subtitle}\n{desc}";
            }

            if (captionRoutine != null)
            {
                StopCoroutine(captionRoutine);
            }
            captionRoutine = StartCoroutine(ArrivalCaptionRoutine());
        }

        private IEnumerator ArrivalCaptionRoutine()
        {
            float fadeIn = 0.45f;
            float fadeOut = 0.55f;

            float t = 0f;
            while (t < fadeIn)
            {
                t += Time.unscaledDeltaTime;
                SetCaptionAlpha(Mathf.Clamp01(t / fadeIn));
                yield return null;
            }
            SetCaptionAlpha(1f);

            yield return new WaitForSecondsRealtime(captionHoldDuration);

            t = 0f;
            while (t < fadeOut)
            {
                t += Time.unscaledDeltaTime;
                SetCaptionAlpha(1f - Mathf.Clamp01(t / fadeOut));
                yield return null;
            }
            SetCaptionAlpha(0f);
            captionRoutine = null;
        }

        private void SetCaptionAlpha(float alpha)
        {
            if (arrivalCaptionGroup != null)
            {
                arrivalCaptionGroup.alpha = Mathf.Clamp01(alpha);
            }
        }

        private void RefreshHudHint()
        {
            if (hudHintText == null)
            {
                return;
            }

            bool locked = playerController != null && playerController.IsCursorLocked;
            string cursorState = locked ? "Tab 解锁光标" : "Tab 锁定视角";
            hudHintText.text = $"WASD 漫步  |  鼠标 环顾  |  E 模拟化解并退卷  |  Q / Backspace / Esc 退回长卷  |  {cursorState}  |  F12 复位";
        }
    }
}
