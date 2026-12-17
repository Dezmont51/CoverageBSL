using System;
using System.ComponentModel;
using System.Globalization;
using System.Numerics;
using System.Threading;
using System.Xml;
using System.Xml.Serialization;

namespace com.github.yukon39.DebugBSL.debugger.debugMeasure
{
    [XmlType(Namespace = "http://v8.1c.ru/8.3/debugger/debugMeasure")]
    public class PerformanceInfoLine
    {
        // How many out-of-range values are reported to stderr; the rest are only saturated.
        private const int MaxReports = 20;
        private static int reports;

        [XmlElement(ElementName = "lineNo")]
        public int LineNo { get; set; }

        // The debug server (seen on 8.3.27) sometimes sends a measure value that does not fit the property
        // type: durability above Int64.MaxValue. With plain numeric properties XmlSerializer throws
        // OverflowException, the whole ping answer (all lines of all modules) is lost and the coverage client
        // dies. So measure values are read as text: a value that fits the type is kept exactly as before,
        // a number outside the type range is saturated to the nearest limit (an executed line keeps
        // Frequency > 0, so its coverage is not lost) and reported to stderr. A value that is not a number
        // still fails deserialization, as before.
        [XmlIgnore]
        public int Frequency { get; set; }

        [XmlElement(ElementName = "frequency")]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public string FrequencyXml
        {
            get => XmlConvert.ToString(Frequency);
            set => Frequency = (int)ParseMeasure(value, int.MinValue, int.MaxValue, "frequency", LineNo);
        }

        [XmlIgnore]
        public long Durability { get; set; }

        [XmlElement(ElementName = "durability")]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public string DurabilityXml
        {
            get => XmlConvert.ToString(Durability);
            set => Durability = ParseMeasure(value, long.MinValue, long.MaxValue, "durability", LineNo);
        }

        [XmlIgnore]
        public long PureDurability { get; set; }

        [XmlElement(ElementName = "pureDurability")]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public string PureDurabilityXml
        {
            get => XmlConvert.ToString(PureDurability);
            set => PureDurability = ParseMeasure(value, long.MinValue, long.MaxValue, "pureDurability", LineNo);
        }

        [XmlElement(ElementName = "serverCallSignal")]
        public byte ServerCallSignal { get; set; }

        internal static long ParseMeasure(string value, long min, long max, string name, int lineNo)
        {
            // Same syntax as XmlConvert.ToInt64: optional sign and digits, surrounding whitespace allowed.
            var number = BigInteger.Parse((value ?? string.Empty).Trim(), NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture);
            if (number >= min && number <= max)
            {
                return (long)number;
            }

            var result = number.Sign > 0 ? max : min;
            if (Interlocked.Increment(ref reports) <= MaxReports)
            {
                Console.Error.WriteLine(
                    $"DebugBSL: measure {name}={value} (line {lineNo}) is out of range, saturated to {result}");
            }
            return result;
        }
    }
}
