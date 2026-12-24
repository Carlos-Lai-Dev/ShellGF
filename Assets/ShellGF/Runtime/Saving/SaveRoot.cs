using System;
using System.Security.Cryptography;
using UnityEngine;

namespace ShellGF.Runtime.Saving
{
    /// <summary>总存档直接持有当前数据；Defaults 引用独立的新游戏初始模板。</summary>
    public abstract class SaveRoot : ScriptableObject
    {
        [SerializeField, Tooltip("改变已有数据含义、删除或重命名模块时递增；第一版不自动迁移不同版本。")]
        private int version = 1;
        [SerializeField, Tooltip("另一份同类型的初始模板 SO；模板自身无需再配置初始模板。")]
        private SaveRoot defaults;
        [SerializeField, HideInInspector] private string encryptionKey;

        public int Version => version;
        public SaveRoot Defaults => defaults;
        internal string EncryptionKey => encryptionKey;

#if UNITY_EDITOR
        protected virtual void OnValidate()
        {
            // 只在新资产尚无密钥时生成。重新生成会使已有存档无法读取。
            if (!string.IsNullOrEmpty(encryptionKey)) return;
            var bytes = new byte[64];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(bytes);
            encryptionKey = Convert.ToBase64String(bytes);
            Array.Clear(bytes, 0, bytes.Length);
            UnityEditor.EditorUtility.SetDirty(this);
        }
#endif
    }
}
