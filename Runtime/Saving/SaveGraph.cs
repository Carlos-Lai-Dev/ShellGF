using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ShellGF.Runtime.Saving
{
    /// <summary>当前 SO 保持原引用；默认值来自独立模板，逐个序列化数据子 SO。</summary>
    internal sealed class SaveGraph
    {
        private readonly SaveRoot current;
        private readonly FieldInfo[] fields;
        private readonly SaveData[] data;
        private readonly SaveData[] defaults;

        internal SaveGraph(SaveRoot current)
        {
            this.current = current;
            var template = current.Defaults;
            if (template == null || template == current || template.GetType() != current.GetType())
                throw new InvalidOperationException("当前总存档必须引用另一份同类型的初始模板 SO。");
            if (current.Version < 1) throw new InvalidOperationException("存档版本必须大于零。");

            var modules = new List<FieldInfo>();
            var names = new HashSet<string>(StringComparer.Ordinal);
            for (var type = current.GetType(); type != typeof(SaveRoot); type = type.BaseType)
            {
                foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public |
                                                     BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (field.IsNotSerialized || field.IsInitOnly ||
                        (!field.IsPublic && !field.IsDefined(typeof(SerializeField), true))) continue;
                    if (!typeof(SaveData).IsAssignableFrom(field.FieldType))
                        throw new InvalidOperationException($"总存档字段 {field.Name} 必须直接引用 SaveData 子 SO；普通数据放在子 SO 中。");
                    if (!names.Add(field.Name))
                        throw new InvalidOperationException($"总存档中存在重复字段名：{field.Name}。");
                    modules.Add(field);
                }
            }
            modules.Sort((left, right) => string.CompareOrdinal(left.Name, right.Name));
            fields = modules.ToArray();
            data = new SaveData[fields.Length];
            defaults = new SaveData[fields.Length];
            var currentObjects = new HashSet<SaveData>();
            for (int index = 0; index < fields.Length; index++)
            {
                data[index] = (SaveData)fields[index].GetValue(current);
                defaults[index] = (SaveData)fields[index].GetValue(template);
                if (data[index] == null || defaults[index] == null)
                    throw new InvalidOperationException($"当前存档和初始模板都必须配置 {fields[index].Name} 数据 SO。");
                if (data[index].GetType() != defaults[index].GetType())
                    throw new InvalidOperationException($"存档字段 {fields[index].Name} 的当前数据与初始模板必须使用相同类型的子 SO。");
                if (!currentObjects.Add(data[index]))
                    throw new InvalidOperationException("当前存档的不同数据模块必须使用独立 SO。");
            }
            foreach (var initial in defaults)
                if (currentObjects.Contains(initial))
                    throw new InvalidOperationException("当前数据与初始模板不能共用数据子 SO。");
        }

        internal string Capture()
        {
            var document = new SaveDocument { format = "ShellGF.Save", version = current.Version,
                modules = new SaveModuleRecord[fields.Length] };
            for (int index = 0; index < fields.Length; index++)
            {
                if ((SaveData)fields[index].GetValue(current) != data[index])
                    throw new InvalidOperationException($"请保持 {fields[index].Name} 的 SO 引用，只修改其中的数据。");
                document.modules[index] = new SaveModuleRecord
                {
                    key = fields[index].Name,
                    data = JsonUtility.ToJson(data[index])
                };
            }
            return JsonUtility.ToJson(document);
        }

        internal string[] DefaultValues()
        {
            var values = new string[defaults.Length];
            for (int index = 0; index < values.Length; index++) values[index] = JsonUtility.ToJson(defaults[index]);
            return values;
        }

        /// <summary>先在临时数据容器中解析全部模块，成功后才允许更新当前 SO。</summary>
        internal string[] Prepare(string json)
        {
            SaveDocument document;
            try { document = JsonUtility.FromJson<SaveDocument>(json); }
            catch (ArgumentException error) { throw new InvalidDataException("存档 JSON 格式损坏。", error); }
            if (document == null || document.format != "ShellGF.Save" || document.modules == null || document.version < 1)
                throw new InvalidDataException("存档缺少有效的格式、版本或模块数据。");
            if (document.version != current.Version)
                throw new NotSupportedException($"存档版本为 {document.version}，当前支持版本为 {current.Version}，未修改原文件。");

            var records = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var record in document.modules)
            {
                if (record == null || string.IsNullOrEmpty(record.key) || records.ContainsKey(record.key) ||
                    string.IsNullOrWhiteSpace(record.data) || !record.data.TrimStart().StartsWith("{", StringComparison.Ordinal))
                    throw new InvalidDataException("存档包含缺失、重复或无效的模块数据。");
                if (Array.FindIndex(fields, item => item.Name == record.key) < 0)
                    throw new InvalidDataException($"无法识别存档模块 {record.key}，请检查存档版本。");
                records.Add(record.key, record.data);
            }

            var values = DefaultValues();
            for (int index = 0; index < fields.Length; index++)
            {
                if (!records.TryGetValue(fields[index].Name, out var saved)) continue;
                var temporary = ScriptableObject.CreateInstance(data[index].GetType());
                try
                {
                    try
                    {
                        JsonUtility.FromJsonOverwrite(values[index], temporary);
                        JsonUtility.FromJsonOverwrite(saved, temporary);
                    }
                    catch (ArgumentException error)
                    { throw new InvalidDataException($"存档模块 {fields[index].Name} 格式损坏。", error); }
                    values[index] = JsonUtility.ToJson(temporary);
                }
                finally
                {
                    if (Application.isPlaying) Object.Destroy(temporary);
                    else Object.DestroyImmediate(temporary);
                }
            }
            return values;
        }

        internal void Apply(string[] values)
        {
            for (int index = 0; index < data.Length; index++)
                JsonUtility.FromJsonOverwrite(values[index], data[index]);
        }

#if UNITY_EDITOR
        internal void SaveEditorAssets()
        {
            // 编辑器明确保存/读档时保留当前数据资产；Player 进度仍以加密文件持久化。
            foreach (var module in data)
            {
                if (!UnityEditor.EditorUtility.IsPersistent(module)) continue;
                EnsureAssetNameMatchesFile(module);
                UnityEditor.EditorUtility.SetDirty(module);
                UnityEditor.AssetDatabase.SaveAssetIfDirty(module);
            }
            if (!UnityEditor.EditorUtility.IsPersistent(current)) return;
            EnsureAssetNameMatchesFile(current);
            UnityEditor.EditorUtility.SetDirty(current);
            UnityEditor.AssetDatabase.SaveAssetIfDirty(current);
        }

        private static void EnsureAssetNameMatchesFile(Object asset)
        {
            string path = UnityEditor.AssetDatabase.GetAssetPath(asset);
            if (string.IsNullOrEmpty(path)) return;
            string expectedName = Path.GetFileNameWithoutExtension(path);
            if (!string.IsNullOrEmpty(expectedName) && asset.name != expectedName)
                asset.name = expectedName;
        }
#endif

        [Serializable]
        private sealed class SaveDocument
        {
            public string format;
            public int version;
            public SaveModuleRecord[] modules;
        }

        [Serializable]
        private sealed class SaveModuleRecord
        {
            public string key;
            public string data;
        }
    }
}
