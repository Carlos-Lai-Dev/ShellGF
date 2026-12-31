using UnityEngine;

namespace ShellGF.Runtime.Saving
{
    /// <summary>一组可存档的数据。只包含可序列化的值，不保存 Unity 对象引用。</summary>
    public abstract class SaveData : ScriptableObject
    {
    }
}
