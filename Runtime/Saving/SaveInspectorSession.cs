#if UNITY_EDITOR
using System;
using UnityEngine;

namespace ShellGF.Runtime.Saving
{
    /// <summary>编辑器 Play Mode 下当前激活存档会话的轻量调试入口，避免 Editor 反向依赖具体游戏入口。</summary>
    public sealed class SaveInspectorSession
    {
        public static SaveInspectorSession Active { get; private set; }

        private readonly Func<SaveRoot> getCurrent;
        private readonly Func<string> getDirectoryPath;
        private readonly Func<string> getFilePath;
        private readonly Func<bool> isInitialized;
        private readonly Action save;
        private readonly Func<bool> load;
        private readonly Action newGame;
        private readonly Func<bool> restoreBackup;

        public SaveRoot Current => getCurrent();
        public string DirectoryPath => getDirectoryPath();
        public string FilePath => getFilePath();
        public bool IsInitialized => isInitialized();

        public void Save() => save();
        public bool Load() => load();
        public void NewGame() => newGame();
        public bool RestoreBackup() => restoreBackup();

        internal SaveInspectorSession(
            Func<SaveRoot> getCurrent,
            Func<string> getDirectoryPath,
            Func<string> getFilePath,
            Func<bool> isInitialized,
            Action save,
            Func<bool> load,
            Action newGame,
            Func<bool> restoreBackup)
        {
            this.getCurrent = getCurrent;
            this.getDirectoryPath = getDirectoryPath;
            this.getFilePath = getFilePath;
            this.isInitialized = isInitialized;
            this.save = save;
            this.load = load;
            this.newGame = newGame;
            this.restoreBackup = restoreBackup;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetActive() => Active = null;

        internal static void Register(SaveInspectorSession session) => Active = session;

        internal static void Unregister(SaveInspectorSession session)
        {
            if (ReferenceEquals(Active, session)) Active = null;
        }
    }
}
#endif
