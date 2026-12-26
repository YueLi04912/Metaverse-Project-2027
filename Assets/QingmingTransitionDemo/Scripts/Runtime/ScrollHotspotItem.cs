using System;
using System.Collections;
using UnityEngine;

namespace QingmingTransitionDemo
{
    /// <summary>
    /// Represents one interactive crisis hotspot on the 2D scroll (Boat / BridgeTop / SlopeCart),
    /// linking it to its 3D spawn/look/NPC targets, its peaceful ripple-swap sprite layer,
    /// its Tab reference close-up detail, and its counter-scaled vermilion seal & button.
    /// </summary>
    public class ScrollHotspotItem : MonoBehaviour
    {
        private const float MaxFrameDt = 1f / 30f;
        private static readonly int RevealProgressId = Shader.PropertyToID("_RevealProgress");
        private static readonly int PatchScrollUVRectId = Shader.PropertyToID("_PatchScrollUVRect");
        private static readonly int ScrollAspectId = Shader.PropertyToID("_ScrollAspect");

        [Header("模块化案件配置（ScriptableObject）")]
        [SerializeField] private CrisisCaseConfig caseConfig;

        [Header("热点信息")]
        [SerializeField] private string hotspotId = "Hotspot_Boat";
        [SerializeField] private string title = "船桅危悬";
        [SerializeField] private string subtitle = "桥下右侧漕船";
        [SerializeField] private string npcDisplayName = "焦急的船老大";
        [TextArea(2, 3)] [SerializeField] private string crisisDescription = "逆水漕船未及时放桅，眼看就要撞上虹桥拱顶。";
        [TextArea(2, 3)] [SerializeField] private string peacefulDescription = "船工齐力放倒高桅，漕船安然穿拱而过。";
        [TextArea(2, 3)] [SerializeField] private string historicalTip = "宋代漕运误期要罚扣银钱，但撞损官桥赔责更重；先稳船身再放高桅，方是两全之策。";
        [SerializeField] private Vector2 normalizedScrollUV = new Vector2(0.70f, 0.42f);

        [Header("3D 入画出生点、朝向、冲突根与核心当事人")]
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private Transform lookAtTarget;
        [SerializeField] private Transform npcTarget;
        [SerializeField] private GameObject vignetteRoot;

        [Header("可替换素材：平顺版图层、真迹对照图与印章节点")]
        [SerializeField] private Sprite peacefulLayerSprite;
        [SerializeField] private Sprite originalDetailSprite;
        [SerializeField] private UnityEngine.UI.Image peacefulLayerImage;
        [SerializeField] private Material rippleMaterialTemplate;
        [SerializeField] private RectTransform markerOverlayRoot;
        [SerializeField] private CanvasGroup markerCanvasGroup;
        [SerializeField] private UnityEngine.UI.Button hotspotButton;
        [SerializeField] private UnityEngine.UI.Image glowImage;
        [SerializeField] private GameObject sealBadgeRoot;
        [SerializeField] private RectTransform focusRect;

        [Header("热点呼吸动效与缩放补偿")]
        [SerializeField] private float pulseSpeed = 2.4f;
        [SerializeField] private float pulseScaleAmplitude = 0.14f;
        [Range(0.5f, 1.0f)] [SerializeField] private float markerScaleCompensation = 0.85f;

        private Material runtimeRippleMat;
        private bool isResolved;
        private CaseSessionRecord sessionRecord;
        private Coroutine revealRoutine;
        private Vector3 baseGlowScale = Vector3.one;
        private Color baseGlowColor = Color.white;
        private Vector3 npcBaseLocalPos;
        private Quaternion npcBaseLocalRot = Quaternion.identity;
        private bool npcPoseCaptured;
        private int lastEmotionScore = 40;
        private int lastRoundsUsed;

        public event Action<ScrollHotspotItem> Clicked;

        public CrisisCaseConfig CaseConfig => caseConfig;
        public bool IsCaseEnabled => caseConfig == null || caseConfig.isEnabled;
        public bool IsCompleted => sessionRecord != null && sessionRecord.isCompleted;
        public CaseSessionRecord SessionRecord => sessionRecord;
        public GameObject VignetteRoot => vignetteRoot;
        public Vector3 NpcBaseLocalPos => npcBaseLocalPos;
        public Quaternion NpcBaseLocalRot => npcBaseLocalRot;
        public string HotspotId => hotspotId;
        public string Title => title;
        public string Subtitle => subtitle;
        public string NpcDisplayName => npcDisplayName;
        public string CrisisDescription => crisisDescription;
        public string PeacefulDescription => peacefulDescription;
        public string HistoricalTip => historicalTip;
        public Vector2 NormalizedScrollUV => normalizedScrollUV;
        public Transform SpawnPoint => spawnPoint;
        public Transform LookAtTarget => lookAtTarget;
        public Transform NpcTarget => npcTarget != null ? npcTarget : lookAtTarget;
        public Sprite OriginalDetailSprite => originalDetailSprite;
        public Sprite PeacefulLayerSprite => peacefulLayerSprite;
        public UnityEngine.UI.Button HotspotButton => hotspotButton;
        public RectTransform FocusRect => focusRect != null ? focusRect : transform as RectTransform;
        public bool IsResolved => isResolved;
        public int LastEmotionScore => lastEmotionScore;
        public int LastRoundsUsed => lastRoundsUsed;

        private void Awake()
        {
            if (glowImage != null)
            {
                baseGlowScale = glowImage.transform.localScale;
                baseGlowColor = glowImage.color;
            }

            CaptureNpcBasePose();
            SetupRippleMaterial();

            if (hotspotButton != null)
            {
                hotspotButton.onClick.AddListener(HandleClicked);
            }

            ResetState();
        }

        private void CaptureNpcBasePose()
        {
            if (!npcPoseCaptured && NpcTarget != null)
            {
                npcBaseLocalPos = NpcTarget.localPosition;
                npcBaseLocalRot = NpcTarget.localRotation;
                npcPoseCaptured = true;
            }
        }

        public void ResetNpcPoseImmediate()
        {
            if (npcPoseCaptured && NpcTarget != null)
            {
                NpcTarget.localPosition = npcBaseLocalPos;
                NpcTarget.localRotation = npcBaseLocalRot;
            }
        }

        public void ApplyCaseConfig(Transform worldRoot = null)
        {
            if (caseConfig != null)
            {
                hotspotId = string.IsNullOrEmpty(caseConfig.caseId) ? hotspotId : $"Hotspot_{caseConfig.caseId}";
                title = caseConfig.title;
                subtitle = caseConfig.subtitle;
                npcDisplayName = caseConfig.npcName;
                crisisDescription = caseConfig.briefPrompt;
                peacefulDescription = caseConfig.peacefulDescription;
                historicalTip = caseConfig.historicalTip;
                normalizedScrollUV = caseConfig.hotspotNormalizedPos;

                if (caseConfig.calmLayerSprite != null)
                {
                    peacefulLayerSprite = caseConfig.calmLayerSprite;
                }
                if (caseConfig.originalDetailSprite != null)
                {
                    originalDetailSprite = caseConfig.originalDetailSprite;
                }

                if (transform.parent is RectTransform contentRT && contentRT.rect.width > 10f && contentRT.rect.height > 10f)
                {
                    if (transform is RectTransform selfRT)
                    {
                        selfRT.anchoredPosition = new Vector2(
                            (normalizedScrollUV.x - 0.5f) * contentRT.rect.width,
                            (normalizedScrollUV.y - 0.5f) * contentRT.rect.height);
                    }
                }

                if (peacefulLayerImage != null)
                {
                    if (peacefulLayerSprite != null)
                    {
                        peacefulLayerImage.sprite = peacefulLayerSprite;
                    }
                    Rect r = caseConfig.calmLayerAnchoredRect;
                    if (r.width > 1f && r.height > 1f)
                    {
                        RectTransform prt = peacefulLayerImage.rectTransform;
                        prt.anchoredPosition = new Vector2(r.x, r.y);
                        prt.sizeDelta = new Vector2(r.width, r.height);
                    }
                }

                if (worldRoot != null)
                {
                    if (spawnPoint == null && !string.IsNullOrEmpty(caseConfig.spawnPointName))
                        spawnPoint = FindChildRecursive(worldRoot, caseConfig.spawnPointName);
                    if (lookAtTarget == null && !string.IsNullOrEmpty(caseConfig.lookTargetName))
                        lookAtTarget = FindChildRecursive(worldRoot, caseConfig.lookTargetName);
                    if (vignetteRoot == null && !string.IsNullOrEmpty(caseConfig.vignetteRootName))
                    {
                        Transform vt = FindChildRecursive(worldRoot, caseConfig.vignetteRootName);
                        if (vt != null) vignetteRoot = vt.gameObject;
                    }
                    if (npcTarget == null && !string.IsNullOrEmpty(caseConfig.npcObjectName))
                        npcTarget = FindChildRecursive(worldRoot, caseConfig.npcObjectName);
                }

                CaptureNpcBasePose();
                UpdateRippleRectUniforms();
            }

            ApplyCaseEnabledVisibility();
        }

        public void ApplyCaseEnabledVisibility()
        {
            bool enabledState = IsCaseEnabled;
            gameObject.SetActive(enabledState);
            if (vignetteRoot != null)
            {
                vignetteRoot.SetActive(enabledState);
            }
            if (npcTarget != null && npcTarget.gameObject != vignetteRoot)
            {
                npcTarget.gameObject.SetActive(enabledState);
            }
        }

        private static Transform FindChildRecursive(Transform root, string targetName)
        {
            if (root == null || string.IsNullOrEmpty(targetName)) return null;
            if (root.name == targetName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindChildRecursive(root.GetChild(i), targetName);
                if (found != null) return found;
            }
            return null;
        }

        public void RecordSession(CaseSessionRecord record)
        {
            sessionRecord = record;
            if (record != null)
            {
                isResolved = record.isResolved;
                lastEmotionScore = Mathf.Clamp(record.finalEmotion, 0, 100);
                lastRoundsUsed = Mathf.Max(0, record.roundsUsed);
            }
        }

        private void OnValidate()
        {
            if (peacefulLayerImage != null && peacefulLayerSprite != null)
            {
                peacefulLayerImage.sprite = peacefulLayerSprite;
            }
        }

        private void OnDestroy()
        {
            if (hotspotButton != null)
            {
                hotspotButton.onClick.RemoveListener(HandleClicked);
            }

            if (runtimeRippleMat != null)
            {
                Destroy(runtimeRippleMat);
                runtimeRippleMat = null;
            }
        }

        private void Update()
        {
            if (glowImage == null)
            {
                return;
            }

            if (!isResolved)
            {
                float wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * pulseSpeed);
                float scaleFactor = 1f + (wave - 0.5f) * 2f * pulseScaleAmplitude;
                glowImage.transform.localScale = baseGlowScale * scaleFactor;
                Color c = baseGlowColor;
                c.a = Mathf.Lerp(0.55f, 1.0f, wave);
                glowImage.color = c;
            }
            else
            {
                glowImage.transform.localScale = baseGlowScale * 0.85f;
                glowImage.color = new Color(0.76f, 0.62f, 0.36f, 0.30f);
            }
        }

        public void ApplyArtOverrides(Sprite peacefulOverride, Sprite detailOverride)
        {
            if (peacefulOverride != null)
            {
                peacefulLayerSprite = peacefulOverride;
                if (peacefulLayerImage != null)
                {
                    peacefulLayerImage.sprite = peacefulLayerSprite;
                }
            }
            if (detailOverride != null)
            {
                originalDetailSprite = detailOverride;
            }
        }

        public void SetMarkerAlpha(float alpha)
        {
            if (markerCanvasGroup != null)
            {
                markerCanvasGroup.alpha = Mathf.Clamp01(alpha);
                markerCanvasGroup.blocksRaycasts = alpha > 0.25f;
            }
            else if (markerOverlayRoot != null)
            {
                markerOverlayRoot.gameObject.SetActive(alpha > 0.05f);
            }
        }

        public void UpdateMarkerScaleForZoom(float contentScale)
        {
            if (markerOverlayRoot == null)
            {
                return;
            }
            float safeScale = Mathf.Max(1f, contentScale);
            float comp = 1f / Mathf.Pow(safeScale, markerScaleCompensation);
            markerOverlayRoot.localScale = Vector3.one * comp;
        }

        public void RecordMediationStats(int emotionScore, int roundsUsed)
        {
            lastEmotionScore = Mathf.Clamp(emotionScore, 0, 100);
            lastRoundsUsed = Mathf.Max(0, roundsUsed);
        }

        private void SetupRippleMaterial()
        {
            if (peacefulLayerImage == null)
            {
                return;
            }

            if (peacefulLayerSprite != null)
            {
                peacefulLayerImage.sprite = peacefulLayerSprite;
            }

            peacefulLayerImage.raycastTarget = false;

            if (rippleMaterialTemplate != null)
            {
                runtimeRippleMat = new Material(rippleMaterialTemplate);
            }
            else
            {
                Shader shader = Shader.Find("UI/RippleLayerSwap");
                if (shader != null)
                {
                    runtimeRippleMat = new Material(shader);
                }
            }

            if (runtimeRippleMat != null)
            {
                peacefulLayerImage.material = runtimeRippleMat;
                runtimeRippleMat.SetFloat(RevealProgressId, 0f);
                UpdateRippleRectUniforms();
            }
        }

        private void UpdateRippleRectUniforms()
        {
            if (runtimeRippleMat == null || peacefulLayerImage == null)
            {
                return;
            }
            RectTransform patchRT = peacefulLayerImage.rectTransform;
            float patchW = patchRT != null ? patchRT.rect.width : 340f;
            float patchH = patchRT != null ? patchRT.rect.height : 340f;
            float scrollW = 4320f;
            float scrollH = 1080f;
            if (transform.parent is RectTransform contentRT && contentRT.rect.width > 10f && contentRT.rect.height > 10f)
            {
                scrollW = contentRT.rect.width;
                scrollH = contentRT.rect.height;
            }
            runtimeRippleMat.SetVector(PatchScrollUVRectId, new Vector4(
                normalizedScrollUV.x,
                normalizedScrollUV.y,
                patchW / Mathf.Max(scrollW, 1f),
                patchH / Mathf.Max(scrollH, 1f)));
            runtimeRippleMat.SetFloat(ScrollAspectId, scrollW / Mathf.Max(scrollH, 1f));
        }

        private void HandleClicked()
        {
            QingmingInputBridge.ClearSelectedUI();
            Clicked?.Invoke(this);
        }

        public void ResetState()
        {
            if (revealRoutine != null)
            {
                StopCoroutine(revealRoutine);
                revealRoutine = null;
            }

            isResolved = false;
            sessionRecord = null;
            lastEmotionScore = 40;
            lastRoundsUsed = 0;

            ResetNpcPoseImmediate();

            if (peacefulLayerImage != null)
            {
                if (peacefulLayerSprite != null)
                {
                    peacefulLayerImage.sprite = peacefulLayerSprite;
                }
                Color c = peacefulLayerImage.color;
                c.a = 0f;
                peacefulLayerImage.color = c;
                peacefulLayerImage.gameObject.SetActive(true);
            }

            if (runtimeRippleMat != null)
            {
                runtimeRippleMat.SetFloat(RevealProgressId, 0f);
            }

            if (sealBadgeRoot != null)
            {
                sealBadgeRoot.transform.localScale = Vector3.one;
                sealBadgeRoot.SetActive(false);
            }

            if (glowImage != null)
            {
                glowImage.transform.localScale = baseGlowScale;
                glowImage.color = baseGlowColor;
            }

            ApplyCaseEnabledVisibility();
        }

        public void SetResolvedImmediate()
        {
            if (revealRoutine != null)
            {
                StopCoroutine(revealRoutine);
                revealRoutine = null;
            }

            isResolved = true;

            if (peacefulLayerImage != null)
            {
                if (peacefulLayerSprite != null)
                {
                    peacefulLayerImage.sprite = peacefulLayerSprite;
                }
                Color c = peacefulLayerImage.color;
                c.a = 1f;
                peacefulLayerImage.color = c;
            }

            if (runtimeRippleMat != null)
            {
                runtimeRippleMat.SetFloat(RevealProgressId, 1f);
            }

            if (sealBadgeRoot != null)
            {
                sealBadgeRoot.SetActive(true);
                sealBadgeRoot.transform.localScale = Vector3.one;
            }
        }

        public Coroutine PlayPeacefulReveal(float duration, Action onSealStamp = null)
        {
            if (revealRoutine != null)
            {
                StopCoroutine(revealRoutine);
            }
            revealRoutine = StartCoroutine(PeacefulRevealRoutine(Mathf.Max(0.2f, duration), onSealStamp));
            return revealRoutine;
        }

        private IEnumerator PeacefulRevealRoutine(float duration, Action onSealStamp)
        {
            isResolved = true;

            if (peacefulLayerImage != null)
            {
                if (peacefulLayerSprite != null)
                {
                    peacefulLayerImage.sprite = peacefulLayerSprite;
                }
                peacefulLayerImage.gameObject.SetActive(true);
                Color c = peacefulLayerImage.color;
                c.a = 1f;
                peacefulLayerImage.color = c;
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Mathf.Min(Time.unscaledDeltaTime, MaxFrameDt);
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = Mathf.SmoothStep(0f, 1f, t);

                if (runtimeRippleMat != null)
                {
                    runtimeRippleMat.SetFloat(RevealProgressId, eased);
                }
                else if (peacefulLayerImage != null)
                {
                    Color c = peacefulLayerImage.color;
                    c.a = eased;
                    peacefulLayerImage.color = c;
                }
                yield return null;
            }

            if (runtimeRippleMat != null)
            {
                runtimeRippleMat.SetFloat(RevealProgressId, 1f);
            }

            if (sealBadgeRoot != null)
            {
                sealBadgeRoot.SetActive(true);
                onSealStamp?.Invoke();

                float stampDuration = 0.28f;
                float stampElapsed = 0f;
                while (stampElapsed < stampDuration)
                {
                    stampElapsed += Mathf.Min(Time.unscaledDeltaTime, MaxFrameDt);
                    float st = Mathf.Clamp01(stampElapsed / stampDuration);
                    float scale = st < 0.6f
                        ? Mathf.Lerp(1.65f, 0.92f, st / 0.6f)
                        : Mathf.Lerp(0.92f, 1.0f, (st - 0.6f) / 0.4f);
                    sealBadgeRoot.transform.localScale = Vector3.one * scale;
                    yield return null;
                }
                sealBadgeRoot.transform.localScale = Vector3.one;
            }

            revealRoutine = null;
        }
    }
}
