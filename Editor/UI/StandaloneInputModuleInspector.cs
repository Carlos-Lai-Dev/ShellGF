using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ShellGF.Editor.UI
{
    /// <summary>
    /// 修正 Input System 1.14.0 在 Unity 2022.3 中读取已移除设置字段导致的旧输入模块误报。
    /// 只替换 Inspector 显示，不修改输入后端、输入组件或 PackageCache 文件。
    /// </summary>
    [CustomEditor(typeof(StandaloneInputModule))]
    [CanEditMultipleObjects]
    public sealed class StandaloneInputModuleInspector : UnityEditor.Editor
    {
        private SerializedObject playerSettings;

        private void OnEnable()
        {
            var settings = UnityEngine.Resources.FindObjectsOfTypeAll<PlayerSettings>();
            if (settings.Length > 0) playerSettings = new SerializedObject(settings[0]);
        }

        /// <summary>0 为旧输入，1 为新输入，2 为 Both；无法读取时不猜测后端状态。</summary>
        internal int? ActiveInputHandling
        {
            get
            {
                if (playerSettings == null) return null;
                playerSettings.Update();
                var setting = playerSettings.FindProperty("activeInputHandler");
                return setting == null ? (int?)null : setting.intValue;
            }
        }

        internal string ValidationMessage
        {
            get
            {
                switch (ActiveInputHandling)
                {
                    case 0:
                    case 2:
                        return null;
                    case 1:
                        return "当前仅启用新 Input System，StandaloneInputModule 使用的旧输入后端已禁用。请改用新输入 EventSystem 预制体，或将 Active Input Handling 设为 Both。";
                    default:
                        return "无法读取当前 Active Input Handling，请到 Player Settings 检查输入后端配置。";
                }
            }
        }

        public override void OnInspectorGUI()
        {
            var message = ValidationMessage;
            if (message != null)
                EditorGUILayout.HelpBox(message, ActiveInputHandling == 1 ? MessageType.Error : MessageType.Warning);
            // 保留组件的所有序列化字段，包括旧输入轴、按钮名与多对象编辑。
            DrawDefaultInspector();
        }
    }
}
