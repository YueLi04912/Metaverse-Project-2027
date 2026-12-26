using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace QingmingTransitionDemo
{
    /// <summary>
    /// Local playable implementation of <see cref="IAIDialogueService"/> (zero API key required).
    /// Round-trips every turn through <see cref="JsonUtility"/> using the exact 9-field
    /// <see cref="DialogueTurnResponse"/> contract, enforces 0–3 subscores, provides curated
    /// 3-round timeout fallback lines, and formats 80–120 char semi-classical colophon prose
    /// quoting 1–2 authentic player utterances.
    /// </summary>
    public class MockAIDialogueService : IAIDialogueService
    {
        public AITimeoutConfig Timeouts { get; } = AITimeoutConfig.Default;

        public Task<DialogueTurnResponse> SendPlayerInput(
            CrisisCaseConfig caseConfig,
            string playerText,
            int currentEmotion,
            int currentResolution,
            int roundIndex,
            IReadOnlyList<DialogueTurnRecord> history,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            string caseId = caseConfig != null ? caseConfig.caseId : "Boat";
            string text = (playerText ?? string.Empty).Trim();

            DialogueTurnResponse response;
            StrategyOption[] options = GetStrategyBubbles(caseConfig);
            bool matchedPreset = false;
            StrategyOption matchedOpt = default;

            for (int i = 0; i < options.Length; i++)
            {
                if (string.Equals(options[i].utterance.Trim(), text, StringComparison.Ordinal))
                {
                    matchedPreset = true;
                    matchedOpt = options[i];
                    break;
                }
            }

            if (matchedPreset)
            {
                int nextRes = Mathf.Clamp(currentResolution + matchedOpt.resolutionDelta, 0, 100);
                response = new DialogueTurnResponse
                {
                    npc_reply = matchedOpt.npcReply,
                    emotion_state = nextRes >= 100 ? "resolved_peaceful" : matchedOpt.emotionState,
                    emotion_delta = matchedOpt.emotionDelta,
                    score_etiquette = matchedOpt.scoreEtiquette,
                    score_empathy = matchedOpt.scoreEmpathy,
                    score_actionability = matchedOpt.scoreActionability,
                    resolution_delta = matchedOpt.resolutionDelta,
                    animation_trigger = nextRes >= 100 ? "relieved_bow" : matchedOpt.animationTrigger,
                    is_resolved = nextRes >= 100
                };
            }
            else
            {
                response = EvaluateFreeText(caseId, text, currentResolution);
            }

            // Round-trip through Unity JsonUtility to verify live 9-field schema serialization.
            string rawJson = JsonUtility.ToJson(response);
            DialogueTurnResponse parsed = JsonUtility.FromJson<DialogueTurnResponse>(rawJson);
            if (parsed == null)
            {
                parsed = BuildFallbackTurnResponse(caseConfig, currentResolution, roundIndex);
            }
            parsed.ClampScores();
            return Task.FromResult(parsed);
        }

        public Task<string> GenerateColophon(
            ColophonEvaluationResult evaluation,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(BuildDeterministicColophonText(evaluation));
        }

        public StrategyOption[] GetStrategyBubbles(CrisisCaseConfig caseConfig)
        {
            string caseId = caseConfig != null ? caseConfig.caseId : "Boat";
            if (caseId == "Boat")
            {
                return new[]
                {
                    new StrategyOption(
                        "强硬斥责",
                        "少废话！再不放桅撞坏官桥，定拿你问罪！",
                        -20, 0, 0, 0, 0, "defensive_angry", "angry_stomp",
                        "你这小吏好生霸道！风浪这么急，你只管唬人，这缆绳谁来替我稳住？"),
                    new StrategyOption(
                        "先稳人心",
                        "船家莫慌，先保船粮要紧，桥上众人都愿搭把手！",
                        12, 42, 2, 3, 2, "hesitant_to_calm", "nod_and_sigh",
                        "客官倒还知情理……可这船要是误了时辰交割，扣银事小，撞断桅杆翻了船才是倾家荡产！"),
                    new StrategyOption(
                        "礼俗破局",
                        "撞桥赔损远重于延误罚金！快接桥上抛缆稳船，众人合力缓放高桅！",
                        22, 62, 3, 2, 3, "relieved_determined", "bow_salute",
                        "一语点醒！兄弟们快接住桥头缆绳，先稳船身，一二三——缓缓放桅！")
                };
            }

            if (caseId == "BridgeTop")
            {
                return new[]
                {
                    new StrategyOption(
                        "强硬喝令",
                        "都在这里堵着像什么话，快给我让开道！",
                        -22, 0, 0, 0, 0, "offended_rigid", "angry_stomp",
                        "好大的口气！自家主子体面岂容你轻言退让？今儿偏不让这半步！"),
                    new StrategyOption(
                        "缓言劝和",
                        "二位皆有要务，不如各退半尺，免得伤了和气。",
                        12, 40, 2, 2, 2, "hesitant_to_calm", "nod_and_sigh",
                        "道理是这么个道理……只是先退一步，旁人怕要笑我府上怯弱失了仪态。"),
                    new StrategyOption(
                        "急公递阶",
                        "桥下漕船危在旦夕！先退一步腾出桥面救船，传出去正是急公好义的美名！",
                        24, 65, 3, 3, 3, "honored_cooperative", "bow_salute",
                        "妙啊！既是为了救桥下危船、解百姓之忧，那我等先退半步便是成全仁义之举！众随从，靠边礼让！")
                };
            }

            // SlopeCart
            return new[]
            {
                new StrategyOption(
                    "催促硬扛",
                    "抓紧缰绳别松手，自己使劲顶住就行了！",
                    -20, 0, 0, 0, 0, "panicked_exhausted", "panic_wave",
                    "我双腿都发抖了，哪还顶得住这一车重货啊！"),
                new StrategyOption(
                    "先安情绪",
                    "别怕！人安货才能保，大家一起帮你稳住车辕！",
                    14, 42, 2, 3, 2, "calming_down", "nod_and_sigh",
                    "多谢客官体恤……只要有人帮着减些下冲力，我便敢听您指挥！"),
                new StrategyOption(
                    "统筹施救",
                    "快向旁摊借木楔垫轮！路边壮汉拉住车尾减重，稳住车辕！",
                    22, 62, 3, 2, 3, "relieved_steady", "relieved_bow",
                    "对对！快拿木楔来！有劳几位壮汉替我拉住车尾——稳住了，稳住了！")
            };
        }

        public string BuildSimulatedVoiceUtterance(CrisisCaseConfig caseConfig, int nextRound)
        {
            StrategyOption[] opts = GetStrategyBubbles(caseConfig);
            if (opts == null || opts.Length == 0)
            {
                return "诸位莫慌，请听我一言，先稳住局面再图良策。";
            }
            if (nextRound <= 1 && opts.Length > 1)
            {
                return opts[1].utterance;
            }
            return opts[opts.Length - 1].utterance;
        }

        public static DialogueTurnResponse BuildFallbackTurnResponse(
            CrisisCaseConfig caseConfig,
            int currentResolution,
            int roundIndex)
        {
            string line = caseConfig != null
                ? caseConfig.GetFallbackLine(roundIndex)
                : "客官所言甚急，且慢说来，先想个两全法子。";
            int resDelta = 18;
            int nextRes = Mathf.Clamp(currentResolution + resDelta, 0, 100);
            var response = new DialogueTurnResponse
            {
                npc_reply = line,
                emotion_state = nextRes >= 100 ? "resolved_peaceful" : "fallback_calming",
                emotion_delta = 6,
                score_etiquette = 1,
                score_empathy = 1,
                score_actionability = 1,
                resolution_delta = resDelta,
                animation_trigger = nextRes >= 100 ? "relieved_bow" : "nod_and_sigh",
                is_resolved = nextRes >= 100
            };
            response.ClampScores();
            return response;
        }

        public static string BuildDeterministicColophonText(ColophonEvaluationResult eval)
        {
            if (eval == null)
            {
                return "岁在清明，观者初览虹桥遗卷，尚待再入画中平息纷扰。";
            }

            string quoteClause = BuildQuoteClause(eval.selectedPlayerQuotes);
            string rank = string.IsNullOrEmpty(eval.rankLabel) ? "待察" : eval.rankLabel;
            int resolvedCount = 0;
            int totalCases = eval.caseOutcomes != null ? eval.caseOutcomes.Count : 0;
            if (eval.caseOutcomes != null)
            {
                for (int i = 0; i < eval.caseOutcomes.Count; i++)
                {
                    if (eval.caseOutcomes[i] != null && eval.caseOutcomes[i].isResolved)
                    {
                        resolvedCount++;
                    }
                }
            }

            var sb = new StringBuilder();
            if (!eval.anyCaseResolved)
            {
                sb.Append("岁在清明，观者入画探访虹桥危局，虽一时未能平息，然已悉两岸情势。");
                if (!string.IsNullOrEmpty(quoteClause))
                {
                    sb.Append("席间曾言").Append(quoteClause).Append("，惜乎辞气未合礼俗。");
                }
                sb.Append("来日再临汴水，先恤人心、再陈利害，定可化险为夷。评为「").Append(rank).Append("」。");
                return sb.ToString();
            }

            switch (rank)
            {
                case "神品":
                    sb.Append("岁在清明，观者入画从容调度，凡历").Append(totalCases).Append("处而平定").Append(resolvedCount).Append("危。");
                    if (!string.IsNullOrEmpty(quoteClause))
                    {
                        sb.Append("尤以").Append(quoteClause).Append("最得宋人礼法与救急之妙。");
                    }
                    sb.Append("言出而船稳桥清，墨迹由危转安，宛如张择端原笔再续，谨钤「神品」以志。");
                    break;
                case "妙品":
                    sb.Append("岁在清明，观者亲临汴水虹桥，调停").Append(totalCases).Append("案、平息").Append(resolvedCount).Append("处。");
                    if (!string.IsNullOrEmpty(quoteClause))
                    {
                        sb.Append("其间所陈").Append(quoteClause).Append("，缓急得当，切中当事人忧虑。");
                    }
                    sb.Append("虽有小疵，仍见从容气度，长卷复归安和，特赐「妙品」鉴藏印。");
                    break;
                case "逸品":
                    sb.Append("岁在清明，观者入卷斡旋，平定").Append(resolvedCount).Append("处市井危情。");
                    if (!string.IsNullOrEmpty(quoteClause))
                    {
                        sb.Append("席间有云").Append(quoteClause).Append("，虽稍嫌匆促，却已解燃眉之急。");
                    }
                    sb.Append("若能更参宋代漕规与礼让之道，则余韵更佳，姑评「逸品」。");
                    break;
                default:
                    sb.Append("岁在清明，观者初试虹桥调停，虽成").Append(resolvedCount).Append("处，仍多滞碍。");
                    if (!string.IsNullOrEmpty(quoteClause))
                    {
                        sb.Append("所留原话").Append(quoteClause).Append("尚有可琢磨之处。");
                    }
                    sb.Append("建议再阅真迹考据，柔声递阶而行，暂记「待察」。");
                    break;
            }
            return sb.ToString();
        }

        private static string BuildQuoteClause(List<string> quotes)
        {
            if (quotes == null || quotes.Count == 0)
            {
                return string.Empty;
            }
            if (quotes.Count == 1)
            {
                return $"“{quotes[0]}”";
            }
            return $"“{quotes[0]}”“{quotes[1]}”";
        }

        private static DialogueTurnResponse EvaluateFreeText(string caseId, string text, int currentResolution)
        {
            string clean = text.Trim();
            int emoDelta = 8;
            int resDelta = 28;
            int etiquette = 1;
            int empathy = 1;
            int actionability = 1;
            string emoState = "listening_thoughtful";
            string anim = "nod_and_sigh";
            string reply = "客官说的有些道理，只是眼下仍需更稳妥的法子……";

            bool hostile = ContainsAny(clean, "骂", "滚", "笨", "废话", "拿你", "关起来", "死", "打", "凶", "活该");
            bool politeOrEmpathy = ContainsAny(clean, "莫慌", "别怕", "放心", "谅", "帮", "一起", "稳", "体面", "请", "劳驾", "仁义", "美名", "好义", "辛苦", "理解", "别急");
            bool etiquetteCue = ContainsAny(clean, "礼", "体面", "风度", "仁义", "美名", "急公", "官桥", "赔", "罚", "劳驾", "请", "大人", "客官", "先人");
            bool smartTactic = ContainsAny(clean, "缆绳", "绳", "放桅", "赔", "罚", "救船", "退一步", "让", "木楔", "垫", "车尾", "减重", "桥", "合力", "稳住", "缓");

            if (hostile)
            {
                emoDelta = -22;
                resDelta = 0;
                etiquette = 0;
                empathy = 0;
                actionability = 0;
                emoState = "defensive_angry";
                anim = "angry_stomp";
                reply = "你这般呵斥，反叫人手忙脚乱！若无体恤良策，休怪我不听吩咐！";
            }
            else if (smartTactic && politeOrEmpathy)
            {
                emoDelta = 22;
                resDelta = 62;
                etiquette = etiquetteCue ? 3 : 2;
                empathy = 3;
                actionability = 3;
                emoState = "relieved_cooperative";
                anim = "bow_salute";
                reply = "客官高见！既顾全了情理利害，又指明了救急步骤，我等这就依计而行！";
            }
            else if (smartTactic)
            {
                emoDelta = 12;
                resDelta = 46;
                etiquette = etiquetteCue ? 2 : 1;
                empathy = 1;
                actionability = 3;
                emoState = "persuaded_acting";
                anim = "nod_and_sigh";
                reply = "此计甚妙，切中要害！只是还要大伙齐心照应，方保万无一失。";
            }
            else if (politeOrEmpathy)
            {
                emoDelta = 15;
                resDelta = 32;
                etiquette = etiquetteCue ? 2 : 2;
                empathy = 3;
                actionability = 1;
                emoState = "hesitant_to_calm";
                anim = "nod_and_sigh";
                reply = "多谢客官宽慰，心下稍安。若能再给个具体救急主意，我这就照办！";
            }
            else if (string.IsNullOrEmpty(clean))
            {
                emoDelta = -4;
                resDelta = 0;
                etiquette = 0;
                empathy = 0;
                actionability = 0;
                emoState = "anxious_waiting";
                anim = "panic_wave";
                reply = "客官倒是快说呀，眼看就要来不及了！";
            }

            if (caseId == "BridgeTop" && ContainsAny(clean, "救船", "危船", "百姓"))
            {
                etiquette = 3;
                actionability = Mathf.Max(actionability, 3);
            }
            else if (caseId == "SlopeCart" && ContainsAny(clean, "木楔", "垫轮"))
            {
                actionability = 3;
            }
            else if (caseId == "Boat" && ContainsAny(clean, "放桅", "缆绳"))
            {
                actionability = 3;
            }

            int nextRes = Mathf.Clamp(currentResolution + resDelta, 0, 100);
            return new DialogueTurnResponse
            {
                npc_reply = reply,
                emotion_state = nextRes >= 100 ? "resolved_peaceful" : emoState,
                emotion_delta = emoDelta,
                score_etiquette = etiquette,
                score_empathy = empathy,
                score_actionability = actionability,
                resolution_delta = resDelta,
                animation_trigger = nextRes >= 100 ? "relieved_bow" : anim,
                is_resolved = nextRes >= 100
            };
        }

        private static bool ContainsAny(string text, params string[] keywords)
        {
            for (int i = 0; i < keywords.Length; i++)
            {
                if (text.Contains(keywords[i]))
                {
                    return true;
                }
            }
            return false;
        }

        public static IEnumerator PlayNpcMicroGesture(
            Transform npcRoot,
            Vector3 baseLocalPos,
            Quaternion baseLocalRot,
            string animationTrigger)
        {
            if (npcRoot == null)
            {
                yield break;
            }

            float duration = 0.55f;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
                float t = Mathf.Clamp01(elapsed / duration);
                float pulse = Mathf.Sin(t * Mathf.PI);

                if (animationTrigger == "angry_stomp" || animationTrigger == "panic_wave")
                {
                    float shake = Mathf.Sin(t * Mathf.PI * 5f) * (1f - t) * 8f;
                    npcRoot.localRotation = baseLocalRot * Quaternion.Euler(0f, shake, shake * 0.4f);
                    npcRoot.localPosition = baseLocalPos + Vector3.up * (Mathf.Abs(Mathf.Sin(t * Mathf.PI * 3f)) * 0.08f);
                }
                else if (animationTrigger == "bow_salute" || animationTrigger == "relieved_bow")
                {
                    npcRoot.localRotation = baseLocalRot * Quaternion.Euler(pulse * 16f, 0f, 0f);
                }
                else
                {
                    npcRoot.localRotation = baseLocalRot * Quaternion.Euler(Mathf.Sin(t * Mathf.PI * 2f) * 8f, 0f, 0f);
                }

                yield return null;
            }

            npcRoot.localPosition = baseLocalPos;
            npcRoot.localRotation = baseLocalRot;
        }
    }
}
