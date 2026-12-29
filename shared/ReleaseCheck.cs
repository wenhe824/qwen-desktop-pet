using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;

internal static class ReleaseCheck
{
    private const string Repo = "wenhe824/qwen-desktop-pet";
    private const string Download = "https://github.com/" + Repo + "/releases/latest";

    internal static Version Parse(string json)
    {
        var data = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
        object tag, flag;
        if (data == null || !data.TryGetValue("tag_name", out tag) || !(tag is string) ||
            !data.TryGetValue("draft", out flag) || !false.Equals(flag) ||
            !data.TryGetValue("prerelease", out flag) || !false.Equals(flag)) return null;
        string name = (string)tag;
        if (name.StartsWith("v", StringComparison.OrdinalIgnoreCase)) name = name.Substring(1);
        Version version;
        return Version.TryParse(name, out version) && version.Build >= 0 && version.Revision < 0 ? version : null;
    }

    internal static Version Latest()
    {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        var request = (HttpWebRequest)WebRequest.Create("https://api.github.com/repos/" + Repo + "/releases/latest");
        request.AllowAutoRedirect = false;
        request.Timeout = request.ReadWriteTimeout = 9000;
        request.UserAgent = "QwenLady-UpdateCheck";
        request.Accept = "application/vnd.github+json";
        request.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
        using (var response = (HttpWebResponse)request.GetResponse())
        using (var reader = new StreamReader(response.GetResponseStream()))
        {
            if (response.StatusCode != HttpStatusCode.OK) throw new InvalidDataException();
            var version = Parse(reader.ReadToEnd());
            if (version == null) throw new InvalidDataException();
            return version;
        }
    }

    internal static bool HasUpdate(Version current, Version latest)
    {
        return latest != null && latest > new Version(current.Major, current.Minor, current.Build);
    }

    internal static async void Check(Window owner, Button button)
    {
        if (!button.IsEnabled) return;
        object caption = button.Content;
        button.IsEnabled = false;
        button.Content = "检查中…";
        var current = new Version(Assembly.GetExecutingAssembly().GetName().Version.ToString(3));
        try
        {
            Version latest = await Task.Run(() => Latest());
            if (!owner.IsVisible) return;
            if (!HasUpdate(current, latest))
            {
                MessageBox.Show(owner, "当前版本 v" + current + "，没有更新的正式版。", "检查更新");
                return;
            }
            Open(owner, "发现新版 v" + latest + "，正在打开 GitHub 下载页。");
        }
        catch (Exception)
        {
            if (owner.IsVisible && MessageBox.Show(owner, "暂时无法获取最新版本。要直接打开 GitHub 下载页吗？",
                "检查更新", MessageBoxButton.YesNo, MessageBoxImage.Information) == MessageBoxResult.Yes)
                Open(owner, "打开 GitHub 下载页");
        }
        finally
        {
            button.Content = caption;
            button.IsEnabled = true;
        }
    }

    private static void Open(Window owner, string message)
    {
        // Never execute an asset or follow a URL supplied by a release.
        try { Process.Start(new ProcessStartInfo(Download) { UseShellExecute = true }); }
        catch (Exception) { MessageBox.Show(owner, message + "\n请在浏览器中访问\n" + Download, "检查更新"); }
    }

    internal static bool SelfTest()
    {
        const string json = "{\"tag_name\":\"v1.0.10\",\"draft\":false,\"prerelease\":false}";
        var latest = Parse(json);
        return HasUpdate(new Version(1, 0, 9, 0), latest) && !HasUpdate(new Version(1, 0, 10, 0), latest) &&
               !HasUpdate(new Version(1, 1, 0), latest) && Parse(json.Replace("false", "true")) == null &&
               Parse(json.Replace("v1.0.10", "v1.0.11-beta")) == null && Parse("{}") == null;
    }
}
