using System;
using System.IO;
using UnityEngine;

namespace ShellGF.Runtime.Core
{
    /// <summary>同目录临时写入后提交文件；可在替换时保留上一份备份。</summary>
    public static class AtomicFile
    {
        public static void Write(string path, byte[] bytes, string backupPath = null)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("文件路径不能为空。", nameof(path));
            if (bytes == null) throw new ArgumentNullException(nameof(bytes));
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            string temporaryPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                if (File.Exists(path)) File.Replace(temporaryPath, path, backupPath);
                else File.Move(temporaryPath, path);
            }
            finally
            {
                // 清理失败不能掩盖保存错误，也不能把已提交的文件报告为保存失败。
                try { if (File.Exists(temporaryPath)) File.Delete(temporaryPath); }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
                { Debug.LogWarning($"[ShellGF] 无法清理临时文件：{temporaryPath}；原因：{error.Message}"); }
            }
        }
    }
}
