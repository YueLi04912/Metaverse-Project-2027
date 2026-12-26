using System;
using System.Collections.Generic;
using UnityEngine;

namespace QingmingTransitionDemo
{
    public enum ExhibitionMode
    {
        /// <summary>单案快玩：化解或结束任一已启用险情后即可直接前往卷尾题跋。</summary>
        SingleCaseQuickPlay,
        /// <summary>全卷通关：完成全部已启用险情后解锁卷尾题跋。</summary>
        FullScrollMode
    }

    /// <summary>
    /// Exact 9-field JSON schema contract shared between the local mock service
    /// and future live LLM backends. Subscores are clamped integers in [0, 3].
    /// </summary>
    [Serializable]
    public class DialogueTurnResponse
    {
        public string npc_reply;
        public string emotion_state;
        public int emotion_delta;
        public int score_etiquette;
        public int score_empathy;
        public int score_actionability;
        public int resolution_delta;
        public string animation_trigger;
        public bool is_resolved;

        public void ClampScores()
        {
            score_etiquette = Mathf.Clamp(score_etiquette, 0, 3);
            score_empathy = Mathf.Clamp(score_empathy, 0, 3);
            score_actionability = Mathf.Clamp(score_actionability, 0, 3);
        }
    }

    [Serializable]
    public struct StrategyOption
    {
        public string label;
        public string utterance;
        public int emotionDelta;
        public int resolutionDelta;
        public int scoreEtiquette;
        public int scoreEmpathy;
        public int scoreActionability;
        public string emotionState;
        public string animationTrigger;
        public string npcReply;

        public StrategyOption(
            string label,
            string utterance,
            int emoDelta,
            int resDelta,
            int etiquette,
            int empathy,
            int actionability,
            string emoState,
            string anim,
            string reply)
        {
            this.label = label;
            this.utterance = utterance;
            this.emotionDelta = emoDelta;
            this.resolutionDelta = resDelta;
            this.scoreEtiquette = etiquette;
            this.scoreEmpathy = empathy;
            this.scoreActionability = actionability;
            this.emotionState = emoState;
            this.animationTrigger = anim;
            this.npcReply = reply;
        }
    }

    [Serializable]
    public class DialogueTurnRecord
    {
        public int roundIndex;
        public string playerText;
        public DialogueTurnResponse response;
        public bool isDuplicate;
        public bool usedFallback;
    }

    [Serializable]
    public class CaseSessionRecord
    {
        public string caseId;
        public string caseTitle;
        public bool isCompleted;
        public bool isResolved;
        public string endReason;
        public int finalEmotion;
        public int finalResolution;
        public int roundsUsed;
        public List<DialogueTurnRecord> turns = new List<DialogueTurnRecord>();
    }

    [Serializable]
    public class CaseOutcomeSummary
    {
        public string caseId;
        public string caseTitle;
        public bool isResolved;
        public int roundsUsed;
        public int etiquetteScore;
        public int strategyScore;
        public int efficiencyScore;
    }

    [Serializable]
    public class ColophonEvaluationResult
    {
        public int etiquetteScore;
        public int strategyScore;
        public int efficiencyScore;
        public int totalScore;
        public string rankLabel;
        public bool isSingleCaseMode;
        public bool anyCaseResolved;
        public List<CaseOutcomeSummary> caseOutcomes = new List<CaseOutcomeSummary>();
        public List<string> selectedPlayerQuotes = new List<string>();
    }
}
