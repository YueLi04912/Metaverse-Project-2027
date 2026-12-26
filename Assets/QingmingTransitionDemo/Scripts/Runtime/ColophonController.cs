using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace QingmingTransitionDemo
{
    /// <summary>
    /// Dedicated controller for the 2D scroll left-tail Colophon panel.
    /// Computes deterministic 3-dimension scores via <see cref="ScoreEvaluator"/>,
    /// pops the vermilion appraisal seal (神品/妙品/逸品/待察), displays semi-classical
    /// review prose quoting 1–2 player utterances, and exports a clean PNG cropped
    /// to the colophon panel's exact screen rect (hiding UI buttons during capture).
    /// </summary>
    public class ColophonController : MonoBehaviour
    {
        private const float MaxFrameDt = 1f / 30f;

        [Header("1. 面板与截取区域")]
        [SerializeField] private GameObject colophonPanelRoot;
        [SerializeField] private RectTransform colophonCaptureRect;

        [Header("2. 评定文本与鉴藏印")]
        [SerializeField] private UnityEngine.UI.Text scoresDetailText;
        [SerializeField] private UnityEngine.UI.Text caseOutcomesText;
        [SerializeField] private UnityEngine.UI.Text colophonReviewText;
        [SerializeField] private GameObject colophonSealRoot;
        [SerializeField] private UnityEngine.UI.Text colophonSealCharText;
        [SerializeField] private UnityEngine.UI.Text colophonToastText;

        [Header("3. 操作按钮与截图时临时隐藏对象")]
        [SerializeField] private UnityEngine.UI.Button saveSouvenirButton;
        [SerializeField] private UnityEngine.UI.Button continueScrollButton;
        [SerializeField] private UnityEngine.UI.Button replayDemoButton;
        [SerializeField] private List<GameObject> hiddenDuringCaptureObjects = new List<GameObject>();

        private IAIDialogueService aiService;
        private bool buttonsWired;
        private bool isOpening;
        private CancellationTokenSource proseCts;
        private Coroutine proseRoutine;
        private Coroutine sealPopRoutine;
        private Coroutine toastRoutine;
        private Coroutine captureRoutine;

        public event Action OnContinueRequested;
        public event Action OnReplayRequested;
        public event Action OnSealStamped;

        public bool IsOpen => colophonPanelRoot != null && colophonPanelRoot.activeSelf;

        private void Awake()
        {
            if (aiService == null)
            {
                aiService = new MockAIDialogueService();
            }
            WireButtons();
            // If Awake fires synchronously from ShowColophon()'s SetActive(true),
            // do NOT hide the panel right back off.
            if (!isOpening)
            {
                HideAndReset();
            }
        }

        private void OnDestroy()
        {
            UnwireButtons();
            CancelPendingProse();
        }

        public void SetAIService(IAIDialogueService service)
        {
            aiService = service ?? new MockAIDialogueService();
        }

        private void WireButtons()
        {
            if (buttonsWired)
            {
                return;
            }
            if (saveSouvenirButton != null) saveSouvenirButton.onClick.AddListener(HandleSaveSouvenirClicked);
            if (continueScrollButton != null) continueScrollButton.onClick.AddListener(HandleContinueClicked);
            if (replayDemoButton != null) replayDemoButton.onClick.AddListener(HandleReplayClicked);
            buttonsWired = true;
        }

        private void UnwireButtons()
        {
            if (!buttonsWired)
            {
                return;
            }
            if (saveSouvenirButton != null) saveSouvenirButton.onClick.RemoveListener(HandleSaveSouvenirClicked);
            if (continueScrollButton != null) continueScrollButton.onClick.RemoveListener(HandleContinueClicked);
            if (replayDemoButton != null) replayDemoButton.onClick.RemoveListener(HandleReplayClicked);
            buttonsWired = false;
        }

        public void ShowColophon(IReadOnlyList<CaseSessionRecord> experiencedCases, ExhibitionMode mode)
        {
            if (aiService == null)
            {
                aiService = new MockAIDialogueService();
            }

            ColophonEvaluationResult eval = ScoreEvaluator.Evaluate(experiencedCases, mode);

            if (colophonPanelRoot != null)
            {
                isOpening = true;
                try
                {
                    colophonPanelRoot.SetActive(true);
                }
                finally
                {
                    isOpening = false;
                }
            }
            WireButtons();

            if (scoresDetailText != null)
            {
                scoresDetailText.text =
                    $"宋代礼俗理解 {eval.etiquetteScore}/10   ·   沟通策略 {eval.strategyScore}/10   ·   化解效率 {eval.efficiencyScore}/10   ·   总分 {eval.totalScore}/30";
            }

            if (caseOutcomesText != null)
            {
                caseOutcomesText.text = BuildCaseOutcomesLine(eval.caseOutcomes);
            }

            if (colophonSealCharText != null)
            {
                colophonSealCharText.text = eval.rankLabel;
            }

            if (colophonReviewText != null)
            {
                // Populate deterministic fallback text immediately, then let AI polish if configured.
                colophonReviewText.text = MockAIDialogueService.BuildDeterministicColophonText(eval);
            }

            if (colophonToastText != null)
            {
                colophonToastText.text = string.Empty;
            }

            if (colophonSealRoot != null)
            {
                if (sealPopRoutine != null) StopCoroutine(sealPopRoutine);
                sealPopRoutine = StartCoroutine(PopSealRoutine());
            }

            CancelPendingProse();
            if (proseRoutine != null) StopCoroutine(proseRoutine);
            proseRoutine = StartCoroutine(FetchColophonProseRoutine(eval));
        }

        public void HideAndReset()
        {
            QingmingInputBridge.ClearSelectedUI();
            CancelPendingProse();
            if (proseRoutine != null) { StopCoroutine(proseRoutine); proseRoutine = null; }
            if (sealPopRoutine != null) { StopCoroutine(sealPopRoutine); sealPopRoutine = null; }
            if (toastRoutine != null) { StopCoroutine(toastRoutine); toastRoutine = null; }
            if (captureRoutine != null) { StopCoroutine(captureRoutine); captureRoutine = null; }

            if (colophonPanelRoot != null) colophonPanelRoot.SetActive(false);
            if (colophonToastText != null) colophonToastText.text = string.Empty;
            if (colophonSealRoot != null) colophonSealRoot.transform.localScale = Vector3.one;
        }

        private IEnumerator FetchColophonProseRoutine(ColophonEvaluationResult eval)
        {
            proseCts = new CancellationTokenSource();
            float timeout = aiService.Timeouts.llmTimeout > 0f ? aiService.Timeouts.llmTimeout : 5f;
            Task<string> task;
            try
            {
                task = aiService.GenerateColophon(eval, proseCts.Token);
            }
            catch
            {
                proseRoutine = null;
                yield break;
            }

            float elapsed = 0f;
            while (!task.IsCompleted && elapsed < timeout)
            {
                elapsed += Mathf.Min(Time.unscaledDeltaTime, MaxFrameDt);
                yield return null;
            }

            if (task.IsCompleted && !task.IsFaulted && !task.IsCanceled && !string.IsNullOrWhiteSpace(task.Result))
            {
                if (colophonReviewText != null)
                {
                    colophonReviewText.text = task.Result;
                }
            }
            else if (!task.IsCompleted)
            {
                proseCts.Cancel();
            }

            proseCts.Dispose();
            proseCts = null;
            proseRoutine = null;
        }

        private IEnumerator PopSealRoutine()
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
                float s = t < 0.65f
                    ? Mathf.Lerp(2.1f, 0.92f, t / 0.65f)
                    : Mathf.Lerp(0.92f, 1.0f, (t - 0.65f) / 0.35f);
                colophonSealRoot.transform.localScale = Vector3.one * s;
                yield return null;
            }
            colophonSealRoot.transform.localScale = Vector3.one;
            sealPopRoutine = null;
        }

        private void HandleSaveSouvenirClicked()
        {
            QingmingInputBridge.ClearSelectedUI();
            if (captureRoutine != null)
            {
                return;
            }
            captureRoutine = StartCoroutine(SaveColophonPngCoroutine());
        }

        private IEnumerator SaveColophonPngCoroutine()
        {
            List<bool> priorActiveStates = new List<bool>(hiddenDuringCaptureObjects.Count);
            for (int i = 0; i < hiddenDuringCaptureObjects.Count; i++)
            {
                GameObject go = hiddenDuringCaptureObjects[i];
                priorActiveStates.Add(go != null && go.activeSelf);
                if (go != null)
                {
                    go.SetActive(false);
                }
            }

            yield return new WaitForEndOfFrame();

            string fullPath = string.Empty;
            string errorMsg = string.Empty;
            Texture2D tex = null;

            try
            {
                Rect screenRect = ComputeClampedScreenRect(colophonCaptureRect);
                int w = Mathf.Max(1, Mathf.RoundToInt(screenRect.width));
                int h = Mathf.Max(1, Mathf.RoundToInt(screenRect.height));

                tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(screenRect.x, screenRect.y, w, h), 0, 0);
                tex.Apply();

                byte[] pngBytes = tex.EncodeToPNG();
                string fileName = $"Qingming_Colophon_{DateTime.Now:yyyyMMdd_HHmmss}.png";
                fullPath = Path.Combine(Application.persistentDataPath, fileName);
                File.WriteAllBytes(fullPath, pngBytes);
            }
            catch (Exception ex)
            {
                errorMsg = ex.Message;
            }
            finally
            {
                if (tex != null)
                {
                    Destroy(tex);
                }
                for (int i = 0; i < hiddenDuringCaptureObjects.Count; i++)
                {
                    GameObject go = hiddenDuringCaptureObjects[i];
                    if (go != null && i < priorActiveStates.Count)
                    {
                        go.SetActive(priorActiveStates[i]);
                    }
                }
            }

            if (string.IsNullOrEmpty(errorMsg) && !string.IsNullOrEmpty(fullPath))
            {
                Debug.Log($"[QingmingDemo] 纪念长图已导出：{fullPath}");
                ShowToast($"已保存纪念长图至：\n{fullPath}");
            }
            else
            {
                Debug.LogError($"[QingmingDemo] 纪念长图导出失败：{errorMsg}");
                ShowToast($"保存失败：{errorMsg}");
            }

            captureRoutine = null;
        }

        private static Rect ComputeClampedScreenRect(RectTransform targetRect)
        {
            if (targetRect == null)
            {
                return new Rect(0f, 0f, Screen.width, Screen.height);
            }

            Canvas canvas = targetRect.GetComponentInParent<Canvas>();
            Camera cam = null;
            if (canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            {
                cam = canvas.rootCanvas.worldCamera;
            }

            Vector3[] corners = new Vector3[4];
            targetRect.GetWorldCorners(corners);

            float minX = float.MaxValue;
            float minY = float.MaxValue;
            float maxX = float.MinValue;
            float maxY = float.MinValue;

            for (int i = 0; i < 4; i++)
            {
                Vector2 sp = cam != null
                    ? RectTransformUtility.WorldToScreenPoint(cam, corners[i])
                    : new Vector2(corners[i].x, corners[i].y);
                if (sp.x < minX) minX = sp.x;
                if (sp.y < minY) minY = sp.y;
                if (sp.x > maxX) maxX = sp.x;
                if (sp.y > maxY) maxY = sp.y;
            }

            minX = Mathf.Clamp(Mathf.Floor(minX), 0f, Screen.width - 1f);
            minY = Mathf.Clamp(Mathf.Floor(minY), 0f, Screen.height - 1f);
            maxX = Mathf.Clamp(Mathf.Ceil(maxX), minX + 1f, Screen.width);
            maxY = Mathf.Clamp(Mathf.Ceil(maxY), minY + 1f, Screen.height);

            return new Rect(minX, minY, maxX - minX, maxY - minY);
        }

        private void ShowToast(string message)
        {
            if (toastRoutine != null) StopCoroutine(toastRoutine);
            toastRoutine = StartCoroutine(ToastRoutine(message));
        }

        private IEnumerator ToastRoutine(string message)
        {
            if (colophonToastText != null)
            {
                colophonToastText.text = message;
            }
            yield return new WaitForSecondsRealtime(6.0f);
            if (colophonToastText != null)
            {
                colophonToastText.text = string.Empty;
            }
            toastRoutine = null;
        }

        private static string BuildCaseOutcomesLine(List<CaseOutcomeSummary> outcomes)
        {
            if (outcomes == null || outcomes.Count == 0)
            {
                return "暂未体验险情案卷";
            }
            var sb = new StringBuilder();
            for (int i = 0; i < outcomes.Count; i++)
            {
                CaseOutcomeSummary o = outcomes[i];
                if (o == null) continue;
                if (sb.Length > 0) sb.Append("   ·   ");
                string status = o.isResolved ? "已平息" : "暂未平息";
                sb.Append($"{o.caseTitle}（{status} / {o.roundsUsed}轮）");
            }
            return sb.ToString();
        }

        private void HandleContinueClicked()
        {
            HideAndReset();
            OnContinueRequested?.Invoke();
        }

        private void HandleReplayClicked()
        {
            HideAndReset();
            OnReplayRequested?.Invoke();
        }

        private void CancelPendingProse()
        {
            if (proseCts != null)
            {
                try { proseCts.Cancel(); } catch { }
                proseCts.Dispose();
                proseCts = null;
            }
        }
    }
}
