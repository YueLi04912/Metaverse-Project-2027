using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace QingmingTransitionDemo
{
    /// <summary>
    /// Non-retrying segmented fast-fallback timeouts defined in PROJECT_CONTEXT.md v1.1:
    /// STT 3s -> text/strategy bubbles, LLM 5s -> local 3-round script fallback, TTS 3s -> subtitle-only.
    /// </summary>
    [Serializable]
    public struct AITimeoutConfig
    {
        public float sttTimeout;
        public float llmTimeout;
        public float ttsTimeout;
        public bool allowRetry;

        public static AITimeoutConfig Default => new AITimeoutConfig
        {
            sttTimeout = 3f,
            llmTimeout = 5f,
            ttsTimeout = 3f,
            allowRetry = false
        };
    }

    /// <summary>
    /// Clean integration boundary for Teammate C's real STT / LLM / TTS backend.
    /// Replace <see cref="MockAIDialogueService"/> by passing a custom implementation
    /// into <see cref="ScrollTransitionController.SetAIService"/>.
    /// </summary>
    public interface IAIDialogueService
    {
        AITimeoutConfig Timeouts { get; }

        Task<DialogueTurnResponse> SendPlayerInput(
            CrisisCaseConfig caseConfig,
            string playerText,
            int currentEmotion,
            int currentResolution,
            int roundIndex,
            IReadOnlyList<DialogueTurnRecord> history,
            CancellationToken cancellationToken = default);

        Task<string> GenerateColophon(
            ColophonEvaluationResult evaluation,
            CancellationToken cancellationToken = default);

        StrategyOption[] GetStrategyBubbles(CrisisCaseConfig caseConfig);

        string BuildSimulatedVoiceUtterance(CrisisCaseConfig caseConfig, int nextRound);
    }
}
