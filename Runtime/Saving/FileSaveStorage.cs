using System;
using System.IO;
using ShellGF.Runtime.Core;
using UnityEngine;

namespace ShellGF.Runtime.Saving
{
    /// <summary>基于本地文件系统的存档存储后端（适用于 PC、Android、iOS 及编辑器），支持临时文件原子写入与 .bak 轮换。</summary>
    public sealed class FileSaveStorage : ISaveStorage
    {
        public string DirectoryPath { get; }
        public string FilePath { get; }

        public FileSaveStorage(string directoryPath = null)
        {
            DirectoryPath = Path.GetFullPath(directoryPath ?? Path.Combine(Application.persistentDataPath, "ShellGF", "Saves"));
            FilePath = Path.Combine(DirectoryPath, "save.sav");
        }

        public bool Exists() => File.Exists(FilePath);

        public bool HasBackup() => File.Exists(FilePath + ".bak");

        public byte[] Read() => ReadFile(FilePath);

        public byte[] ReadBackup() => ReadFile(FilePath + ".bak");

        public void Write(byte[] bytes, bool rotateBackup)
        {
            AtomicFile.Write(FilePath, bytes, rotateBackup ? FilePath + ".bak" : null);
        }

        public void RestoreFromBackup(byte[] backupBytes)
        {
            if (File.Exists(FilePath))
                File.Copy(FilePath, FilePath + ".before-restore." + Guid.NewGuid().ToString("N"));
            AtomicFile.Write(FilePath, backupBytes);
        }

        public void QuarantineMain(string tag)
        {
            if (!File.Exists(FilePath)) return;
            string safeTag = string.IsNullOrWhiteSpace(tag) ? "corrupt" : tag;
            string quarantinedPath = FilePath + "." + safeTag + "." + Guid.NewGuid().ToString("N");
            File.Move(FilePath, quarantinedPath);
        }

        private static byte[] ReadFile(string path)
        {
            try { return File.ReadAllBytes(path); }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
        }
    }
}
