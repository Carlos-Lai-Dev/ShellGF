using ShellGF.Runtime.Resources;
using ShellGF.Runtime.UI;
using UnityEditor;

namespace ShellGF.Editor.Catalogs
{
    [CustomEditor(typeof(UICatalog))]
    public sealed class UICatalogInspector : KeyCatalogInspector
    {
        protected override string ResourcePropertyPath => "prefab.m_AssetGUID";

        protected override void InitializeEntry(SerializedProperty entry)
        {
            ClearAssetReference(entry, "prefab");
            entry.FindPropertyRelative("layer").intValue = (int)UILayer.Panel;
            entry.FindPropertyRelative("lifetime").intValue = (int)ResourceLifetime.Scene;
        }
    }
}
