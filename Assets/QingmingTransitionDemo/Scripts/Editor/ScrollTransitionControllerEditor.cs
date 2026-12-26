using UnityEditor;
using UnityEngine;

namespace QingmingTransitionDemo.EditorTools
{
    [CustomEditor(typeof(ScrollTransitionController))]
    public class ScrollTransitionControllerEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            ScrollTransitionController controller = (ScrollTransitionController)target;

            if (Application.isPlaying)
            {
                EditorGUILayout.HelpBox(
                    $"当前状态机：{controller.CurrentState}   |   展台模式：{controller.CurrentExhibitionMode}   |   待机计时：{controller.IdleTimerSeconds:0.0}s",
                    MessageType.None);
            }

            DrawDefaultInspector();

            EditorGUILayout.Space(10f);
            EditorGUILayout.LabelField("展台双模式 (Exhibition Mode)", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            DrawModeButton(controller, ExhibitionMode.SingleCaseQuickPlay, "单案快玩\n(SingleCaseQuickPlay)");
            DrawModeButton(controller, ExhibitionMode.FullScrollMode, "全卷通关\n(FullScrollMode)");
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(10f);
            EditorGUILayout.LabelField("转场风格对比 (Transition Style)", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            DrawStyleButton(controller, InkTransitionStyle.PortalMatchCut, "方案3: 破画直溶\n(默认 · 0黑屏)");
            DrawStyleButton(controller, InkTransitionStyle.SilkCloudMist, "方案2: 绢白云雾\n(留白过渡)");
            DrawStyleButton(controller, InkTransitionStyle.ClassicDarkSumi, "传统浓墨\n(遮屏切镜)");
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(10f);
            EditorGUILayout.LabelField("模块化案件与配置资产 (Modular Cases)", EditorStyles.boldLabel);

            if (controller.DemoConfig != null)
            {
                if (GUILayout.Button("选中主配置资产 (QingmingDemoConfig.asset)", GUILayout.Height(24f)))
                {
                    Selection.activeObject = controller.DemoConfig;
                    EditorGUIUtility.PingObject(controller.DemoConfig);
                }

                if (controller.DemoConfig.crisisCases != null && controller.DemoConfig.crisisCases.Count > 0)
                {
                    EditorGUILayout.BeginHorizontal();
                    for (int i = 0; i < controller.DemoConfig.crisisCases.Count; i++)
                    {
                        CrisisCaseConfig c = controller.DemoConfig.crisisCases[i];
                        if (c == null) continue;
                        string status = c.isEnabled ? "启用" : "已关";
                        Color prev = GUI.backgroundColor;
                        GUI.backgroundColor = c.isEnabled
                            ? new Color(0.68f, 0.85f, 0.72f)
                            : new Color(0.85f, 0.72f, 0.68f);
                        if (GUILayout.Button($"{c.title}\n[{status}]", GUILayout.Height(34f)))
                        {
                            Selection.activeObject = c;
                            EditorGUIUtility.PingObject(c);
                        }
                        GUI.backgroundColor = prev;
                    }
                    EditorGUILayout.EndHorizontal();
                }
            }

            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox(
                    "一键关闭第三案测试：点击上方「陡坡惊车」资产 -> 取消勾选 Is Enabled -> 点击 Play 即可验证 2 案完整闭环。\n" +
                    "操作键位：2D 拖拽/滚轮/点击热点入画 | 3D WASD/鼠标(按住Alt或按C解锁光标)/Tab对照/E调解/Shift+E快解/Q退卷/F12复位",
                    MessageType.Info);
            }

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Play 模式调试快捷键 (Quick Actions)", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(!Application.isPlaying))
            {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Test Enter Boat\n(船桅危悬)", GUILayout.Height(34f)))
                {
                    controller.TestEnterHotspotByIndex(0);
                }
                if (GUILayout.Button("Test Enter Bridge\n(桥顶争道)", GUILayout.Height(34f)))
                {
                    controller.TestEnterHotspotByIndex(1);
                }
                if (GUILayout.Button("Test Enter Slope\n(陡坡惊车)", GUILayout.Height(34f)))
                {
                    controller.TestEnterHotspotByIndex(2);
                }
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.Space(4f);
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Open Mediation (E)\n当面调解", GUILayout.Height(30f)))
                {
                    controller.OpenActiveNpcMediation();
                }
                if (GUILayout.Button("Quick Resolve\n快解退卷", GUILayout.Height(30f)))
                {
                    controller.TriggerResolveAndExit();
                }
                if (GUILayout.Button("View Colophon\n卷尾题跋", GUILayout.Height(30f)))
                {
                    controller.OpenColophonView();
                }
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.Space(4f);
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Exit to 2D (Q)\n退回长卷", GUILayout.Height(28f)))
                {
                    controller.TriggerExitTo2D();
                }
                if (GUILayout.Button("Reset All State (F12)\n全量复位", GUILayout.Height(28f)))
                {
                    controller.ResetAllState();
                }
                EditorGUILayout.EndHorizontal();
            }
        }

        private void DrawModeButton(ScrollTransitionController controller, ExhibitionMode mode, string label)
        {
            bool isSelected = controller.CurrentExhibitionMode == mode;
            Color prev = GUI.backgroundColor;
            if (isSelected)
            {
                GUI.backgroundColor = new Color(0.56f, 0.76f, 0.68f);
            }
            if (GUILayout.Button(label, GUILayout.Height(34f)))
            {
                if (Application.isPlaying)
                {
                    controller.SetExhibitionMode(mode);
                }
                else
                {
                    SerializedProperty prop = serializedObject.FindProperty("exhibitionMode");
                    prop.enumValueIndex = (int)mode;
                    serializedObject.ApplyModifiedProperties();
                }
            }
            GUI.backgroundColor = prev;
        }

        private void DrawStyleButton(ScrollTransitionController controller, InkTransitionStyle style, string label)
        {
            bool isSelected = controller.TransitionStyle == style;
            Color prev = GUI.backgroundColor;
            if (isSelected)
            {
                GUI.backgroundColor = new Color(0.82f, 0.45f, 0.34f);
            }
            if (GUILayout.Button(label, GUILayout.Height(34f)))
            {
                if (Application.isPlaying)
                {
                    controller.SetTransitionStyle(style);
                }
                else
                {
                    SerializedProperty prop = serializedObject.FindProperty("transitionStyle");
                    prop.enumValueIndex = (int)style;
                    serializedObject.ApplyModifiedProperties();
                }
            }
            GUI.backgroundColor = prev;
        }
    }
}
