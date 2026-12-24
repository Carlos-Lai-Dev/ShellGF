using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace ShellGF.Runtime.Configuration
{
    /// <summary>表格配置 JSON 的读写与结构校验；使用 headers + rows 格式，保留空表头与字符串单元格语义。</summary>
    public static class ConfigJsonCodec
    {
        private const string HeadersKey = "headers";
        private const string RowsKey = "rows";

        public static string WriteTable(string[] headers, IEnumerable<string[]> rows)
        {
            if (headers == null || headers.Length == 0)
                throw new FormatException("配置表缺少表头。");

            var rowArray = new JArray();
            if (rows != null)
            {
                foreach (var row in rows)
                {
                    var item = new JObject();
                    for (int i = 0; i < headers.Length; i++)
                    {
                        string cell = row != null && i < row.Length ? (row[i] ?? string.Empty) : string.Empty;
                        item[headers[i]] = cell;
                    }
                    rowArray.Add(item);
                }
            }

            var root = new JObject
            {
                [HeadersKey] = new JArray(headers),
                [RowsKey] = rowArray
            };
            return root.ToString(Formatting.Indented) + "\n";
        }

        public static Dictionary<string, Dictionary<string, string>> ReadTable(TextAsset text)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            return ReadTable(text.text, text.name);
        }

        public static Dictionary<string, Dictionary<string, string>> ReadTable(string json, string sourceName = "Config")
        {
            if (string.IsNullOrWhiteSpace(json))
                throw new FormatException(sourceName + " 内容为空。");

            JObject root;
            try
            {
                root = JObject.Parse(json);
            }
            catch (JsonException error)
            {
                throw new FormatException($"{sourceName} 不是有效的 JSON 对象：{error.Message}", error);
            }

            if (!(root[HeadersKey] is JArray headersToken) || headersToken.Count == 0)
                throw new FormatException(sourceName + " 缺少表头。");

            var headers = new string[headersToken.Count];
            for (int i = 0; i < headersToken.Count; i++)
            {
                if (headersToken[i].Type != JTokenType.String)
                    throw new FormatException(sourceName + " 表头列名必须为字符串。");
                headers[i] = headersToken[i].Value<string>();
            }

            if (Array.IndexOf(headers, "Id") < 0 || headers.Any(string.IsNullOrWhiteSpace) ||
                headers.Distinct(StringComparer.Ordinal).Count() != headers.Length)
                throw new FormatException(sourceName + " 表头必须含 Id，列名不能为空或重复。");

            var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
            if (!(root[RowsKey] is JArray rowsToken))
                throw new FormatException(sourceName + " 缺少 rows 数组。");

            for (int index = 0; index < rowsToken.Count; index++)
            {
                if (!(rowsToken[index] is JObject rowObject))
                    throw new FormatException($"{sourceName} 第 {index + 1} 行必须为 JSON 对象。");

                var fields = new Dictionary<string, string>(StringComparer.Ordinal);
                for (int i = 0; i < headers.Length; i++)
                {
                    string column = headers[i];
                    if (!rowObject.TryGetValue(column, StringComparison.Ordinal, out var token))
                        throw new FormatException($"{sourceName} 第 {index + 1} 行缺少列：{column}。");
                    fields.Add(column, token.Type == JTokenType.Null ? string.Empty : token.ToString());
                }

                string id = fields["Id"];
                if (string.IsNullOrWhiteSpace(id) || id != id.Trim() || result.ContainsKey(id))
                    throw new FormatException($"{sourceName} 第 {index + 1} 行 Id 为空、有首尾空白或重复：{id}");
                result.Add(id, fields);
            }

            return result;
        }
    }
}
