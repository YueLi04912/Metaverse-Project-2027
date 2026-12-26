using UnityEngine;

namespace QingmingTransitionDemo
{
    /// <summary>
    /// Standalone ScriptableObject driving a single modular crisis hotspot
    /// (Boat / BridgeTop / SlopeCart). Toggling <see cref="isEnabled"/> off hides
    /// both its 2D scroll hotspot and 3D conflict vignette/NPC at runtime while
    /// preserving the full loop across the remaining enabled cases.
    /// </summary>
    [CreateAssetMenu(fileName = "Case_New", menuName = "Qingming Demo/Crisis Case Config")]
    public class CrisisCaseConfig : ScriptableObject
    {
        [Header("1. 险情标识与一键裁剪开关")]
        public string caseId = "Boat";
        [Tooltip("取消勾选后，运行时将自动隐藏该案件对应的 2D 热点与 3D 冲突占位，其余案件仍可完整通关。")]
        public bool isEnabled = true;

        [Header("2. 展示文案")]
        public string title = "船桅危悬";
        public string subtitle = "桥下右侧漕船";
        [TextArea(2, 3)] public string briefPrompt = "逆水漕船未及时放桅，眼看就要撞上虹桥拱顶。";
        [TextArea(2, 3)] public string peacefulDescription = "船工齐力放倒高桅，漕船安然穿拱而过。";
        [TextArea(2, 3)] public string historicalTip = "宋代漕运误期要罚扣银钱，但撞损官桥赔责更重；先稳船身再放高桅，方是两全之策。";

        [Header("3. 2D 长卷定位与像素对齐平顺图层")]
        public Vector2 hotspotNormalizedPos = new Vector2(0.70f, 0.42f);
        public Sprite calmLayerSprite;
        [Tooltip("x/y 为相对热点中心的 anchoredPosition 偏移，width/height 为平顺版图层像素宽高，用于与底图严格对齐。")]
        public Rect calmLayerAnchoredRect = new Rect(0f, 0f, 340f, 340f);
        public Sprite originalDetailSprite;

        [Header("4. 3D 场景锚点命名")]
        public string spawnPointName = "Spawn_Boat";
        public string lookTargetName = "Look_Boat";
        public string vignetteRootName = "Boat_Crisis";
        public string npcObjectName = "NPC_BoatCaptain";

        [Header("5. 当事人 NPC 与 5 秒超时本地精编兜底（3 轮）")]
        public string npcName = "焦急的船老大";
        [TextArea(2, 3)] public string openingLine = "哎哟！汴河水急，这船官粮误了申时交割东家非剥了我的皮不可……哪有工夫慢腾腾放桅！";
        [TextArea(2, 3)] public string[] fallbackScriptLines = new string[3];

        public string GetFallbackLine(int roundIndex)
        {
            if (fallbackScriptLines != null && fallbackScriptLines.Length > 0)
            {
                int idx = Mathf.Clamp(roundIndex - 1, 0, fallbackScriptLines.Length - 1);
                if (!string.IsNullOrWhiteSpace(fallbackScriptLines[idx]))
                {
                    return fallbackScriptLines[idx];
                }
            }
            return "客官所言甚急，且慢说来，先想个两全法子。";
        }
    }
}
