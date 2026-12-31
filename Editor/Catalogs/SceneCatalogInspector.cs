using ShellGF.Runtime.Scenes;
using UnityEditor;

namespace ShellGF.Editor.Catalogs
{
    [CustomEditor(typeof(SceneCatalog))]
    public sealed class SceneCatalogInspector : KeyCatalogInspector
    {
        protected override string ResourcePropertyPath => "scene.path";
        protected override string HelpText => "场景使用 Build Settings 路径；填写唯一 Key 并拖入场景，运行时按 SceneKey 加载。";

        protected override void InitializeEntry(SerializedProperty entry)
        {
            entry.FindPropertyRelative("scene.path").stringValue = string.Empty;
        }
    }
}
