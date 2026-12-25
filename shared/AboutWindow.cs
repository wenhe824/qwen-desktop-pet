using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;

internal sealed class AboutWindow : Window
{
    private const string ProjectUrl = "https://github.com/hrh20060824-stack/qwen-desktop-pet";
    private static readonly Assembly Build = typeof(AboutWindow).Assembly;
    private static readonly string[] Files = { null, "LICENSE", "ASSETS.md", "THIRD_PARTY_NOTICES.md", "CC-BY-NC-SA-4.0.txt" };

    private const string Intro =
        "代码与立绘\n" +
        "本项目代码采用 MIT 许可。角色原设归相应权利人，立绘和角色预览不在 MIT 授权范围内。请在「美术素材」中查看原作者、修改记录和使用范围。\n\n" +
        "本地数据与隐私\n" +
        "千问版在本机读取积分缓存，必要时识别积分面板上方区域。Qoder 版读取本机用量日志，手动同步时可读取窗口文字。挂件不上传这些数据，也不保存截图。\n\n" +
        "设置和最近一次额度摘要保存在当前用户的本地应用数据目录。开启启动绑定会注册当前用户的登录启动项，可在设置中关闭。\n\n" +
        "本项目为非官方同人作品。下方按钮会在默认浏览器打开项目主页。\n" + ProjectUrl;

    private static string Read(int index)
    {
        if (index == 0) return Intro;
        using (var stream = Build.GetManifestResourceStream(Files[index]))
        using (var reader = new StreamReader(stream))
            return reader.ReadToEnd();
    }

    internal static Grid CreateView()
    {
        Grid view;
        using (var stream = Build.GetManifestResourceStream("AboutView.xaml"))
            view = (Grid)XamlReader.Load(stream);
        var title = (AssemblyTitleAttribute)Attribute.GetCustomAttribute(Build, typeof(AssemblyTitleAttribute));
        ((TextBlock)view.FindName("Product")).Text = title.Title;
        ((TextBlock)view.FindName("Version")).Text = "v" + Build.GetName().Version.ToString(3) + "    ·    雯何  /  hrh20060824-stack";
        var topics = (ListBox)view.FindName("Topics");
        var document = (TextBox)view.FindName("Document");
        topics.SelectionChanged += delegate
        {
            if (topics.SelectedIndex < 0) return;
            document.Text = Read(topics.SelectedIndex);
            document.Select(0, 0);
            document.ScrollToHome();
        };
        topics.SelectedIndex = 0;
        return view;
    }

    internal AboutWindow(Window owner)
    {
        Owner = owner;
        Title = "关于与开源许可";
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Width = Math.Min(650, SystemParameters.WorkArea.Width);
        Height = Math.Min(650, SystemParameters.WorkArea.Height - 20);
        MinWidth = Math.Min(420, Width);
        MinHeight = Math.Min(380, Height);
        ShowInTaskbar = false;
        Topmost = owner.Topmost;
        var view = CreateView();
        Content = view;
        ((Button)view.FindName("Close")).Click += delegate { Close(); };
        ((Button)view.FindName("Project")).Click += delegate
        {
            try { Process.Start(new ProcessStartInfo(ProjectUrl) { UseShellExecute = true }); }
            catch (System.ComponentModel.Win32Exception) { MessageBox.Show(this, ProjectUrl, Title); }
        };
        PreviewKeyDown += delegate(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) { e.Handled = true; Close(); }
        };
    }

    internal static bool CheckResources()
    {
        var view = CreateView();
        var topics = (ListBox)view.FindName("Topics");
        var document = (TextBox)view.FindName("Document");
        string[] expected = { ProjectUrl, "Permission is hereby granted", "ZipZipPipe", "Antigravity-Star-Suite",
                              "Attribution-NonCommercial-ShareAlike 4.0 International" };
        if (topics.Items.Count != Files.Length) return false;
        for (int i = 0; i < Files.Length; i++)
        {
            topics.SelectedIndex = i;
            if (!document.Text.Contains(expected[i])) return false;
        }
        return true;
    }
}
