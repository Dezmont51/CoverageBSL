using com.github.yukon39.DebugBSL.debugger.debugDBGUICommands;
using com.github.yukon39.DebugBSL.debugger.debugRDBGRequestResponse;
using NUnit.Framework;

namespace com.github.yukon39.DebugBSL.Tests.debugger.debugDBGUICommands
{
    class PerformanceInfoLineOverflowTest
    {
        [Test]
        public void TestDurabilityOverflowIsIgnored()
        {
            // Given: 8.3.27 sometimes sends durability above Int64.MaxValue
            var xmlString = UtilsTest.XmlString("debugger", "debugDBGUICommands", "DBGUIExtCmdInfoMeasureTest.xml")
                .Replace("<debugMeasure:durability>85<", "<debugMeasure:durability>18446744073709551615<")
                .Replace("<debugMeasure:pureDurability>85<", "<debugMeasure:pureDurability>-5<");

            // When
            var response = DebuggerXmlSerializer.Deserialize<RDBGPingDebugUIResponse>(xmlString);

            // Then
            var infoMeasure = response.Result[0] as DBGUIExtCmdInfoMeasure;
            var lineInfo = infoMeasure.Measure.ModuleData[0].LineInfo[0];
            Assert.That(lineInfo.LineNo, Is.GreaterThan(0));
            Assert.That(lineInfo.Frequency, Is.GreaterThan(0));
            Assert.That(lineInfo.Durability, Is.EqualTo(0));
            Assert.That(lineInfo.PureDurability, Is.EqualTo(0));
        }

        [Test]
        public void TestNormalValuesAreKept()
        {
            var xmlString = UtilsTest.XmlString("debugger", "debugDBGUICommands", "DBGUIExtCmdInfoMeasureTest.xml");
            var response = DebuggerXmlSerializer.Deserialize<RDBGPingDebugUIResponse>(xmlString);
            var lineInfo = (response.Result[0] as DBGUIExtCmdInfoMeasure).Measure.ModuleData[0].LineInfo[0];
            Assert.That(lineInfo.Durability, Is.EqualTo(85));
            Assert.That(lineInfo.PureDurability, Is.EqualTo(85));
        }
    }
}
