using System;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal sealed class SettingsWindow : Window
{
    private readonly PetWindow owner;
    private readonly Grid view;
    private readonly ScrollViewer scroll;
    private readonly ToggleButton pausedSwitch, hostOnlySwitch, topMostSwitch, clickThroughSwitch;
    private readonly ToggleButton autoHideSwitch, easterSwitch, reducedSwitch, soundSwitch, linkSwitch;
    private readonly RadioButton sizeSmall, sizeMedium, sizeLarge, sizeXLarge, dockLeft, dockRight, dockAuto;
    private bool syncing;
    private bool centered;

    internal SettingsWindow(PetWindow owner)
    {
        this.owner = owner;
        Title = "千问大小姐 · 设置";
        Width = 404;
        SizeToContent = SizeToContent.Height;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        Topmost = true;
        WindowStartupLocation = WindowStartupLocation.Manual;

        var assembly = Assembly.GetExecutingAssembly();
        using (var markup = assembly.GetManifestResourceStream("SettingsView.xaml"))
            view = (Grid)XamlReader.Load(markup);
        Content = view;

        var avatar = (Border)view.FindName("Avatar");
        avatar.Background = new ImageBrush(LoadBitmap(assembly, "QwenIdle.png"))
        {
            Stretch = Stretch.UniformToFill,
            Viewbox = new Rect(0.05, 0.02, 0.90, 0.84),
            ViewboxUnits = BrushMappingMode.RelativeToBoundingBox
        };

        scroll = (ScrollViewer)view.FindName("SettingsScroll");
        scroll.MaxHeight = Math.Max(220, SystemParameters.WorkArea.Height - 224);

        pausedSwitch = (ToggleButton)view.FindName("SwitchPaused");
        hostOnlySwitch = (ToggleButton)view.FindName("SwitchHostOnly");
        topMostSwitch = (ToggleButton)view.FindName("SwitchTopMost");
        clickThroughSwitch = (ToggleButton)view.FindName("SwitchClickThrough");
        autoHideSwitch = (ToggleButton)view.FindName("SwitchAutoHide");
        easterSwitch = (ToggleButton)view.FindName("SwitchEaster");
        reducedSwitch = (ToggleButton)view.FindName("SwitchReduced");
        soundSwitch = (ToggleButton)view.FindName("SwitchSound");
        linkSwitch = (ToggleButton)view.FindName("SwitchLink");
        sizeSmall = (RadioButton)view.FindName("SizeSmall");
        sizeMedium = (RadioButton)view.FindName("SizeMedium");
        sizeLarge = (RadioButton)view.FindName("SizeLarge");
        sizeXLarge = (RadioButton)view.FindName("SizeXLarge");
        dockLeft = (RadioButton)view.FindName("DockLeft");
        dockRight = (RadioButton)view.FindName("DockRight");
        dockAuto = (RadioButton)view.FindName("DockAuto");

        WireEvents();

        PreviewKeyDown += delegate(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) { e.Handled = true; Close(); }
        };
        Loaded += delegate
        {
            if (centered) return;
            centered = true;
            var work = SystemParameters.WorkArea;
            Left = work.Left + Math.Max(0, (work.Width - ActualWidth) / 2);
            Top = work.Top + Math.Max(0, (work.Height - ActualHeight) / 2 - 16);
        };
    }

    private void WireEvents()
    {
        ((Button)view.FindName("CloseSettings")).Click += delegate { Close(); };
        ((Button)view.FindName("AboutButton")).Click += delegate { new AboutWindow(this).ShowDialog(); };
        var update = (Button)view.FindName("CheckUpdate");
        update.Click += delegate { ReleaseCheck.Check(this, update); };
        var header = (Grid)view.FindName("HeaderArea");
        header.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState != MouseButtonState.Pressed) return;
            try { DragMove(); }
            catch (InvalidOperationException) { }
        };

        Bind(pausedSwitch, delegate(bool on) { owner.SetPaused(on); });
        Bind(hostOnlySwitch, delegate(bool on) { owner.SetHostWindowOnly(on); });
        Bind(topMostSwitch, delegate(bool on) { owner.SetAlwaysOnTop(on); });
        Bind(clickThroughSwitch, delegate(bool on) { owner.SetClickThrough(on); });
        Bind(autoHideSwitch, delegate(bool on) { owner.SetBubbleAutoHide(on); });
        Bind(easterSwitch, delegate(bool on) { owner.SetEasterEggs(on); });
        Bind(reducedSwitch, delegate(bool on) { owner.SetReducedMotion(on); });
        Bind(soundSwitch, delegate(bool on) { owner.SetSoundEnabled(on); });
        Bind(linkSwitch, delegate(bool on) { owner.SetLinkWithQianwen(on); });

        Bind(sizeSmall, delegate { owner.SetCharacterSize(104); });
        Bind(sizeMedium, delegate { owner.SetCharacterSize(128); });
        Bind(sizeLarge, delegate { owner.SetCharacterSize(152); });
        Bind(sizeXLarge, delegate { owner.SetCharacterSize(220); });
        Bind(dockLeft, delegate { owner.DockTo("left"); });
        Bind(dockRight, delegate { owner.DockTo("right"); });
        Bind(dockAuto, delegate { owner.DockTo("auto"); });

        ((Button)view.FindName("PreviewIdle")).Click += delegate { owner.PreviewExpression("idle"); };
        ((Button)view.FindName("PreviewProud")).Click += delegate { owner.PreviewExpression("proud"); };
        ((Button)view.FindName("PreviewSad")).Click += delegate { owner.PreviewExpression("sad"); };
        ((Button)view.FindName("RecallButton")).Click += delegate { owner.RecallWidget(); Close(); };
        ((Button)view.FindName("OfficialButton")).Click += delegate { owner.OpenUsagePage(); };
        ((Button)view.FindName("QuitButton")).Click += delegate { Application.Current.Shutdown(); };
    }

    private void Bind(ToggleButton button, Action<bool> apply)
    {
        RoutedEventHandler handler = delegate
        {
            if (syncing) return;
            apply(button.IsChecked == true);
        };
        button.Checked += handler;
        button.Unchecked += handler;
    }

    private void Bind(RadioButton button, Action apply)
    {
        button.Checked += delegate
        {
            if (!syncing) apply();
        };
    }

    internal void RefreshFromSettings()
    {
        if (syncing) return;
        syncing = true;
        try
        {
            var s = owner.Settings;
            pausedSwitch.IsChecked = owner.IsPaused;
            hostOnlySwitch.IsChecked = s.HostWindowOnly;
            topMostSwitch.IsChecked = s.AlwaysOnTop;
            clickThroughSwitch.IsChecked = s.ClickThrough;
            autoHideSwitch.IsChecked = s.BubbleAutoHide;
            easterSwitch.IsChecked = s.EasterEggs;
            reducedSwitch.IsChecked = s.ReducedMotion;
            soundSwitch.IsChecked = s.SoundEnabled;
            linkSwitch.IsChecked = s.LinkWithQianwen;
            sizeSmall.IsChecked = s.CharacterSize <= 110;
            sizeMedium.IsChecked = s.CharacterSize > 110 && s.CharacterSize <= 138;
            sizeLarge.IsChecked = s.CharacterSize > 138 && s.CharacterSize <= 185;
            sizeXLarge.IsChecked = s.CharacterSize > 185;
            dockLeft.IsChecked = s.DockSide == "left";
            dockRight.IsChecked = s.DockSide == "right";
            dockAuto.IsChecked = s.DockSide == "auto";
        }
        finally { syncing = false; }
    }

    private static BitmapImage LoadBitmap(Assembly assembly, string resourceName)
    {
        using (var stream = assembly.GetManifestResourceStream(resourceName))
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.StreamSource = stream;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
    }
}
