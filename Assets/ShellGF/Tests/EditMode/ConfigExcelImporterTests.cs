using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Xml.Linq;
using NUnit.Framework;
using ShellGF.Editor.Configuration;
using ShellGF.Runtime.Configuration;
using UnityEditor;
using UnityEngine;

namespace ShellGF.Tests.EditMode
{
    public sealed class ConfigExcelImporterTests
    {
        private readonly List<string[]> values = new List<string[]>();
        private object table;
        private string path;

        [SetUp]
        public void SetUp() => path = Path.Combine(Path.GetTempPath(), "ShellGFConfig-" + Guid.NewGuid().ToString("N") + ".xlsx");

        [TearDown]
        public void TearDown()
        {
            values.Clear();
            if (File.Exists(path)) File.Delete(path);
        }

        private sealed class ConfigTestLevelPack
        {
            public int Version;
            public int[][] Grid;
        }

        [Test, Description("Excel 数值、文本和布尔转为 JSON 表格单元格，零和空白保持不同。")]
        public void ImportsCellsAsJsonTable()
        {
            Write(new[] { "Id", "health", "speed", "enabled", "label" },
                new object[] { "敌人-1", 0, 2.75, true, "测试内容" },
                new object[] { "1001", null, 1.5, false, "" });
            Read();
            Assert.AreEqual("0", values[0][1]);
            Assert.AreEqual("2.75", values[0][2]);
            Assert.AreEqual("true", values[0][3]);
            Assert.AreEqual("测试内容", values[0][4]);
            Assert.AreEqual("", values[1][1]);
            Assert.AreEqual("false", values[1][3]);
            Assert.AreEqual(Path.GetFileNameWithoutExtension(path), table.GetType().GetField("Name").GetValue(table));
        }

        [Test]
        public void EmptyWorkbookStillExportsHeader()
        {
            Write(new[] { "Id", "price" });
            Read();
            var method = typeof(ConfigExcelImporter).GetMethod("BuildOutputs", BindingFlags.NonPublic | BindingFlags.Static);
            var tables = Array.CreateInstance(table.GetType(), 1);
            tables.SetValue(table, 0);
            string jsonPath = "Temp/Json/" + Path.GetFileNameWithoutExtension(path) + ".json";
            table.GetType().GetField("OutputPath").SetValue(table, jsonPath);
            var outputs = (Dictionary<string, string>)method.Invoke(null, new object[] { tables });
            Assert.AreEqual(1, outputs.Count);
            StringAssert.Contains("\"headers\"", outputs[jsonPath]);
            StringAssert.Contains("\"price\"", outputs[jsonPath]);
            var parsed = ConfigJsonCodec.ReadTable(outputs[jsonPath], "Empty");
            Assert.AreEqual(0, parsed.Count);
        }

        [Test]
        public void RejectsDuplicateColumnsAndIds()
        {
            Write(new[] { "Id", "health", "health" }, new object[] { "EntryOne", 10, 20 });
            StringAssert.Contains("列名不能重复", Assert.Throws<FormatException>(Read).Message);
            Write(new[] { "Id", "health" }, new object[] { "EntryOne", 10 }, new object[] { "EntryOne", 20 });
            StringAssert.Contains("重复", Assert.Throws<FormatException>(Read).Message);
        }

        [Test]
        public void RejectsNonFiniteNumber()
        {
            Write(new[] { "Id", "speed" }, new object[] { "EntryOne", double.NaN });
            StringAssert.Contains("第 2 行 speed", Assert.Throws<FormatException>(Read).Message);
        }

        [Test, Description("按表名、Id 和列名读取表格 JSON，并支持嵌套文档 JSON 反序列化与缓存。")]
        public void ModuleReadsJsonTablesAndDocuments()
        {
            var text = new TextAsset(ConfigJsonCodec.WriteTable(
                new[] { "Id", "health", "speed", "enabled", "label", "empty", "letter", "date", "largeId" },
                new[] { new[] { "SameId", "100", "2.5", "true", "普通敌人", "", "A", "2026-11-13", "9223372036854775807" } }));
            var itemText = new TextAsset(ConfigJsonCodec.WriteTable(
                new[] { "Id", "price" },
                new[] { new[] { "SameId", "10" } }));
            var levelText = new TextAsset("{\"Version\":2,\"Grid\":[[0,1,2],[3,2,1]]}");
            var catalog = ScriptableObject.CreateInstance<ConfigCatalog>();
            var serialized = new SerializedObject(catalog);
            var tables = serialized.FindProperty("tables");
            tables.arraySize = 3;
            tables.GetArrayElementAtIndex(0).FindPropertyRelative("name").stringValue = "Enemies";
            tables.GetArrayElementAtIndex(0).FindPropertyRelative("text").objectReferenceValue = text;
            tables.GetArrayElementAtIndex(1).FindPropertyRelative("name").stringValue = "Items";
            tables.GetArrayElementAtIndex(1).FindPropertyRelative("text").objectReferenceValue = itemText;
            tables.GetArrayElementAtIndex(2).FindPropertyRelative("name").stringValue = "Levels";
            tables.GetArrayElementAtIndex(2).FindPropertyRelative("text").objectReferenceValue = levelText;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var module = new ConfigModule(catalog);
            var previousCulture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
                module.InitializeAsync().GetAwaiter().GetResult();
                Assert.IsTrue(module.HasConfig("Enemies"));
                Assert.IsFalse(module.HasConfig("Unknown"));
                CollectionAssert.AreEquivalent(new[] { "SameId" }, module.GetRowIds("Enemies"));
                Assert.IsTrue(module.TryGet("Enemies", "SameId", "health", out int triedHealth));
                Assert.AreEqual(100, triedHealth);
                Assert.IsFalse(module.TryGet("Enemies", "Missing", "health", out int _));
                Assert.IsFalse(module.TryGet("Unknown", "SameId", "health", out int _));
                Assert.AreEqual(100, module.Get<int>("Enemies", "SameId", "health"));
                Assert.AreEqual(100U, module.Get<uint>("Enemies", "SameId", "health"));
                Assert.AreEqual(100UL, module.Get<ulong>("Enemies", "SameId", "health"));
                Assert.AreEqual((short)100, module.Get<short>("Enemies", "SameId", "health"));
                Assert.AreEqual((ushort)100, module.Get<ushort>("Enemies", "SameId", "health"));
                Assert.AreEqual((byte)100, module.Get<byte>("Enemies", "SameId", "health"));
                Assert.AreEqual((sbyte)100, module.Get<sbyte>("Enemies", "SameId", "health"));
                Assert.AreEqual(long.MaxValue, module.Get<long>("Enemies", "SameId", "largeId"));
                Assert.AreEqual(2.5f, module.Get<float>("Enemies", "SameId", "speed"));
                Assert.AreEqual(2.5d, module.Get<double>("Enemies", "SameId", "speed"));
                Assert.AreEqual(2.5m, module.Get<decimal>("Enemies", "SameId", "speed"));
                Assert.IsTrue(module.Get<bool>("Enemies", "SameId", "enabled"));
                Assert.AreEqual("普通敌人", module.Get<string>("Enemies", "SameId", "label"));
                Assert.AreEqual("普通敌人", module.Get<object>("Enemies", "SameId", "label"));
                Assert.AreEqual('A', module.Get<char>("Enemies", "SameId", "letter"));
                Assert.AreEqual(new DateTime(2026, 11, 13), module.Get<DateTime>("Enemies", "SameId", "date"));
                Assert.AreEqual(10, module.Get<int>("Items", "SameId", "price"));
                Assert.AreEqual("", module.Get<string>("Enemies", "SameId", "empty"));

                var pack = module.GetDocument<ConfigTestLevelPack>("Levels");
                Assert.AreEqual(2, pack.Version);
                CollectionAssert.AreEqual(new[] { 0, 1, 2 }, pack.Grid[0]);
                CollectionAssert.AreEqual(new[] { 3, 2, 1 }, pack.Grid[1]);
                Assert.AreSame(pack, module.GetDocument<ConfigTestLevelPack>("Levels"));

                Assert.Throws<ArgumentException>(() => module.Get<int>("Enemies", "Missing", "health"));
                Assert.Throws<ArgumentException>(() => module.Get<int>("Enemies", "SameId", "missing"));
                Assert.Throws<FormatException>(() => module.Get<int>("Enemies", "SameId", "empty"));
                Assert.Throws<OverflowException>(() => module.Get<int>("Enemies", "SameId", "largeId"));
                Assert.Throws<InvalidCastException>(() => module.Get<DayOfWeek>("Enemies", "SameId", "health"));
            }
            finally
            {
                CultureInfo.CurrentCulture = previousCulture;
                module.ShutdownAsync().GetAwaiter().GetResult();
                UnityEngine.Object.DestroyImmediate(catalog);
                UnityEngine.Object.DestroyImmediate(text);
                UnityEngine.Object.DestroyImmediate(itemText);
                UnityEngine.Object.DestroyImmediate(levelText);
            }
        }

        private void Read()
        {
            var method = typeof(ConfigExcelImporter).GetMethod("ReadSource", BindingFlags.NonPublic | BindingFlags.Static);
            try { table = method.Invoke(null, new object[] { path }); }
            catch (TargetInvocationException error) { throw error.InnerException; }
            values.Clear();
            values.AddRange((List<string[]>)table.GetType().GetField("Rows").GetValue(table));
        }

        private void Write(string[] headers, params object[][] rows)
        {
            bool updating = File.Exists(path);
            using var zip = ZipFile.Open(path, updating ? ZipArchiveMode.Update : ZipArchiveMode.Create);
            if (updating)
                foreach (string name in new[] { "xl/workbook.xml", "xl/_rels/workbook.xml.rels", "xl/worksheets/sheet1.xml" }) zip.GetEntry(name)?.Delete();
            XNamespace main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            XNamespace relation = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
            Save(zip, "xl/workbook.xml", new XElement(main + "workbook", new XElement(main + "sheets",
                new XElement(main + "sheet", new XAttribute("name", "Enemies"), new XAttribute(relation + "id", "rId1")))));
            Save(zip, "xl/_rels/workbook.xml.rels", new XElement("Relationships", new XElement("Relationship", new XAttribute("Id", "rId1"), new XAttribute("Target", "worksheets/sheet1.xml"))));
            var data = new XElement(main + "sheetData");
            var all = new List<object[]> { headers };
            all.AddRange(rows);
            for (int r = 0; r < all.Count; r++)
            {
                var row = new XElement(main + "row", new XAttribute("r", r + 1));
                for (int c = 0; c < all[r].Length; c++)
                {
                    object value = all[r][c];
                    if (value == null) continue;
                    var cell = new XElement(main + "c", new XAttribute("r", ((char)('A' + c)).ToString() + (r + 1)));
                    if (value is string text) cell.Add(new XAttribute("t", "inlineStr"), new XElement(main + "is", new XElement(main + "t", text)));
                    else if (value is bool flag) cell.Add(new XAttribute("t", "b"), new XElement(main + "v", flag ? "1" : "0"));
                    else cell.Add(new XElement(main + "v", Convert.ToString(value, CultureInfo.InvariantCulture)));
                    row.Add(cell);
                }
                data.Add(row);
            }
            Save(zip, "xl/worksheets/sheet1.xml", new XElement(main + "worksheet", data));
        }

        private static void Save(ZipArchive zip, string path, XElement xml)
        {
            using var stream = zip.CreateEntry(path).Open();
            new XDocument(xml).Save(stream);
        }
    }
}
