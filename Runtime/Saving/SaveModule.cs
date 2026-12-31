using System;
using Cysharp.Threading.Tasks;
using ShellGF.Runtime.Core;

namespace ShellGF.Runtime.Saving
{
    /// <summary>主线程同步保存整套 SO；不自动读档、保存或恢复备份。</summary>
    public sealed class SaveModule<T> : IFrameworkModule where T : SaveRoot
    {
        private readonly T current;
        private readonly ISaveStorage storage;
        private SaveGraph graph;
        private SaveCipher cipher;
        private bool stopped;
#if UNITY_EDITOR
        private SaveInspectorSession editorSession;
#endif

        public string DirectoryPath => (storage as FileSaveStorage)?.DirectoryPath;
        public string FilePath => (storage as FileSaveStorage)?.FilePath;
        public bool IsInitialized { get; private set; }
        public T Current { get { EnsureInitialized(); return current; } }

        public SaveModule(T current, string directoryPath = null)
            : this(current, new FileSaveStorage(directoryPath))
        {
        }

        public SaveModule(T current, ISaveStorage storage)
        {
            if (current == null) throw new ArgumentNullException(nameof(current));
            if (storage == null) throw new ArgumentNullException(nameof(storage));
            this.current = current;
            this.storage = storage;
        }

        public UniTask InitializeAsync()
        {
            if (stopped) throw new InvalidOperationException("存档模块已关闭，请创建新的实例。");
            if (IsInitialized) return UniTask.CompletedTask;
            graph = new SaveGraph(current);
            cipher = new SaveCipher(current.EncryptionKey);
            graph.Apply(graph.DefaultValues());
            IsInitialized = true;
#if UNITY_EDITOR
            editorSession = new SaveInspectorSession(
                () => current,
                () => DirectoryPath,
                () => FilePath,
                () => IsInitialized,
                Save,
                Load,
                NewGame,
                RestoreBackup);
            SaveInspectorSession.Register(editorSession);
#endif
            return UniTask.CompletedTask;
        }

        /// <summary>创建新游戏数据，不写存储；之后保存会轮换已有的有效存档。</summary>
        public void NewGame()
        {
            EnsureInitialized();
            graph.Apply(graph.DefaultValues());
        }

        /// <summary>唯一写入入口，保存整个 Current；拒绝覆盖损坏或版本不兼容的正式存档。</summary>
        public void Save()
        {
            EnsureInitialized();
            var bytes = cipher.Encrypt(graph.Capture());
            // 只有上一份存档通过完整性、版本和解密校验，才允许轮换成备份。
            var previous = Read();
            storage.Write(bytes, previous != null);
#if UNITY_EDITOR
            graph.SaveEditorAssets();
#endif
        }

        /// <summary>没有存档返回 false；其他读取错误向调用方报告，当前数据保持原样。</summary>
        public bool Load()
        {
            EnsureInitialized();
            var next = Read();
            if (next == null) return false;
            graph.Apply(next);
#if UNITY_EDITOR
            graph.SaveEditorAssets();
#endif
            return true;
        }

        /// <summary>显式恢复备份并加载；保留原正式存档副本，不轮换或覆盖现有备份。</summary>
        public bool RestoreBackup()
        {
            EnsureInitialized();
            var bytes = storage.ReadBackup();
            if (bytes == null) return false;
            var next = graph.Prepare(cipher.Decrypt(bytes));
            storage.RestoreFromBackup(bytes);
            graph.Apply(next);
#if UNITY_EDITOR
            graph.SaveEditorAssets();
#endif
            return true;
        }

        /// <summary>隔离无法读取或版本不兼容的正式存档副本并解除后续写入阻塞，不删除原文件。</summary>
        public bool QuarantineCorruptMain(string tag = "corrupt")
        {
            EnsureInitialized();
            if (!storage.Exists()) return false;
            storage.QuarantineMain(tag);
            return true;
        }

        public bool Exists() => storage.Exists();
        public bool HasBackup() => storage.HasBackup();

        private string[] Read()
        {
            var bytes = storage.Read();
            if (bytes == null) return null;
            return graph.Prepare(cipher.Decrypt(bytes));
        }

        public UniTask ShutdownAsync()
        {
            IsInitialized = false;
            stopped = true;
#if UNITY_EDITOR
            SaveInspectorSession.Unregister(editorSession);
            editorSession = null;
#endif
            graph = null;
            cipher?.Dispose();
            cipher = null;
            return UniTask.CompletedTask;
        }

        private void EnsureInitialized()
        {
            if (!IsInitialized) throw new InvalidOperationException("存档模块尚未初始化或已关闭。");
        }
    }
}
