using System;
using System.Collections;
using UnityEngine;

namespace QingmingTransitionDemo
{
    /// <summary>
    /// Exact structured JSON schema specified in Proposal Section 4.2.
    /// Both the local mock evaluator and future live LLM backends share this exact contract.
    /// </summary>
    [Serializable]
    public class NpcDialogueResponseJson
    {
        public string npc_reply;
        public string emotion_state;
        public int emotion_delta;
        public int resolution_delta;
        public string animation_trigger;
        public string historical_tip_id;
        public bool is_resolved;
    }

    [Serializable]
    public struct StrategyOption
    {
        public string label;
        public string utterance;
        public int emotionDelta;
        public int resolutionDelta;
        public string emotionState;
        public string animationTrigger;
        public string npcReply;

        public StrategyOption(string label, string utterance, int emoDelta, int resDelta, string emoState, string anim, string reply)
        {
            this.label = label;
            this.utterance = utterance;
            this.emotionDelta = emoDelta;
            this.resolutionDelta = resDelta;
            this.emotionState = emoState;
            this.animationTrigger = anim;
            this.npcReply = reply;
        }
    }

    /// <summary>
    /// Local mock LLM dialogue service that emits and parses authentic JSON matching NpcDialogueResponseJson.
    /// Serves both M1 vertical-slice verification and the future offline fallback specified in Proposal Section 5.3.
    /// </summary>
    public static class CrisisDialogueMockService
    {
        /// <summary>
        /// Optional hook for Teammate C to plug in a live LLM HTTP backend returning raw JSON strings.
        /// Args: (hotspotId, playerUtterance) -> raw JSON string matching NpcDialogueResponseJson.
        /// </summary>
        public static Func<string, string, string> CustomJsonBackendOverride;

        public static string GetOpeningLine(string hotspotId)
        {
            switch (hotspotId)
            {
                case "Hotspot_Boat":
                    return "哎哟！汴河水急，这船官粮误了申时交割东家非剥了我的皮不可……你站桥头嚷嚷什么，哪有工夫慢腾腾放桅！";
                case "Hotspot_BridgeTop":
                    return "休得无礼！我家大人奉差过桥，对面那武官马队仗着人多寸步不让，难道要我文官大轿先倒退丢了体面？";
                case "Hotspot_SlopeCart":
                    return "糟了糟了！车上全是贵重瓷器，下坡太陡拽不住了！万一翻了车我一辈子也赔不起呀！";
                default:
                    return "客官来得正好，眼下危急，可有良策？";
            }
        }

        public static StrategyOption[] GetStrategyOptions(string hotspotId)
        {
            if (hotspotId == "Hotspot_Boat")
            {
                return new[]
                {
                    new StrategyOption(
                        "强硬斥责",
                        "少废话！再不放桅撞坏官桥，定拿你问罪！",
                        -20, 0, "defensive_angry", "angry_stomp",
                        "你这小吏好生霸道！风浪这么急，你只管唬人，这缆绳谁来替我稳住？"),
                    new StrategyOption(
                        "先稳人心",
                        "船家莫慌，先保船粮要紧，桥上众人都愿搭把手！",
                        12, 40, "hesitant_to_calm", "nod_and_sigh",
                        "客官倒还知情理……可这船要是误了时辰交割，扣银事小，撞断桅杆翻了船才是倾家荡产！"),
                    new StrategyOption(
                        "礼俗破局",
                        "撞桥赔损远重于延误罚金！快接桥上抛缆稳船，众人合力缓放高桅！",
                        20, 62, "relieved_determined", "bow_salute",
                        "一语点醒！兄弟们快接住桥头缆绳，先稳船身，一二三——缓缓放桅！")
                };
            }

            if (hotspotId == "Hotspot_BridgeTop")
            {
                return new[]
                {
                    new StrategyOption(
                        "强硬喝令",
                        "都在这里堵着像什么话，快给我让开道！",
                        -22, 0, "offended_rigid", "angry_stomp",
                        "好大的口气！自家主子体面岂容你轻言退让？今儿偏不让这半步！"),
                    new StrategyOption(
                        "缓言劝和",
                        "二位皆有要务，不如各退半尺，免得伤了和气。",
                        10, 38, "hesitant_to_calm", "nod_and_sigh",
                        "道理是这么个道理……只是先退一步，旁人怕要笑我府上怯弱失了仪态。"),
                    new StrategyOption(
                        "急公递阶",
                        "桥下漕船危在旦夕！先退一步腾出桥面救船，传出去正是急公好义的美名！",
                        22, 65, "honored_cooperative", "bow_salute",
                        "妙啊！既是为了救桥下危船、解百姓之忧，那我等先退半步便是成全仁义之举！众随从，靠边礼让！")
                };
            }

            // Hotspot_SlopeCart
            return new[]
            {
                new StrategyOption(
                    "催促硬扛",
                    "抓紧缰绳别松手，自己使劲顶住就行了！",
                    -20, 0, "panicked_exhausted", "panic_wave",
                    "我双腿都发抖了，哪还顶得住这一车重货啊！"),
                new StrategyOption(
                    "先安情绪",
                    "别怕！人安货才能保，大家一起帮你稳住车辕！",
                    12, 40, "calming_down", "nod_and_sigh",
                    "多谢客官体恤……只要有人帮着减些下冲力，我便敢听您指挥！"),
                new StrategyOption(
                    "统筹施救",
                    "快向旁摊借木楔垫轮！路边壮汉拉住车尾减重，稳住车辕！",
                    20, 62, "relieved_steady", "relieved_bow",
                    "对对！快拿木楔来！有劳几位壮汉替我拉住车尾——稳住了，稳住了！")
            };
        }

        public static NpcDialogueResponseJson EvaluateTurn(
            string hotspotId,
            string playerUtterance,
            int currentEmotion,
            int currentResolution,
            StrategyOption? explicitOption = null)
        {
            string rawJson;
            if (CustomJsonBackendOverride != null && !explicitOption.HasValue)
            {
                rawJson = CustomJsonBackendOverride(hotspotId, playerUtterance);
            }
            else if (explicitOption.HasValue)
            {
                StrategyOption opt = explicitOption.Value;
                int nextRes = Mathf.Clamp(currentResolution + opt.resolutionDelta, 0, 100);
                NpcDialogueResponseJson response = new NpcDialogueResponseJson
                {
                    npc_reply = opt.npcReply,
                    emotion_state = nextRes >= 100 ? "resolved_peaceful" : opt.emotionState,
                    emotion_delta = opt.emotionDelta,
                    resolution_delta = opt.resolutionDelta,
                    animation_trigger = nextRes >= 100 ? "relieved_bow" : opt.animationTrigger,
                    historical_tip_id = GetTipId(hotspotId),
                    is_resolved = nextRes >= 100
                };
                rawJson = JsonUtility.ToJson(response);
            }
            else
            {
                NpcDialogueResponseJson evaluated = EvaluateFreeText(hotspotId, playerUtterance ?? string.Empty, currentResolution);
                rawJson = JsonUtility.ToJson(evaluated);
            }

            try
            {
                NpcDialogueResponseJson parsed = JsonUtility.FromJson<NpcDialogueResponseJson>(rawJson);
                if (parsed == null)
                {
                    throw new Exception("Parsed JSON was null.");
                }
                return parsed;
            }
            catch
            {
                return new NpcDialogueResponseJson
                {
                    npc_reply = "客官所言甚急，且慢说来，先想个两全法子。",
                    emotion_state = "confused_wait",
                    emotion_delta = 0,
                    resolution_delta = 10,
                    animation_trigger = "nod_and_sigh",
                    historical_tip_id = GetTipId(hotspotId),
                    is_resolved = currentResolution + 10 >= 100
                };
            }
        }

        private static NpcDialogueResponseJson EvaluateFreeText(string hotspotId, string text, int currentResolution)
        {
            string clean = text.Trim();
            int emoDelta = 8;
            int resDelta = 28;
            string emoState = "listening_thoughtful";
            string anim = "nod_and_sigh";
            string reply = "客官说的有些道理，只是眼下仍需更稳妥的法子……";

            bool hostile = ContainsAny(clean, "骂", "滚", "笨", "废话", "拿你", "关起来", "死", "打", "凶");
            bool politeOrEmpathy = ContainsAny(clean, "莫慌", "别怕", "放心", "谅", "帮", "一起", "稳", "体面", "请", "劳驾", "仁义", "美名", "好义");
            bool smartTactic = ContainsAny(clean, "缆绳", "绳", "放桅", "赔", "罚", "救船", "退一步", "让", "礼", "木楔", "垫", "车尾", "减重", "桥");

            if (hostile)
            {
                emoDelta = -22;
                resDelta = 0;
                emoState = "defensive_angry";
                anim = "angry_stomp";
                reply = "你这般呵斥，反叫人手忙脚乱！若无体恤良策，休怪我不听吩咐！";
            }
            else if (smartTactic && politeOrEmpathy)
            {
                emoDelta = 22;
                resDelta = 62;
                emoState = "relieved_cooperative";
                anim = "bow_salute";
                reply = "客官高见！既顾全了情理利害，又指明了救急步骤，我等这就依计而行！";
            }
            else if (smartTactic)
            {
                emoDelta = 12;
                resDelta = 46;
                emoState = "persuaded_acting";
                anim = "nod_and_sigh";
                reply = "此计甚妙，切中要害！只是还要大伙齐心照应，方保万无一失。";
            }
            else if (politeOrEmpathy)
            {
                emoDelta = 15;
                resDelta = 32;
                emoState = "hesitant_to_calm";
                anim = "nod_and_sigh";
                reply = "多谢客官宽慰，心下稍安。若能再给个具体救急主意，我这就照办！";
            }
            else if (string.IsNullOrEmpty(clean))
            {
                emoDelta = -4;
                resDelta = 0;
                emoState = "anxious_waiting";
                anim = "panic_wave";
                reply = "客官倒是快说呀，眼看就要来不及了！";
            }

            int nextRes = Mathf.Clamp(currentResolution + resDelta, 0, 100);
            return new NpcDialogueResponseJson
            {
                npc_reply = reply,
                emotion_state = nextRes >= 100 ? "resolved_peaceful" : emoState,
                emotion_delta = emoDelta,
                resolution_delta = resDelta,
                animation_trigger = nextRes >= 100 ? "relieved_bow" : anim,
                historical_tip_id = GetTipId(hotspotId),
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

        private static string GetTipId(string hotspotId)
        {
            switch (hotspotId)
            {
                case "Hotspot_Boat": return "song_canal_transport_penalty";
                case "Hotspot_BridgeTop": return "song_official_etiquette_yield";
                case "Hotspot_SlopeCart": return "song_slope_cart_wedge_safety";
                default: return "song_rainbow_bridge_general";
            }
        }

        public static string BuildSimulatedVoiceUtterance(string hotspotId, int round)
        {
            StrategyOption[] opts = GetStrategyOptions(hotspotId);
            // Return moderate first, then high-score etiquette tactic to showcase realistic 2-turn resolution
            if (round <= 1)
            {
                return opts[1].utterance;
            }
            return opts[2].utterance;
        }

        public static IEnumerator PlayNpcMicroGesture(Transform npcRoot, string animationTrigger)
        {
            if (npcRoot == null)
            {
                yield break;
            }

            Vector3 basePos = npcRoot.localPosition;
            Quaternion baseRot = npcRoot.localRotation;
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
                    npcRoot.localRotation = baseRot * Quaternion.Euler(0f, shake, shake * 0.4f);
                    npcRoot.localPosition = basePos + Vector3.up * (Mathf.Abs(Mathf.Sin(t * Mathf.PI * 3f)) * 0.08f);
                }
                else if (animationTrigger == "bow_salute" || animationTrigger == "relieved_bow")
                {
                    npcRoot.localRotation = baseRot * Quaternion.Euler(pulse * 16f, 0f, 0f);
                }
                else
                {
                    npcRoot.localRotation = baseRot * Quaternion.Euler(Mathf.Sin(t * Mathf.PI * 2f) * 8f, 0f, 0f);
                }

                yield return null;
            }

            npcRoot.localPosition = basePos;
            npcRoot.localRotation = baseRot;
        }
    }
}
