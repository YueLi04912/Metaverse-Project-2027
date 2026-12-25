using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace QingmingTransitionDemo
{
    /// <summary>
    /// Safely resolves a CJK-capable OS dynamic font at runtime (avoiding missing Chinese glyphs / tofu boxes),
    /// falls back cleanly to Unity's built-in LegacyRuntime.ttf, and provides classical vertical right-to-left text formatting.
    /// </summary>
    public static class ChineseFontHelper
    {
        private static readonly string[] PreferredOSFonts =
        {
            "Microsoft YaHei UI",
            "Microsoft YaHei",
            "SimSun",
            "SimHei",
            "KaiTi",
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

        /// <summary>
        /// Formats classical Chinese lines into traditional vertical right-to-left (由右向左竖排) columns
        /// using full-width ideographic spaces so standard UnityEngine.UI.Text displays an authentic colophon.
        /// </summary>
        public static string FormatVerticalClassicalText(string[] phrases, int maxRowsPerColumn = 11)
        {
            if (phrases == null || phrases.Length == 0)
            {
                return string.Empty;
            }

            int safeRows = Mathf.Max(4, maxRowsPerColumn);
            List<string> columns = new List<string>();
            for (int i = 0; i < phrases.Length; i++)
            {
                string line = phrases[i] ?? string.Empty;
                int idx = 0;
                while (idx < line.Length)
                {
                    int len = Mathf.Min(safeRows, line.Length - idx);
                    columns.Add(line.Substring(idx, len));
                    idx += len;
                }
            }

            int colCount = columns.Count;
            if (colCount == 0)
            {
                return string.Empty;
            }

            int maxLen = 0;
            for (int c = 0; c < colCount; c++)
            {
                if (columns[c].Length > maxLen)
                {
                    maxLen = columns[c].Length;
                }
            }

            StringBuilder sb = new StringBuilder();
            for (int r = 0; r < maxLen; r++)
            {
                // Right-to-left: render last column on the leftmost visual column? No:
                // Traditional vertical scrolls read right-to-left, so column 0 sits at the FAR RIGHT.
                for (int c = colCount - 1; c >= 0; c--)
                {
                    string col = columns[c];
                    char ch = r < col.Length ? col[r] : '\u3000';
                    sb.Append(ch);
                    if (c > 0)
                    {
                        sb.Append('\u3000');
                    }
                }
                if (r < maxLen - 1)
                {
                    sb.Append('\n');
                }
            }

            return sb.ToString();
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
