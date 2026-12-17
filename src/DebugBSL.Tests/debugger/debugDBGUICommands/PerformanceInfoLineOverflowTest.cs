using com.github.yukon39.DebugBSL.debugger.debugDBGUICommands;
using com.github.yukon39.DebugBSL.debugger.debugMeasure;
using com.github.yukon39.DebugBSL.debugger.debugRDBGRequestResponse;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml;

namespace com.github.yukon39.DebugBSL.Tests.debugger.debugDBGUICommands
{
    class PerformanceInfoLineOverflowTest
    {
        private const string LineInfo = @"<debugMeasure:lineInfo>
          <debugMeasure:lineNo>5</debugMeasure:lineNo>
          <debugMeasure:frequency>1</debugMeasure:frequency>
          <debugMeasure:durability>85</debugMeasure:durability>
          <debugMeasure:pureDurability>85</debugMeasure:pureDurability>
          <debugMeasure:serverCallSignal>0</debugMeasure:serverCallSignal>
        </debugMeasure:lineInfo>";

        private static string LineXml(int lineNo, string frequency, string durability, string pureDurability) =>
            $@"<debugMeasure:lineInfo>
          <debugMeasure:lineNo>{lineNo}</debugMeasure:lineNo>
          <debugMeasure:frequency>{frequency}</debugMeasure:frequency>
          <debugMeasure:durability>{durability}</debugMeasure:durability>
          <debugMeasure:pureDurability>{pureDurability}</debugMeasure:pureDurability>
          <debugMeasure:serverCallSignal>0</debugMeasure:serverCallSignal>
        </debugMeasure:lineInfo>";

        private static List<PerformanceInfoLine> Lines(params string[] lineInfos)
        {
            var xmlString = UtilsTest.XmlString("debugger", "debugDBGUICommands", "DBGUIExtCmdInfoMeasureTest.xml");
            var template = LineInfo.Replace("\r\n", "\n");
            xmlString = xmlString.Replace("\r\n", "\n");
            Assert.That(xmlString, Does.Contain(template));
            xmlString = xmlString.Replace(template, string.Join("\n", lineInfos));

            var response = DebuggerXmlSerializer.Deserialize<RDBGPingDebugUIResponse>(xmlString);

            var infoMeasure = response.Result[0] as DBGUIExtCmdInfoMeasure;
            return infoMeasure.Measure.ModuleData[0].LineInfo;
        }

        // vanessa-runner (КонвертерПокрытия/СлияниеПокрытия) counts a line as covered when count = Frequency > 0
        private static int CoveredLines(IEnumerable<PerformanceInfoLine> lines) =>
            lines.Count(x => x.Frequency > 0);

        [TestCase("0")]
        [TestCase("1")]
        [TestCase("85")]
        [TestCase("-5")]
        [TestCase("+7")]
        [TestCase(" 42 ")]
        [TestCase("007")]
        [TestCase("2147483647")]
        [TestCase("-2147483648")]
        [TestCase("9223372036854775807")]
        [TestCase("-9223372036854775808")]
        public void TestValuesInRangeAreReadAsBefore(string value)
        {
            // Given: a value the stock XmlSerializer (XmlConvert) reads without error
            var expected = XmlConvert.ToInt64(value);

            // When
            var line = Lines(LineXml(5, "1", value, value))[0];

            // Then: exactly the same as before the fix
            Assert.That(line.Durability, Is.EqualTo(expected));
            Assert.That(line.PureDurability, Is.EqualTo(expected));
        }

        [TestCase("1")]
        [TestCase("0")]
        [TestCase("-1")]
        [TestCase("2147483647")]
        [TestCase("-2147483648")]
        public void TestFrequencyInRangeIsReadAsBefore(string value)
        {
            var line = Lines(LineXml(5, value, "85", "85"))[0];

            Assert.That(line.Frequency, Is.EqualTo(XmlConvert.ToInt32(value)));
        }

        [TestCase("9223372036854775808", long.MaxValue)]
        [TestCase("18446744073709551615", long.MaxValue)]
        [TestCase("340282366920938463463374607431768211455", long.MaxValue)]
        [TestCase("-9223372036854775809", long.MinValue)]
        public void TestDurabilityOutOfRangeIsSaturated(string value, long expected)
        {
            // Given: 8.3.27 sometimes sends durability above Int64.MaxValue (stock build: OverflowException)
            // When
            var line = Lines(LineXml(5, "3", value, value))[0];

            // Then: the line is kept with its frequency, the duration is saturated
            Assert.That(line.LineNo, Is.EqualTo(5));
            Assert.That(line.Frequency, Is.EqualTo(3));
            Assert.That(line.Durability, Is.EqualTo(expected));
            Assert.That(line.PureDurability, Is.EqualTo(expected));
        }

        [TestCase("2147483648", int.MaxValue)]
        [TestCase("18446744073709551615", int.MaxValue)]
        [TestCase("-2147483649", int.MinValue)]
        public void TestFrequencyOutOfRangeIsSaturated(string value, int expected)
        {
            var line = Lines(LineXml(5, value, "85", "85"))[0];

            Assert.That(line.Frequency, Is.EqualTo(expected));
            Assert.That(line.Durability, Is.EqualTo(85));
        }

        [Test]
        public void TestExecutedLineWithFrequencyOverflowStaysCovered()
        {
            // Given: an executed line whose frequency does not fit Int32
            // When
            var lines = Lines(LineXml(7, "4294967296", "10", "10"));

            // Then
            Assert.That(CoveredLines(lines), Is.EqualTo(1));
        }

        [Test]
        public void TestOneBadLineDoesNotLoseOtherLines()
        {
            // Given: three executed lines, the middle one with an overflowing durability and pureDurability
            // When
            var lines = Lines(
                LineXml(5, "1", "85", "80"),
                LineXml(6, "2", "18446744073709551615", "18446744073709551615"),
                LineXml(8, "12", "300", "290"));

            // Then: all lines and the coverage are kept, good values are exact
            Assert.That(lines.Select(x => x.LineNo), Is.EqualTo(new[] { 5, 6, 8 }));
            Assert.That(lines.Select(x => x.Frequency), Is.EqualTo(new[] { 1, 2, 12 }));
            Assert.That(lines.Select(x => x.Durability), Is.EqualTo(new[] { 85L, long.MaxValue, 300L }));
            Assert.That(lines.Select(x => x.PureDurability), Is.EqualTo(new[] { 80L, long.MaxValue, 290L }));
            Assert.That(CoveredLines(lines), Is.EqualTo(3));
        }

        [TestCase("abc")]
        [TestCase("")]
        [TestCase("1.5")]
        [TestCase("1e3")]
        public void TestNotANumberStillFails(string value)
        {
            // Not a number is a protocol error: it fails as with the stock build, nothing is invented
            Assert.Throws<InvalidOperationException>(() => Lines(LineXml(5, "1", value, "85")));
            Assert.Throws<InvalidOperationException>(() => Lines(LineXml(5, value, "85", "85")));
        }

        [Test]
        public void TestMalformedXmlStillFails()
        {
            var xmlString = UtilsTest.XmlString("debugger", "debugDBGUICommands", "DBGUIExtCmdInfoMeasureTest.xml");
            xmlString = xmlString.Substring(0, xmlString.IndexOf("</debugMeasure:durability>", StringComparison.Ordinal));

            Assert.Throws<InvalidOperationException>(() => DebuggerXmlSerializer.Deserialize<RDBGPingDebugUIResponse>(xmlString));
        }

        [Test]
        public void TestSerializationIsAsBefore()
        {
            // Given
            var line = new PerformanceInfoLine { LineNo = 5, Frequency = 2, Durability = 85, PureDurability = -1 };

            // When
            var xml = DebuggerXmlSerializer.Serialize(line);

            // Then: the same document as the stock build writes (captured from v0.5.0)
            const string ns = " xmlns=\"http://v8.1c.ru/8.3/debugger/debugMeasure\"";
            var expected = string.Join(Environment.NewLine,
                "<?xml version=\"1.0\" encoding=\"utf-16\"?>",
                "<PerformanceInfoLine xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\""
                + " xmlns:cfg=\"http://v8.1c.ru/8.1/data/enterprise/current-config\""
                + " xmlns:v8=\"http://v8.1c.ru/8.1/data/core\""
                + " xmlns:debugAutoAttach=\"http://v8.1c.ru/8.3/debugger/debugAutoAttach\""
                + " xmlns:debugRDBGRequestResponse=\"http://v8.1c.ru/8.3/debugger/debugRDBGRequestResponse\""
                + " xmlns:debugRTEFilter=\"http://v8.1c.ru/8.3/debugger/debugRTEFilter\">",
                $"  <lineNo{ns}>5</lineNo>",
                $"  <frequency{ns}>2</frequency>",
                $"  <durability{ns}>85</durability>",
                $"  <pureDurability{ns}>-1</pureDurability>",
                $"  <serverCallSignal{ns}>0</serverCallSignal>",
                "</PerformanceInfoLine>");
            Assert.That(xml, Is.EqualTo(expected));
        }
    }
}
