using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;

namespace ShellGF.Editor.Catalogs
{
    /// <summary>配置文件的原子写入和关联删除；资源导入与目录映射由调用方维护。</summary>
    internal static class CatalogAssetFiles
    {
        internal static void WriteAtomic(string path, byte[] content)
        {
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(temporary, content);
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }

        /// <summary>关联文件一起放入回收站；失败时恢复原路径和 GUID。</summary>
        internal static void Delete(params string[] paths)
        {
            var existing = paths.Where(path => !string.IsNullOrEmpty(path) && File.Exists(path)).Distinct().ToArray();
            if (existing.Length == 0) return;
            string assetsRoot = Path.GetFullPath("Assets") + Path.DirectorySeparatorChar;
            if (existing.Any(path => !path.StartsWith("Assets/", StringComparison.Ordinal) ||
                !Path.GetFullPath(path).StartsWith(assetsRoot, StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("只能删除项目 Assets 内的配置文件。");
            string folder = "Assets/__ShellGFDeleted_" + Guid.NewGuid().ToString("N");
            if (!Path.GetFullPath(folder).StartsWith(assetsRoot, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("临时删除目录必须位于 Assets 内。");
            AssetDatabase.CreateFolder("Assets", Path.GetFileName(folder));
            var moved = new List<(string original, string staged)>();
            try
            {
                foreach (string path in existing)
                {
                    string staged = folder + "/" + moved.Count + "_" + Path.GetFileName(path);
                    string error = AssetDatabase.MoveAsset(path, staged);
                    if (!string.IsNullOrEmpty(error)) throw new IOException(error);
                    moved.Add((path, staged));
                }
                if (!AssetDatabase.MoveAssetToTrash(folder)) throw new IOException("无法将配置文件移入回收站。");
            }
            catch (Exception error)
            {
                var rollbackErrors = new List<string>();
                foreach (var file in moved.AsEnumerable().Reverse())
                {
                    string moveError = AssetDatabase.MoveAsset(file.staged, file.original);
                    if (!string.IsNullOrEmpty(moveError)) rollbackErrors.Add(file.original + "：" + moveError);
                }
                if (AssetDatabase.IsValidFolder(folder) && !Directory.EnumerateFileSystemEntries(folder).Any()) AssetDatabase.DeleteAsset(folder);
                if (rollbackErrors.Count > 0)
                    throw new IOException("恢复配置文件失败：" + string.Join("；", rollbackErrors), error);
                throw;
            }
        }
    }
}
