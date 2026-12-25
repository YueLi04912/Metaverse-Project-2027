using UnityEngine;

namespace QingmingTransitionDemo
{
    /// <summary>
    /// Safely resolves a CJK-capable OS dynamic font at runtime (avoiding missing Chinese glyphs / tofu boxes)
    /// and falls back cleanly to Unity's built-in LegacyRuntime.ttf.
    /// </summary>
    public static class ChineseFontHelper
    {
        private static readonly string[] PreferredOSFonts =
        {
            "Microsoft YaHei UI",
            "Microsoft YaHei",
            "SimSun",
            "SimHei",
            "PingFang SC",
            "Hiragino Sans GB",
            "Noto Sans CJK SC",
            "Source Han Sans SC",
            "Arial"
        };

        private static Font cachedOSFont;

        public static Font GetSafeChineseFont(Font customOverride = null)
        {
            if (customOverride != null)
            {
                return customOverride;
            }

            if (cachedOSFont != null)
            {
                return cachedOSFont;
            }

            try
            {
                cachedOSFont = Font.CreateDynamicFontFromOSFont(PreferredOSFonts, 32);
            }
            catch
            {
                cachedOSFont = null;
            }

            if (cachedOSFont == null)
            {
                cachedOSFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                Debug.LogWarning("[QingmingDemo] 未在当前系统找到中文字体，已回退至 LegacyRuntime.ttf；如需完美中文显示请在 DemoController 的 Custom Chinese Font 槽位拖入中文字体资产。");
            }

            return cachedOSFont;
        }

        public static void ApplyFontToHierarchy(GameObject root, Font customOverride = null)
        {
            if (root == null)
            {
                return;
            }

            Font font = GetSafeChineseFont(customOverride);
            if (font == null)
            {
                return;
            }

            UnityEngine.UI.Text[] texts = root.GetComponentsInChildren<UnityEngine.UI.Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                if (texts[i] != null)
                {
                    texts[i].font = font;
                }
            }
        }
    }

    /// <summary>
    /// Applies a safe CJK font to all child UnityEngine.UI.Text elements on Awake.
    /// </summary>
    public class ChineseSafeFontApplier : MonoBehaviour
    {
        [Header("可选：自定义中文字体资产（留空则自动调用系统安全中文字体）")]
        [SerializeField] private Font customChineseFont;

        [Header("要批量应用字体的根 Canvas（留空则仅作用于当前对象层级）")]
        [SerializeField] private GameObject[] targetRoots;

        private void Awake()
        {
            Apply(customChineseFont);
        }

        public void Apply(Font overrideFont)
        {
            if (overrideFont != null)
            {
                customChineseFont = overrideFont;
            }

            if (targetRoots != null && targetRoots.Length > 0)
            {
                for (int i = 0; i < targetRoots.Length; i++)
                {
                    if (targetRoots[i] != null)
                    {
                        ChineseFontHelper.ApplyFontToHierarchy(targetRoots[i], customChineseFont);
                    }
                }
            }
            else
            {
                ChineseFontHelper.ApplyFontToHierarchy(gameObject, customChineseFont);
            }
        }
    }
}
