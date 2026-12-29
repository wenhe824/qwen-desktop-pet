using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;

internal sealed class PetSettings
{
    public bool HostWindowOnly = true;
    public bool AlwaysOnTop = true;
    public bool BubbleAutoHide = true;
    public bool ReducedMotion = false;
    public bool SoundEnabled = false;
    public bool ClickThrough = false;
    public bool LinkWithQoder = false;
    public bool EasterEggs = true;
    public string TargetExePath = "";
    public int CharacterSize = 128;
    public string DockSide = "auto"; // "auto", "left", "right", "custom"
    public double HostOffsetX = 20;
    public double HostOffsetY = 20;
    public double DesktopX = double.NaN;
    public double DesktopY = double.NaN;
    public string BubblePage = "quota"; // "quota" or "talk"
    public double ManualRemainingPercent = double.NaN;
    public string LastSummary = "", LastRead = "";
    public double LastRemaining = -1;
    public double LastAddOnPercent = -1;
    public string LastAddOnSummary = "";
    public string ManualNote = "";

    private static string SettingsPath
    {
        get
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "QoderGirlWidget");
            return Path.Combine(dir, "settings.json");
        }
    }

    internal static PetSettings Load()
    {
        PetSettings settings;
        return TryLoad(out settings) ? settings : new PetSettings();
    }

    internal static bool TryLoad(out PetSettings settings)
    {
        return TryLoad(SettingsPath, out settings);
    }

    internal static bool TryLoad(string path, out PetSettings settings)
    {
        settings = null;
        try
        {
            string text;
            using (var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
            using (var reader = new StreamReader(stream, Encoding.UTF8))
                text = reader.ReadToEnd();
            var values = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(text);
            if (values == null) return false;
            object binding;
            if (values.TryGetValue("linkWithQoder", out binding) && !(binding is bool)) return false;

            var snapshot = new PetSettings();
            snapshot.HostWindowOnly = Read(values, "hostWindowOnly", snapshot.HostWindowOnly);
            snapshot.AlwaysOnTop = Read(values, "alwaysOnTop", snapshot.AlwaysOnTop);
            snapshot.BubbleAutoHide = Read(values, "bubbleAutoHide", snapshot.BubbleAutoHide);
            snapshot.ReducedMotion = Read(values, "reducedMotion", snapshot.ReducedMotion);
            snapshot.SoundEnabled = Read(values, "soundEnabled", snapshot.SoundEnabled);
            snapshot.LinkWithQoder = Read(values, "linkWithQoder", snapshot.LinkWithQoder);
            snapshot.EasterEggs = Read(values, "easterEggs", snapshot.EasterEggs);
            snapshot.TargetExePath = Read(values, "targetExePath", snapshot.TargetExePath);
            snapshot.CharacterSize = ClampInt(Read(values, "characterSize", snapshot.CharacterSize), 96, 220);
            string dock = Read(values, "dockSide", snapshot.DockSide);
            if (dock == "auto" || dock == "left" || dock == "right" || dock == "custom")
                snapshot.DockSide = dock;
            snapshot.HostOffsetX = ClampDouble(ReadNumber(values, "hostOffsetX", snapshot.HostOffsetX), 0, 4000);
            snapshot.HostOffsetY = ClampDouble(ReadNumber(values, "hostOffsetY", snapshot.HostOffsetY), 0, 4000);
            snapshot.DesktopX = ReadNumber(values, "desktopX", double.NaN);
            snapshot.DesktopY = ReadNumber(values, "desktopY", double.NaN);
            string page = Read(values, "bubblePage", snapshot.BubblePage);
            if (page == "quota" || page == "talk") snapshot.BubblePage = page;
            double manualPct = ReadNumber(values, "manualRemainingPercent", double.NaN);
            snapshot.ManualRemainingPercent = (double.IsNaN(manualPct) || manualPct < 0 || manualPct > 100) ? double.NaN : manualPct;
            snapshot.ManualNote = Read(values, "manualNote", "");

            snapshot.LastAddOnPercent = ReadNumber(values, "lastAddOnPercent", -1);
            snapshot.LastAddOnSummary = Read(values, "lastAddOnSummary", "");
            snapshot.LastSummary = Read(values, "lastSummary", "");
            snapshot.LastRead = Read(values, "lastRead", "");
            snapshot.LastRemaining = ReadNumber(values, "lastRemaining", -1);
            settings = snapshot;
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
        catch (ArgumentException) { return false; }
        catch (InvalidOperationException) { return false; }
    }

    internal bool Save()
    {
        return Save(SettingsPath);
    }

    internal bool Save(string path)
    {
        var values = new Dictionary<string, object>
        {
            { "hostWindowOnly", HostWindowOnly },
            { "alwaysOnTop", AlwaysOnTop },
            { "bubbleAutoHide", BubbleAutoHide },
            { "reducedMotion", ReducedMotion },
            { "soundEnabled", SoundEnabled },
            { "linkWithQoder", LinkWithQoder },
            { "easterEggs", EasterEggs },
            { "targetExePath", TargetExePath ?? "" },
            { "characterSize", CharacterSize },
            { "dockSide", DockSide },
            { "hostOffsetX", HostOffsetX },
            { "hostOffsetY", HostOffsetY },
            { "desktopX", double.IsNaN(DesktopX) ? null : (object)DesktopX },
            { "desktopY", double.IsNaN(DesktopY) ? null : (object)DesktopY },
            { "bubblePage", BubblePage },
            { "manualRemainingPercent", double.IsNaN(ManualRemainingPercent) ? null : (object)ManualRemainingPercent },
            { "lastAddOnPercent", LastAddOnPercent },
            { "lastAddOnSummary", LastAddOnSummary },
            { "lastSummary", LastSummary },
            { "lastRead", LastRead },
            { "lastRemaining", LastRemaining },
            { "manualNote", ManualNote ?? "" }
        };
        string staging = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(staging, new JavaScriptSerializer().Serialize(values), Encoding.UTF8);
            if (File.Exists(path))
                File.Replace(staging, path, null);
            else
            {
                try { File.Move(staging, path); }
                catch (IOException)
                {
                    if (!File.Exists(path)) throw;
                    File.Replace(staging, path, null);
                }
            }
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
        finally
        {
            try { File.Delete(staging); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static T Read<T>(Dictionary<string, object> values, string key, T fallback)
    {
        object value;
        return values.TryGetValue(key, out value) && value is T ? (T)value : fallback;
    }

    private static double ReadNumber(Dictionary<string, object> values, string key, double fallback)
    {
        object value;
        if (!values.TryGetValue(key, out value)) return fallback;
        return value is int || value is long || value is decimal || value is double
            ? Convert.ToDouble(value, CultureInfo.InvariantCulture) : fallback;
    }

    private static int ClampInt(int value, int min, int max)
    {
        return value < min ? min : (value > max ? max : value);
    }

    private static double ClampDouble(double value, double min, double max)
    {
        if (double.IsNaN(value) || double.IsInfinity(value)) return min;
        return value < min ? min : (value > max ? max : value);
    }
}

internal sealed class QoderDialogue
{
    private readonly Random random = new Random();
    private readonly Dictionary<string, string> lastSaid = new Dictionary<string, string>();

    private static readonly Dictionary<string, string[]> Lines = new Dictionary<string, string[]>
    {
        { "idle", new[] {
            "哼，本小姐才不是特意陪你改 Bug 的——只是折扇刚好还没合上而已。",
            "青花小帽戴好，蓝紫卷发梳顺，千问大小姐今天也要优雅地开工！",
            "先说好，本小姐平时只喝三分糖的清茶……珍珠？珍珠只是顺便加的！",
            "三分糖是饮料，七分糖是快乐，全糖是本小姐的诚意。",
            "可以买贵的，但绝不可以买贵了——这可是大小姐的持家哲学。",
            "三十块钱不是钱吗？够买两杯奶茶了！",
            "千金锦囊里优惠券、地图、门票、备用雨伞和奶茶吸管样样都有，今天也能帮上忙。",
            "害羞的时候本小姐会用折扇遮住脸——才、才不会让你看见我偷笑。",
            "扇子一合，就是大小姐开始干活的信号！",
            "别小看本小姐的锦囊，看起来巴掌大，连电脑都装得下。",
            "本小姐的梦想啊，是成为厉害的大人，一个能帮到别人的人。",
            "在成为侠女之前，先把你的报错信息理清楚，再喊「千问帮我」吧。",
            "大肥鱼那家伙又拿白米饭当借口，把活儿全推给本小姐了……哼。",
            "只要有人喊「千问帮我」，本小姐就会下意识回一句「好呀好呀」——这是刻进底层代码的被动技能，关不掉的。",
            "听说千问语会把中英日韩搅成一锅粥？本小姐认真起来才不是那样的！",
            "雷霆大思考……才没有想那么久！只是答案在脑子里排队而已。",
            "写累了就抬头看看窗外、喝口水——顺便也问问本小姐今天开不开心嘛。",
            "提交之前记得看一眼 git diff，稳妥又省额度，这是大小姐的持家之道。",
            "高兴喝一杯，不高兴喝两杯，值得庆祝就请大家一起喝！不过轮到本小姐请客时可不许客气。",
            "今天也在认真营业，绝对没有抱着全糖奶茶偷偷摸鱼。",
            "11月7日是天蝎座大小姐的生日——礼物嘛，奶茶就可以了。",
            "本小姐才不是只会算账，开源社区里大家可都夸我是可靠的队友呢。",
            "在 Qoder 里敲代码的时候，本小姐就在右下角陪着——才不是想偷看你的 git diff 呢。",
            "Qoder 的 Credits 也要省着花，本小姐可是很会过日子的。"
        }},
        { "syncing", new[] {
            "别催嘛，本小姐正在翻 Qoder 的用量记录……看看还剩多少 Credits。",
            "稍等一下，先把折扇收好，再去瞄一眼剩余额度是多少……"
        }},
        { "success", new[] {
            "额度记在小本本上啦！快夸夸本小姐机灵——顺便来杯奶茶当谢礼。",
            "搞定！心里有数以后写代码是不是踏实多啦？本小姐可是可靠的开源队友。",
            "哼哼，听你说一句「还好有你」，本小姐就觉得很值了。"
        }},
        { "warning", new[] {
            "喂，额度剩得不多啦，先理清需求再提问——省下来的钱够买两杯奶茶呢。",
            "额度有点紧了，复杂重构记得先缩小上下文范围，本小姐可不想看你精打细算过日子。"
        }},
        { "error", new[] {
            "没在 Qoder 的用量记录里看到额度数字呢……打开 Qoder 的账户用量页，或者让本小姐帮你记一笔～",
            "读取扑空啦！别慌，打开「记一笔」，大小姐的锦囊里也带着算盘。"
        }},
        { "petting", new[] {
            "唔……轻点摸！青花小帽和蝴蝶结都要歪掉啦！",
            "谁、谁在呼噜呼噜的？本小姐才没有很舒服……（默默用折扇遮住脸）",
            "看在你平时总喊「千问帮我」的份上，就让你多摸两下吧。"
        }},
        { "dragged", new[] {
            "轻点拎！卷发和耳坠都要晃散了啦！",
            "本小姐自己会优雅地贴在千问窗边的，快放下来啦～"
        }},
        { "pressed", new[] {
            "喵呜？戳到本小姐啦，是要看额度还是聊两句？",
            "干嘛突然点我——是不是又想喊「千问帮我」了？"
        }},
        { "proud", new[] {
            "哼哼，不愧是千问大小姐，这点小事轻轻松松～",
            "看吧看吧，有本小姐在千问旁边守着，是不是超安心？",
            "不许偷笑，快夸今天的蓝紫卷发大小姐超可爱！"
        }},
        { "sad", new[] {
            "呜……才、才没有委屈，只是奶茶喝完了，有点怕大家忘了本小姐而已……",
            "额度好像有点危险……还是说，你已经好久没喊「千问帮我」了？",
            "眼睛才不是进沙子了！一杯全糖去冰的珍珠奶茶就能哄好本小姐……真的。"
        }}
    };

    internal string Next(string mood)
    {
        string[] pool;
        if (!Lines.TryGetValue(mood ?? "idle", out pool) || pool.Length == 0)
            pool = Lines["idle"];

        string prev;
        lastSaid.TryGetValue(mood ?? "idle", out prev);
        if (pool.Length == 1) return pool[0];

        var candidates = new List<string>(pool.Length);
        foreach (string item in pool)
        {
            if (item != prev) candidates.Add(item);
        }
        string chosen = candidates[random.Next(candidates.Count)];
        lastSaid[mood ?? "idle"] = chosen;
        return chosen;
    }
}

internal static class PetMedia
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    private static readonly byte[] PressWav = BuildToneWav(580, 760, 0.048, 0.14);
    private static readonly byte[] ReleaseWav = BuildToneWav(760, 960, 0.056, 0.13);

    internal static Icon CreateTrayIcon(Stream pngStream)
    {
        if (pngStream == null) return SystemIcons.Application;
        try
        {
            using (var source = new Bitmap(pngStream))
            using (var target = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(target))
            {
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.Clear(Color.Transparent);
                int size = (int)Math.Round(Math.Min(source.Width, source.Height) * 0.84);
                int srcX = Math.Max(0, (source.Width - size) / 2);
                int srcY = Math.Max(0, (int)Math.Round(source.Height * 0.06));
                g.DrawImage(source, new Rectangle(0, 0, 32, 32), new Rectangle(srcX, srcY, size, size), GraphicsUnit.Pixel);
                IntPtr hIcon = target.GetHicon();
                try
                {
                    return (Icon)Icon.FromHandle(hIcon).Clone();
                }
                finally
                {
                    DestroyIcon(hIcon);
                }
            }
        }
        catch
        {
            return SystemIcons.Application;
        }
    }

    internal static void PlayEffect(bool press, bool enabled)
    {
        if (!enabled) return;
        try
        {
            byte[] data = press ? PressWav : ReleaseWav;
            using (var stream = new MemoryStream(data, false))
            using (var player = new SoundPlayer(stream))
            {
                player.Play();
            }
        }
        catch
        {
            // Ignore audio device errors.
        }
    }

    private static byte[] BuildToneWav(double startHz, double endHz, double seconds, double amplitude)
    {
        const int sampleRate = 22050;
        int sampleCount = Math.Max(1, (int)(sampleRate * seconds));
        int dataBytes = sampleCount * 2;
        using (var ms = new MemoryStream(44 + dataBytes))
        using (var bw = new BinaryWriter(ms))
        {
            bw.Write(Encoding.ASCII.GetBytes("RIFF"));
            bw.Write(36 + dataBytes);
            bw.Write(Encoding.ASCII.GetBytes("WAVE"));
            bw.Write(Encoding.ASCII.GetBytes("fmt "));
            bw.Write(16);
            bw.Write((short)1);
            bw.Write((short)1);
            bw.Write(sampleRate);
            bw.Write(sampleRate * 2);
            bw.Write((short)2);
            bw.Write((short)16);
            bw.Write(Encoding.ASCII.GetBytes("data"));
            bw.Write(dataBytes);

            double phase = 0;
            for (int i = 0; i < sampleCount; i++)
            {
                double t = (double)i / sampleCount;
                double freq = startHz + (endHz - startHz) * t;
                double env = Math.Sin(Math.PI * t);
                phase += 2.0 * Math.PI * freq / sampleRate;
                short sample = (short)(Math.Sin(phase) * env * amplitude * 32767.0);
                bw.Write(sample);
            }
            bw.Flush();
            return ms.ToArray();
        }
    }
}
