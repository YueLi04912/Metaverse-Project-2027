using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace QingmingTransitionDemo
{
    /// <summary>
    /// Coordinates the 3D proximity mediation prompt, Tab Original Painting Reference Window,
    /// and face-to-face AI Mediation Dialogue UI driven by <see cref="IAIDialogueService"/>.
    /// Enforces adjacent-turn duplicate detection (zero resolution & excluded from scoring),
    /// 9-field JSON contract clamping, 5s LLM timeout fast-fallback without retries,
    /// and round/emotion termination bounds. Colophon UI lives in <see cref="ColophonController"/>.
    /// </summary>
    public class DialogueAndReferenceUIController : MonoBehaviour
    {
        private const float MaxFrameDt = 1f / 30f;

        [Header("1. 3D 靠近交互提示")]
        [SerializeField] private GameObject interactPromptRoot;
        [SerializeField] private UnityEngine.UI.Text interactPromptText;

        [Header("2. Tab 原画真迹对照窗")]
        [SerializeField] private GameObject referenceWindowRoot;
        [SerializeField] private UnityEngine.UI.Image referenceDetailImage;
        [SerializeField] private UnityEngine.UI.Text referenceTitleText;
        [SerializeField] private UnityEngine.UI.Text referenceTipText;
        [SerializeField] private UnityEngine.UI.Button referenceToggleBtn;

        [Header("3. 高压 AI 调解面板（9 字段 JSON 驱动）")]
        [SerializeField] private GameObject dialoguePanelRoot;
        [SerializeField] private UnityEngine.UI.Text dialogueNpcNameText;
        [SerializeField] private UnityEngine.UI.Text dialogueEmotionStateText;
        [SerializeField] private UnityEngine.UI.Text dialogueRoundText;
        [SerializeField] private UnityEngine.UI.Image emotionBarFill;
        [SerializeField] private UnityEngine.UI.Text emotionValueText;
        [SerializeField] private UnityEngine.UI.Image resolutionBarFill;
        [SerializeField] private UnityEngine.UI.Text resolutionValueText;
        [SerializeField] private UnityEngine.UI.Text dialogueReplyText;
        [SerializeField] private UnityEngine.UI.Text duplicateNoticeText;
        [SerializeField] private UnityEngine.UI.Text dialogueJsonDebugText;
        [SerializeField] private UnityEngine.UI.Button[] strategyButtons;
        [SerializeField] private UnityEngine.UI.Text[] strategyButtonLabels;
        [SerializeField] private UnityEngine.UI.InputField playerInputField;
        [SerializeField] private UnityEngine.UI.Button submitInputButton;
        [SerializeField] private UnityEngine.UI.Button voiceSimButton;
        [SerializeField] private UnityEngine.UI.Text voiceSimLabel;
        [SerializeField] private UnityEngine.UI.Button closeDialogueButton;

        [Header("4. 对话边界参数")]
        [SerializeField] private int initialEmotion = 40;
        [SerializeField] private int maxRounds = 6;
        [SerializeField] private float autoExitDelayOnFinish = 1.45f;

        private IAIDialogueService aiService;
        private bool isDialogueOpen;
        private bool isReferenceOpen;
        private bool isVoiceHolding;
        private bool isAwaitingResponse;
        private ScrollHotspotItem currentHotspot;
        private int currentEmotion = 40;
        private int currentResolution;
        private int currentRound;
        private string lastPlayerUtterance;
        private StrategyOption[] currentOptions;
        private readonly List<DialogueTurnRecord> turnHistory = new List<DialogueTurnRecord>();
        private CancellationTokenSource activeRequestCts;
        private Coroutine turnRoutine;
        private Coroutine gestureRoutine;
        private Coroutine finishDelayRoutine;

        public event Action<CaseSessionRecord> OnMediationFinished;
        public event Action OnDialogueClosedByPlayer;

        public bool IsDialogueOpen => isDialogueOpen;
        public bool IsReferenceOpen => isReferenceOpen;

        private void Awake()
        {
            if (aiService == null)
            {
                aiService = new MockAIDialogueService();
            }
            WireButtons();
            ResetAndHideAll();
        }

        private void OnDestroy()
        {
            UnwireButtons();
            CancelPendingRequest();
        }

        public void SetAIService(IAIDialogueService service)
        {
            aiService = service ?? new MockAIDialogueService();
        }

        private void WireButtons()
        {
            if (referenceToggleBtn != null) referenceToggleBtn.onClick.AddListener(ToggleReferenceWindow);
            if (submitInputButton != null) submitInputButton.onClick.AddListener(HandleSubmitText);
            if (closeDialogueButton != null) closeDialogueButton.onClick.AddListener(CloseDialogueWithoutResolving);
            if (voiceSimButton != null) voiceSimButton.onClick.AddListener(HandleSimulatedVoiceClick);

            if (strategyButtons != null)
            {
                for (int i = 0; i < strategyButtons.Length; i++)
                {
                    int idx = i;
                    if (strategyButtons[i] != null)
                    {
                        strategyButtons[i].onClick.AddListener(() => HandleStrategyClicked(idx));
                    }
                }
            }
        }

        private void UnwireButtons()
        {
            if (referenceToggleBtn != null) referenceToggleBtn.onClick.RemoveListener(ToggleReferenceWindow);
            if (submitInputButton != null) submitInputButton.onClick.RemoveListener(HandleSubmitText);
            if (closeDialogueButton != null) closeDialogueButton.onClick.RemoveListener(CloseDialogueWithoutResolving);
            if (voiceSimButton != null) voiceSimButton.onClick.RemoveListener(HandleSimulatedVoiceClick);
        }

        private void Update()
        {
            if (!isDialogueOpen || isAwaitingResponse)
            {
                return;
            }

            if (QingmingInputBridge.WasSubmitPressed() && playerInputField != null && !string.IsNullOrWhiteSpace(playerInputField.text))
            {
                HandleSubmitText();
                return;
            }

            if (QingmingInputBridge.IsVoiceSimulateHeld())
            {
                if (!isVoiceHolding)
                {
                    isVoiceHolding = true;
                    if (voiceSimLabel != null) voiceSimLabel.text = "松开提交语音…";
                }
            }
            else if (isVoiceHolding && QingmingInputBridge.WasVoiceSimulateReleased())
            {
                isVoiceHolding = false;
                if (voiceSimLabel != null) voiceSimLabel.text = "模拟语音输入 (按住空格)";
                HandleSimulatedVoiceClick();
            }
        }

        public void HideAllPanelsImmediate()
        {
            StopAllPendingCoroutines();
            CancelPendingRequest();
            isDialogueOpen = false;
            isReferenceOpen = false;
            isVoiceHolding = false;
            isAwaitingResponse = false;

            if (interactPromptRoot != null) interactPromptRoot.SetActive(false);
            if (referenceWindowRoot != null) referenceWindowRoot.SetActive(false);
            if (dialoguePanelRoot != null) dialoguePanelRoot.SetActive(false);
        }

        public void ResetAndHideAll()
        {
            HideAllPanelsImmediate();
            currentHotspot = null;
            currentEmotion = initialEmotion;
            currentResolution = 0;
            currentRound = 0;
            lastPlayerUtterance = null;
            turnHistory.Clear();

            if (playerInputField != null) playerInputField.text = string.Empty;
            if (duplicateNoticeText != null) duplicateNoticeText.text = string.Empty;
            if (dialogueJsonDebugText != null) dialogueJsonDebugText.text = string.Empty;
            RefreshBarsAndRound();
        }

        public void UpdateProximityPrompt(bool visible, string npcName)
        {
            if (interactPromptRoot == null)
            {
                return;
            }
            bool show = visible && !isDialogueOpen;
            if (interactPromptRoot.activeSelf != show)
            {
                interactPromptRoot.SetActive(show);
            }
            if (show && interactPromptText != null)
            {
                interactPromptText.text = $"[E] 与「{npcName}」当面调解";
            }
        }

        public void ToggleReferenceWindow()
        {
            QingmingInputBridge.ClearSelectedUI();
            isReferenceOpen = !isReferenceOpen;
            if (referenceWindowRoot != null)
            {
                referenceWindowRoot.SetActive(isReferenceOpen);
            }
        }

        public void SetReferenceContent(ScrollHotspotItem hotspot)
        {
            if (hotspot == null)
            {
                return;
            }
            if (referenceTitleText != null)
            {
                referenceTitleText.text = $"真迹对照 · {hotspot.Title}";
            }
            if (referenceTipText != null)
            {
                referenceTipText.text = hotspot.HistoricalTip;
            }
            if (referenceDetailImage != null && hotspot.OriginalDetailSprite != null)
            {
                referenceDetailImage.sprite = hotspot.OriginalDetailSprite;
            }
        }

        public void OpenDialogue(ScrollHotspotItem hotspot)
        {
            if (hotspot == null)
            {
                return;
            }
            if (aiService == null)
            {
                aiService = new MockAIDialogueService();
            }

            StopAllPendingCoroutines();
            CancelPendingRequest();

            currentHotspot = hotspot;
            currentEmotion = initialEmotion;
            currentResolution = 0;
            currentRound = 0;
            lastPlayerUtterance = null;
            turnHistory.Clear();
            isDialogueOpen = true;
            isVoiceHolding = false;
            isAwaitingResponse = false;

            if (interactPromptRoot != null) interactPromptRoot.SetActive(false);
            if (dialoguePanelRoot != null) dialoguePanelRoot.SetActive(true);
            if (playerInputField != null) playerInputField.text = string.Empty;
            if (duplicateNoticeText != null) duplicateNoticeText.text = string.Empty;
            if (voiceSimLabel != null) voiceSimLabel.text = "模拟语音输入 (按住空格)";

            SetReferenceContent(hotspot);

            currentOptions = aiService.GetStrategyBubbles(hotspot.CaseConfig);
            if (strategyButtons != null && strategyButtonLabels != null)
            {
                for (int i = 0; i < strategyButtons.Length; i++)
                {
                    bool has = currentOptions != null && i < currentOptions.Length;
                    if (strategyButtons[i] != null)
                    {
                        strategyButtons[i].gameObject.SetActive(has);
                        strategyButtons[i].interactable = has;
                    }
                    if (has && i < strategyButtonLabels.Length && strategyButtonLabels[i] != null)
                    {
                        strategyButtonLabels[i].text = $"「{currentOptions[i].label}」\n{currentOptions[i].utterance}";
                    }
                }
            }

            if (dialogueNpcNameText != null)
            {
                dialogueNpcNameText.text = $"{hotspot.NpcDisplayName}  ·  {hotspot.Subtitle}";
            }
            if (dialogueReplyText != null)
            {
                string opening = hotspot.CaseConfig != null && !string.IsNullOrWhiteSpace(hotspot.CaseConfig.openingLine)
                    ? hotspot.CaseConfig.openingLine
                    : "客官来得正好，眼下危急，可有良策？";
                dialogueReplyText.text = opening;
            }
            if (dialogueEmotionStateText != null)
            {
                dialogueEmotionStateText.text = "状态：anxious_tense";
            }
            if (dialogueJsonDebugText != null)
            {
                dialogueJsonDebugText.text =
                    $"IAIDialogueService 已就绪（超时：STT {aiService.Timeouts.sttTimeout:0}s / LLM {aiService.Timeouts.llmTimeout:0}s / TTS {aiService.Timeouts.ttsTimeout:0}s，不重试）";
            }

            SetInputsInteractable(true);
            RefreshBarsAndRound();
        }

        public void CloseDialogueWithoutResolving()
        {
            QingmingInputBridge.ClearSelectedUI();
            if (!isDialogueOpen)
            {
                return;
            }
            StopAllPendingCoroutines();
            CancelPendingRequest();
            isDialogueOpen = false;
            isVoiceHolding = false;
            isAwaitingResponse = false;
            if (dialoguePanelRoot != null) dialoguePanelRoot.SetActive(false);
            OnDialogueClosedByPlayer?.Invoke();
        }

        private void HandleStrategyClicked(int index)
        {
            QingmingInputBridge.ClearSelectedUI();
            if (!isDialogueOpen || isAwaitingResponse || currentHotspot == null || currentOptions == null || index < 0 || index >= currentOptions.Length)
            {
                return;
            }
            SubmitPlayerUtterance(currentOptions[index].utterance);
        }

        private void HandleSubmitText()
        {
            QingmingInputBridge.ClearSelectedUI();
            if (!isDialogueOpen || isAwaitingResponse || currentHotspot == null || playerInputField == null)
            {
                return;
            }
            string text = playerInputField.text;
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }
            playerInputField.text = string.Empty;
            SubmitPlayerUtterance(text);
        }

        private void HandleSimulatedVoiceClick()
        {
            QingmingInputBridge.ClearSelectedUI();
            if (!isDialogueOpen || isAwaitingResponse || currentHotspot == null)
            {
                return;
            }
            string spoken = aiService.BuildSimulatedVoiceUtterance(currentHotspot.CaseConfig, currentRound + 1);
            SubmitPlayerUtterance(spoken);
        }

        private void SubmitPlayerUtterance(string utterance)
        {
            if (turnRoutine != null) StopCoroutine(turnRoutine);
            turnRoutine = StartCoroutine(ProcessTurnCoroutine(utterance));
        }

        private IEnumerator ProcessTurnCoroutine(string utterance)
        {
            isAwaitingResponse = true;
            SetInputsInteractable(false);
            currentRound++;

            string cleanText = (utterance ?? string.Empty).Trim();
            bool isDuplicate = ScoreEvaluator.IsDuplicateOrTooSimilar(lastPlayerUtterance, cleanText);
            bool usedFallback = false;

            if (duplicateNoticeText != null)
            {
                duplicateNoticeText.text = string.Empty;
            }

            CrisisCaseConfig cfg = currentHotspot != null ? currentHotspot.CaseConfig : null;
            DialogueTurnResponse res = null;

            CancelPendingRequest();
            activeRequestCts = new CancellationTokenSource();
            float llmTimeout = aiService.Timeouts.llmTimeout > 0f ? aiService.Timeouts.llmTimeout : 5f;
            Task<DialogueTurnResponse> reqTask = null;

            try
            {
                reqTask = aiService.SendPlayerInput(
                    cfg,
                    cleanText,
                    currentEmotion,
                    currentResolution,
                    currentRound,
                    turnHistory,
                    activeRequestCts.Token);
            }
            catch
            {
                usedFallback = true;
            }

            if (reqTask != null)
            {
                float elapsed = 0f;
                while (!reqTask.IsCompleted && elapsed < llmTimeout)
                {
                    elapsed += Mathf.Min(Time.unscaledDeltaTime, MaxFrameDt);
                    yield return null;
                }

                if (reqTask.IsCompleted && !reqTask.IsFaulted && !reqTask.IsCanceled && reqTask.Result != null)
                {
                    res = reqTask.Result;
                }
                else
                {
                    usedFallback = true;
                    try { activeRequestCts.Cancel(); } catch { }
                }
            }

            if (activeRequestCts != null)
            {
                activeRequestCts.Dispose();
                activeRequestCts = null;
            }

            if (res == null)
            {
                usedFallback = true;
                res = MockAIDialogueService.BuildFallbackTurnResponse(cfg, currentResolution, currentRound);
            }

            res.ClampScores();

            if (isDuplicate)
            {
                // Anti-farming rule: duplicate/near-duplicate adjacent turn yields 0 resolution and is excluded from scoring.
                res.resolution_delta = 0;
                res.is_resolved = false;
                if (duplicateNoticeText != null)
                {
                    duplicateNoticeText.text = "提示：与上一轮措辞相近，本次不计化解进度与评分，请换一种思路劝说。";
                }
            }
            else
            {
                lastPlayerUtterance = cleanText;
                if (usedFallback && duplicateNoticeText != null)
                {
                    duplicateNoticeText.text = "提示：对话服务超时，已快速切换至本地精编应对。";
                }
            }

            turnHistory.Add(new DialogueTurnRecord
            {
                roundIndex = currentRound,
                playerText = cleanText,
                response = res,
                isDuplicate = isDuplicate,
                usedFallback = usedFallback
            });

            currentEmotion = Mathf.Clamp(currentEmotion + res.emotion_delta, 0, 100);
            currentResolution = Mathf.Clamp(currentResolution + res.resolution_delta, 0, 100);

            if (dialogueReplyText != null)
            {
                dialogueReplyText.text = res.npc_reply;
            }
            if (dialogueEmotionStateText != null)
            {
                dialogueEmotionStateText.text = $"状态：{res.emotion_state}";
            }
            if (dialogueJsonDebugText != null)
            {
                string signE = res.emotion_delta >= 0 ? "+" : "";
                string signR = res.resolution_delta >= 0 ? "+" : "";
                string dupTag = isDuplicate ? " [DUP]" : (usedFallback ? " [FALLBACK]" : string.Empty);
                dialogueJsonDebugText.text =
                    $"JSON{dupTag} | emo:{signE}{res.emotion_delta}  res:{signR}{res.resolution_delta}  礼:{res.score_etiquette} 共:{res.score_empathy} 策:{res.score_actionability}  anim:{res.animation_trigger}  resolved:{res.is_resolved}";
            }

            if (currentHotspot != null && currentHotspot.NpcTarget != null)
            {
                if (gestureRoutine != null) StopCoroutine(gestureRoutine);
                gestureRoutine = StartCoroutine(MockAIDialogueService.PlayNpcMicroGesture(
                    currentHotspot.NpcTarget,
                    currentHotspot.NpcBaseLocalPos,
                    currentHotspot.NpcBaseLocalRot,
                    res.animation_trigger));
            }

            RefreshBarsAndRound();

            bool resolved = !isDuplicate && (res.is_resolved || currentResolution >= 100);
            bool failedOut = !resolved && (currentEmotion <= 0 || currentRound >= maxRounds);

            if (resolved || failedOut)
            {
                if (dialogueReplyText != null)
                {
                    dialogueReplyText.text = resolved
                        ? res.npc_reply + "\n（危机已化解！即将退卷见证画作由危转安…）"
                        : res.npc_reply + "\n（本轮暂未平息，即将退卷并在题跋中保留复盘…）";
                }

                CaseSessionRecord sessionRecord = new CaseSessionRecord
                {
                    caseId = cfg != null ? cfg.caseId : (currentHotspot != null ? currentHotspot.HotspotId : string.Empty),
                    caseTitle = cfg != null ? cfg.title : (currentHotspot != null ? currentHotspot.Title : string.Empty),
                    isCompleted = true,
                    isResolved = resolved,
                    endReason = resolved ? "已平息" : "暂未平息",
                    finalEmotion = currentEmotion,
                    finalResolution = currentResolution,
                    roundsUsed = currentRound,
                    turns = new List<DialogueTurnRecord>(turnHistory)
                };

                if (finishDelayRoutine != null) StopCoroutine(finishDelayRoutine);
                finishDelayRoutine = StartCoroutine(FinishMediationAfterDelay(sessionRecord));
            }
            else
            {
                isAwaitingResponse = false;
                SetInputsInteractable(true);
            }

            turnRoutine = null;
        }

        private IEnumerator FinishMediationAfterDelay(CaseSessionRecord sessionRecord)
        {
            yield return new WaitForSecondsRealtime(autoExitDelayOnFinish);
            isDialogueOpen = false;
            isAwaitingResponse = false;
            if (dialoguePanelRoot != null) dialoguePanelRoot.SetActive(false);
            finishDelayRoutine = null;
            OnMediationFinished?.Invoke(sessionRecord);
        }

        private void SetInputsInteractable(bool interactable)
        {
            if (strategyButtons != null)
            {
                for (int i = 0; i < strategyButtons.Length; i++)
                {
                    if (strategyButtons[i] != null) strategyButtons[i].interactable = interactable;
                }
            }
            if (submitInputButton != null) submitInputButton.interactable = interactable;
            if (voiceSimButton != null) voiceSimButton.interactable = interactable;
            if (playerInputField != null) playerInputField.interactable = interactable;
        }

        private void RefreshBarsAndRound()
        {
            if (emotionBarFill != null)
            {
                emotionBarFill.fillAmount = currentEmotion / 100f;
            }
            if (emotionValueText != null)
            {
                emotionValueText.text = $"{currentEmotion}/100";
            }
            if (resolutionBarFill != null)
            {
                resolutionBarFill.fillAmount = currentResolution / 100f;
            }
            if (resolutionValueText != null)
            {
                resolutionValueText.text = $"{currentResolution}/100";
            }
            if (dialogueRoundText != null)
            {
                dialogueRoundText.text = $"第 {Mathf.Min(currentRound + 1, maxRounds)}/{maxRounds} 轮";
            }
        }

        private void CancelPendingRequest()
        {
            if (activeRequestCts != null)
            {
                try { activeRequestCts.Cancel(); } catch { }
                activeRequestCts.Dispose();
                activeRequestCts = null;
            }
        }

        private void StopAllPendingCoroutines()
        {
            if (turnRoutine != null) { StopCoroutine(turnRoutine); turnRoutine = null; }
            if (gestureRoutine != null) { StopCoroutine(gestureRoutine); gestureRoutine = null; }
            if (finishDelayRoutine != null) { StopCoroutine(finishDelayRoutine); finishDelayRoutine = null; }
        }
    }
}
