using ShellGF.Runtime.Audio;
using ShellGF.Runtime.Pooling;
using ShellGF.Runtime.Scenes;
using ShellGF.Runtime.UI;
using UnityEditor;
using UnityEngine;

namespace ShellGF.Editor.Catalogs
{
    /// <summary>将 UIKey / AudioKey / PoolKey / SceneKey 在 Inspector 中绘制为紧凑单行文本输入框。</summary>
    [CustomPropertyDrawer(typeof(UIKey))]
    [CustomPropertyDrawer(typeof(AudioKey))]
    [CustomPropertyDrawer(typeof(PoolKey))]
    [CustomPropertyDrawer(typeof(SceneKey))]
    public sealed class CatalogKeyDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            var valueProperty = property.FindPropertyRelative("value");
            if (valueProperty == null)
            {
                EditorGUI.PropertyField(position, property, label, true);
                return;
            }
            EditorGUI.BeginProperty(position, label, property);
            string updated = EditorGUI.TextField(position, label, valueProperty.stringValue);
            if (updated != valueProperty.stringValue)
                valueProperty.stringValue = updated;
            EditorGUI.EndProperty();
        }
    }
}
