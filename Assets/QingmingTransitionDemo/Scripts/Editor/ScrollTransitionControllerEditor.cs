using UnityEditor;
using UnityEngine;

namespace QingmingTransitionDemo.EditorTools
{
    [CustomEditor(typeof(ScrollTransitionController))]
    public class ScrollTransitionControllerEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            ScrollTransitionController controller = (ScrollTransitionController)target;

            EditorGUILayout.Space(12f);
            EditorGUILayout.LabelField("配置资产与调试工具 (Quick Actions)", EditorStyles.boldLabel);

            if (controller.DemoConfig != null)
            {
                if (GUILayout.Button("选中持久化配置资产 (QingmingDemoConfig.asset)", GUILayout.Height(26f)))
                {
                    Selection.activeObject = controller.DemoConfig;
                    EditorGUIUtility.PingObject(controller.DemoConfig);
                }
            }

            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox(
                    "进入 Play 模式后可在此一键测试全闭环：\n" +
                    "• 2D：拖拽/滚轮/点击热点入画 | 【展阅卷尾题跋】\n" +
                    "• 3D：WASD | 鼠标(按住Alt/按C解锁光标) | Tab 真迹对照 | E 当面调解 | Shift+E 快速化解 | Q/Esc 退卷 | F12 复位",
                    MessageType.Info);
            }

            using (new EditorGUI.DisabledScope(!Application.isPlaying))
            {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Test Enter Boat\n(船桅危悬)", GUILayout.Height(36f)))
                {
                    controller.TestEnterHotspotByIndex(0);
                }
                if (GUILayout.Button("Test Enter Bridge\n(桥顶争道)", GUILayout.Height(36f)))
                {
                    controller.TestEnterHotspotByIndex(1);
                }
                if (GUILayout.Button("Test Enter Slope\n(陡坡惊车)", GUILayout.Height(36f)))
                {
                    controller.TestEnterHotspotByIndex(2);
                }
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.Space(4f);
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Open Mediation (E)\n当面调解面板", GUILayout.Height(32f)))
                {
                    controller.OpenActiveNpcMediation();
                }
                if (GUILayout.Button("Quick Resolve\n快速化解退卷", GUILayout.Height(32f)))
                {
                    controller.TriggerResolveAndExit();
                }
                if (GUILayout.Button("View Colophon\n卷尾题跋", GUILayout.Height(32f)))
                {
                    controller.OpenColophonView();
                }
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.Space(4f);
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Exit to 2D (Q)\n退回长卷", GUILayout.Height(30f)))
                {
                    controller.TriggerExitTo2D();
                }
                if (GUILayout.Button("Reset Demo (F12)\n一键复位", GUILayout.Height(30f)))
                {
                    controller.ResetDemo();
                }
                EditorGUILayout.EndHorizontal();
            }
        }
    }
}
