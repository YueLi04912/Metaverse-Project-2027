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
        InDialogue,
        ExitingTo2D,
        ViewingColophon
    }

    public enum InkTransitionStyle
    {
        PortalMatchCut,  // 方案3（默认）：零黑屏破画直溶 + 径向俯冲 + 构图对齐
        SilkCloudMist,   // 方案2：暖黄旧绢云气留白过渡
        ClassicDarkSumi  // 方案1：传统浓墨遮屏切镜
    }

    /// <summary>
    /// Upgraded bidirectional "One-Shot Into the Painting" single-scene state machine
    /// integrating Packages A + B + C:
    /// - Persistent QingmingDemoConfig + direct AudioClip/Sprite/Slice/Silk slots
    /// - Seamless overlapping dive-zoom + wet-ink eruption + 3D shader pre-warm + clamped dt
    /// - True Multiply silk overlay + ultra-fine depth-Laplacian ink outline quad
    /// - Opening right-to-left unroll, M1 NPC mediation (JSON mock), Tab reference window,
    ///   Alt cursor hold, Act 6 vertical right-to-left colophon, and 2-min booth idle auto-reset.
    /// </summary>
    public class ScrollTransitionController : MonoBehaviour
    {
        private const float MaxFrameDt = 1f / 30f;

        private static readonly int ProgressId = Shader.PropertyToID("_Progress");
        private static readonly int OriginUVId = Shader.PropertyToID("_OriginUV");
        private static readonly int AspectRatioId = Shader.PropertyToID("_AspectRatio");
        private static readonly int InkColorId = Shader.PropertyToID("_InkColor");
        private static readonly int EdgeColorId = Shader.PropertyToID("_EdgeColor");
        private static readonly int SilkIntensityId = Shader.PropertyToID("_Intensity");
        private static readonly int OutlineColorId = Shader.PropertyToID("_OutlineColor");
        private static readonly int OutlineOpacityId = Shader.PropertyToID("_OutlineOpacity");
        private static readonly int OutlineThicknessId = Shader.PropertyToID("_OutlineThickness");
        private static readonly int TransitionBlurId = Shader.PropertyToID("_TransitionBlur");
        private static readonly int TransitionVeilId = Shader.PropertyToID("_TransitionVeil");
        private static readonly int OutlineEmphasisId = Shader.PropertyToID("_OutlineEmphasis");
        private static readonly int BlurCenterUVId = Shader.PropertyToID("_BlurCenterUV");

        [Header("1. 持久化配置与可替换美术/音效槽位")]
        [SerializeField] private QingmingDemoConfig demoConfig;
        [SerializeField] private Sprite scrollMapSprite;
        [SerializeField] private Sprite[] scrollSliceSprites;
        [SerializeField] private Texture2D silkGrainTexture;
        [Range(0f, 0.35f)] [SerializeField] private float silkGrainAlpha = 0.09f;
        [SerializeField] private Font customChineseFont;
        [SerializeField] private AudioClip scrollBgmClip;
        [SerializeField] private AudioClip brushDipClip;
        [SerializeField] private AudioClip resolveSealClip;
        [SerializeField] private AudioClip riverAmbience3DClip;
        [SerializeField] private AudioClip crowdAmbience3DClip;

        [Header("2. 轻绢本第二层：极细淡墨描边")]
        [SerializeField] private bool enableInkOutline = true;
        [SerializeField] private Renderer inkOutlineQuadRenderer;
        [Range(0f, 1f)] [SerializeField] private float inkOutlineOpacity = 0.42f;
        [Range(0.5f, 2.5f)] [SerializeField] private float inkOutlineThickness = 0.95f;
        [SerializeField] private Color inkOutlineColor = new Color(0.23f, 0.19f, 0.15f, 1f);

        [Header("3. 场景与 UI 核心引用")]
        [SerializeField] private ScrollMapViewer scrollMapViewer;
        [SerializeField] private List<ScrollHotspotItem> hotspots = new List<ScrollHotspotItem>();
        [SerializeField] private DialogueAndReferenceUIController dialogueAndRefUI;
        [SerializeField] private Canvas scrollCanvas;
        [SerializeField] private CanvasGroup scrollChromeCanvasGroup;
        [SerializeField] private Canvas hud3DCanvas;
        [SerializeField] private Canvas inkOverlayCanvas;
        [SerializeField] private UnityEngine.UI.RawImage inkOverlayImage;
        [SerializeField] private Material inkMaterialTemplate;
        [SerializeField] private Material portalDissolveMaterialTemplate;
        [SerializeField] private UnityEngine.UI.RawImage silkGrainOverlayImage;
        [SerializeField] private Material silkMultiplyMaterialTemplate;
        [SerializeField] private Camera camera3D;
        [SerializeField] private AudioListener listener3D;
        [SerializeField] private Camera scrollBackdropCamera;
        [SerializeField] private AudioListener listener2D;
        [SerializeField] private SimpleFirstPersonController playerController;
        [SerializeField] private AudioCrossfadeController audioController;
        [SerializeField] private ChineseSafeFontApplier fontApplier;

        [Header("4. 2D 悬浮信息卡与卷尾入口")]
        [SerializeField] private GameObject infoCardRoot;
        [SerializeField] private UnityEngine.UI.Text cardTitleText;
        [SerializeField] private UnityEngine.UI.Text cardSubtitleText;
        [SerializeField] private UnityEngine.UI.Text cardDescText;
        [SerializeField] private UnityEngine.UI.Button enterButton;
        [SerializeField] private UnityEngine.UI.Button closeCardButton;
        [SerializeField] private UnityEngine.UI.Button openColophonButton;
        [SerializeField] private UnityEngine.UI.Text scrollStatusText;

        [Header("5. 3D HUD 控件")]
        [SerializeField] private CanvasGroup arrivalCaptionGroup;
        [SerializeField] private UnityEngine.UI.Text arrivalCaptionText;
        [SerializeField] private UnityEngine.UI.Button resolveAndExitButton;
        [SerializeField] private UnityEngine.UI.Button exitTo2DButton;
        [SerializeField] private UnityEngine.UI.Text hudHintText;

        [Header("6. 展台流转与开场/卷尾设置")]
        [SerializeField] private bool playOpeningUnroll = true;
        [SerializeField] private float openingUnrollDuration = 1.8f;
        [SerializeField] private float openingStartU = 0.85f;
        [SerializeField] private float openingEndU = 0.56f;
        [SerializeField] private float colophonTargetU = 0.12f;
        [SerializeField] private bool singleCaseQuickMode;
        [SerializeField] private bool enableIdleAutoReset = true;
        [SerializeField] private float idleResetSeconds = 120f;
        [SerializeField] private float npcInteractDistance = 4.8f;

        [Header("7. 转场风格对比与一气呵成时间轴")]
        [SerializeField] private InkTransitionStyle transitionStyle = InkTransitionStyle.PortalMatchCut;
        [SerializeField] private float portalEnterDuration = 2.35f;
        [Range(0.1f, 0.45f)] [SerializeField] private float portalEnterOpenStartRatio = 0.18f;
        [Range(0.55f, 0.90f)] [SerializeField] private float portalEnterOpenEndRatio = 0.72f;
        [SerializeField] private float portalEnterTargetZoom = 3.8f;
        [SerializeField] private float portalExitDuration = 1.55f;
        [SerializeField] private float portalExitStartZoom = 3.3f;
        [SerializeField] private float enterDiveDuration = 1.5f;
        [Range(0.4f, 0.95f)] [SerializeField] private float enterInkStartRatio = 0.72f;
        [SerializeField] private float enterTargetZoom = 3.5f;
        [SerializeField] private float enterInkCoverDuration = 0.75f;
        [SerializeField] private float enterInkHoldDuration = 0.25f;
        [SerializeField] private float enterInkRevealDuration = 1.25f;
        [SerializeField] private float arrivalPushDuration = 1.0f;
        [SerializeField] private float arrivalPushDistance = 0.8f;
        [SerializeField] private float arrivalPitchUpDegrees = 3.0f;
        [SerializeField] private float captionHoldDuration = 2.5f;

        [SerializeField] private float exitInkCoverDuration = 0.78f;
        [SerializeField] private float exitInkHoldDuration = 0.22f;
        [SerializeField] private float exitInkRevealDuration = 1.1f;
        [SerializeField] private float exitZoomOutDuration = 0.75f;
        [SerializeField] private float exitOverviewZoom = 1.35f;
        [SerializeField] private float peacefulRippleDuration = 1.2f;

        [Header("8. 缓动曲线（入画默认越推越快，衔接墨染不卡拍）")]
        [SerializeField] private AnimationCurve zoomDiveCurve = new AnimationCurve(
            new Keyframe(0f, 0f, 0.15f, 0.25f),
            new Keyframe(1f, 1f, 2.35f, 0f));
        [SerializeField] private AnimationCurve inkInCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        [SerializeField] private AnimationCurve inkOutCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        [SerializeField] private AnimationCurve cameraPushCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        private Material runtimeInkMat;
        private Material runtimeSilkMat;
        private Material runtimeOutlineMat;
        private TransitionDemoState currentState = TransitionDemoState.Mode2D;
        private ScrollHotspotItem selectedHotspot;
        private ScrollHotspotItem activeHotspot;
        private ScrollHotspotItem nearestNpcHotspot;
        private bool pendingResolveCurrentHotspot;
        private bool prewarmDone;
        private float idleTimer;
        private Coroutine transitionRoutine;
        private Coroutine captionRoutine;
        private Coroutine unrollRoutine;
        private Coroutine focusRoutine;

        public TransitionDemoState CurrentState => currentState;
        public InkTransitionStyle TransitionStyle => transitionStyle;
        public List<ScrollHotspotItem> Hotspots => hotspots;
        public QingmingDemoConfig DemoConfig => demoConfig;
        public bool SingleCaseQuickMode => singleCaseQuickMode;

        public void SetTransitionStyle(InkTransitionStyle style)
        {
            transitionStyle = style;
            ApplyOverlayMaskPaletteForStyle();
        }

        private void Awake()
        {
            ApplyConfigFallbacks();
            SetupInkMaterial();
            SetupSilkMultiplyMaterial();
            SetupInkOutlineMaterial();
            ApplyScrollMedia();
            if (scrollMapViewer != null)
            {
                scrollMapViewer.BindPortalMaterial(portalDissolveMaterialTemplate);
                scrollMapViewer.SetHotspotsForScaleSync(hotspots);
            }
            ApplyAudioOverrides();

            if (fontApplier != null && customChineseFont != null)
            {
                fontApplier.Apply(customChineseFont);
            }

            WireListeners();
            ApplyInitialMode2DState(runOpeningUnroll: false);
        }

        private void Start()
        {
            if (playOpeningUnroll)
            {
                StartOpeningUnroll();
            }
            StartCoroutine(Prewarm3DCameraRoutine());
        }

        private void OnValidate()
        {
            ApplySilkParameters();
            ApplyInkOutlineParameters();
        }

        private void OnDestroy()
        {
            UnwireListeners();
            if (runtimeInkMat != null) Destroy(runtimeInkMat);
            if (runtimeSilkMat != null) Destroy(runtimeSilkMat);
            if (runtimeOutlineMat != null) Destroy(runtimeOutlineMat);
        }

        private void Update()
        {
            // Exhibition booth 2-minute idle auto-reset
            if (enableIdleAutoReset)
            {
                if (QingmingInputBridge.HasAnyUserActivityThisFrame())
                {
                    idleTimer = 0f;
                }
                else if (currentState != TransitionDemoState.Mode2D || selectedHotspot != null)
                {
                    idleTimer += Time.unscaledDeltaTime;
                    if (idleTimer >= idleResetSeconds)
                    {
                        idleTimer = 0f;
                        ResetDemo();
                        return;
                    }
                }
            }

            if (QingmingInputBridge.WasResetPressed())
            {
                ResetDemo();
                return;
            }

            if (currentState == TransitionDemoState.Mode3D)
            {
                Update3DInteraction();
            }
            else if (currentState == TransitionDemoState.InDialogue)
            {
                if (QingmingInputBridge.WasReferenceTogglePressed() && dialogueAndRefUI != null)
                {
                    dialogueAndRefUI.ToggleReferenceWindow();
                }
                else if (QingmingInputBridge.WasEscapeOnlyPressed() && dialogueAndRefUI != null)
                {
                    dialogueAndRefUI.CloseDialogueWithoutResolving();
                }
            }
        }

        private void Update3DInteraction()
        {
            // Hold Alt to temporarily unlock mouse cursor for clicking corner buttons / Inspector
            if (playerController != null)
            {
                playerController.SetTemporaryCursorUnlock(QingmingInputBridge.IsCursorUnlockHeld());
            }

            // Proximity check against all 3 hotspot NPCs
            nearestNpcHotspot = FindNearestNpcHotspot(out float nearestDist);
            bool inRange = nearestNpcHotspot != null && nearestDist <= npcInteractDistance;
            if (dialogueAndRefUI != null)
            {
                dialogueAndRefUI.UpdateProximityPrompt(inRange, inRange ? nearestNpcHotspot.NpcDisplayName : string.Empty);
                if (inRange)
                {
                    dialogueAndRefUI.SetReferenceContent(nearestNpcHotspot);
                }
            }

            if (QingmingInputBridge.WasReferenceTogglePressed() && dialogueAndRefUI != null)
            {
                dialogueAndRefUI.SetReferenceContent(inRange ? nearestNpcHotspot : activeHotspot);
                dialogueAndRefUI.ToggleReferenceWindow();
            }
            else if (QingmingInputBridge.WasCursorTogglePressed() && playerController != null)
            {
                playerController.ToggleCursorLock();
                RefreshHudHint();
            }
            else if (QingmingInputBridge.WasQuickResolvePressed())
            {
                TriggerResolveAndExit();
            }
            else if (QingmingInputBridge.WasInteractPressed())
            {
                ScrollHotspotItem target = inRange ? nearestNpcHotspot : activeHotspot;
                if (target != null)
                {
                    OpenMediationForHotspot(target);
                }
            }
            else if (QingmingInputBridge.WasExitPressed())
            {
                TriggerExitTo2D();
            }
        }

        private ScrollHotspotItem FindNearestNpcHotspot(out float bestDistance)
        {
            bestDistance = float.MaxValue;
            if (playerController == null)
            {
                return activeHotspot;
            }

            Vector3 pPos = playerController.transform.position;
            ScrollHotspotItem best = null;
            for (int i = 0; i < hotspots.Count; i++)
            {
                ScrollHotspotItem hs = hotspots[i];
                if (hs == null || hs.NpcTarget == null)
                {
                    continue;
                }
                float d = Vector3.Distance(pPos, hs.NpcTarget.position);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = hs;
                }
            }
            return best;
        }

        private void ApplyConfigFallbacks()
        {
            if (demoConfig == null)
            {
                return;
            }

            if (scrollMapSprite == null && demoConfig.scrollFullSprite != null)
                scrollMapSprite = demoConfig.scrollFullSprite;
            if ((scrollSliceSprites == null || scrollSliceSprites.Length == 0) && demoConfig.scrollSliceSprites != null && demoConfig.scrollSliceSprites.Length > 0)
                scrollSliceSprites = demoConfig.scrollSliceSprites;
            if (silkGrainTexture == null && demoConfig.silkGrainTexture != null)
                silkGrainTexture = demoConfig.silkGrainTexture;
            if (customChineseFont == null && demoConfig.customChineseFont != null)
                customChineseFont = demoConfig.customChineseFont;

            if (scrollBgmClip == null) scrollBgmClip = demoConfig.scrollBgmClip;
            if (brushDipClip == null) brushDipClip = demoConfig.brushDipClip;
            if (resolveSealClip == null) resolveSealClip = demoConfig.resolveSealClip;
            if (riverAmbience3DClip == null) riverAmbience3DClip = demoConfig.riverAmbience3DClip;
            if (crowdAmbience3DClip == null) crowdAmbience3DClip = demoConfig.crowdAmbience3DClip;

            for (int i = 0; i < hotspots.Count; i++)
            {
                if (hotspots[i] == null) continue;
                Sprite p = (demoConfig.peacefulSprites != null && i < demoConfig.peacefulSprites.Length) ? demoConfig.peacefulSprites[i] : null;
                Sprite d = (demoConfig.originalDetailSprites != null && i < demoConfig.originalDetailSprites.Length) ? demoConfig.originalDetailSprites[i] : null;
                hotspots[i].ApplyArtOverrides(p, d);
            }
        }

        private void SetupInkMaterial()
        {
            if (inkOverlayImage == null) return;

            if (inkMaterialTemplate != null)
            {
                runtimeInkMat = new Material(inkMaterialTemplate);
            }
            else
            {
                Shader shader = Shader.Find("UI/InkWashTransition");
                if (shader != null) runtimeInkMat = new Material(shader);
            }

            if (runtimeInkMat != null)
            {
                inkOverlayImage.material = runtimeInkMat;
                runtimeInkMat.SetFloat(ProgressId, 0f);
                runtimeInkMat.SetVector(OriginUVId, new Vector4(0.5f, 0.5f, 0f, 0f));
                UpdateInkAspectRatio();
                ApplyOverlayMaskPaletteForStyle();
            }

            inkOverlayImage.raycastTarget = false;
            inkOverlayImage.color = Color.white;
            if (inkOverlayCanvas != null) inkOverlayCanvas.gameObject.SetActive(true);
        }

        private void ApplyOverlayMaskPaletteForStyle()
        {
            if (runtimeInkMat == null) return;
            if (transitionStyle == InkTransitionStyle.SilkCloudMist)
            {
                // 方案2：原画同色暖黄旧绢云气留白（零黑屏）
                runtimeInkMat.SetColor(InkColorId, new Color(0.918f, 0.878f, 0.784f, 1f));  // #EAE0C8
                runtimeInkMat.SetColor(EdgeColorId, new Color(0.650f, 0.590f, 0.490f, 1f));
            }
            else
            {
                // 传统浓墨
                runtimeInkMat.SetColor(InkColorId, new Color(0.1686f, 0.1569f, 0.1490f, 1f)); // #2B2826
                runtimeInkMat.SetColor(EdgeColorId, new Color(0.7216f, 0.6392f, 0.4941f, 1f)); // #B8A37E
            }
        }

        private void SetupSilkMultiplyMaterial()
        {
            if (silkGrainOverlayImage == null) return;

            if (silkMultiplyMaterialTemplate != null)
            {
                runtimeSilkMat = new Material(silkMultiplyMaterialTemplate);
            }
            else
            {
                Shader shader = Shader.Find("UI/SilkMultiplyOverlay");
                if (shader != null) runtimeSilkMat = new Material(shader);
            }

            if (runtimeSilkMat != null)
            {
                silkGrainOverlayImage.material = runtimeSilkMat;
            }
            ApplySilkParameters();
        }

        private void ApplySilkParameters()
        {
            if (silkGrainOverlayImage == null) return;

            if (silkGrainTexture != null)
            {
                silkGrainOverlayImage.texture = silkGrainTexture;
            }
            silkGrainOverlayImage.raycastTarget = false;

            if (runtimeSilkMat != null)
            {
                runtimeSilkMat.SetFloat(SilkIntensityId, silkGrainAlpha);
                silkGrainOverlayImage.color = Color.white;
            }
            else if (silkGrainOverlayImage.material != null && silkGrainOverlayImage.material.HasProperty(SilkIntensityId))
            {
                silkGrainOverlayImage.material.SetFloat(SilkIntensityId, silkGrainAlpha);
                silkGrainOverlayImage.color = Color.white;
            }
            else
            {
                Color c = silkGrainOverlayImage.color;
                c.a = silkGrainAlpha;
                silkGrainOverlayImage.color = c;
            }
        }

        private void SetupInkOutlineMaterial()
        {
            if (inkOutlineQuadRenderer == null) return;

            if (inkOutlineQuadRenderer.sharedMaterial != null)
            {
                runtimeOutlineMat = new Material(inkOutlineQuadRenderer.sharedMaterial);
                inkOutlineQuadRenderer.material = runtimeOutlineMat;
            }
            ApplyInkOutlineParameters();
        }

        private void ApplyInkOutlineParameters()
        {
            if (inkOutlineQuadRenderer == null) return;

            inkOutlineQuadRenderer.enabled = enableInkOutline;
            Material targetMat = runtimeOutlineMat != null ? runtimeOutlineMat : inkOutlineQuadRenderer.sharedMaterial;
            if (targetMat != null)
            {
                if (targetMat.HasProperty(OutlineColorId)) targetMat.SetColor(OutlineColorId, inkOutlineColor);
                if (targetMat.HasProperty(OutlineOpacityId)) targetMat.SetFloat(OutlineOpacityId, enableInkOutline ? inkOutlineOpacity : 0f);
                if (targetMat.HasProperty(OutlineThicknessId)) targetMat.SetFloat(OutlineThicknessId, inkOutlineThickness);
            }
            SetOpticalBridgeParams(0f, 0f, 0f, new Vector2(0.5f, 0.5f));
        }

        private void SetOpticalBridgeParams(float blur, float veil, float outlineEmphasis, Vector2 blurCenterUV)
        {
            if (inkOutlineQuadRenderer == null) return;
            Material targetMat = runtimeOutlineMat != null ? runtimeOutlineMat : inkOutlineQuadRenderer.sharedMaterial;
            if (targetMat == null) return;

            if (targetMat.HasProperty(TransitionBlurId)) targetMat.SetFloat(TransitionBlurId, Mathf.Clamp01(blur));
            if (targetMat.HasProperty(TransitionVeilId)) targetMat.SetFloat(TransitionVeilId, Mathf.Clamp01(veil));
            if (targetMat.HasProperty(OutlineEmphasisId)) targetMat.SetFloat(OutlineEmphasisId, Mathf.Clamp01(outlineEmphasis));
            if (targetMat.HasProperty(BlurCenterUVId)) targetMat.SetVector(BlurCenterUVId, new Vector4(blurCenterUV.x, blurCenterUV.y, 0f, 0f));
        }

        private void ApplyScrollMedia()
        {
            if (scrollMapViewer != null)
            {
                scrollMapViewer.ApplyScrollSlices(scrollSliceSprites, scrollMapSprite);
            }
        }

        private void ApplyAudioOverrides()
        {
            if (audioController != null)
            {
                audioController.ApplyClipOverrides(
                    scrollBgmClip, brushDipClip, resolveSealClip, riverAmbience3DClip, crowdAmbience3DClip);
            }
        }

        private void UpdateInkAspectRatio()
        {
            if (runtimeInkMat != null && Screen.height > 0)
            {
                runtimeInkMat.SetFloat(AspectRatioId, (float)Screen.width / Screen.height);
            }
        }

        private void WireListeners()
        {
            for (int i = 0; i < hotspots.Count; i++)
            {
                if (hotspots[i] != null) hotspots[i].Clicked += SelectHotspot;
            }

            if (scrollMapViewer != null) scrollMapViewer.BackgroundClicked += CloseInfoCard;
            if (enterButton != null) enterButton.onClick.AddListener(HandleEnterButtonClicked);
            if (closeCardButton != null) closeCardButton.onClick.AddListener(CloseInfoCard);
            if (openColophonButton != null) openColophonButton.onClick.AddListener(OpenColophonView);
            if (resolveAndExitButton != null) resolveAndExitButton.onClick.AddListener(TriggerResolveAndExit);
            if (exitTo2DButton != null) exitTo2DButton.onClick.AddListener(TriggerExitTo2D);

            if (dialogueAndRefUI != null)
            {
                dialogueAndRefUI.OnMediationFinished += HandleMediationFinished;
                dialogueAndRefUI.OnDialogueClosedByPlayer += HandleDialogueClosedByPlayer;
                dialogueAndRefUI.OnColophonContinueRequested += HandleColophonContinue;
                dialogueAndRefUI.OnColophonReplayRequested += ResetDemo;
                dialogueAndRefUI.OnSealStamped += HandleSealSound;
            }
        }

        private void UnwireListeners()
        {
            for (int i = 0; i < hotspots.Count; i++)
            {
                if (hotspots[i] != null) hotspots[i].Clicked -= SelectHotspot;
            }

            if (scrollMapViewer != null) scrollMapViewer.BackgroundClicked -= CloseInfoCard;
            if (enterButton != null) enterButton.onClick.RemoveListener(HandleEnterButtonClicked);
            if (closeCardButton != null) closeCardButton.onClick.RemoveListener(CloseInfoCard);
            if (openColophonButton != null) openColophonButton.onClick.RemoveListener(OpenColophonView);
            if (resolveAndExitButton != null) resolveAndExitButton.onClick.RemoveListener(TriggerResolveAndExit);
            if (exitTo2DButton != null) exitTo2DButton.onClick.RemoveListener(TriggerExitTo2D);

            if (dialogueAndRefUI != null)
            {
                dialogueAndRefUI.OnMediationFinished -= HandleMediationFinished;
                dialogueAndRefUI.OnDialogueClosedByPlayer -= HandleDialogueClosedByPlayer;
                dialogueAndRefUI.OnColophonContinueRequested -= HandleColophonContinue;
                dialogueAndRefUI.OnColophonReplayRequested -= ResetDemo;
                dialogueAndRefUI.OnSealStamped -= HandleSealSound;
            }
        }

        private IEnumerator Prewarm3DCameraRoutine()
        {
            if (prewarmDone || camera3D == null)
            {
                yield break;
            }
            prewarmDone = true;

            // Render 2 silent frames underneath the opaque 2D scroll canvas to compile URP/depth/outline shaders upfront
            bool wasEnabled = camera3D.enabled;
            float prevDepth = camera3D.depth;
            camera3D.depth = -20f;
            camera3D.enabled = true;
            yield return null;
            yield return null;
            camera3D.enabled = wasEnabled;
            camera3D.depth = prevDepth;
        }

        private void ApplyInitialMode2DState(bool runOpeningUnroll)
        {
            currentState = TransitionDemoState.Mode2D;
            pendingResolveCurrentHotspot = false;
            idleTimer = 0f;

            SetInkProgress(0f);
            SetInkRaycastBlock(false);

            if (scrollCanvas != null) scrollCanvas.gameObject.SetActive(true);
            if (hud3DCanvas != null) hud3DCanvas.gameObject.SetActive(false);
            if (infoCardRoot != null) infoCardRoot.SetActive(false);
            if (dialogueAndRefUI != null) dialogueAndRefUI.HideAllPanelsImmediate();
            SetCaptionAlpha(0f);

            SwitchCameraRig(use3D: false);

            if (playerController != null)
            {
                playerController.SetControlEnabled(false);
                playerController.SetCursorLocked(false);
            }

            if (scrollMapViewer != null)
            {
                scrollMapViewer.SetViewportBackdropVisible(true);
                scrollMapViewer.SetPortalShaderParams(0f, new Vector2(0.55f, 0.5f), new Vector2(0.5f, 0.5f), 0f, active: false);
                scrollMapViewer.SetInteractionEnabled(true);
                scrollMapViewer.ResetViewImmediate();
            }
            SetOpticalBridgeParams(0f, 0f, 0f, new Vector2(0.5f, 0.5f));
            SetScrollChromeAndMarkersAlpha(1f);

            if (playerController != null)
            {
                playerController.ResetCameraOffsets();
            }

            if (audioController != null)
            {
                audioController.ResetTo2DState();
            }

            RefreshScrollStatusText();

            if (runOpeningUnroll && playOpeningUnroll)
            {
                StartOpeningUnroll();
            }
        }

        private void StartOpeningUnroll()
        {
            if (scrollMapViewer == null) return;
            if (unrollRoutine != null) StopCoroutine(unrollRoutine);
            unrollRoutine = StartCoroutine(OpeningUnrollRoutine());
        }

        private IEnumerator OpeningUnrollRoutine()
        {
            float scale = Mathf.Max(scrollMapViewer.EffectiveMinZoom, 1.08f);
            Vector2 startPos = scrollMapViewer.ComputeAnchoredPositionForNormalizedU(openingStartU, scale);
            Vector2 endPos = scrollMapViewer.ComputeAnchoredPositionForNormalizedU(openingEndU, scale);
            scrollMapViewer.SetTransformImmediate(startPos, scale);

            float elapsed = 0f;
            while (elapsed < openingUnrollDuration)
            {
                if (currentState != TransitionDemoState.Mode2D)
                {
                    unrollRoutine = null;
                    yield break;
                }
                elapsed += Mathf.Min(Time.unscaledDeltaTime, MaxFrameDt);
                float t = Mathf.Clamp01(elapsed / Mathf.Max(0.1f, openingUnrollDuration));
                float eased = Mathf.SmoothStep(0f, 1f, t);
                scrollMapViewer.SetTransformImmediate(Vector2.Lerp(startPos, endPos, eased), scale);
                yield return null;
            }
            scrollMapViewer.SetTransformImmediate(endPos, scale);
            unrollRoutine = null;
        }

        public void SelectHotspot(ScrollHotspotItem hotspot)
        {
            if (currentState != TransitionDemoState.Mode2D || hotspot == null) return;
            if (unrollRoutine != null) { StopCoroutine(unrollRoutine); unrollRoutine = null; }

            selectedHotspot = hotspot;
            if (infoCardRoot != null) infoCardRoot.SetActive(true);
            if (cardTitleText != null) cardTitleText.text = hotspot.IsResolved ? $"{hotspot.Title}（已安）" : hotspot.Title;
            if (cardSubtitleText != null) cardSubtitleText.text = $"{hotspot.Subtitle}  ·  {hotspot.NpcDisplayName}";
            if (cardDescText != null) cardDescText.text = hotspot.IsResolved ? hotspot.PeacefulDescription : hotspot.CrisisDescription;
        }

        public void CloseInfoCard()
        {
            QingmingInputBridge.ClearSelectedUI();
            selectedHotspot = null;
            if (infoCardRoot != null) infoCardRoot.SetActive(false);
        }

        private void HandleEnterButtonClicked()
        {
            QingmingInputBridge.ClearSelectedUI();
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
            if (index < 0 || index >= hotspots.Count || hotspots[index] == null) return;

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

        public void OpenActiveNpcMediation()
        {
            if (!Application.isPlaying || currentState != TransitionDemoState.Mode3D) return;
            ScrollHotspotItem target = activeHotspot != null ? activeHotspot : (hotspots.Count > 0 ? hotspots[0] : null);
            if (target != null)
            {
                OpenMediationForHotspot(target);
            }
        }

        private void OpenMediationForHotspot(ScrollHotspotItem hotspot)
        {
            if (hotspot == null || dialogueAndRefUI == null || currentState != TransitionDemoState.Mode3D) return;

            activeHotspot = hotspot;
            currentState = TransitionDemoState.InDialogue;

            if (playerController != null)
            {
                playerController.SetControlEnabled(false);
                playerController.SetCursorLocked(false);
                if (hotspot.NpcTarget != null)
                {
                    if (focusRoutine != null) StopCoroutine(focusRoutine);
                    focusRoutine = StartCoroutine(playerController.SmoothFocusWorldPoint(hotspot.NpcTarget.position + Vector3.up * 1.35f, 0.40f));
                }
            }

            dialogueAndRefUI.OpenDialogue(hotspot);
        }

        private void HandleDialogueClosedByPlayer()
        {
            if (currentState != TransitionDemoState.InDialogue) return;
            currentState = TransitionDemoState.Mode3D;
            if (playerController != null)
            {
                playerController.SetControlEnabled(true);
                playerController.SetCursorLocked(true);
            }
            RefreshHudHint();
        }

        private void HandleMediationFinished(bool resolved, int finalEmotion, int roundsUsed)
        {
            if (activeHotspot != null)
            {
                activeHotspot.RecordMediationStats(finalEmotion, roundsUsed);
            }
            pendingResolveCurrentHotspot = resolved;
            currentState = TransitionDemoState.Mode3D;
            StartExitTransition();
        }

        public void StartEnterTransition(ScrollHotspotItem hotspot)
        {
            if (hotspot == null || currentState != TransitionDemoState.Mode2D) return;
            if (unrollRoutine != null) { StopCoroutine(unrollRoutine); unrollRoutine = null; }
            if (transitionRoutine != null) StopCoroutine(transitionRoutine);

            activeHotspot = hotspot;
            pendingResolveCurrentHotspot = false;
            transitionRoutine = StartCoroutine(transitionStyle == InkTransitionStyle.PortalMatchCut
                ? Enter3DPortalRoutine(hotspot)
                : Enter3DRoutine(hotspot));
        }

        public void TriggerResolveAndExit()
        {
            QingmingInputBridge.ClearSelectedUI();
            if (currentState != TransitionDemoState.Mode3D && currentState != TransitionDemoState.InDialogue) return;
            if (dialogueAndRefUI != null) dialogueAndRefUI.HideAllPanelsImmediate();
            if (activeHotspot != null) activeHotspot.RecordMediationStats(82, 2);
            pendingResolveCurrentHotspot = true;
            StartExitTransition();
        }

        public void TriggerExitTo2D()
        {
            QingmingInputBridge.ClearSelectedUI();
            if (currentState != TransitionDemoState.Mode3D && currentState != TransitionDemoState.InDialogue) return;
            if (dialogueAndRefUI != null) dialogueAndRefUI.HideAllPanelsImmediate();
            StartExitTransition();
        }

        public void OpenColophonView()
        {
            QingmingInputBridge.ClearSelectedUI();
            if (currentState != TransitionDemoState.Mode2D || dialogueAndRefUI == null) return;
            if (transitionRoutine != null) StopCoroutine(transitionRoutine);
            transitionRoutine = StartCoroutine(PanToColophonRoutine());
        }

        private void HandleColophonContinue()
        {
            currentState = TransitionDemoState.Mode2D;
            if (scrollMapViewer != null) scrollMapViewer.SetInteractionEnabled(true);
            RefreshScrollStatusText();
        }

        private void HandleSealSound()
        {
            if (audioController != null) audioController.PlayResolveSeal();
        }

        private void StartExitTransition()
        {
            if (transitionRoutine != null) StopCoroutine(transitionRoutine);
            transitionRoutine = StartCoroutine(transitionStyle == InkTransitionStyle.PortalMatchCut
                ? ExitTo2DPortalRoutine()
                : ExitTo2DRoutine());
        }

        public void ResetDemo()
        {
            QingmingInputBridge.ClearSelectedUI();
            if (transitionRoutine != null) { StopCoroutine(transitionRoutine); transitionRoutine = null; }
            if (captionRoutine != null) { StopCoroutine(captionRoutine); captionRoutine = null; }
            if (unrollRoutine != null) { StopCoroutine(unrollRoutine); unrollRoutine = null; }
            if (focusRoutine != null) { StopCoroutine(focusRoutine); focusRoutine = null; }

            selectedHotspot = null;
            activeHotspot = null;
            nearestNpcHotspot = null;
            pendingResolveCurrentHotspot = false;

            for (int i = 0; i < hotspots.Count; i++)
            {
                if (hotspots[i] != null) hotspots[i].ResetState();
            }

            ApplyInitialMode2DState(runOpeningUnroll: true);
        }

        private void SetScrollChromeAndMarkersAlpha(float alpha)
        {
            if (scrollChromeCanvasGroup != null)
            {
                scrollChromeCanvasGroup.alpha = Mathf.Clamp01(alpha);
                scrollChromeCanvasGroup.blocksRaycasts = alpha > 0.25f;
            }
            for (int i = 0; i < hotspots.Count; i++)
            {
                if (hotspots[i] != null) hotspots[i].SetMarkerAlpha(alpha);
            }
        }

        /// <summary>
        /// Scheme 3 AAA Upgrade: Continuous zero-black-screen dive with screen-space feathered ink/gold portal,
        /// synchronized 2D+3D radial speed blur, golden Xuan-paper mist veil, and dynamic thick-to-fine brush outlines.
        /// </summary>
        private IEnumerator Enter3DPortalRoutine(ScrollHotspotItem hotspot)
        {
            currentState = TransitionDemoState.Entering3D;
            SetInkProgress(0f);
            SetInkRaycastBlock(true);
            CloseInfoCard();

            if (scrollMapViewer != null)
            {
                scrollMapViewer.SetInteractionEnabled(false);
                scrollMapViewer.SetViewportBackdropVisible(false);
            }

            // Activate live 3D scene immediately underneath, wrapped initially in golden Xuan-paper mist + radial rush + bold brush lines
            if (camera3D != null) camera3D.enabled = true;
            if (listener3D != null) listener3D.enabled = true;
            if (scrollBackdropCamera != null) scrollBackdropCamera.enabled = false;
            if (listener2D != null) listener2D.enabled = false;

            SetOpticalBridgeParams(blur: 0.90f, veil: 0.92f, outlineEmphasis: 1.0f, new Vector2(0.5f, 0.5f));

            Coroutine pushCoroutine = null;
            if (playerController != null)
            {
                playerController.SetControlEnabled(false);
                playerController.TeleportAndAim(hotspot.SpawnPoint, hotspot.LookAtTarget);
                playerController.SetCursorLocked(true);
                pushCoroutine = StartCoroutine(playerController.PlayArrivalPushCoroutine(
                    Mathf.Max(portalEnterDuration + 0.35f, arrivalPushDuration),
                    Mathf.Max(arrivalPushDistance, 2.35f),
                    Mathf.Max(arrivalPitchUpDegrees, 4.2f),
                    new AnimationCurve(new Keyframe(0f, 0f, 0.2f, 1.8f), new Keyframe(1f, 1f, 0.0f, 0f)),
                    startFovOffset: 12.0f,
                    startRollDegrees: 1.6f));
            }

            if (audioController != null)
            {
                audioController.PlayBrushDip();
                audioController.Fade3DAmbience(1.0f, portalEnterDuration);
                audioController.FadeScrollBgm(0.16f, portalEnterDuration);
            }

            Vector2 startPos = scrollMapViewer != null ? scrollMapViewer.CurrentAnchoredPosition : Vector2.zero;
            float startScale = scrollMapViewer != null ? scrollMapViewer.CurrentScale : 1f;
            float targetScale = portalEnterTargetZoom;
            Vector2 targetPos = scrollMapViewer != null
                ? scrollMapViewer.ComputeCenteredAnchoredPosition(hotspot.FocusRect, targetScale)
                : Vector2.zero;
            Vector2 originScrollUV = hotspot.NormalizedScrollUV;

            float elapsed = 0f;
            float safeDur = Mathf.Max(0.6f, portalEnterDuration);
            float openSpan = Mathf.Max(0.2f, portalEnterOpenEndRatio - portalEnterOpenStartRatio);
            bool scrollHidden = false;

            while (elapsed < safeDur)
            {
                elapsed += Mathf.Min(Time.unscaledDeltaTime, MaxFrameDt);
                float t = Mathf.Clamp01(elapsed / safeDur);

                // Fade 2D chrome & hotspot labels smoothly during initial buildup
                SetScrollChromeAndMarkersAlpha(1f - Mathf.Clamp01(t / 0.20f));

                // Smooth continuous accelerating dive for the 2D silk painting
                float diveEased = zoomDiveCurve != null ? zoomDiveCurve.Evaluate(t) : t;
                Vector2 originScreenUV = new Vector2(0.5f, 0.5f);
                if (scrollMapViewer != null && !scrollHidden)
                {
                    scrollMapViewer.SetTransformImmediate(
                        Vector2.LerpUnclamped(startPos, targetPos, diveEased),
                        Mathf.LerpUnclamped(startScale, targetScale, diveEased));
                    originScreenUV = scrollMapViewer.GetTargetScreenUV(hotspot.FocusRect);

                    // Constant-velocity screen-space portal sweep (zero jump-cut snap!)
                    float portalT = Mathf.Clamp01((t - portalEnterOpenStartRatio) / openSpan);
                    float portalEased = Mathf.SmoothStep(0f, 1f, portalT);
                    float diveWarp = Mathf.Sin(Mathf.Clamp01(t / portalEnterOpenEndRatio) * Mathf.PI) * 0.88f;
                    scrollMapViewer.SetPortalShaderParams(portalEased, originScrollUV, originScreenUV, diveWarp, active: true);

                    if (portalT >= 1f)
                    {
                        scrollHidden = true;
                        scrollMapViewer.SetPortalShaderParams(0f, originScrollUV, new Vector2(0.5f, 0.5f), 0f, active: false);
                        scrollMapViewer.SetViewportBackdropVisible(true);
                        SetScrollChromeAndMarkersAlpha(1f);
                        if (scrollCanvas != null) scrollCanvas.gameObject.SetActive(false);
                    }
                }

                // Synchronized 3D Optical Bridge: mist clears, radial blur settles, brush lines refine to silk hairlines
                float settleT = Mathf.Clamp01((t - 0.34f) / 0.66f);
                float smoothSettle = 1f - Mathf.Pow(1f - settleT, 2.4f);
                float bridgeBlur = Mathf.Lerp(0.90f, 0f, smoothSettle);
                float bridgeVeil = Mathf.Lerp(0.92f, 0f, Mathf.Pow(smoothSettle, 0.85f));
                float brushEmphasis = Mathf.Lerp(1.0f, 0f, smoothSettle);
                SetOpticalBridgeParams(bridgeBlur, bridgeVeil, brushEmphasis, originScreenUV);

                yield return null;
            }

            // Guarantee crystal-clear final state
            SetOpticalBridgeParams(0f, 0f, 0f, new Vector2(0.5f, 0.5f));
            if (!scrollHidden)
            {
                if (scrollMapViewer != null)
                {
                    scrollMapViewer.SetPortalShaderParams(0f, originScrollUV, new Vector2(0.5f, 0.5f), 0f, active: false);
                    scrollMapViewer.SetViewportBackdropVisible(true);
                }
                SetScrollChromeAndMarkersAlpha(1f);
                if (scrollCanvas != null) scrollCanvas.gameObject.SetActive(false);
            }

            if (hud3DCanvas != null) hud3DCanvas.gameObject.SetActive(true);
            if (dialogueAndRefUI != null)
            {
                dialogueAndRefUI.HideAllPanelsImmediate();
                dialogueAndRefUI.SetReferenceContent(hotspot);
            }

            RefreshHudHint();
            ShowArrivalCaption(hotspot);

            if (pushCoroutine != null) yield return pushCoroutine;

            SetInkRaycastBlock(false);
            if (playerController != null) playerController.SetControlEnabled(true);
            currentState = TransitionDemoState.Mode3D;
            transitionRoutine = null;
        }

        /// <summary>
        /// Scheme 3 Reverse AAA: 3D view recedes with soft radial blur & golden silk mist while the 2D painting gracefully wraps back inward.
        /// </summary>
        private IEnumerator ExitTo2DPortalRoutine()
        {
            currentState = TransitionDemoState.ExitingTo2D;
            SetInkProgress(0f);
            SetInkRaycastBlock(true);

            if (captionRoutine != null) { StopCoroutine(captionRoutine); captionRoutine = null; }
            SetCaptionAlpha(0f);

            if (hud3DCanvas != null) hud3DCanvas.gameObject.SetActive(false);

            Coroutine pullRoutine = null;
            if (playerController != null)
            {
                playerController.SetControlEnabled(false);
                playerController.SetCursorLocked(false);
                pullRoutine = StartCoroutine(playerController.PlayExitPullBackCoroutine(portalExitDuration, 1.15f, 8.0f));
            }

            if (audioController != null)
            {
                audioController.PlayBrushDip();
                audioController.Fade3DAmbience(0f, portalExitDuration);
                audioController.FadeScrollBgm(1f, portalExitDuration + 0.35f);
            }

            Vector2 originScrollUV = activeHotspot != null ? activeHotspot.NormalizedScrollUV : new Vector2(0.55f, 0.5f);
            float startScale = Mathf.Max(scrollMapViewer != null ? scrollMapViewer.EffectiveMinZoom : 1f, portalExitStartZoom);
            float endScale = Mathf.Max(scrollMapViewer != null ? scrollMapViewer.EffectiveMinZoom : 1f, exitOverviewZoom);
            Vector2 startPos = scrollMapViewer != null && activeHotspot != null
                ? scrollMapViewer.ComputeCenteredAnchoredPosition(activeHotspot.FocusRect, startScale)
                : Vector2.zero;
            Vector2 endPos = scrollMapViewer != null && activeHotspot != null
                ? scrollMapViewer.ComputeCenteredAnchoredPosition(activeHotspot.FocusRect, endScale)
                : Vector2.zero;

            if (scrollMapViewer != null)
            {
                scrollMapViewer.SetInteractionEnabled(false);
                scrollMapViewer.SetViewportBackdropVisible(false);
                scrollMapViewer.SetTransformImmediate(startPos, startScale);
                Vector2 initialScreenUV = activeHotspot != null ? scrollMapViewer.GetTargetScreenUV(activeHotspot.FocusRect) : new Vector2(0.5f, 0.5f);
                scrollMapViewer.SetPortalShaderParams(1f, originScrollUV, initialScreenUV, 0f, active: true);
            }
            SetScrollChromeAndMarkersAlpha(0f);
            if (scrollCanvas != null) scrollCanvas.gameObject.SetActive(true);

            float elapsed = 0f;
            float safeDur = Mathf.Max(0.5f, portalExitDuration);
            float totalDur = safeDur + 0.35f;
            bool disabled3D = false;

            while (elapsed < totalDur)
            {
                elapsed += Mathf.Min(Time.unscaledDeltaTime, MaxFrameDt);
                float sealT = Mathf.Clamp01(elapsed / safeDur);
                float sealEased = Mathf.SmoothStep(0f, 1f, sealT);

                float zoomT = Mathf.Clamp01((elapsed - 0.20f) / Mathf.Max(0.2f, totalDur - 0.20f));
                float zoomEased = Mathf.SmoothStep(0f, 1f, zoomT);

                if (scrollMapViewer != null)
                {
                    scrollMapViewer.SetTransformImmediate(
                        Vector2.Lerp(startPos, endPos, zoomEased),
                        Mathf.Lerp(startScale, endScale, zoomEased));

                    if (!disabled3D)
                    {
                        Vector2 originScreenUV = activeHotspot != null ? scrollMapViewer.GetTargetScreenUV(activeHotspot.FocusRect) : new Vector2(0.5f, 0.5f);
                        float portalProgress = 1f - sealEased;
                        float diveWarp = Mathf.Sin(sealT * Mathf.PI) * 0.42f;
                        scrollMapViewer.SetPortalShaderParams(portalProgress, originScrollUV, originScreenUV, diveWarp, active: true);

                        // Ease 3D optical bridge smoothly UP as 2D painting closes in
                        float rampUp = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(sealT / 0.65f));
                        SetOpticalBridgeParams(rampUp * 0.58f, rampUp * 0.72f, rampUp * 0.90f, originScreenUV);
                    }
                }

                if (!disabled3D && sealT >= 1f)
                {
                    disabled3D = true;
                    SetOpticalBridgeParams(0f, 0f, 0f, new Vector2(0.5f, 0.5f));
                    SwitchCameraRig(use3D: false);
                    if (playerController != null) playerController.ResetCameraOffsets();
                    if (scrollMapViewer != null)
                    {
                        scrollMapViewer.SetPortalShaderParams(0f, originScrollUV, new Vector2(0.5f, 0.5f), 0f, active: false);
                        scrollMapViewer.SetViewportBackdropVisible(true);
                    }
                }

                if (elapsed >= safeDur * 0.80f)
                {
                    float chromeT = Mathf.Clamp01((elapsed - safeDur * 0.80f) / 0.35f);
                    SetScrollChromeAndMarkersAlpha(chromeT);
                }

                yield return null;
            }

            if (pullRoutine != null) StopCoroutine(pullRoutine);
            SetOpticalBridgeParams(0f, 0f, 0f, new Vector2(0.5f, 0.5f));
            if (!disabled3D)
            {
                SwitchCameraRig(use3D: false);
                if (playerController != null) playerController.ResetCameraOffsets();
                if (scrollMapViewer != null)
                {
                    scrollMapViewer.SetPortalShaderParams(0f, originScrollUV, new Vector2(0.5f, 0.5f), 0f, active: false);
                    scrollMapViewer.SetViewportBackdropVisible(true);
                }
            }
            SetScrollChromeAndMarkersAlpha(1f);

            bool justResolved = pendingResolveCurrentHotspot && activeHotspot != null;
            if (justResolved)
            {
                pendingResolveCurrentHotspot = false;
                yield return activeHotspot.PlayPeacefulReveal(peacefulRippleDuration, HandleSealSound);
            }

            RefreshScrollStatusText();

            int resolvedCount = CountResolvedHotspots();
            bool shouldOpenColophon = justResolved && ((singleCaseQuickMode && resolvedCount >= 1) || (resolvedCount >= hotspots.Count && hotspots.Count > 0));
            if (shouldOpenColophon && dialogueAndRefUI != null)
            {
                yield return new WaitForSecondsRealtime(0.45f);
                yield return PanToColophonRoutine();
                yield break;
            }

            if (scrollMapViewer != null) scrollMapViewer.SetInteractionEnabled(true);
            SetInkRaycastBlock(false);
            currentState = TransitionDemoState.Mode2D;
            transitionRoutine = null;
        }

        private IEnumerator Enter3DRoutine(ScrollHotspotItem hotspot)
        {
            ApplyOverlayMaskPaletteForStyle();
            float holdDur = transitionStyle == InkTransitionStyle.SilkCloudMist ? 0.04f : enterInkHoldDuration;
            currentState = TransitionDemoState.Entering3D;
            SetInkRaycastBlock(true);
            CloseInfoCard();

            if (scrollMapViewer != null) scrollMapViewer.SetInteractionEnabled(false);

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

            // Overlapping dive + wet-ink eruption: ink starts erupting at enterInkStartRatio of the dive
            float inkStartTime = enterDiveDuration * enterInkStartRatio;
            float totalCoverPhaseEnd = Mathf.Max(enterDiveDuration, inkStartTime + enterInkCoverDuration);
            bool inkOriginInitialized = false;

            UpdateInkAspectRatio();

            float elapsed = 0f;
            while (elapsed < totalCoverPhaseEnd)
            {
                elapsed += Mathf.Min(Time.unscaledDeltaTime, MaxFrameDt);

                if (scrollMapViewer != null)
                {
                    float diveT = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, enterDiveDuration));
                    float diveEased = zoomDiveCurve != null ? zoomDiveCurve.Evaluate(diveT) : diveT;
                    scrollMapViewer.SetTransformImmediate(
                        Vector2.LerpUnclamped(startPos, targetPos, diveEased),
                        Mathf.LerpUnclamped(startScale, targetScale, diveEased));
                }

                if (elapsed >= inkStartTime)
                {
                    if (!inkOriginInitialized)
                    {
                        inkOriginInitialized = true;
                        Vector2 originUV = scrollMapViewer != null
                            ? scrollMapViewer.GetTargetScreenUV(hotspot.FocusRect)
                            : new Vector2(0.5f, 0.5f);
                        SetInkOrigin(originUV);
                    }
                    float inkT = Mathf.Clamp01((elapsed - inkStartTime) / Mathf.Max(0.01f, enterInkCoverDuration));
                    float inkEased = inkInCurve != null ? inkInCurve.Evaluate(inkT) : inkT;
                    SetInkProgress(inkEased);
                }

                yield return null;
            }
            SetInkProgress(1f);

            // Single-scene zero-hitch swap while screen is 100% covered in ink
            if (scrollCanvas != null) scrollCanvas.gameObject.SetActive(false);
            if (hud3DCanvas != null) hud3DCanvas.gameObject.SetActive(true);
            if (dialogueAndRefUI != null)
            {
                dialogueAndRefUI.HideAllPanelsImmediate();
                dialogueAndRefUI.SetReferenceContent(hotspot);
            }
            SwitchCameraRig(use3D: true);

            if (playerController != null)
            {
                playerController.SetControlEnabled(false);
                playerController.TeleportAndAim(hotspot.SpawnPoint, hotspot.LookAtTarget);
                playerController.SetCursorLocked(true);
            }
            RefreshHudHint();

            if (holdDur > 0f)
            {
                yield return new WaitForSecondsRealtime(holdDur);
            }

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
                revealElapsed += Mathf.Min(Time.unscaledDeltaTime, MaxFrameDt);
                float t = Mathf.Clamp01(revealElapsed / Mathf.Max(0.01f, enterInkRevealDuration));
                float eased = inkOutCurve != null ? inkOutCurve.Evaluate(t) : t;
                SetInkProgress(1f - eased);
                yield return null;
            }
            SetInkProgress(0f);

            if (pushCoroutine != null) yield return pushCoroutine;

            SetInkRaycastBlock(false);
            if (playerController != null) playerController.SetControlEnabled(true);

            currentState = TransitionDemoState.Mode3D;
            transitionRoutine = null;
        }

        private IEnumerator ExitTo2DRoutine()
        {
            ApplyOverlayMaskPaletteForStyle();
            float holdDur = transitionStyle == InkTransitionStyle.SilkCloudMist ? 0.04f : exitInkHoldDuration;
            currentState = TransitionDemoState.ExitingTo2D;
            SetInkRaycastBlock(true);

            if (captionRoutine != null) { StopCoroutine(captionRoutine); captionRoutine = null; }
            SetCaptionAlpha(0f);

            if (playerController != null) playerController.SetControlEnabled(false);

            if (audioController != null)
            {
                audioController.PlayBrushDip();
                audioController.Fade3DAmbience(0f, Mathf.Max(0.2f, exitInkCoverDuration));
                audioController.FadeScrollBgm(1f, Mathf.Max(0.2f, exitInkCoverDuration + exitInkRevealDuration));
            }

            UpdateInkAspectRatio();
            SetInkOrigin(new Vector2(0.5f, 0.5f));

            float coverElapsed = 0f;
            while (coverElapsed < exitInkCoverDuration)
            {
                coverElapsed += Mathf.Min(Time.unscaledDeltaTime, MaxFrameDt);
                float t = Mathf.Clamp01(coverElapsed / Mathf.Max(0.01f, exitInkCoverDuration));
                float eased = inkInCurve != null ? inkInCurve.Evaluate(t) : t;
                SetInkProgress(eased);
                yield return null;
            }
            SetInkProgress(1f);

            if (hud3DCanvas != null) hud3DCanvas.gameObject.SetActive(false);
            if (scrollCanvas != null) scrollCanvas.gameObject.SetActive(true);
            SwitchCameraRig(use3D: false);

            if (playerController != null) playerController.SetCursorLocked(false);

            Vector2 zoomedPos = Vector2.zero;
            float zoomedScale = enterTargetZoom;
            Vector2 overviewPos = Vector2.zero;
            float overviewScale = Mathf.Max(scrollMapViewer != null ? scrollMapViewer.EffectiveMinZoom : 1f, exitOverviewZoom);

            if (scrollMapViewer != null && activeHotspot != null)
            {
                zoomedPos = scrollMapViewer.ComputeCenteredAnchoredPosition(activeHotspot.FocusRect, zoomedScale);
                overviewPos = scrollMapViewer.ComputeCenteredAnchoredPosition(activeHotspot.FocusRect, overviewScale);
                scrollMapViewer.SetTransformImmediate(zoomedPos, zoomedScale);
                SetInkOrigin(scrollMapViewer.GetTargetScreenUV(activeHotspot.FocusRect));
            }

            if (holdDur > 0f)
            {
                yield return new WaitForSecondsRealtime(holdDur);
            }

            float revealElapsed = 0f;
            while (revealElapsed < exitInkRevealDuration)
            {
                revealElapsed += Mathf.Min(Time.unscaledDeltaTime, MaxFrameDt);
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

            bool justResolved = pendingResolveCurrentHotspot && activeHotspot != null;
            if (justResolved)
            {
                pendingResolveCurrentHotspot = false;
                yield return activeHotspot.PlayPeacefulReveal(peacefulRippleDuration, HandleSealSound);
            }

            RefreshScrollStatusText();

            int resolvedCount = CountResolvedHotspots();
            bool shouldOpenColophon = justResolved && ((singleCaseQuickMode && resolvedCount >= 1) || (resolvedCount >= hotspots.Count && hotspots.Count > 0));

            if (shouldOpenColophon && dialogueAndRefUI != null)
            {
                yield return new WaitForSecondsRealtime(0.45f);
                yield return PanToColophonRoutine();
                yield break;
            }

            if (scrollMapViewer != null) scrollMapViewer.SetInteractionEnabled(true);
            SetInkRaycastBlock(false);
            currentState = TransitionDemoState.Mode2D;
            transitionRoutine = null;
        }

        private IEnumerator PanToColophonRoutine()
        {
            currentState = TransitionDemoState.ViewingColophon;
            CloseInfoCard();
            if (scrollMapViewer != null)
            {
                scrollMapViewer.SetInteractionEnabled(false);
                float startScale = scrollMapViewer.CurrentScale;
                float targetScale = Mathf.Max(scrollMapViewer.EffectiveMinZoom, 1.0f);
                Vector2 startPos = scrollMapViewer.CurrentAnchoredPosition;
                Vector2 endPos = scrollMapViewer.ComputeAnchoredPositionForNormalizedU(colophonTargetU, targetScale);

                float dur = 1.45f;
                float elapsed = 0f;
                while (elapsed < dur)
                {
                    elapsed += Mathf.Min(Time.unscaledDeltaTime, MaxFrameDt);
                    float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / dur));
                    scrollMapViewer.SetTransformImmediate(
                        Vector2.Lerp(startPos, endPos, t),
                        Mathf.Lerp(startScale, targetScale, t));
                    yield return null;
                }
                scrollMapViewer.SetTransformImmediate(endPos, targetScale);
            }

            SetInkRaycastBlock(false);
            if (dialogueAndRefUI != null)
            {
                dialogueAndRefUI.ShowColophon(hotspots);
            }
            transitionRoutine = null;
        }

        private int CountResolvedHotspots()
        {
            int count = 0;
            for (int i = 0; i < hotspots.Count; i++)
            {
                if (hotspots[i] != null && hotspots[i].IsResolved) count++;
            }
            return count;
        }

        private void RefreshScrollStatusText()
        {
            if (scrollStatusText == null) return;
            int resolved = CountResolvedHotspots();
            int total = hotspots.Count;
            scrollStatusText.text = resolved >= total && total > 0
                ? $"已平顺 {resolved}/{total} 处  ·  全卷安然"
                : $"已平顺 {resolved}/{total} 处";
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

            if (captionRoutine != null) StopCoroutine(captionRoutine);
            captionRoutine = StartCoroutine(ArrivalCaptionRoutine());
        }

        private IEnumerator ArrivalCaptionRoutine()
        {
            float fadeIn = 0.45f;
            float fadeOut = 0.55f;

            float t = 0f;
            while (t < fadeIn)
            {
                t += Mathf.Min(Time.unscaledDeltaTime, MaxFrameDt);
                SetCaptionAlpha(Mathf.Clamp01(t / fadeIn));
                yield return null;
            }
            SetCaptionAlpha(1f);

            yield return new WaitForSecondsRealtime(captionHoldDuration);

            t = 0f;
            while (t < fadeOut)
            {
                t += Mathf.Min(Time.unscaledDeltaTime, MaxFrameDt);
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
            if (hudHintText == null) return;
            hudHintText.text = "WASD 漫步  |  鼠标 环顾 (按住Alt/按C解锁光标)  |  Tab 真迹对照  |  E 当面调解  |  Shift+E 快速化解  |  Q/Esc 退卷  |  F12 复位";
        }
    }
}
