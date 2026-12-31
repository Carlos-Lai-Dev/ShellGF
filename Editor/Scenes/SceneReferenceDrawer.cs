using ShellGF.Runtime.Scenes;
using UnityEditor;
using UnityEngine;

namespace ShellGF.Editor.Scenes
{
    /// <summary>只允许拖入场景资产，运行时代码不引用 UnityEditor。</summary>
    [CustomPropertyDrawer(typeof(SceneReference))]
    public sealed class SceneReferenceDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            using (new EditorGUI.PropertyScope(position, label, property))
            {
                var path = property.FindPropertyRelative("path");
                var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(path.stringValue);
                EditorGUI.BeginChangeCheck();
                scene = (SceneAsset)EditorGUI.ObjectField(position, label, scene, typeof(SceneAsset), false);
                if (EditorGUI.EndChangeCheck()) path.stringValue = AssetDatabase.GetAssetPath(scene);
            }
        }
    }
}
