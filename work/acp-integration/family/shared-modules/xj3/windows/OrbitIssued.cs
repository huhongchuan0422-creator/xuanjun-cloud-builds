using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Xml;
using System.Xml.Linq;

public static class OrbitIssued
{
    public sealed class Statistics
    {
        public readonly string Scope = "issued-tickets";
        public readonly bool CoverageVerified = false;
        public readonly string Timezone = "UTC+08:00";
        public DateTime GeneratedAtUtc { get; internal set; }
        public DateTime BeijingDate { get; internal set; }
        public long Registered, Running, Completed, Held, Waiting, Failed, Closed;
        public long CompletedToday, CompletedYesterday, Issued1, Issued7, Issued30, Completed7, Completed30;
        public long[] DailyIssued { get; internal set; }
        public long[] DailyCompleted { get; internal set; }
        public long? DeliveryN;
        public long? ClaimN, WorkbenchResolved;
        public double? ClaimMedianSeconds, ClaimP90Seconds;
        public long? ConsultationN;
        public double? ConsultationMedianSeconds, ConsultationP90Seconds;
        public double? MedianSeconds, P90Seconds;
    }

    static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    static readonly string[] TimestampFormats = {
        "yyyy-MM-dd'T'HH:mm:ss'Z'", "yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'"
    };

    static void Require(bool ok)
    {
        if (!ok) throw new InvalidDataException("Invalid issued statistics.");
    }

    static bool Typed(XElement value, string type)
    {
        return value != null && (string)value.Attribute("type") == type;
    }

    static XElement Field(XElement obj, string name)
    {
        Require(Typed(obj, "object"));
        var matches = obj.Elements(name).Take(2).ToArray();
        Require(matches.Length == 1);
        return matches[0];
    }

    static long Count(XElement value)
    {
        long count;
        Require(Typed(value, "number"));
        Require(long.TryParse(value.Value, NumberStyles.None, Invariant, out count));
        return count;
    }

    static double Seconds(XElement value)
    {
        double seconds;
        Require(Typed(value, "number"));
        Require(double.TryParse(value.Value, NumberStyles.Float, Invariant, out seconds)
            && !double.IsNaN(seconds) && !double.IsInfinity(seconds) && seconds >= 0);
        return seconds;
    }

    static void Literal(XElement obj, string name, string type, string value)
    {
        var field = Field(obj, name);
        Require(Typed(field, type) && field.Value == value);
    }

    static long[] Series(XElement array)
    {
        Require(Typed(array, "array"));
        var rows = array.Elements().Take(31).ToArray();
        Require(rows.Length == 30);
        var counts = new long[30];
        for (int i = 0; i < 30; i++)
            counts[i] = Count(rows[i]);
        return counts;
    }

    // The framework JSON reader can synthesize the root close at EOF.
    static bool HasCompleteRoot(byte[] json)
    {
        int i = 0, end = json.Length;
        if (end >= 3 && json[0] == 0xef && json[1] == 0xbb && json[2] == 0xbf) i = 3;
        while (i < end && IsJsonSpace(json[i])) i++;
        while (end > i && IsJsonSpace(json[end - 1])) end--;
        if (i == end || json[i] != '{') return false;
        int depth = 0;
        bool inString = false;
        for (; i < end; i++)
        {
            byte b = json[i];
            if (inString)
            {
                if (b == '\\') i++;
                else if (b == '"') inString = false;
            }
            else if (b == '"') inString = true;
            else if (b == '{') depth++;
            else if (b == '}' && --depth == 0) return i == end - 1;
        }
        return false;
    }

    static bool IsJsonSpace(byte b)
    {
        return b == ' ' || b == '\t' || b == '\r' || b == '\n';
    }

    public static bool TryRead(byte[] json, DateTime nowUtc, out Statistics result)
    {
        result = null;
        if (nowUtc.Kind != DateTimeKind.Utc || json == null || json.Length == 0 || json.Length > 32768 || !HasCompleteRoot(json))
            return false;
        try
        {
            XElement root;
            using (var reader = JsonReaderWriterFactory.CreateJsonReader(json, new XmlDictionaryReaderQuotas()))
            {
                root = XElement.Load(reader);
            }
            Require(Count(Field(root, "schemaVersion")) == 1);
            Literal(root, "scope", "string", "issued-tickets");
            Literal(root, "coverageVerified", "boolean", "false");
            Literal(root, "timezone", "string", "UTC+08:00");
            var stamp = Field(root, "generatedAt");
            DateTime generated;
            Require(Typed(stamp, "string"));
            Require(DateTime.TryParseExact(stamp.Value, TimestampFormats, Invariant,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out generated));
            var age = nowUtc - generated;
            Require(age >= TimeSpan.FromSeconds(-60) && age < TimeSpan.FromSeconds(120));
            var date = generated.AddHours(8).Date;
            var c = Field(root, "counts");
            var output = new Statistics {
                GeneratedAtUtc = generated, BeijingDate = date,
                Registered = Count(Field(c, "registered")), Running = Count(Field(c, "running")),
                Completed = Count(Field(c, "completed")), Held = Count(Field(c, "held")),
                Waiting = Count(Field(c, "waiting")), Failed = Count(Field(c, "failed")),
                Closed = Count(Field(c, "closed"))
            };
            Require(output.Registered == checked(output.Running + output.Completed + output.Held
                + output.Waiting + output.Failed + output.Closed));
            var issued = Series(Field(root, "issued"));
            var completed = Series(Field(root, "completed"));
            output.Issued30 = issued.Sum();
            output.Completed30 = completed.Sum();
            Require(output.Issued30 <= output.Registered && output.Completed30 <= output.Completed);
            output.Issued1 = issued[29];
            output.Issued7 = issued.Skip(23).Sum();
            output.CompletedToday = completed[29];
            output.CompletedYesterday = completed[28];
            output.Completed7 = completed.Skip(23).Sum();
            output.DailyIssued = issued.ToArray();
            output.DailyCompleted = completed.ToArray();

            if (c.Element("workbenchResolved") != null)
            {
                var resolved = Field(c, "workbenchResolved");
                if (!Typed(resolved, "null"))
                    output.WorkbenchResolved = Count(resolved);
            }
            if (root.Element("claim") != null)
            {
                var claim = Field(root, "claim");
                if (!Typed(claim, "null"))
                {
                    var n = Count(Field(claim, "n"));
                    Require(n > 0 && n <= output.Registered);
                    var median = Seconds(Field(claim, "medianSeconds"));
                    var high = Seconds(Field(claim, "p90Seconds"));
                    Require(high >= median);
                    output.ClaimN = n;
                    output.ClaimMedianSeconds = median;
                    output.ClaimP90Seconds = high;
                }
            }
            if (root.Element("consultation") != null)
            {
                var consultation = Field(root, "consultation");
                if (!Typed(consultation, "null"))
                {
                    var n = Count(Field(consultation, "n"));
                    var median = Seconds(Field(consultation, "medianSeconds"));
                    var high = Seconds(Field(consultation, "p90Seconds"));
                    Require(n > 0 && high >= median);
                    output.ConsultationN = n;
                    output.ConsultationMedianSeconds = median;
                    output.ConsultationP90Seconds = high;
                }
            }
            var delivery = Field(root, "delivery");
            if (!Typed(delivery, "null"))
            {
                var n = Count(Field(delivery, "n"));
                Require(n > 0 && n <= output.Completed);
                output.DeliveryN = n;
                output.MedianSeconds = Seconds(Field(delivery, "medianSeconds"));
                output.P90Seconds = Seconds(Field(delivery, "p90Seconds"));
            }
            result = output;
            return true;
        }
        catch (XmlException) { return false; }
        catch (InvalidDataException) { return false; }
        catch (OverflowException) { return false; }
        catch (ArgumentException) { return false; }
        catch (System.Runtime.Serialization.SerializationException) { return false; }
    }
}
