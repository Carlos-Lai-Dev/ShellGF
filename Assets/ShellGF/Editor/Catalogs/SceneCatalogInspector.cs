using System;
using ShellGF.Runtime.Scenes;
using UnityEditor;

namespace ShellGF.Editor.Catalogs
{
    [CustomEditor(typeof(SceneCatalog))]
    public sealed class SceneCatalogInspector : ResourceCatalogInspector
    {
        protected override Type IdType => typeof(SceneId);
        protected override string SourcePath => "Assets/ShellGF/Runtime/Scenes/SceneId.cs";
        protected override string ResourcePropertyPath => "scene.path";
        protected override string HelpText => "场景使用 Build Settings 路径；拖入场景后运行时按枚举加载。";

        protected override void InitializeEntry(SerializedProperty entry)
        {
            entry.FindPropertyRelative("scene.path").stringValue = string.Empty;
        }
    }
}
