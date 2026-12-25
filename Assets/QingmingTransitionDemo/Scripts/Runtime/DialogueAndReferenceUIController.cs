using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace QingmingTransitionDemo
{
    /// <summary>
    /// Coordinates the 3D proximity mediation prompt, Tab Original Painting Reference Window,
    /// M1 High-Stakes Mock JSON Dialogue UI (with Emotion/Resolution bars, 3 strategy bubbles, text input,
    /// and Hold-Space simulated voice input), and Act 6 Vertical Right-to-Left Colophon Evaluation & Export.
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

        [Header("3. 高压 AI 调解面板（JSON 驱动）")]
        [SerializeField] private GameObject dialoguePanelRoot;
        [SerializeField] private UnityEngine.UI.Text dialogueNpcNameText;
        [SerializeField] private UnityEngine.UI.Text dialogueEmotionStateText;
        [SerializeField] private UnityEngine.UI.Text dialogueRoundText;
        [SerializeField] private UnityEngine.UI.Image emotionBarFill;
        [SerializeField] private UnityEngine.UI.Text emotionValueText;
        [SerializeField] private UnityEngine.UI.Image resolutionBarFill;
        [SerializeField] private UnityEngine.UI.Text resolutionValueText;
        [SerializeField] private UnityEngine.UI.Text dialogueReplyText;
        [SerializeField] private UnityEngine.UI.Text dialogueJsonDebugText;
        [SerializeField] private UnityEngine.UI.Button[] strategyButtons;
        [SerializeField] private UnityEngine.UI.Text[] strategyButtonLabels;
        [SerializeField] private UnityEngine.UI.InputField playerInputField;
        [SerializeField] private UnityEngine.UI.Button submitInputButton;
        [SerializeField] private UnityEngine.UI.Button voiceSimButton;
        [SerializeField] private UnityEngine.UI.Text voiceSimLabel;
        [SerializeField] private UnityEngine.UI.Button closeDialogueButton;

        [Header("4. 第六幕：卷尾题跋与鉴藏印面板")]
        [SerializeField] private GameObject colophonPanelRoot;
        [SerializeField] private UnityEngine.UI.Text colophonVerticalText;
        [SerializeField] private GameObject colophonSealRoot;
        [SerializeField] private UnityEngine.UI.Text colophonSealCharText;
        [SerializeField] private UnityEngine.UI.Text colophonSummaryText;
        [SerializeField] private UnityEngine.UI.Text colophonToastText;
        [SerializeField] private UnityEngine.UI.Button saveSouvenirButton;
        [SerializeField] private UnityEngine.UI.Button continueScrollButton;
        [SerializeField] private UnityEngine.UI.Button replayDemoButton;

        [Header("5. 对话参数")]
        [SerializeField] private int initialEmotion = 40;
        [SerializeField] private int maxRounds = 6;
        [SerializeField] private float autoExitDelayOnFinish = 1.45f;

        private bool isDialogueOpen;
        private bool isReferenceOpen;
        private bool isVoiceHolding;
        private ScrollHotspotItem currentHotspot;
        private int currentEmotion = 40;
        private int currentResolution;
        private int currentRound;
        private StrategyOption[] currentOptions;
        private Coroutine gestureRoutine;
        private Coroutine finishDelayRoutine;
        private Coroutine sealPopRoutine;
        private Coroutine toastRoutine;

        public event Action<bool, int, int> OnMediationFinished;
        public event Action OnDialogueClosedByPlayer;
        public event Action OnColophonContinueRequested;
        public event Action OnColophonReplayRequested;
        public event Action OnSealStamped;

        public bool IsDialogueOpen => isDialogueOpen;
        public bool IsReferenceOpen => isReferenceOpen;
        public bool IsColophonOpen => colophonPanelRoot != null && colophonPanelRoot.activeSelf;

        private void Awake()
        {
            WireButtons();
            HideAllPanelsImmediate();
        }

        private void OnDestroy()
        {
            UnwireButtons();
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

            if (saveSouvenirButton != null) saveSouvenirButton.onClick.AddListener(CaptureAndSaveSouvenir);
            if (continueScrollButton != null) continueScrollButton.onClick.AddListener(HandleColophonContinue);
            if (replayDemoButton != null) replayDemoButton.onClick.AddListener(HandleColophonReplay);
        }

        private void UnwireButtons()
        {
            if (referenceToggleBtn != null) referenceToggleBtn.onClick.RemoveListener(ToggleReferenceWindow);
            if (submitInputButton != null) submitInputButton.onClick.RemoveListener(HandleSubmitText);
            if (closeDialogueButton != null) closeDialogueButton.onClick.RemoveListener(CloseDialogueWithoutResolving);
            if (voiceSimButton != null) voiceSimButton.onClick.RemoveListener(HandleSimulatedVoiceClick);

            if (saveSouvenirButton != null) saveSouvenirButton.onClick.RemoveListener(CaptureAndSaveSouvenir);
            if (continueScrollButton != null) continueScrollButton.onClick.RemoveListener(HandleColophonContinue);
            if (replayDemoButton != null) replayDemoButton.onClick.RemoveListener(HandleColophonReplay);
        }

        private void Update()
        {
            if (!isDialogueOpen)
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
                if (voiceSimLabel != null) voiceSimLabel.text = "按住空格模拟语音";
                HandleSimulatedVoiceClick();
            }
        }

        public void HideAllPanelsImmediate()
        {
            StopAllPendingCoroutines();
            isDialogueOpen = false;
            isReferenceOpen = false;
            isVoiceHolding = false;

            if (interactPromptRoot != null) interactPromptRoot.SetActive(false);
            if (referenceWindowRoot != null) referenceWindowRoot.SetActive(false);
            if (dialoguePanelRoot != null) dialoguePanelRoot.SetActive(false);
            if (colophonPanelRoot != null) colophonPanelRoot.SetActive(false);
            if (colophonToastText != null) colophonToastText.text = string.Empty;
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

            if (finishDelayRoutine != null)
            {
                StopCoroutine(finishDelayRoutine);
                finishDelayRoutine = null;
            }

            currentHotspot = hotspot;
            currentEmotion = initialEmotion;
            currentResolution = 0;
            currentRound = 0;
            isDialogueOpen = true;
            isVoiceHolding = false;

            if (interactPromptRoot != null) interactPromptRoot.SetActive(false);
            if (dialoguePanelRoot != null) dialoguePanelRoot.SetActive(true);
            if (playerInputField != null) playerInputField.text = string.Empty;
            if (voiceSimLabel != null) voiceSimLabel.text = "按住空格模拟语音";

            SetReferenceContent(hotspot);

            currentOptions = CrisisDialogueMockService.GetStrategyOptions(hotspot.HotspotId);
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
                dialogueReplyText.text = CrisisDialogueMockService.GetOpeningLine(hotspot.HotspotId);
            }
            if (dialogueEmotionStateText != null)
            {
                dialogueEmotionStateText.text = "状态：anxious_tense";
            }
            if (dialogueJsonDebugText != null)
            {
                dialogueJsonDebugText.text = "JSON 协议已就绪（本地模拟后端，可一键替换真实 LLM）";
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
            if (finishDelayRoutine != null)
            {
                StopCoroutine(finishDelayRoutine);
                finishDelayRoutine = null;
            }
            isDialogueOpen = false;
            isVoiceHolding = false;
            if (dialoguePanelRoot != null) dialoguePanelRoot.SetActive(false);
            OnDialogueClosedByPlayer?.Invoke();
        }

        private void HandleStrategyClicked(int index)
        {
            QingmingInputBridge.ClearSelectedUI();
            if (!isDialogueOpen || currentHotspot == null || currentOptions == null || index < 0 || index >= currentOptions.Length)
            {
                return;
            }

            StrategyOption opt = currentOptions[index];
            ProcessTurn(opt.utterance, opt);
        }

        private void HandleSubmitText()
        {
            QingmingInputBridge.ClearSelectedUI();
            if (!isDialogueOpen || currentHotspot == null || playerInputField == null)
            {
                return;
            }
            string text = playerInputField.text;
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }
            playerInputField.text = string.Empty;
            ProcessTurn(text, null);
        }

        private void HandleSimulatedVoiceClick()
        {
            QingmingInputBridge.ClearSelectedUI();
            if (!isDialogueOpen || currentHotspot == null)
            {
                return;
            }
            string spoken = CrisisDialogueMockService.BuildSimulatedVoiceUtterance(currentHotspot.HotspotId, currentRound + 1);
            ProcessTurn(spoken, null);
        }

        private void ProcessTurn(string utterance, StrategyOption? explicitOpt)
        {
            currentRound++;
            NpcDialogueResponseJson res = CrisisDialogueMockService.EvaluateTurn(
                currentHotspot.HotspotId, utterance, currentEmotion, currentResolution, explicitOpt);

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
                dialogueJsonDebugText.text =
                    $"JSON 驱动 | emo: {signE}{res.emotion_delta}  res: {signR}{res.resolution_delta}  anim: {res.animation_trigger}  resolved: {res.is_resolved}";
            }

            if (currentHotspot.NpcTarget != null)
            {
                if (gestureRoutine != null) StopCoroutine(gestureRoutine);
                gestureRoutine = StartCoroutine(CrisisDialogueMockService.PlayNpcMicroGesture(currentHotspot.NpcTarget, res.animation_trigger));
            }

            RefreshBarsAndRound();

            bool resolved = res.is_resolved || currentResolution >= 100;
            bool failedOut = currentEmotion <= 0 || currentRound >= maxRounds;

            if (resolved || failedOut)
            {
                SetInputsInteractable(false);
                if (dialogueReplyText != null && !resolved && failedOut)
                {
                    dialogueReplyText.text = res.npc_reply + "\n（本轮暂未平息，即将退卷并保留题跋复盘…）";
                }
                else if (dialogueReplyText != null && resolved)
                {
                    dialogueReplyText.text = res.npc_reply + "\n（危机已化解！即将退卷见证画作由危转安…）";
                }

                if (finishDelayRoutine != null) StopCoroutine(finishDelayRoutine);
                finishDelayRoutine = StartCoroutine(FinishMediationAfterDelay(resolved));
            }
        }

        private IEnumerator FinishMediationAfterDelay(bool resolved)
        {
            yield return new WaitForSecondsRealtime(autoExitDelayOnFinish);
            isDialogueOpen = false;
            if (dialoguePanelRoot != null) dialoguePanelRoot.SetActive(false);
            finishDelayRoutine = null;
            OnMediationFinished?.Invoke(resolved, currentEmotion, currentRound);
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

        public void ShowColophon(List<ScrollHotspotItem> hotspots)
        {
            int resolvedCount = 0;
            int totalEmotion = 0;
            int totalRounds = 0;
            List<string> titles = new List<string>();

            if (hotspots != null)
            {
                for (int i = 0; i < hotspots.Count; i++)
                {
                    if (hotspots[i] != null && hotspots[i].IsResolved)
                    {
                        resolvedCount++;
                        totalEmotion += hotspots[i].LastEmotionScore;
                        totalRounds += Mathf.Max(1, hotspots[i].LastRoundsUsed);
                        titles.Add(hotspots[i].Title);
                    }
                }
            }

            string rank = resolvedCount >= 3 ? "神品"
                : resolvedCount == 2 ? "妙品"
                : "逸品";

            string[] phrases;
            if (resolvedCount >= 3)
            {
                phrases = new[]
                {
                    "虹桥遗事卷尾题跋",
                    "观者入画平定三危",
                    "船桅放平漕舟顺渡",
                    "轿马相让桥面有序",
                    "坡车稳驻行商安然",
                    "礼法得宜辞气从容",
                    "岁在清明谨志此卷"
                };
            }
            else if (resolvedCount > 0)
            {
                phrases = new[]
                {
                    "虹桥遗事卷尾题跋",
                    $"入画解危凡{resolvedCount}处",
                    string.Join("与", titles.ToArray()) + "已安",
                    "缓急有度尚可再进",
                    "余处危局待君续写"
                };
            }
            else
            {
                phrases = new[]
                {
                    "虹桥遗事卷尾题跋",
                    "初览长卷暂未平息",
                    "不妨顺应宋人礼俗",
                    "缓言递阶再入画中"
                };
            }

            if (colophonPanelRoot != null)
            {
                colophonPanelRoot.SetActive(true);
            }
            if (colophonVerticalText != null)
            {
                colophonVerticalText.text = ChineseFontHelper.FormatVerticalClassicalText(phrases, 10);
            }
            if (colophonSealCharText != null)
            {
                colophonSealCharText.text = rank;
            }
            if (colophonSummaryText != null)
            {
                int avgEmo = resolvedCount > 0 ? Mathf.RoundToInt((float)totalEmotion / resolvedCount) : 40;
                colophonSummaryText.text = $"已平险情：{resolvedCount}/3   ·   均和情绪：{avgEmo}   ·   累计轮次：{totalRounds}";
            }
            if (colophonToastText != null)
            {
                colophonToastText.text = string.Empty;
            }

            if (colophonSealRoot != null)
            {
                if (sealPopRoutine != null) StopCoroutine(sealPopRoutine);
                sealPopRoutine = StartCoroutine(PopColophonSealRoutine());
            }
        }

        private IEnumerator PopColophonSealRoutine()
        {
            colophonSealRoot.SetActive(true);
            colophonSealRoot.transform.localScale = Vector3.one * 2.1f;
            yield return new WaitForSecondsRealtime(0.22f);
            OnSealStamped?.Invoke();

            float duration = 0.30f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Mathf.Min(Time.unscaledDeltaTime, MaxFrameDt);
                float t = Mathf.Clamp01(elapsed / duration);
                float s = t < 0.65f ? Mathf.Lerp(2.1f, 0.92f, t / 0.65f) : Mathf.Lerp(0.92f, 1.0f, (t - 0.65f) / 0.35f);
                colophonSealRoot.transform.localScale = Vector3.one * s;
                yield return null;
            }
            colophonSealRoot.transform.localScale = Vector3.one;
            sealPopRoutine = null;
        }

        public void HideColophon()
        {
            QingmingInputBridge.ClearSelectedUI();
            if (colophonPanelRoot != null)
            {
                colophonPanelRoot.SetActive(false);
            }
        }

        private void CaptureAndSaveSouvenir()
        {
            QingmingInputBridge.ClearSelectedUI();
            string fileName = $"Qingming_Colophon_{DateTime.Now:yyyyMMdd_HHmmss}.png";
            string fullPath = Path.Combine(Application.persistentDataPath, fileName);
            ScreenCapture.CaptureScreenshot(fullPath);

            if (toastRoutine != null) StopCoroutine(toastRoutine);
            toastRoutine = StartCoroutine(ShowToastRoutine($"已保存纪念长图：{fileName}"));
        }

        private IEnumerator ShowToastRoutine(string message)
        {
            if (colophonToastText != null)
            {
                colophonToastText.text = message;
            }
            yield return new WaitForSecondsRealtime(3.2f);
            if (colophonToastText != null)
            {
                colophonToastText.text = string.Empty;
            }
            toastRoutine = null;
        }

        private void HandleColophonContinue()
        {
            HideColophon();
            OnColophonContinueRequested?.Invoke();
        }

        private void HandleColophonReplay()
        {
            HideColophon();
            OnColophonReplayRequested?.Invoke();
        }

        private void StopAllPendingCoroutines()
        {
            if (gestureRoutine != null) { StopCoroutine(gestureRoutine); gestureRoutine = null; }
            if (finishDelayRoutine != null) { StopCoroutine(finishDelayRoutine); finishDelayRoutine = null; }
            if (sealPopRoutine != null) { StopCoroutine(sealPopRoutine); sealPopRoutine = null; }
            if (toastRoutine != null) { StopCoroutine(toastRoutine); toastRoutine = null; }
        }
    }
}
