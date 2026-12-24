using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;
using NUnit.Framework;
using ShellGF.Editor.Configuration;
using ShellGF.Runtime.Configuration;
using UnityEditor;
using UnityEngine;

namespace ShellGF.Tests.EditMode
{
    public sealed class ConfigTableEditorTests
    {
        [Test, Description("创建的 xlsx 包含可编辑表头、合法关系地址和样式，不需要 Office。")]
        public void WorkbookTemplateContainsHeadersAndRelationships()
        {
            var writer = typeof(ConfigTableEditor).Assembly.GetType("ShellGF.Editor.Excel.ExcelWorkbookWriter");
            using var memory = new MemoryStream();
            writer.GetMethod("Write", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { memory, new[] { "Id", "Context", "cost", "cooldown" } });
            memory.Position = 0;
            using var zip = new ZipArchive(memory, ZipArchiveMode.Read);
            XNamespace main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            using (var sheetStream = zip.GetEntry("xl/worksheets/sheet1.xml").Open())
            {
                var sheet = XDocument.Load(sheetStream);
                CollectionAssert.AreEqual(new[] { "Id", "Context", "cost", "cooldown" }, sheet.Descendants(main + "t").Select(cell => cell.Value));
            }
            using (var relations = zip.GetEntry("xl/_rels/workbook.xml.rels").Open())
            {
                var root = XDocument.Load(relations).Root;
                Assert.IsTrue(root.Elements().All(item => ((string)item.Attribute("Type")).StartsWith("http://schemas.openxmlformats.org/officeDocument/2006/relationships/", StringComparison.Ordinal)));
            }
            Assert.IsNotNull(zip.GetEntry("[Content_Types].xml"));
            Assert.IsNotNull(zip.GetEntry("xl/styles.xml"));
        }

        [TestCase("Enemies")]
        [TestCase("Items")]
        [Description("单独移动任意表的 JSON 后，独立导表器仍更新各自文件，保留 GUID 和引用，不在其他目录生成副本。")]
        public void ExportKeepsEachJsonPathAndGuid(string movedTable)
        {
            string folder = "Assets/ShellGFConfigPathTest_" + Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets", Path.GetFileName(folder));
            AssetDatabase.CreateFolder(folder, "Moved");
            try
            {
                var catalog = ScriptableObject.CreateInstance<ConfigCatalog>();
                AssetDatabase.CreateAsset(catalog, folder + "/Catalog.asset");
                var serialized = new SerializedObject(catalog);
                var entries = serialized.FindProperty("tables");
                entries.arraySize = 2;
                string[] names = { "Enemies", "Items" };
                var excelPaths = new string[2];
                var guids = new string[2];
                for (int i = 0; i < names.Length; i++)
                {
                    string name = names[i];
                    excelPaths[i] = folder + "/" + name + ".xlsx";
                    Assert.IsTrue(AssetDatabase.CopyAsset("Assets/ShellGF/Configuration/Editor/Excel/" + name + ".xlsx", excelPaths[i]));
                    string jsonPath = folder + "/" + name + ".json";
                    File.WriteAllText(jsonPath, "{}");
                    AssetDatabase.ImportAsset(jsonPath, ImportAssetOptions.ForceSynchronousImport);
                    guids[i] = AssetDatabase.AssetPathToGUID(jsonPath);
                    entries.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue = name;
                    entries.GetArrayElementAtIndex(i).FindPropertyRelative("text").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>(jsonPath);
                }
                serialized.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssetIfDirty(catalog);
                Assert.IsEmpty(AssetDatabase.MoveAsset(folder + "/" + movedTable + ".json", folder + "/Moved/" + movedTable + ".json"));

                ConfigExcelImporter.ImportFiles(excelPaths, folder, catalog);
                serialized.Update();
                entries = serialized.FindProperty("tables");
                for (int i = 0; i < names.Length; i++)
                {
                    string jsonPath = folder + (names[i] == movedTable ? "/Moved/" : "/") + names[i] + ".json";
                    Assert.AreEqual(guids[i], AssetDatabase.AssetPathToGUID(jsonPath));
                    Assert.AreEqual(jsonPath, AssetDatabase.GetAssetPath(entries.GetArrayElementAtIndex(i).FindPropertyRelative("text").objectReferenceValue));
                    Assert.AreEqual(jsonPath, ConfigExcelImporter.ResolveJsonAssetPath(names[i], folder, catalog));
                    Assert.Greater(ConfigJsonCodec.ReadTable(File.ReadAllText(jsonPath), names[i]).Count, 0);
                    string extraPath = folder + (names[i] == movedTable ? "/" : "/Moved/") + names[i] + ".json";
                    Assert.IsFalse(File.Exists(extraPath));
                }
            }
            finally
            {
                SessionState.EraseString("ShellGF.CatalogInspector.Pending");
                AssetDatabase.DeleteAsset(folder);
            }
        }

        [Test, Description("删除 Excel 配置时同步删除该表的 Excel、JSON 和目录登记，保留其他配置。")]
        public void DeleteExcelClearsOnlySelectedTable()
        {
            string folder = "Assets/ShellGFConfigTableTest_" + Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets", Path.GetFileName(folder));
            try
            {
                foreach (string name in new[] { "Enemies", "Items" })
                {
                    Assert.IsTrue(AssetDatabase.CopyAsset("Assets/ShellGF/Configuration/Editor/Excel/" + name + ".xlsx", folder + "/" + name + ".xlsx"));
                    Assert.IsTrue(AssetDatabase.CopyAsset("Assets/ShellGF/Configuration/Json/" + name + ".json", folder + "/" + name + ".json"));
                }
                var enemyJson = AssetDatabase.LoadAssetAtPath<TextAsset>(folder + "/Enemies.json");
                var itemJson = AssetDatabase.LoadAssetAtPath<TextAsset>(folder + "/Items.json");
                var catalog = ScriptableObject.CreateInstance<ConfigCatalog>();
                AssetDatabase.CreateAsset(catalog, folder + "/Catalog.asset");
                var serialized = new SerializedObject(catalog);
                var entries = serialized.FindProperty("tables");
                entries.arraySize = 2;
                entries.GetArrayElementAtIndex(0).FindPropertyRelative("name").stringValue = "Enemies";
                entries.GetArrayElementAtIndex(0).FindPropertyRelative("text").objectReferenceValue = enemyJson;
                entries.GetArrayElementAtIndex(1).FindPropertyRelative("name").stringValue = "Items";
                entries.GetArrayElementAtIndex(1).FindPropertyRelative("text").objectReferenceValue = itemJson;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssetIfDirty(catalog);

                ConfigTableEditor.DeleteExcel(folder + "/Items.xlsx", folder, catalog);
                serialized.Update();
                Assert.AreEqual(1, serialized.FindProperty("tables").arraySize);
                Assert.IsFalse(File.Exists(folder + "/Items.xlsx"));
                Assert.IsFalse(File.Exists(folder + "/Items.json"));
                Assert.IsTrue(File.Exists(folder + "/Enemies.xlsx"));
                Assert.IsTrue(File.Exists(folder + "/Enemies.json"));

                ConfigTableEditor.DeleteExcel(folder + "/Enemies.xlsx", folder, catalog);
                serialized.Update();
                Assert.AreEqual(0, serialized.FindProperty("tables").arraySize);
                Assert.IsFalse(File.Exists(folder + "/Enemies.xlsx"));
                Assert.IsFalse(File.Exists(folder + "/Enemies.json"));
            }
            finally
            {
                SessionState.EraseString("ShellGF.CatalogInspector.Pending");
                AssetDatabase.DeleteAsset(folder);
            }
        }

        [Test, Description("独立 JSON 登记在 Excel 导出时保留，移除登记时保留原 JSON 文件。")]
        public void StandaloneJsonRegistrationPersistsAcrossExcelImport()
        {
            string folder = "Assets/ShellGFConfigJsonTest_" + Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets", Path.GetFileName(folder));
            try
            {
                string excelPath = folder + "/Enemies.xlsx";
                Assert.IsTrue(AssetDatabase.CopyAsset("Assets/ShellGF/Configuration/Editor/Excel/Enemies.xlsx", excelPath));
                string levelsPath = folder + "/Levels.json";
                File.WriteAllText(levelsPath, "{\"levels\":[1,2,3]}");
                AssetDatabase.ImportAsset(levelsPath, ImportAssetOptions.ForceSynchronousImport);

                var catalog = ScriptableObject.CreateInstance<ConfigCatalog>();
                AssetDatabase.CreateAsset(catalog, folder + "/Catalog.asset");
                var levelsJson = AssetDatabase.LoadAssetAtPath<TextAsset>(levelsPath);

                ConfigTableEditor.RegisterJson(catalog, levelsJson);
                ConfigExcelImporter.ImportFiles(new[] { excelPath }, folder, catalog);

                var serialized = new SerializedObject(catalog);
                Assert.AreEqual(2, serialized.FindProperty("tables").arraySize);

                ConfigTableEditor.RemoveJson(catalog, levelsJson);
                serialized.Update();
                Assert.AreEqual(1, serialized.FindProperty("tables").arraySize);
                Assert.IsTrue(File.Exists(levelsPath));
            }
            finally
            {
                SessionState.EraseString("ShellGF.CatalogInspector.Pending");
                AssetDatabase.DeleteAsset(folder);
            }
        }
    }
}
