using System;
using System.IO;
using System.Text;
using ShellGF.Runtime.Core;
using UnityEngine;

namespace ShellGF.Runtime.Settings
{
    /// <summary>基于本地文件系统的用户设置存储后端，使用原子临时文件提交。</summary>
    public sealed class FileSettingsStorage : ISettingsStorage
    {
        private static readonly Encoding Utf8 = new UTF8Encoding(false);

        public string FilePath { get; }

        /// <param name="filePath">为空时使用 persistentDataPath/ShellGF/settings.json。</param>
        public FileSettingsStorage(string filePath = null)
        {
            if (filePath != null && string.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException("设置文件路径不能为空白。", nameof(filePath));

            FilePath = Path.GetFullPath(filePath ?? Path.Combine(Application.persistentDataPath, "ShellGF", "settings.json"));
        }

        public string Read()
        {
            if (!File.Exists(FilePath)) return null;
            return File.ReadAllText(FilePath, Encoding.UTF8);
        }

        public void Write(string json)
        {
            if (json == null) throw new ArgumentNullException(nameof(json));
            AtomicFile.Write(FilePath, Utf8.GetBytes(json));
        }
    }
}
