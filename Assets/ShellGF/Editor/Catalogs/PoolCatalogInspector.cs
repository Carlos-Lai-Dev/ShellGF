using System;
using ShellGF.Runtime.Pooling;
using ShellGF.Runtime.Resources;
using UnityEditor;

namespace ShellGF.Editor.Catalogs
{
    [CustomEditor(typeof(PoolCatalog))]
    public sealed class PoolCatalogInspector : ResourceCatalogInspector
    {
        protected override Type IdType => typeof(PoolId);
        protected override string SourcePath => "Assets/ShellGF/Runtime/Pooling/PoolId.cs";
        protected override string ResourcePropertyPath => "prefab.m_AssetGUID";

        protected override void InitializeEntry(SerializedProperty entry)
        {
            ClearAssetReference(entry, "prefab");
            entry.FindPropertyRelative("prewarmCount").intValue = 0;
            entry.FindPropertyRelative("maxIdleCount").intValue = 16;
            entry.FindPropertyRelative("lifetime").intValue = (int)ResourceLifetime.Scene;
        }
    }
}
