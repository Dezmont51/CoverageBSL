using System.Globalization;
using System.Xml.Serialization;

namespace com.github.yukon39.DebugBSL.debugger.debugMeasure
{
    [XmlType(Namespace = "http://v8.1c.ru/8.3/debugger/debugMeasure")]
    public class PerformanceInfoLine
    {
        [XmlElement(ElementName = "lineNo")]
        public int LineNo { get; set; }

        // The debug server sometimes sends garbage measure values that do not fit the numeric type
        // (seen on 8.3.27: durability above Int64.MaxValue). XmlSerializer then throws OverflowException
        // and the whole ping answer is lost, which kills the coverage client. Numbers are read as text
        // and an unusable value becomes 0: the line is still reported as executed.
        [XmlIgnore]
        public int Frequency { get; set; }

        [XmlElement(ElementName = "frequency")]
        public string FrequencyXml
        {
            get => Frequency.ToString(CultureInfo.InvariantCulture);
            set => Frequency = (int)Clamp(value, int.MaxValue);
        }

        [XmlIgnore]
        public long Durability { get; set; }

        [XmlElement(ElementName = "durability")]
        public string DurabilityXml
        {
            get => Durability.ToString(CultureInfo.InvariantCulture);
            set => Durability = Clamp(value, long.MaxValue);
        }

        [XmlIgnore]
        public long PureDurability { get; set; }

        [XmlElement(ElementName = "pureDurability")]
        public string PureDurabilityXml
        {
            get => PureDurability.ToString(CultureInfo.InvariantCulture);
            set => PureDurability = Clamp(value, long.MaxValue);
        }

        [XmlElement(ElementName = "serverCallSignal")]
        public byte ServerCallSignal { get; set; }

        // Parses a measure value; values out of 0..max or not numbers give 0.
        internal static long Clamp(string value, long max)
        {
            if (long.TryParse(value?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var result)
                && result >= 0 && result <= max)
            {
                return result;
            }
            return 0;
        }
    }
}
