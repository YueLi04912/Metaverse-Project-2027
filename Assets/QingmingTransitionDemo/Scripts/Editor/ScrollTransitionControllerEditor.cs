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
            EditorGUILayout.LabelField("调试与快速测试 (Play Mode Quick Actions)", EditorStyles.boldLabel);

            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox(
                    "进入 Play 模式后，可在此一键测试三个热点的入画、模拟化解退卷与一键复位。\n快捷键：WASD 漫步 | E 模拟化解并退卷 | Q/Backspace/Esc 退回长卷 | Tab 解锁鼠标 | F12 复位",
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
                if (GUILayout.Button("Resolve & Exit (E)\n模拟化解并退卷", GUILayout.Height(32f)))
                {
                    controller.TriggerResolveAndExit();
                }
                if (GUILayout.Button("Exit to 2D (Q)\n退回长卷", GUILayout.Height(32f)))
                {
                    controller.TriggerExitTo2D();
                }
                if (GUILayout.Button("Reset Demo (F12)\n一键复位", GUILayout.Height(32f)))
                {
                    controller.ResetDemo();
                }
                EditorGUILayout.EndHorizontal();
            }
        }
    }
}
