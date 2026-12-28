using System;
using System.Diagnostics;
using System.IO;

// Only manage the current user's standard desktop entries on explicit binding.
internal static class DesktopLink
{
    private const string Flag = "--launch-client";

    private static bool Equal(string a, string b)
    {
        return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }

    private static string Original(string pet, string name)
    {
        return Path.Combine(Path.GetDirectoryName(pet), "OriginalShortcuts", name + ".lnk");
    }

    private static dynamic Shell()
    {
        return Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
    }

    internal static void Configure(string pet, string[] names, Func<string, bool> matches, bool bind)
    {
        ConfigureIn(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), pet, names, matches, bind);
    }

    private static void ConfigureIn(string desktop, string pet, string[] names, Func<string, bool> matches, bool bind)
    {
        if (string.IsNullOrEmpty(desktop)) return;
        foreach (string name in names)
        {
            string path = Path.Combine(desktop, name + ".lnk");
            if (!File.Exists(path)) continue;
            string backup = Original(pet, name);
            string arguments = Flag + " \"" + name + "\"";
            try
            {
                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) continue;
                dynamic shell = Shell();
                dynamic link = shell.CreateShortcut(path);
                string target = link.TargetPath;
                bool ours = Equal(target, pet) && Equal(link.Arguments, arguments);
                if (!bind)
                {
                    if (ours) File.Copy(backup, path, true);
                    continue;
                }
                if (ours || !File.Exists(target) || !matches(target)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(backup));
                File.Copy(path, backup, true);
                string icon = link.IconLocation;
                if (string.IsNullOrWhiteSpace(icon) || icon.StartsWith(","))
                    link.IconLocation = target + ",0";
                link.TargetPath = pet;
                link.Arguments = arguments;
                link.Description = name + " + 千问大小姐（取消启动绑定可还原）";
                link.WorkingDirectory = Path.GetDirectoryName(pet);
                link.Save();
            }
            catch (Exception e)
            {
                throw new IOException("无法更新桌面快捷方式 " + path + "\n" + e.Message, e);
            }
        }
    }

    internal static bool SelfTest()
    {
        string dir = Path.Combine(Path.GetTempPath(), "QwenLink-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "Client.lnk");
        string pet = Path.Combine(dir, "Pet.exe");
        string client = Path.Combine(dir, "Client.exe");
        string[] names = { "Client" };
        Func<string, bool> matches = p => Equal(p, client);
        try
        {
            File.WriteAllBytes(client, new byte[0]);
            File.WriteAllBytes(pet, new byte[0]);
            dynamic shell = Shell();
            dynamic original = shell.CreateShortcut(path);
            original.TargetPath = client;
            original.Arguments = "--test";
            original.Save();
            string bytes = Convert.ToBase64String(File.ReadAllBytes(path));
            ConfigureIn(dir, pet, names, matches, true);
            ConfigureIn(dir, pet, names, matches, true);
            dynamic linked = shell.CreateShortcut(path);
            if (!Equal(linked.TargetPath, pet) || linked.Arguments != Flag + " \"Client\"") return false;
            ConfigureIn(dir, pet, names, matches, false);
            if (Convert.ToBase64String(File.ReadAllBytes(path)) != bytes) return false;
            ConfigureIn(dir, pet, names, matches, true);
            dynamic edited = shell.CreateShortcut(path);
            edited.Arguments = "--changed";
            edited.Save();
            ConfigureIn(dir, pet, names, matches, false);
            return shell.CreateShortcut(path).Arguments == "--changed";
        }
        finally
        {
            File.Delete(path);
            File.Delete(pet);
            File.Delete(client);
            File.Delete(Original(pet, names[0]));
            string backups = Path.Combine(dir, "OriginalShortcuts");
            if (Directory.Exists(backups)) Directory.Delete(backups);
            Directory.Delete(dir);
        }
    }

    internal static void Launch(string pet, string[] names, Func<string, bool> matches, string name)
    {
        if (Array.IndexOf(names, name) < 0) throw new ArgumentException("未知的客户端快捷方式。");
        string backup = Original(pet, name);
        if (!File.Exists(backup)) throw new IOException("找不到原始快捷方式：" + backup);
        dynamic shell = Shell();
        dynamic link = shell.CreateShortcut(backup);
        string target = link.TargetPath;
        if (!matches(target) || !File.Exists(target))
            throw new IOException("原客户端路径无效，请从开始菜单启动客户端并重新绑定。");
        string args = link.Arguments;
        string workDir = link.WorkingDirectory;
        int style = link.WindowStyle;
        using (Process.Start(new ProcessStartInfo(target, args) {
            UseShellExecute = true,
            WorkingDirectory = Directory.Exists(workDir) ? workDir : Path.GetDirectoryName(target),
            WindowStyle = style == 3 ? ProcessWindowStyle.Maximized :
                style == 7 ? ProcessWindowStyle.Minimized : ProcessWindowStyle.Normal
        })) { }
    }
}
