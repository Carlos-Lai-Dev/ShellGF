using System;
using NUnit.Framework;
using ShellGF.Runtime.Configuration;

namespace ShellGF.Tests.EditMode
{
    public sealed class ConfigJsonCodecTests
    {
        [Test]
        public void RoundTripsTabsQuotesNewlinesAndEmptyFields()
        {
            var headers = new[] { "Id", "name", "note", "empty" };
            var rows = new[] { new[] { "001", "名字\t带Tab", "引号\"和\r\n换行", "" } };
            string json = ConfigJsonCodec.WriteTable(headers, rows);
            var parsed = ConfigJsonCodec.ReadTable(json, "Test");
            Assert.AreEqual(1, parsed.Count);
            Assert.AreEqual("名字\t带Tab", parsed["001"]["name"]);
            Assert.AreEqual("引号\"和\r\n换行", parsed["001"]["note"]);
            Assert.AreEqual("", parsed["001"]["empty"]);
        }

        [Test]
        public void EmptyTableKeepsHeadersAndReadsZeroRows()
        {
            string json = ConfigJsonCodec.WriteTable(new[] { "Id", "price" }, Array.Empty<string[]>());
            var parsed = ConfigJsonCodec.ReadTable(json, "Empty");
            Assert.AreEqual(0, parsed.Count);
        }

        [TestCase("")]
        [TestCase("{bad json")]
        [TestCase("[]")]
        [TestCase("{\"headers\":[],\"rows\":[]}")]
        [TestCase("{\"headers\":[\"name\"],\"rows\":[]}")]
        [TestCase("{\"headers\":[\"Id\",\"Id\"],\"rows\":[]}")]
        [TestCase("{\"headers\":[\"Id\"],\"rows\":[{\"Id\":\" 1\"}]}")]
        public void RejectsMalformedTableJson(string json)
        {
            Assert.Throws<FormatException>(() => ConfigJsonCodec.ReadTable(json, "Bad"));
        }
    }
}
