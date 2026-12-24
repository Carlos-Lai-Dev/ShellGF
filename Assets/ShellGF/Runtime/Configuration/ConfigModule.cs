using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using ShellGF.Runtime.Core;
using UnityEngine;

namespace ShellGF.Runtime.Configuration
{
    /// <summary>统一读取 JSON 配置：支持表格型按表名/Id/列名查询，也支持嵌套结构整份反序列化，首次使用时缓存，转场保留。</summary>
    public sealed class ConfigModule : IFrameworkModule
    {
        private readonly struct ConfigDocumentKey : IEquatable<ConfigDocumentKey>
        {
            public readonly string Name;
            public readonly Type DocumentType;

            public ConfigDocumentKey(string name, Type documentType)
            {
                Name = name;
                DocumentType = documentType;
            }

            public bool Equals(ConfigDocumentKey other) =>
                string.Equals(Name, other.Name, StringComparison.Ordinal) && DocumentType == other.DocumentType;

            public override bool Equals(object obj) => obj is ConfigDocumentKey other && Equals(other);

            public override int GetHashCode() => HashCode.Combine(StringComparer.Ordinal.GetHashCode(Name), DocumentType);
        }

        private readonly ConfigCatalog catalog;
        private readonly Dictionary<string, TextAsset> registrations = new Dictionary<string, TextAsset>(StringComparer.Ordinal);
        private readonly Dictionary<string, Dictionary<string, Dictionary<string, string>>> tables = new Dictionary<string, Dictionary<string, Dictionary<string, string>>>(StringComparer.Ordinal);
        private readonly Dictionary<ConfigDocumentKey, object> documents = new Dictionary<ConfigDocumentKey, object>();
        private bool stopped;

        public bool IsInitialized { get; private set; }

        public ConfigModule(ConfigCatalog catalog) => this.catalog = catalog;

        public UniTask InitializeAsync()
        {
            if (stopped) throw new InvalidOperationException("配置模块已关闭，请创建新的实例。");
            if (IsInitialized) return UniTask.CompletedTask;
            foreach (var entry in catalog.Tables) registrations.Add(entry.Name, entry.Text);
            IsInitialized = true;
            return UniTask.CompletedTask;
        }

        public bool HasConfig(string configName)
        {
            EnsureReady();
            return !string.IsNullOrEmpty(configName) && registrations.TryGetValue(configName, out var text) && text != null;
        }

        /// <summary>读取表格型配置的单元格；只读取固定数值，将玩家变化写入存档。</summary>
        public T Get<T>(string tableName, string id, string field)
        {
            var table = GetOrParseTable(tableName);
            if (!table.TryGetValue(id, out var row)) throw new ArgumentException($"配置表 {tableName} 缺少 Id：{id}。", nameof(id));
            if (!row.TryGetValue(field, out string content)) throw new ArgumentException($"配置 {tableName}/{id} 缺少参数 {field}。", nameof(field));
            return ConfigValueParser<T>.Parse(content);
        }

        /// <summary>安全读取表格型配置；表、行或列不存在时返回 false。</summary>
        public bool TryGet<T>(string tableName, string id, string field, out T value)
        {
            EnsureReady();
            if (!registrations.ContainsKey(tableName))
            {
                value = default;
                return false;
            }
            var table = GetOrParseTable(tableName);
            if (!table.TryGetValue(id, out var row) || !row.TryGetValue(field, out string content))
            {
                value = default;
                return false;
            }
            value = ConfigValueParser<T>.Parse(content);
            return true;
        }

        /// <summary>获取表格型配置中的所有行 Id。</summary>
        public IReadOnlyCollection<string> GetRowIds(string tableName)
        {
            return GetOrParseTable(tableName).Keys;
        }

        /// <summary>读取任意结构化 JSON 文档并按类型缓存（支持二维数组、列表、嵌套对象等）。</summary>
        public T GetDocument<T>(string configName)
        {
            EnsureReady();
            var text = GetRegisteredText(configName);
            var key = new ConfigDocumentKey(configName, typeof(T));
            if (documents.TryGetValue(key, out object cached)) return (T)cached;
            T parsed = JsonConvert.DeserializeObject<T>(text.text);
            if (parsed == null) throw new FormatException($"配置文档 {configName} 反序列化结果为 null。");
            documents.Add(key, parsed);
            return parsed;
        }

        /// <summary>获取已登记配置的原始 JSON 文本。</summary>
        public string GetRawJson(string configName)
        {
            EnsureReady();
            return GetRegisteredText(configName).text;
        }

        public UniTask ShutdownAsync()
        {
            stopped = true;
            IsInitialized = false;
            registrations.Clear();
            tables.Clear();
            documents.Clear();
            return UniTask.CompletedTask;
        }

        private void EnsureReady()
        {
            if (!IsInitialized) throw new InvalidOperationException("配置模块尚未就绪或已经关闭。");
        }

        private TextAsset GetRegisteredText(string configName)
        {
            if (!registrations.TryGetValue(configName, out var text) || text == null)
                throw new ArgumentException($"配置 {configName} 尚未登记。", nameof(configName));
            return text;
        }

        private Dictionary<string, Dictionary<string, string>> GetOrParseTable(string tableName)
        {
            EnsureReady();
            if (tables.TryGetValue(tableName, out var table)) return table;
            var text = GetRegisteredText(tableName);
            table = ConfigTable.Parse(text);
            tables.Add(tableName, table);
            return table;
        }
    }
}
