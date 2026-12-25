using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Drawing;
using System.Web.Script.Serialization;

using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;

internal sealed class QianwenQuotaSample
{
    internal double RemainingPercent { get; private set; }
    internal string Summary { get; private set; }
    internal DateTimeOffset ReadAt { get; private set; }
    internal bool IsManual { get; private set; }

    internal QianwenQuotaSample(double remainingPercent, string summary, DateTimeOffset readAt, bool isManual)
    {
        RemainingPercent = remainingPercent;
        Summary = summary;
        ReadAt = readAt;
        IsManual = isManual;
    }
}

internal static class QuotaReader
{
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr hwnd,IntPtr dc,uint flags);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out Box rect);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point pt);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd,uint flags);
    [StructLayout(LayoutKind.Sequential)] struct Box { public int L,T,R,B; }

    static bool Visible(IntPtr w, Rectangle area)
    {
        for (int x = area.Left; x < area.Right; x += 32)
            for (int y = area.Top; y < area.Bottom; y += 24)
                if (GetAncestor(WindowFromPoint(new Point(x,y)),2) != w) return false;
        return true;
    }

    internal static IntPtr Panel(IntPtr host)
    {
        foreach (var w in HostWindow.Panels(host))
        {
            Box r;
            if (!GetWindowRect(w,out r)) continue;
            int width = r.R-r.L, height = r.B-r.T;
            if (width >= 400 && width <= 2000 && Math.Abs((double)height/width-1.075)<0.055) return w;
        }
        return IntPtr.Zero;
    }

    internal static QianwenQuotaSample Read(IntPtr host, IntPtr companion)
    {
        IntPtr w = Panel(host);
        Box r;
        if (w == IntPtr.Zero || !GetWindowRect(w,out r)) return null;
        int width = r.R-r.L, height = r.B-r.T;
        var area = new Rectangle(r.L + width/9, r.T + height/12, width*78/100, height*26/100);
        using (var bmp = new Bitmap(width,height*35/100))
        {
            using (var g = Graphics.FromImage(bmp))
            {
                if (Visible(w,area))
                {
                    g.CopyFromScreen(area.Left,area.Top,area.Left-r.L,area.Top-r.T,area.Size);
                    if (!Visible(w,area)) return null;
                }
                else
                {
                    var dc = g.GetHdc();
                    try { if (!PrintWindow(w,dc,2)) return null; }
                    finally { g.ReleaseHdc(dc); }
                }
            }
            if (w != Panel(host)) return null;
            return Recognize(bmp);
        }
    }

    internal static QianwenQuotaSample Recognize(Bitmap bmp)
    {
        var engine = OcrEngine.TryCreateFromLanguage(new Windows.Globalization.Language("zh-CN"));
        if (engine == null) throw new InvalidOperationException("需安装 Windows 中文文字识别。");
        using (var large = new Bitmap(bmp, 1905, 718))
        using (var writer = new Windows.Storage.Streams.DataWriter())
        {
            var data = large.LockBits(new Rectangle(0,0,large.Width,large.Height),
                System.Drawing.Imaging.ImageLockMode.ReadOnly,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            byte[] bytes = new byte[data.Stride*data.Height];
            try { Marshal.Copy(data.Scan0,bytes,0,bytes.Length); }
            finally { large.UnlockBits(data); }
            writer.WriteBytes(bytes);
            using (var input = SoftwareBitmap.CreateCopyFromBuffer(writer.DetachBuffer(),BitmapPixelFormat.Bgra8,large.Width,large.Height,BitmapAlphaMode.Ignore))
            {
                var op = engine.RecognizeAsync(input);
                for (int i=0; i<250 && op.Status==Windows.Foundation.AsyncStatus.Started; i++)
                    System.Threading.Thread.Sleep(20);
                if (op.Status!=Windows.Foundation.AsyncStatus.Completed) { op.Cancel(); return null; }
                var result = op.GetResults();
                var title = new StringBuilder();
                var points = new StringBuilder();
                var shortRow = new StringBuilder();
                var week = new StringBuilder();
                foreach (var line in result.Lines)
                foreach (var word in line.Words)
                {
                    var b = word.BoundingRect;
                    double x = (b.X+b.Width/2)/large.Width, y = (b.Y+b.Height/2)/large.Height;
                    if (x<.41 && y<.56) title.Append(word.Text);
                    else if (x<.41 && y<.79) points.Append(word.Text);
                    else if (x>.41 && y>.47 && y<.695) shortRow.Append(word.Text);
                    else if (x>.41 && y>=.695 && y<.92) week.Append(word.Text);
                }
                if (TestMode) Console.WriteLine(title+"|"+points+"|"+shortRow+"|"+week);
                return Parse(title.ToString(),points.ToString(),shortRow.ToString(),week.ToString());
            }
        }
    }

    static bool TestMode;
    internal static bool Fixture()
    {
        TestMode = true;
        using (var b = new Bitmap(762,287))
        using (var g = Graphics.FromImage(b))
        using (var f = new Font("Microsoft YaHei UI",14,GraphicsUnit.Pixel))
        using (var big = new Font("Microsoft YaHei UI",28,FontStyle.Bold,GraphicsUnit.Pixel))
        {
            g.Clear(Color.White);
            g.DrawString("我的积分",f,Brushes.Black,100,76);
            g.DrawString("积分余额",f,Brushes.Black,116,139);
            g.DrawString("1280",big,Brushes.Black,116,161);
            g.DrawString("5小时限额",f,Brushes.Black,338,161);
            g.DrawString("开始使用后计时",f,Brushes.Gray,407,161);
            g.DrawString("已使用 0%",f,Brushes.Black,573,161);
            g.DrawString("7天限额",f,Brushes.Black,338,217);
            g.DrawString("2026/12/28 16:39 重置",f,Brushes.Gray,390,217);
            g.DrawString("已使用 100%",f,Brushes.Red,563,217);
            var s = Recognize(b);
            if (s==null) return false;
            Console.WriteLine(s.Summary);
            return s.RemainingPercent==0 && s.Summary.Contains("1280");
        }
    }

    private static string Clean(string raw)
    {
        return Regex.Replace(raw.Normalize(NormalizationForm.FormKC),@"\s","").Replace('。','.').Replace('·','.');
    }

    internal static QianwenQuotaSample Parse(string title,string balance,string five,string seven)
    {
        title=Clean(title);
        balance=Clean(balance).Replace(",","").TrimEnd('✦','★','*','✧','✩');
        five=Clean(five);
        seven=Clean(seven);
        if (!(title.Contains("积分余额") || Regex.IsMatch(title,@"我的积分.*积分.?额")) || !Regex.IsMatch(balance,@"^\d{1,9}(?:\.\d{1,2})?$")) return null;
        double h,d;
        if (!Usage(five,"5小时限额",out h) || !Usage(seven,"7天限额",out d)) return null;
        string summary = string.Format(CultureInfo.InvariantCulture,"积分 {0}  ·  5小时已用 {1:0.##}%  ·  7天已用 {2:0.##}%",balance,h,d);
        var reset = Regex.Match(seven,@"\d{4}/(\d{1,2}/\d{1,2})(\d{2}:\d{2})(?:重置|已)");
        if (reset.Success) summary += "\n7天重置 " + reset.Groups[1].Value + " " + reset.Groups[2].Value;
        return new QianwenQuotaSample(100-Math.Max(h,d),summary,DateTimeOffset.Now,false);
    }

    static bool Usage(string row,string label,out double used)
    {
        used=0;
        var m=Regex.Match(row,@"已[使便]用(\d{1,3}(?:\.\d{1,2})?)%");
        return row.Contains(label) && m.Success && TryParseNumber(m.Groups[1].Value,out used) && used<=100;
    }

    private static readonly Regex RatioRegex = new Regex(@"^(?<a>\d+(?:\.\d+)?)\s*/\s*(?<b>\d+(?:\.\d+)?)$");
    internal static QianwenQuotaSample ParseManualInput(string input, DateTimeOffset now)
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
                return new QianwenQuotaSample(remaining, summary, now, true);
            }
            return null;
        }

        Match pctMatch = Regex.Match(clean, @"^\s*(?<v>\d{1,3}(?:[.,]\d{1,2})?)\s*%?\s*$");
        if (pctMatch.Success)
        {
            double remaining;
            if (TryParseNumber(pctMatch.Groups["v"].Value, out remaining) && remaining >= 0 && remaining <= 100)
            {
                return new QianwenQuotaSample(remaining, "手动记录", now, true);
            }
        }
        return null;
    }

    private sealed class CacheHit
    {
        internal long Seq = -1;
        internal byte[] Value;
    }

    private static string LocalStorageDir
    {
        get
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                @"Qianwen\User Data\Default\Local Storage\leveldb");
        }
    }

    internal static bool HasPointsCache()
    {
        string json;
        return TryReadPointsAccount(out json);
    }

    internal static QianwenQuotaSample ReadCached()
    {
        try
        {
            string json;
            if (!TryReadPointsAccount(out json)) return null;
            return ParseCachedAccount(json, ToUnixMs(DateTimeOffset.Now));
        }
        catch (Exception) { return null; }
    }

    private static long ToUnixMs(DateTimeOffset time)
    {
        return (long)(time.UtcDateTime - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
    }

    internal static QianwenQuotaSample ParseCachedAccount(string json, long nowMs)
    {
        if (string.IsNullOrEmpty(json)) return null;
        Dictionary<string, object> root;
        try { root = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json); }
        catch (ArgumentException) { return null; }
        catch (InvalidOperationException) { return null; }
        if (root == null) return null;
        long expireAt;
        if (!QuotaFields.OptionalTime(root, "expireAt", out expireAt) ||
            (expireAt > 0 && nowMs >= expireAt)) return null;
        object dataRaw;
        if (!root.TryGetValue("data", out dataRaw)) return null;
        var data = dataRaw as Dictionary<string, object>;
        if (data == null) return null;
        object scopesRaw;
        if (!data.TryGetValue("scopes", out scopesRaw)) return null;
        if (scopesRaw == null || scopesRaw is string) return null;
        var scopes = scopesRaw as System.Collections.IEnumerable;
        if (scopes == null) return null;
        double five = -1, week = -1;
        long weekRefresh = 0;
        foreach (object item in scopes)
        {
            var scope = item as Dictionary<string, object>;
            if (scope == null) continue;
            string name = Convert.ToString(scope.ContainsKey("scope") ? scope["scope"] : null, CultureInfo.InvariantCulture);
            if (name != "5H" && name != "WEEKLY") continue;
            double used;
            if (!QuotaFields.Number(scope, "usedPercent", out used) || used > 100) return null;
            if (name == "5H")
            {
                if (five >= 0) return null;
                five = used;
            }
            else
            {
                if (week >= 0 || !QuotaFields.OptionalTime(scope, "refreshAt", out weekRefresh)) return null;
                week = used;
            }
        }
        double balance;
        if (five < 0 || week < 0 || !QuotaFields.Number(data, "totalBalance", out balance) || balance >= long.MaxValue)
            return null;
        string balanceText = balance == Math.Floor(balance)
            ? ((long)balance).ToString(CultureInfo.InvariantCulture)
            : balance.ToString("0.##", CultureInfo.InvariantCulture);
        string summary = string.Format(CultureInfo.InvariantCulture,
            "积分 {0}  ·  5小时已用 {1:0.##}%  ·  7天已用 {2:0.##}%", balanceText, five, week);
        if (weekRefresh > 0)
        {
            var reset = DateTimeOffset.FromUnixTimeMilliseconds(weekRefresh).ToLocalTime();
            summary += "\n7天重置 " + reset.ToString("MM/dd HH:mm", CultureInfo.InvariantCulture);
        }
        return new QianwenQuotaSample(100 - Math.Max(five, week), summary, DateTimeOffset.Now, false);
    }

    private static bool TryReadPointsAccount(out string json)
    {
        json = null;
        try
        {
            string dir = LocalStorageDir;
            if (!Directory.Exists(dir)) return false;
            var hit = new CacheHit();
            string[] tables = Directory.GetFiles(dir, "*.ldb");
            Array.Sort(tables, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < tables.Length; i++)
            {
                try { ScanCacheTable(tables[i], hit); }
                catch (Exception) { }
            }
            string[] logs = Directory.GetFiles(dir, "*.log");
            Array.Sort(logs, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < logs.Length; i++)
            {
                try { ScanCacheLog(logs[i], hit); }
                catch (Exception) { }
            }
            if (hit.Value == null) return false;
            json = DecodeLocalStorageValue(hit.Value);
            return !string.IsNullOrEmpty(json);
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    private static bool IsPointsAccountKey(string key)
    {
        return key != null && key.IndexOf(":points-account", StringComparison.Ordinal) >= 0 &&
            key.IndexOf("p.qianwen.com", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static string DecodeLocalStorageValue(byte[] raw)
    {
        if (raw == null || raw.Length == 0) return "";
        if (raw[0] == 0) return Encoding.Unicode.GetString(raw, 1, raw.Length - 1);
        var chars = new char[raw.Length - 1];
        for (int i = 1; i < raw.Length; i++) chars[i - 1] = (char)raw[i];
        return new string(chars);
    }

    private static byte[] ReadShared(string path)
    {
        using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var memory = new MemoryStream())
        {
            stream.CopyTo(memory);
            return memory.ToArray();
        }
    }

    private delegate void BlockEntryHandler(byte[] key, byte[] block, int valueOffset, int valueLength);

    private static long ReadVarint(byte[] buf, int start, int limit, ref int pos)
    {
        long result = 0;
        int shift = 0;
        while (pos < limit && shift <= 63)
        {
            byte b = buf[pos++];
            result |= (long)(b & 0x7F) << shift;
            if (b < 0x80) return result;
            shift += 7;
        }
        return -1;
    }

    private static void ParseCacheBlock(byte[] block, BlockEntryHandler handler)
    {
        if (block == null || block.Length < 4) return;
        int restartCount = (int)BitConverter.ToUInt32(block, block.Length - 4);
        int dataEnd = block.Length - 4 - restartCount * 4;
        if (dataEnd < 0 || dataEnd > block.Length) return;
        int pos = 0;
        byte[] lastKey = new byte[0];
        while (pos < dataEnd)
        {
            long shared = ReadVarint(block, 0, dataEnd, ref pos);
            long nonShared = ReadVarint(block, 0, dataEnd, ref pos);
            long valueLength = ReadVarint(block, 0, dataEnd, ref pos);
            if (shared < 0 || nonShared < 0 || valueLength < 0 || shared + nonShared > 1048576 || pos + nonShared + valueLength > block.Length) return;
            var key = new byte[shared + nonShared];
            if (shared > 0) Buffer.BlockCopy(lastKey, 0, key, 0, (int)shared);
            Buffer.BlockCopy(block, pos, key, (int)shared, (int)nonShared);
            pos += (int)nonShared;
            handler(key, block, pos, (int)valueLength);
            pos += (int)valueLength;
            lastKey = key;
        }
    }

    private static byte[] DecompressBlock(byte[] table, int offset, int size)
    {
        if (offset < 0 || size < 0 || offset + size + 5 > table.Length) return null;
        byte compression = table[offset + size];
        if (compression > 1) return null;
        var raw = new byte[size];
        Buffer.BlockCopy(table, offset, raw, 0, size);
        return compression == 0 ? raw : SnappyDecompress(raw);
    }

    private static byte[] SnappyDecompress(byte[] input)
    {
        int pos = 0;
        long outputLength = ReadVarint(input, 0, input.Length, ref pos);
        if (outputLength < 0 || outputLength > 64L * 1024 * 1024) return null;
        var output = new byte[(int)outputLength];
        int op = 0;
        while (pos < input.Length)
        {
            byte tag = input[pos++];
            int kind = tag & 3;
            if (kind == 0)
            {
                int len = tag >> 2;
                if (len < 60) len += 1;
                else
                {
                    int extra = len - 59;
                    len = 0;
                    for (int i = 0; i < extra; i++) len |= input[pos++] << (8 * i);
                    len += 1;
                }
                if (pos + len > input.Length || op + len > output.Length) return null;
                Buffer.BlockCopy(input, pos, output, op, len);
                pos += len;
                op += len;
            }
            else
            {
                int len, distance;
                if (kind == 1) { len = 4 + ((tag >> 2) & 7); distance = ((tag & 0xE0) << 3) | input[pos++]; }
                else if (kind == 2) { len = 1 + (tag >> 2); distance = input[pos] | (input[pos + 1] << 8); pos += 2; }
                else
                {
                    len = 1 + (tag >> 2);
                    distance = input[pos] | (input[pos + 1] << 8) | (input[pos + 2] << 16) | (input[pos + 3] << 24);
                    pos += 4;
                }
                if (distance <= 0 || distance > op || op + len > output.Length) return null;
                int copy = op - distance;
                for (int i = 0; i < len; i++) output[op++] = output[copy++];
            }
        }
        return op == output.Length ? output : null;
    }

    private static void ScanCacheTable(string path, CacheHit hit)
    {
        byte[] table = ReadShared(path);
        if (table.Length < 48) return;
        int footer = table.Length - 48;
        if (BitConverter.ToUInt32(table, footer + 40) != 0x8B80FB57) return;
        int pos = footer;
        ReadVarint(table, footer, footer + 40, ref pos);
        ReadVarint(table, footer, footer + 40, ref pos);
        long indexOffset = ReadVarint(table, footer, footer + 40, ref pos);
        long indexSize = ReadVarint(table, footer, footer + 40, ref pos);
        if (indexOffset < 0 || indexSize < 0 || indexOffset + indexSize > table.Length) return;
        byte[] indexBlock = DecompressBlock(table, (int)indexOffset, (int)indexSize);
        if (indexBlock == null) return;
        var handles = new List<long>();
        ParseCacheBlock(indexBlock, delegate(byte[] key, byte[] block, int valueOffset, int valueLength)
        {
            var handle = new byte[valueLength];
            Buffer.BlockCopy(block, valueOffset, handle, 0, valueLength);
            int p = 0;
            long offset = ReadVarint(handle, 0, handle.Length, ref p);
            long size = ReadVarint(handle, 0, handle.Length, ref p);
            if (offset >= 0 && size >= 0) { handles.Add(offset); handles.Add(size); }
        });
        for (int i = 0; i + 1 < handles.Count; i += 2)
        {
            byte[] data = DecompressBlock(table, (int)handles[i], (int)handles[i + 1]);
            if (data == null) continue;
            ParseCacheBlock(data, delegate(byte[] key, byte[] block, int valueOffset, int valueLength)
            {
                if (key.Length < 8) return;
                if (key[key.Length - 8] != 1) return;
                long seq = (long)(BitConverter.ToUInt64(key, key.Length - 8) >> 8);
                string userKey = Encoding.UTF8.GetString(key, 0, key.Length - 8);
                if (!IsPointsAccountKey(userKey) || seq <= hit.Seq) return;
                var value = new byte[valueLength];
                Buffer.BlockCopy(block, valueOffset, value, 0, valueLength);
                hit.Seq = seq;
                hit.Value = value;
            });
        }
    }

    private static void ScanCacheLog(string path, CacheHit hit)
    {
        byte[] data = ReadShared(path);
        const int BlockSize = 32768;
        int pos = 0;
        var record = new List<byte>();
        while (pos + 7 <= data.Length)
        {
            int blockLeft = BlockSize - (pos % BlockSize);
            if (blockLeft < 7) { pos += blockLeft; record.Clear(); continue; }
            int length = data[pos + 4] | (data[pos + 5] << 8);
            int type = data[pos + 6];
            pos += 7;
            if (type == 0) { record.Clear(); pos += blockLeft - 7; continue; }
            if (pos + length > data.Length) break;
            for (int i = 0; i < length; i++) record.Add(data[pos + i]);
            pos += length;
            if (type == 1 || type == 4)
            {
                ApplyWriteBatch(record, hit);
                record.Clear();
            }
        }
    }

    private static void ApplyWriteBatch(List<byte> record, CacheHit hit)
    {
        if (record.Count < 12) return;
        byte[] batch = record.ToArray();
        ulong baseSeq = BitConverter.ToUInt64(batch, 0);
        int count = BitConverter.ToInt32(batch, 8);
        if (count < 0 || count > 100000) return;
        int pos = 12;
        for (int i = 0; i < count && pos < batch.Length; i++)
        {
            byte kind = batch[pos++];
            long keyLength = ReadVarint(batch, 0, batch.Length, ref pos);
            if (keyLength < 0 || pos + keyLength > batch.Length) return;
            string key = Encoding.UTF8.GetString(batch, pos, (int)keyLength);
            pos += (int)keyLength;
            long entrySeq = (long)(baseSeq + (ulong)i);
            if (kind == 1)
            {
                long valueLength = ReadVarint(batch, 0, batch.Length, ref pos);
                if (valueLength < 0 || pos + valueLength > batch.Length) return;
                if (IsPointsAccountKey(key) && entrySeq > hit.Seq)
                {
                    var value = new byte[valueLength];
                    Buffer.BlockCopy(batch, pos, value, 0, (int)valueLength);
                    hit.Seq = entrySeq;
                    hit.Value = value;
                }
                pos += (int)valueLength;
            }
            else if (kind == 0)
            {
                if (IsPointsAccountKey(key) && entrySeq > hit.Seq) { hit.Seq = entrySeq; hit.Value = null; }
            }
            else return;
        }
    }

    private static bool TryParseNumber(string text, out double value)
    {
        return double.TryParse((text ?? "").Replace(',', '.'), NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out value);
    }

}
