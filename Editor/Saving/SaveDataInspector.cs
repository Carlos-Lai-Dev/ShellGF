using ShellGF.Runtime.Saving;
using UnityEditor;

namespace ShellGF.Editor.Saving
{
    /// <summary>只读查看所选数据 SO 自身，不转向其他实例。</summary>
    [CustomEditor(typeof(SaveData), true)]
    [CanEditMultipleObjects]
    public sealed class SaveDataInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            EditorGUILayout.HelpBox("显示所选 SO 自身的数据，只读；游戏代码可正常修改。", MessageType.Info);
            using (new EditorGUI.DisabledScope(true)) DrawDefaultInspector();
        }

        public override bool RequiresConstantRepaint() => EditorApplication.isPlaying;
    }
}
