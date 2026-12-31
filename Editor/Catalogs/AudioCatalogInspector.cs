using ShellGF.Runtime.Audio;
using ShellGF.Runtime.Resources;
using UnityEditor;

namespace ShellGF.Editor.Catalogs
{
    [CustomEditor(typeof(AudioCatalog))]
    public sealed class AudioCatalogInspector : KeyCatalogInspector
    {
        protected override string ResourcePropertyPath => "clip.m_AssetGUID";

        protected override void InitializeEntry(SerializedProperty entry)
        {
            ClearAssetReference(entry, "clip");
            entry.FindPropertyRelative("preload").boolValue = false;
            entry.FindPropertyRelative("lifetime").intValue = (int)ResourceLifetime.Scene;
            var vol = entry.FindPropertyRelative("volume");
            if (vol != null) vol.floatValue = 1f;
        }
    }
}
