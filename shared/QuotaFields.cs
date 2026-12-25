using System;
using System.Collections.Generic;
using System.Globalization;

// Keep missing fields distinct from an explicit zero, including numeric JSON strings.
internal static class QuotaFields
{
    internal static bool Number(Dictionary<string, object> fields, string name, out double result)
    {
        result = 0;
        object raw;
        if (!fields.TryGetValue(name, out raw) || raw == null || raw is bool) return false;
        return double.TryParse(Convert.ToString(raw, CultureInfo.InvariantCulture), NumberStyles.Float,
            CultureInfo.InvariantCulture, out result) && !double.IsInfinity(result) && !double.IsNaN(result) && result >= 0;
    }

    internal static bool OptionalTime(Dictionary<string, object> fields, string name, out long result)
    {
        result = 0;
        if (!fields.ContainsKey(name) || fields[name] == null) return true;
        double value;
        if (!Number(fields, name, out value) || value > 253402300799999L || value != Math.Truncate(value)) return false;
        result = (long)value;
        return true;
    }
}
