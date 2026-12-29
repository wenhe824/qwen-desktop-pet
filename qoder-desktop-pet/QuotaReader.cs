using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Automation;
using System.Web.Script.Serialization;

internal sealed class QoderQuotaSample
{
    internal double RemainingPercent { get; private set; }
    internal string Summary { get; private set; }
    internal DateTimeOffset ReadAt { get; private set; }
    internal double AddOnPercent { get; private set; }
    internal string AddOnSummary { get; private set; }
    internal bool HasAddOn { get { return AddOnPercent >= 0 && AddOnPercent <= 100 && !string.IsNullOrEmpty(AddOnSummary); } }
    internal bool IsManual { get; private set; }

    internal QoderQuotaSample(double remainingPercent, string summary, DateTimeOffset readAt, bool isManual, double addOnPercent = -1, string addOnSummary = "")
    {
        RemainingPercent = remainingPercent;
        Summary = summary;
        ReadAt = readAt;
        IsManual = isManual;
        AddOnPercent = addOnPercent;
        AddOnSummary = addOnSummary;
    }
}

internal static class QuotaReader
{
    private const string UsageSummaryMarker = "用量响应摘要";
    private const int LogTailLimitBytes = 512 * 1024;

    private static string LogsRootDir
    {
        get
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                @"com.qodercn.app.stable\logs");
        }
    }

    internal static bool HasUsageLog()
    {
        return ReadLog() != null;
    }

    internal static QoderQuotaSample ReadLog()
    {
        try
        {
            string dir = LogsRootDir;
            if (!Directory.Exists(dir)) return null;
            string[] sessions = Directory.GetDirectories(dir);
            Array.Sort(sessions, StringComparer.OrdinalIgnoreCase);
            for (int i = sessions.Length - 1; i >= 0; i--)
            {
                string mainLog = Path.Combine(sessions[i], "main.log");
                if (!File.Exists(mainLog)) continue;
                string tail = ReadTail(mainLog, LogTailLimitBytes);
                if (string.IsNullOrEmpty(tail)) continue;
                string[] lines = tail.Split('\n');
                for (int j = lines.Length - 1; j >= 0; j--)
                {
                    QoderQuotaSample sample = ParseUsageLogLine(lines[j]);
                    if (sample != null)
                    {
                        var age = DateTimeOffset.Now - sample.ReadAt;
                        return age >= TimeSpan.FromMinutes(-5) && age < TimeSpan.FromDays(1) ? sample : null;
                    }
                    if (lines[j].Contains(UsageSummaryMarker)) return null;
                }
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        catch (ArgumentException) { }
        return null;
    }

    private static string ReadTail(string path, int maxBytes)
    {
        using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        {
            long length = stream.Length;
            long start = length > maxBytes ? length - maxBytes : 0;
            stream.Seek(start, SeekOrigin.Begin);
            var buffer = new byte[length - start];
            int read = 0;
            while (read < buffer.Length)
            {
                int n = stream.Read(buffer, read, buffer.Length - read);
                if (n <= 0) break;
                read += n;
            }
            return Encoding.UTF8.GetString(buffer, 0, read);
        }
    }

    internal static QoderQuotaSample ParseUsageLogLine(string line)
    {
        if (string.IsNullOrEmpty(line)) return null;
        int marker = line.IndexOf(UsageSummaryMarker, StringComparison.Ordinal);
        if (marker < 0) return null;
        int brace = line.IndexOf('{', marker);
        if (brace < 0) return null;
        string json = line.Substring(brace).Trim();
        DateTimeOffset readAt = DateTimeOffset.MinValue;
        if (line.Length > 0 && line[0] == '[')
        {
            int close = line.IndexOf(']');
            if (close > 1)
            {
                DateTimeOffset parsed;
                if (DateTimeOffset.TryParse(line.Substring(1, close - 1), CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out parsed))
                    readAt = parsed.ToLocalTime();
            }
        }
        if (readAt == DateTimeOffset.MinValue) return null;
        return ParseUsageSummary(json, readAt);
    }

    internal static QoderQuotaSample ParseUsageSummary(string json, DateTimeOffset readAt)
    {
        if (string.IsNullOrEmpty(json)) return null;
        Dictionary<string, object> root;
        try { root = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json); }
        catch (ArgumentException) { return null; }
        catch (InvalidOperationException) { return null; }
        if (root == null) return null;
        double status;
        if (root.ContainsKey("status") && (!QuotaFields.Number(root, "status", out status) ||
            (status != 0 && status != 200))) return null;
        object usageRaw;
        if (!root.TryGetValue("qoderUsage", out usageRaw)) return null;
        var usage = usageRaw as Dictionary<string, object>;
        if (usage == null) return null;
        double total, remaining, extraTotal, extraRemaining;
        bool exceeded = ToBoolValue(usage, "isQuotaExceeded");
        bool hasPack = ReadBalance(usage, "addOnQuota", false, out extraTotal, out extraRemaining) && extraTotal > 0;
        if (!ReadBalance(usage, "userQuota", exceeded, out total, out remaining)) return null;
        if (total == 0 && !exceeded && !hasPack) return null;
        double percent = total > 0 ? remaining / total * 100 : 0;
        string summary = total > 0 ? string.Format(CultureInfo.InvariantCulture,
            "Credits 剩余 {0} / {1}  ·  已用 {2:0.##}%", FormatNumber(remaining), FormatNumber(total), 100 - percent)
            : hasPack ? "套餐内 Credits 0 / 0" : "Credits 0 / 0  ·  额度已用尽或无可用额度";
        if (!hasPack) return new QoderQuotaSample(percent, summary, readAt, false);
        double packPercent = extraRemaining / extraTotal * 100;
        string pack = string.Format(CultureInfo.InvariantCulture, "剩余 {0} / {1}  ·  已用 {2:0.##}%",
            FormatNumber(extraRemaining), FormatNumber(extraTotal), 100 - packPercent);
        return new QoderQuotaSample(percent, summary, readAt, false, packPercent, pack);
    }

    private static bool ReadBalance(Dictionary<string, object> usage, string key, bool exceeded,
        out double total, out double remaining)
    {
        total = remaining = 0;
        object raw;
        if (!usage.TryGetValue(key, out raw)) return false;
        var quota = raw as Dictionary<string, object>;
        if (quota == null || !QuotaFields.Number(quota, "total", out total) || total >= long.MaxValue) return false;
        double used = 0;
        bool hasRemaining = quota.ContainsKey("remaining");
        bool hasUsed = quota.ContainsKey("used");
        if (hasRemaining && (!QuotaFields.Number(quota, "remaining", out remaining) || remaining > total)) return false;
        if (hasUsed && (!QuotaFields.Number(quota, "used", out used) || used > total)) return false;
        if (!hasRemaining && !hasUsed && !exceeded) return false;
        if (!hasRemaining) remaining = hasUsed ? total - used : 0;
        if (exceeded && remaining > 0) return false;
        return !hasRemaining || !hasUsed || Math.Abs(remaining + used - total) <= 0.01;
    }

    private static string FormatNumber(double value)
    {
        return value == Math.Floor(value)
            ? ((long)Math.Round(value)).ToString(CultureInfo.InvariantCulture)
            : value.ToString("0.##", CultureInfo.InvariantCulture);
    }

    private static bool ToBoolValue(Dictionary<string, object> values, string key)
    {
        object value;
        return values != null && values.TryGetValue(key, out value) && value is bool && (bool)value;
    }

    private static readonly Condition VisibleInteractiveText = new AndCondition(
        new PropertyCondition(AutomationElement.IsOffscreenProperty, false),
        new OrCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Text),
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button)));

    private static readonly Regex RatioRegex = new Regex(
        @"(?<a>\d{1,7}(?:[.,]\d{1,2})?)\s*/\s*(?<b>\d{1,7}(?:[.,]\d{1,2})?)",
        RegexOptions.CultureInvariant);

    private static readonly Regex PercentRegex = new Regex(
        @"(?<value>\d{1,3}(?:[.,]\d{1,2})?)\s*%",
        RegexOptions.CultureInvariant);

    private static readonly Regex CreditsHintRegex = new Regex(
        @"(credit|credits|积分|额度|用量|剩余|已用|usage|quota)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex UsedHintRegex = new Regex(
        @"(已用|used|consumed|消耗)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex RemainingHintRegex = new Regex(
        @"(剩余|可用|remaining|left|available)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal static QoderQuotaSample ReadWindow(IntPtr host, IntPtr companion)
    {
        if (!IsActiveHost(host, companion))
            throw new InvalidOperationException("请先切到 Qoder 窗口，再点同步重试。");

        var root = AutomationElement.FromHandle(host);
        if (root == null) return null;

        string bestText = null;
        int bestScore = -1;
        foreach (AutomationElement item in root.FindAll(TreeScope.Descendants, VisibleInteractiveText))
        {
            string raw = item.Current.Name;
            if (string.IsNullOrEmpty(raw)) continue;
            string name = raw.Normalize(NormalizationForm.FormKC).Trim();
            if (name.Length == 0 || name.Length > 120) continue;

            bool hasRatio = RatioRegex.IsMatch(name);
            bool hasPercent = PercentRegex.IsMatch(name);
            if (!hasRatio && !hasPercent) continue;

            int score = 0;
            if (CreditsHintRegex.IsMatch(name)) score += 10;
            if (hasRatio) score += 5;
            if (hasPercent) score += 3;
            if (score > bestScore)
            {
                QoderQuotaSample parsed = ParseVisibleText(name, DateTimeOffset.Now);
                if (parsed != null)
                {
                    bestScore = score;
                    bestText = name;
                    if (score >= 15) break;
                }
            }
        }

        if (!IsActiveHost(host, companion))
            throw new InvalidOperationException("读取时 Qoder 窗口已切换，请重试。");

        return bestText == null ? null : ParseVisibleText(bestText, DateTimeOffset.Now);
    }

    internal static QoderQuotaSample ParseVisibleText(string text, DateTimeOffset readAt)
    {
        if (string.IsNullOrEmpty(text)) return null;
        string normalized = text.Normalize(NormalizationForm.FormKC).Replace(",", "").Trim();
        if (normalized.Contains("资源包") || !CreditsHintRegex.IsMatch(normalized))
            return null;

        Match ratio = RatioRegex.Match(normalized);
        if (ratio.Success)
        {
            double a, b;
            if (TryParseNumber(ratio.Groups["a"].Value, out a) &&
                TryParseNumber(ratio.Groups["b"].Value, out b) && b > 0 && a >= 0 && a <= b)
            {
                double pct = Math.Max(0, Math.Min(100, (a / b) * 100.0));
                bool isUsed = UsedHintRegex.IsMatch(normalized) && !RemainingHintRegex.IsMatch(normalized);
                double remaining = isUsed ? Math.Max(0, 100.0 - pct) : pct;
                string label = isUsed
                    ? string.Format(CultureInfo.InvariantCulture, "已用 {0:0.##} / {1:0.##}", a, b)
                    : string.Format(CultureInfo.InvariantCulture, "剩余 {0:0.##} / {1:0.##}", a, b);
                return new QoderQuotaSample(remaining, label, readAt, false);
            }
        }

        Match percent = PercentRegex.Match(normalized);
        if (percent.Success && CreditsHintRegex.IsMatch(normalized))
        {
            double pct;
            if (TryParseNumber(percent.Groups["value"].Value, out pct) && pct >= 0 && pct <= 100)
            {
                bool isUsed = UsedHintRegex.IsMatch(normalized) && !RemainingHintRegex.IsMatch(normalized);
                double remaining = isUsed ? Math.Max(0, 100.0 - pct) : pct;
                string label = isUsed
                    ? string.Format(CultureInfo.InvariantCulture, "已用 {0:0.##}%", pct)
                    : string.Format(CultureInfo.InvariantCulture, "剩余 {0:0.##}%", pct);
                return new QoderQuotaSample(remaining, label, readAt, false);
            }
        }

        return null;
    }

    internal static QoderQuotaSample ParseManualInput(string input, DateTimeOffset now)
    {
        if (string.IsNullOrEmpty(input)) return null;
        string clean = input.Replace(",", "").Trim();

        Match ratio = RatioRegex.Match(clean);
        if (ratio.Success)
        {
            double a, b;
            if (TryParseNumber(ratio.Groups["a"].Value, out a) &&
                TryParseNumber(ratio.Groups["b"].Value, out b) && b > 0 && a >= 0 && a <= b)
            {
                double remaining = Math.Max(0, Math.Min(100, (a / b) * 100.0));
                string summary = string.Format(CultureInfo.InvariantCulture, "手动记录 · {0:0.##} / {1:0.##}", a, b);
                return new QoderQuotaSample(remaining, summary, now, true);
            }
            return null;
        }

        Match pctMatch = Regex.Match(clean, @"^\s*(?<v>\d{1,3}(?:[.,]\d{1,2})?)\s*%?\s*$");
        if (pctMatch.Success)
        {
            double remaining;
            if (TryParseNumber(pctMatch.Groups["v"].Value, out remaining) && remaining >= 0 && remaining <= 100)
            {
                return new QoderQuotaSample(remaining, "手动记录", now, true);
            }
        }
        return null;
    }

    private static bool TryParseNumber(string text, out double value)
    {
        return double.TryParse((text ?? "").Replace(',', '.'), NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out value);
    }

    private static bool IsActiveHost(IntPtr host, IntPtr companion)
    {
        var foreground = HostWindow.GetForegroundWindow();
        return foreground != IntPtr.Zero && (foreground == host || foreground == companion) && HostWindow.IsQoder(host);
    }
}
