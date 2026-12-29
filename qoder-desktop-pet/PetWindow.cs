using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using MediaColor = System.Windows.Media.Color;
using MediaBrush = System.Windows.Media.Brush;
using MediaBrushes = System.Windows.Media.Brushes;

[assembly: AssemblyTitle("千问大小姐 · Qoder版")]
[assembly: AssemblyProduct("千问大小姐")]
[assembly: AssemblyVersion("1.0.7.0")]
[assembly: AssemblyFileVersion("1.0.7.0")]

internal sealed class PetWindow : Window
{
    private readonly Grid view;
    private readonly Grid bubbleContainer;
    private readonly Grid petArea;
    private readonly Grid quotaTrack;
    private readonly Border mascot;
    private readonly Border quotaFill;
    private readonly Border quotaShimmer;
    private readonly Button syncButton;
    private readonly StackPanel widgetTools;
    private readonly StackPanel manualRow;
    private readonly TextBox manualInput;
    private readonly System.Windows.Controls.Image portraitIdle;
    private readonly System.Windows.Controls.Image portraitProud;
    private readonly System.Windows.Controls.Image portraitSad;
    private readonly ScaleTransform bubbleScale;
    private readonly ScaleTransform portraitScale;
    private readonly RotateTransform portraitRotate;
    private readonly TranslateTransform portraitTranslate;
    private readonly TranslateTransform shimmerShift;
    private readonly UIElement effectThinking;
    private readonly UIElement effectSparkle;
    private readonly UIElement effectHeart;
    private readonly UIElement effectTear;

    private readonly DispatcherTimer windowTimer;
    private readonly DispatcherTimer reactionTimer;
    private readonly DispatcherTimer expressionTimer;
    private readonly DispatcherTimer ambientEggTimer;
    private readonly DispatcherTimer toolsHideTimer;
    private readonly Forms.NotifyIcon tray;
    private readonly Forms.ContextMenuStrip trayMenu;
    private readonly PetSettings settings;
    private readonly QoderDialogue dialogue = new QoderDialogue();
    private readonly Random random = new Random();

    private SettingsWindow settingsWindow;

    private IntPtr host;
    private IntPtr petHandle;
    private Rectangle lastHostClient;
    private QoderQuotaSample sample;
    private DateTime lastActive;
    private DateTime nextHostSearch;
    private DateTime fastFollowUntil;
    private DateTime lastPettingAt = DateTime.MinValue;
    private DateTime lastHoverSampleAt = DateTime.MinValue;
    private int hoverSweepCount;
    private bool paused;
    private bool reading;
    private bool facingLeft;
    private bool bubbleOpen;
    private string currentMood = "idle";
    private string currentExpression = "idle";
    private string currentLine = "";
    private string status;
    private string lastDiagnostic;

    // Drag tracking state
    private bool pointerDown;
    private bool dragging;
    private System.Windows.Point dragStartScreen;
    private double dragStartWinLeftPx;
    private double dragStartWinTopPx;
    private double dragStartVisualLeftPx;
    private double dragCurrentArtShiftDip;
    private double activeScale = 1.0;

    internal PetWindow(bool openSettings = false)
    {
        settings = PetSettings.Load();
        Title = "千问大小姐 · Qoder 随窗挂件";
        Width = HostWindow.LogicalWindowWidth;
        Height = HostWindow.WindowHeightFor(settings.CharacterSize);
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = MediaBrushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = settings.AlwaysOnTop;

        var assembly = Assembly.GetExecutingAssembly();
        using (var markup = assembly.GetManifestResourceStream("PetView.xaml"))
            view = (Grid)XamlReader.Load(markup);
        Content = view;

        bubbleContainer = Part<Grid>("BubbleContainer");
        petArea = Part<Grid>("PetArea");
        mascot = Part<Border>("Mascot");
        quotaTrack = Part<Grid>("QuotaTrack");
        quotaFill = Part<Border>("QuotaFill");
        quotaShimmer = Part<Border>("QuotaShimmer");
        syncButton = Part<Button>("SyncQuota");
        widgetTools = Part<StackPanel>("WidgetTools");
        manualRow = Part<StackPanel>("ManualRow");
        manualInput = Part<TextBox>("ManualInput");
        portraitIdle = Part<System.Windows.Controls.Image>("PortraitIdle");
        portraitProud = Part<System.Windows.Controls.Image>("PortraitProud");
        portraitSad = Part<System.Windows.Controls.Image>("PortraitSad");
        bubbleScale = Part<ScaleTransform>("BubbleScale");
        portraitScale = Part<ScaleTransform>("PortraitScale");
        portraitRotate = Part<RotateTransform>("PortraitRotate");
        portraitTranslate = Part<TranslateTransform>("PortraitTranslate");
        shimmerShift = Part<TranslateTransform>("ShimmerShift");
        effectThinking = Part<UIElement>("EffectThinking");
        effectSparkle = Part<UIElement>("EffectSparkle");
        effectHeart = Part<UIElement>("EffectHeart");
        effectTear = Part<UIElement>("EffectTear");

        portraitIdle.Source = LoadFrozenBitmap(assembly, "QwenIdle.png");
        portraitProud.Source = LoadFrozenBitmap(assembly, "QwenProud.png");
        portraitSad.Source = LoadFrozenBitmap(assembly, "QwenSad.png");

        if (!double.IsNaN(settings.ManualRemainingPercent))
        {
            sample = new QoderQuotaSample(
                settings.ManualRemainingPercent,
                string.IsNullOrEmpty(settings.ManualNote) ? "手动记录" : settings.ManualNote,
                DateTimeOffset.Now,
                true);
        }

        DateTimeOffset previous;
        if (sample == null && settings.LastRemaining >= 0 && settings.LastRemaining <= 100 &&
            DateTimeOffset.TryParse(settings.LastRead, out previous) && previous <= DateTimeOffset.Now &&
            DateTimeOffset.Now - previous < TimeSpan.FromDays(1))
            sample = new QoderQuotaSample(settings.LastRemaining, settings.LastSummary, previous, false,
                settings.LastAddOnPercent, settings.LastAddOnSummary);

        ApplyCharacterSize();

        SourceInitialized += delegate
        {
            petHandle = new WindowInteropHelper(this).Handle;
            HostWindow.ConfigurePetStyles(petHandle, settings.ClickThrough, false);
        };

        WireBubbleEvents();
        WireMascotEvents();

        Forms.Application.EnableVisualStyles();
        trayMenu = BuildTrayMenu();
        using (var trayPng = assembly.GetManifestResourceStream("QwenIdle.png"))
        {
            tray = new Forms.NotifyIcon
            {
                Text = "千问大小姐 · 等待 Qoder",
                Icon = PetMedia.CreateTrayIcon(trayPng),
                ContextMenuStrip = trayMenu,
                Visible = true
            };
        }
        tray.DoubleClick += delegate { RecallWidget(); };

        reactionTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.8) };
        reactionTimer.Tick += delegate
        {
            reactionTimer.Stop();
            ClearTransientEffects();
        };

        expressionTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.2) };
        expressionTimer.Tick += delegate
        {
            expressionTimer.Stop();
            ApplyExpressionFrame("idle");
        };

        ambientEggTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(38) };
        ambientEggTimer.Tick += delegate { TriggerAmbientEasterEgg(); };
        ambientEggTimer.Start();

        StartOrStopAmbientMotion();

        windowTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(140) };
        windowTimer.Tick += delegate { Follow(); };

        toolsHideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(380) };
        toolsHideTimer.Tick += delegate
        {
            bool inRegion = IsPointerInToolsRegion();
            if (Program.Diagnosing) Program.Trace("tools tick inRegion=" + inRegion + " petOver=" + petArea.IsMouseOver + " toolsOver=" + widgetTools.IsMouseOver + " opacity=" + widgetTools.Opacity.ToString("0.00"));
            if (inRegion) return;
            toolsHideTimer.Stop();
            if (!dragging) AnimateToolsOpacity(0.0);
        };

        IsVisibleChanged += delegate
        {
            if (IsVisible) return;
            toolsHideTimer.Stop();
            widgetTools.BeginAnimation(OpacityProperty, null);
            widgetTools.Opacity = 0;
            widgetTools.IsHitTestVisible = false;
        };

        Closed += delegate
        {
            if (settingsWindow != null)
            {
                var openSettingsWindow = settingsWindow;
                settingsWindow = null;
                openSettingsWindow.Close();
            }
            windowTimer.Stop();
            reactionTimer.Stop();
            expressionTimer.Stop();
            ambientEggTimer.Stop();
            toolsHideTimer.Stop();
            var trayIconObj = tray.Icon;
            tray.Visible = false;
            tray.Dispose();
            if (trayIconObj != null) trayIconObj.Dispose();
            trayMenu.Dispose();
        };

        SyncMenuChecks();
        if (settings.LinkWithQoder) QoderWatcher.EnsureWatcherRunning(settings);
        settings.BubblePage = "quota";
        ShowPage(true);
        windowTimer.Start();
        Follow();

        if (settings.HostWindowOnly && host == IntPtr.Zero && !Program.Diagnosing)
        {
            tray.ShowBalloonTip(3500, "千问大小姐已在系统托盘待命",
                "检测到 Qoder 尚未打开；打开 Qoder 后会自动贴窗显示，也可双击托盘切到桌面模式。",
                Forms.ToolTipIcon.Info);
        }

        if (openSettings)
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(OpenSettings));
    }

    private static ImageSource LoadFrozenBitmap(Assembly assembly, string resourceName)
    {
        using (var stream = assembly.GetManifestResourceStream(resourceName))
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.StreamSource = stream;
            bitmap.EndInit();
            bitmap.Freeze();
            var cropped = new CroppedBitmap(bitmap, new Int32Rect(69, 95, 886, 929));
            cropped.Freeze();
            return cropped;
        }
    }

    private T Part<T>(string name) where T : class
    {
        return (T)view.FindName(name);
    }

    private void WireBubbleEvents()
    {
        Part<Button>("CloseBubble").Click += delegate
        {
            CloseManualEditor();
            SetBubbleOpen(false);
        };
        Part<Button>("PrevPage").Click += delegate { TogglePage(); };
        Part<Button>("NextPage").Click += delegate { TogglePage(); };
        Part<Button>("NextLine").Click += delegate
        {
            AdvanceLine("idle");
            if (settings.EasterEggs && random.NextDouble() < 0.28)
                TriggerExpression("proud", null, true);
            else
                Bounce();
            PetMedia.PlayEffect(false, settings.SoundEnabled);
        };
        Part<Button>("OpenOfficial").Click += delegate { OpenUsagePage(); };
        Part<Button>("ToggleManual").Click += delegate { ToggleManualEditor(); };
        Part<Button>("ManualApply").Click += delegate { ApplyManualQuota(); };
        manualInput.KeyDown += delegate(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) { e.Handled = true; ApplyManualQuota(); }
            else if (e.Key == Key.Escape) { e.Handled = true; CloseManualEditor(); }
        };
        syncButton.Click += async delegate { await SyncAsync(); };

        Part<Button>("ToggleBubbleTool").Click += delegate
        {
            SetBubbleOpen(!bubbleOpen);
            PetMedia.PlayEffect(false, settings.SoundEnabled);
        };
        Part<Button>("MenuTool").Click += delegate { OpenSettings(); };

        bubbleContainer.MouseEnter += delegate { lastActive = DateTime.UtcNow; };
        quotaTrack.SizeChanged += delegate { RenderQuota(); };
    }

    private void WireMascotEvents()
    {
        petArea.MouseEnter += delegate
        {
            lastActive = DateTime.UtcNow;
            toolsHideTimer.Stop();
            AnimateToolsOpacity(1.0);
            if (!bubbleOpen)
            {
                SetBubbleOpen(true);
                ShowPage(true);
            }
            if (Program.Diagnosing) Program.Trace("petArea enter");
        };
        petArea.MouseLeave += delegate
        {
            if (Program.Diagnosing) Program.Trace("petArea leave; dragging=" + dragging);
            if (dragging) return;
            toolsHideTimer.Stop();
            toolsHideTimer.Start();
        };
        mascot.MouseEnter += delegate { if (Program.Diagnosing) Program.Trace("mascot enter"); };
        mascot.MouseLeave += delegate { if (Program.Diagnosing) Program.Trace("mascot leave"); };

        mascot.MouseRightButtonUp += delegate(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            OpenSettings();
        };

        mascot.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            pointerDown = true;
            dragging = false;
            lastActive = DateTime.UtcNow;
            dragStartScreen = PointToScreen(e.GetPosition(this));

            Rectangle rect = HostWindow.GetWindowRectPx(petHandle);
            activeScale = HostWindow.Scale(host != IntPtr.Zero ? host : petHandle);
            double charPx = settings.CharacterSize * activeScale;
            double centerGapPx = (rect.Width - charPx) / 2.0;
            dragStartWinLeftPx = rect.Left;
            dragStartWinTopPx = rect.Top;
            dragStartVisualLeftPx = rect.Left + centerGapPx + dragCurrentArtShiftDip * activeScale;

            mascot.CaptureMouse();
            AnimateSquish(true);
            PetMedia.PlayEffect(true, settings.SoundEnabled);
        };

        mascot.MouseMove += delegate(object sender, MouseEventArgs e)
        {
            System.Windows.Point screenPt = PointToScreen(e.GetPosition(this));
            if (pointerDown)
            {
                double dx = screenPt.X - dragStartScreen.X;
                double dy = screenPt.Y - dragStartScreen.Y;
                if (!dragging && Math.Sqrt(dx * dx + dy * dy) > 8.0)
                {
                    dragging = true;
                    mascot.Cursor = Cursors.SizeAll;
                    TriggerExpression("sad", "dragged", false);
                }
                if (dragging)
                    ApplyDragMove(dx, dy);
                return;
            }

            DateTime now = DateTime.UtcNow;
            if ((now - lastHoverSampleAt).TotalMilliseconds < 260)
                hoverSweepCount++;
            else
                hoverSweepCount = 1;
            lastHoverSampleAt = now;

            if (hoverSweepCount > 16 && (now - lastPettingAt).TotalSeconds > 10)
            {
                hoverSweepCount = 0;
                lastPettingAt = now;
                TriggerPettingReaction();
            }
        };

        mascot.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            FinishPointer(false);
        };

        mascot.LostMouseCapture += delegate
        {
            if (pointerDown) FinishPointer(true);
        };
    }

    private void FinishPointer(bool cancelled)
    {
        if (!pointerDown) return;
        bool wasDragging = dragging;
        pointerDown = false;
        dragging = false;
        mascot.Cursor = Cursors.Hand;
        if (mascot.IsMouseCaptured) mascot.ReleaseMouseCapture();

        AnimateSquish(false);
        PetMedia.PlayEffect(false, settings.SoundEnabled);

        toolsHideTimer.Stop();
        if (!IsPointerInToolsRegion()) toolsHideTimer.Start();

        if (cancelled) return;
        if (wasDragging)
        {
            CommitDragPosition();
            return;
        }

        lastActive = DateTime.UtcNow;
        if (!bubbleOpen)
        {
            SetBubbleOpen(true);
            ShowPage(true);
        }
        else if (settings.BubblePage == "talk")
        {
            AdvanceLine("idle");
            if (settings.EasterEggs && random.NextDouble() < 0.25)
                TriggerExpression(random.NextDouble() < 0.65 ? "proud" : "sad", null, true);
            else
                Bounce();
        }
        else
        {
            CloseManualEditor();
            ShowPage(false);
            AdvanceLine("idle");
            Bounce();
        }
    }

    private void ToggleManualEditor()
    {
        if (manualRow.Visibility == Visibility.Visible)
        {
            CloseManualEditor();
            return;
        }
        manualRow.Visibility = Visibility.Visible;
        if (!double.IsNaN(settings.ManualRemainingPercent))
            manualInput.Text = FormatPercent(settings.ManualRemainingPercent).TrimEnd('%');
        HostWindow.ConfigurePetStyles(petHandle, settings.ClickThrough, true);
        Activate();
        manualInput.Focus();
        manualInput.SelectAll();
        lastActive = DateTime.UtcNow;
    }

    private void CloseManualEditor()
    {
        if (manualRow.Visibility != Visibility.Visible) return;
        manualRow.Visibility = Visibility.Collapsed;
        HostWindow.ConfigurePetStyles(petHandle, settings.ClickThrough, false);
    }

    private void ApplyManualQuota()
    {
        QoderQuotaSample parsed = QuotaReader.ParseManualInput(manualInput.Text, DateTimeOffset.Now);
        if (parsed == null)
        {
            status = "格式示例：68（剩余68%）或 1200/2000";
            TriggerExpression("sad", null, false);
            RenderQuota();
            return;
        }
        sample = parsed;
        settings.ManualRemainingPercent = parsed.RemainingPercent;
        settings.ManualNote = parsed.Summary;
        settings.Save();
        status = null;
        CloseManualEditor();
        TriggerExpression(parsed.RemainingPercent <= 20 ? "sad" : "proud", null, false);
        Bounce();
        RenderQuota();
    }

    private void ApplyDragMove(double dxPx, double dyPx)
    {
        double scale = activeScale <= 0 ? 1.0 : activeScale;
        int winW = (int)Math.Round(HostWindow.LogicalWindowWidth * scale);
        int winH = (int)Math.Round(HostWindow.WindowHeightFor(settings.CharacterSize) * scale);
        int charW = (int)Math.Round(settings.CharacterSize * scale);

        Rectangle area;
        Rectangle screenArea;
        if (settings.HostWindowOnly && host != IntPtr.Zero && HostWindow.IsQoder(host))
        {
            area = HostWindow.ClientBounds(host);
            if (area.IsEmpty) return;
            screenArea = Forms.Screen.FromHandle(host).WorkingArea;
        }
        else
        {
            screenArea = Forms.Screen.FromPoint(new System.Drawing.Point(
                (int)Math.Round(dragStartWinLeftPx + dxPx + winW / 2.0),
                (int)Math.Round(dragStartWinTopPx + dyPx + winH / 2.0))).WorkingArea;
            area = screenArea;
        }

        var placement = HostWindow.ClampCharacterIntoArea(
            area, screenArea, scale, winW, winH, charW,
            dragStartVisualLeftPx + dxPx, dragStartWinTopPx + dyPx);
        ApplyPlacement(placement);
    }

    private void CommitDragPosition()
    {
        Rectangle rect = HostWindow.GetWindowRectPx(petHandle);
        if (rect.IsEmpty) return;
        double scale = activeScale <= 0 ? 1.0 : activeScale;
        int charW = (int)Math.Round(settings.CharacterSize * scale);
        double centerGapPx = (rect.Width - charW) / 2.0;
        double visualLeftPx = rect.Left + centerGapPx + dragCurrentArtShiftDip * scale;

        if (settings.HostWindowOnly && host != IntPtr.Zero && HostWindow.IsQoder(host))
        {
            Rectangle client = HostWindow.ClientBounds(host);
            if (!client.IsEmpty)
            {
                double leftDist = visualLeftPx - client.Left;
                double rightDist = client.Right - (visualLeftPx + charW);
                double bottomDist = client.Bottom - rect.Bottom;
                if (bottomDist <= 42 * scale && leftDist <= 42 * scale)
                    settings.DockSide = "left";
                else if (bottomDist <= 42 * scale && rightDist <= 42 * scale)
                    settings.DockSide = "right";
                else
                {
                    settings.DockSide = "custom";
                    settings.HostOffsetX = Math.Max(0, rightDist / scale);
                    settings.HostOffsetY = Math.Max(0, bottomDist / scale);
                }
            }
        }
        else
        {
            Rectangle work = Forms.Screen.FromHandle(petHandle).WorkingArea;
            double leftDist = visualLeftPx - work.Left;
            double rightDist = work.Right - (visualLeftPx + charW);
            double bottomDist = work.Bottom - rect.Bottom;
            if (bottomDist <= 42 * scale && leftDist <= 42 * scale)
                settings.DockSide = "left";
            else if (bottomDist <= 42 * scale && rightDist <= 42 * scale)
                settings.DockSide = "right";
            else
            {
                settings.DockSide = "custom";
                settings.DesktopX = rect.Left;
                settings.DesktopY = rect.Top;
            }
        }
        settings.Save();
        SyncMenuChecks();
        Follow();
    }

    private Forms.ContextMenuStrip BuildTrayMenu()
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("显示 / 唤回千问大小姐", null, delegate { RecallWidget(); });
        menu.Items.Add("设置…", null, delegate { OpenSettings(); });
        menu.Items.Add("打开 Qoder 用量页", null, delegate { OpenUsagePage(); });
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("退出千问大小姐", null, delegate { Application.Current.Shutdown(); });
        return menu;
    }

    private void SyncMenuChecks()
    {
        if (settingsWindow != null) settingsWindow.RefreshFromSettings();
    }

    internal void OpenSettings()
    {
        if (settingsWindow == null)
        {
            settingsWindow = new SettingsWindow(this);
            var window = settingsWindow;
            window.Closed += delegate
            {
                if (ReferenceEquals(settingsWindow, window)) settingsWindow = null;
            };
        }
        settingsWindow.RefreshFromSettings();
        settingsWindow.Show();
        if (settingsWindow.WindowState == WindowState.Minimized) settingsWindow.WindowState = WindowState.Normal;
        settingsWindow.Activate();
        settingsWindow.Focus();
    }

    internal PetSettings Settings { get { return settings; } }
    internal bool IsPaused { get { return paused; } }

    internal void SetPaused(bool value)
    {
        if (paused == value) return;
        paused = value;
        SyncMenuChecks();
        Follow();
    }

    internal void SetHostWindowOnly(bool value)
    {
        if (settings.HostWindowOnly == value) return;
        settings.HostWindowOnly = value;
        settings.Save();
        SyncMenuChecks();
        Follow();
    }

    internal void SetAlwaysOnTop(bool value)
    {
        if (settings.AlwaysOnTop == value) return;
        settings.AlwaysOnTop = value;
        settings.Save();
        SyncMenuChecks();
        Follow();
    }

    internal void SetClickThrough(bool value)
    {
        if (settings.ClickThrough == value) return;
        settings.ClickThrough = value;
        HostWindow.ConfigurePetStyles(petHandle, settings.ClickThrough, false);
        SyncMenuChecks();
    }

    internal void SetBubbleAutoHide(bool value)
    {
        settings.BubbleAutoHide = value;
        settings.Save();
    }

    internal void SetEasterEggs(bool value)
    {
        settings.EasterEggs = value;
        settings.Save();
    }

    internal void SetReducedMotion(bool value)
    {
        settings.ReducedMotion = value;
        settings.Save();
        StartOrStopAmbientMotion();
    }

    internal void SetSoundEnabled(bool value)
    {
        settings.SoundEnabled = value;
        settings.Save();
        if (value) PetMedia.PlayEffect(false, true);
    }

    internal void SetLinkWithQoder(bool value)
    {
        try
        {
            if (value) QoderWatcher.EnableBinding(settings, true);
            else QoderWatcher.DisableBinding(settings);
        }
        catch (IOException error)
        {
            Forms.MessageBox.Show(error.Message, "千问大小姐");
        }
        SyncMenuChecks();
    }

    internal void PreviewExpression(string kind)
    {
        if (kind == "proud") TriggerExpression("proud", "proud", true);
        else if (kind == "sad") TriggerExpression("sad", "sad", true);
        else
        {
            expressionTimer.Stop();
            ApplyExpressionFrame("idle");
        }
    }

    internal void SetCharacterSize(int size)
    {
        settings.CharacterSize = size;
        settings.Save();
        ApplyCharacterSize();
        SyncMenuChecks();
        Follow();
    }

    private void ApplyCharacterSize()
    {
        double w = settings.CharacterSize;
        double h = Math.Round(w * 929.0 / 886.0);
        Height = HostWindow.WindowHeightFor(settings.CharacterSize);
        mascot.Width = w;
        mascot.Height = h;
        bubbleContainer.Margin = new Thickness(0, 0, 0, h + 18);
    }

    internal void DockTo(string side)
    {
        settings.DockSide = side;
        if (side == "auto")
        {
            settings.HostOffsetX = 20;
            settings.HostOffsetY = 20;
            settings.DesktopX = double.NaN;
            settings.DesktopY = double.NaN;
        }
        settings.Save();
        Follow();
    }

    internal void RecallWidget()
    {
        if (paused) TogglePaused();
        if (settings.ClickThrough)
        {
            settings.ClickThrough = false;
            HostWindow.ConfigurePetStyles(petHandle, false, false);
            SyncMenuChecks();
        }
        if (settings.HostWindowOnly && (host == IntPtr.Zero || !HostWindow.IsQoder(host)))
        {
            settings.HostWindowOnly = false;
            settings.Save();
            SyncMenuChecks();
        }
        Follow();
        SetBubbleOpen(true);
        TriggerExpression("proud", null, false);
        Bounce();
    }

    private void Follow()
    {
        if (dragging) return;

        DateTime now = DateTime.UtcNow;
        if (paused)
        {
            if (IsVisible) Hide();
            tray.Text = "千问大小姐 · 已暂停";
            UpdateTimerCadence(false, now);
            return;
        }

        IntPtr foreground = HostWindow.GetForegroundWindow();
        IntPtr target = host;
        if (now >= nextHostSearch || !HostWindow.IsQoder(target))
        {
            nextHostSearch = now.AddMilliseconds(520);
            target = HostWindow.IsQoder(foreground) ? foreground : HostWindow.FindQoder();
        }

        if (Program.Diagnosing)
        {
            string diagnostic = String.Format("foreground={0}; Qoder={1}; HWND={2}; visible={3}; hostOnly={4}",
                foreground, target, petHandle, IsVisible, settings.HostWindowOnly);
            if (diagnostic != lastDiagnostic)
            {
                lastDiagnostic = diagnostic;
                Program.Trace(diagnostic);
            }
        }

        if (target != host)
        {
            host = target;
            lastHostClient = Rectangle.Empty;
        }

        if (settings.HostWindowOnly)
        {
            if (host == IntPtr.Zero || !HostWindow.IsQoder(host))
            {
                if (IsVisible) Hide();
                tray.Text = "千问大小姐 · 等待 Qoder";
                UpdateTimerCadence(false, now);
                return;
            }

            if (!HostWindow.IsHostForeground(host))
            {
                if (IsVisible) Hide();
                tray.Text = "千问大小姐 · 等待切回 Qoder";
                UpdateTimerCadence(false, now);
                return;
            }

            Rectangle client = HostWindow.ClientBounds(host);
            if (client.IsEmpty)
            {
                if (IsVisible) Hide();
                UpdateTimerCadence(false, now);
                return;
            }

            bool hostMoved = client != lastHostClient;
            lastHostClient = client;

            double scale = HostWindow.Scale(host);
            activeScale = scale;
            var placement = HostWindow.ComputeHostPlacement(
                client, Forms.Screen.FromHandle(host).WorkingArea, scale, settings);
            if (placement.HostTooSmall)
            {
                if (IsVisible) Hide();
                tray.Text = "千问大小姐 · 窗口过小已隐藏";
                UpdateTimerCadence(false, now);
                return;
            }

            tray.Text = "千问大小姐 · 跟随 Qoder";
            if (Topmost != settings.AlwaysOnTop) Topmost = settings.AlwaysOnTop;
            if (!IsVisible) Show();
            ApplyPlacement(placement);
            if (settings.AlwaysOnTop)
                HostWindow.SyncDesktopZOrder(petHandle, true);
            else
                HostWindow.SyncZOrderWithHost(petHandle, host);
            UpdateTimerCadence(hostMoved, now);
        }
        else
        {
            double scale = HostWindow.Scale(petHandle);
            activeScale = scale;
            var placement = HostWindow.ComputeDesktopPlacement(petHandle, scale, settings);
            tray.Text = host != IntPtr.Zero ? "千问大小姐 · 桌面模式 (Qoder 已就绪)" : "千问大小姐 · 桌面模式";
            if (Topmost != settings.AlwaysOnTop) Topmost = settings.AlwaysOnTop;
            if (!IsVisible) Show();
            ApplyPlacement(placement);
            HostWindow.SyncDesktopZOrder(petHandle, settings.AlwaysOnTop);
            UpdateTimerCadence(false, now);
        }

        CheckPanel(now);
        if (bubbleOpen)
        {
            bool hovering = petArea.IsMouseOver || bubbleContainer.IsMouseOver || reading || manualRow.Visibility == Visibility.Visible;
            if (hovering)
                lastActive = now;
            else if (settings.BubbleAutoHide && now - lastActive > TimeSpan.FromSeconds(6.5))
            {
                CloseManualEditor();
                SetBubbleOpen(false);
            }

            if (settings.BubblePage == "quota")
                RenderQuota();
        }
    }

    private void UpdateTimerCadence(bool movedNow, DateTime now)
    {
        if (movedNow)
            fastFollowUntil = now.AddMilliseconds(420);
        int desiredMs = now < fastFollowUntil ? 20 : 140;
        if ((int)windowTimer.Interval.TotalMilliseconds != desiredMs)
            windowTimer.Interval = TimeSpan.FromMilliseconds(desiredMs);
    }

    private void ApplyPlacement(HostWindow.PlacementResult placement)
    {
        HostWindow.ApplyWindowBounds(petHandle, placement.WindowBounds);
        dragCurrentArtShiftDip = placement.ArtShiftDip;
        petArea.Margin = new Thickness(placement.ArtShiftDip * 2, 0, 0, 0);

        var dots = Part<Grid>("BubbleDots");
        dots.Margin = new Thickness(placement.ArtShiftDip * 2, 4, 0, 0);

        if (facingLeft != placement.FacingLeft)
        {
            facingLeft = placement.FacingLeft;
            double sign = facingLeft ? -1.0 : 1.0;
            portraitScale.ScaleX = sign * Math.Abs(portraitScale.ScaleX);
        }
    }

    private void TogglePaused()
    {
        paused = !paused;
        SyncMenuChecks();
        Follow();
    }

    private void SetBubbleOpen(bool open)
    {
        if (bubbleOpen == open) return;
        bubbleOpen = open;
        lastActive = DateTime.UtcNow;

        if (open)
        {
            bubbleContainer.Visibility = Visibility.Visible;
            if (settings.ReducedMotion)
            {
                bubbleContainer.Opacity = 1;
                bubbleScale.ScaleX = 1;
                bubbleScale.ScaleY = 1;
                return;
            }
            var ease = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.32 };
            bubbleContainer.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)));
            bubbleScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.24, 1, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease });
            bubbleScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.24, 1, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease });
        }
        else
        {
            if (settings.ReducedMotion)
            {
                bubbleContainer.Visibility = Visibility.Collapsed;
                return;
            }
            var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(140));
            fade.Completed += delegate
            {
                if (!bubbleOpen) bubbleContainer.Visibility = Visibility.Collapsed;
            };
            bubbleContainer.BeginAnimation(OpacityProperty, fade);
            bubbleScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1, 0.25, TimeSpan.FromMilliseconds(140)));
            bubbleScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1, 0.25, TimeSpan.FromMilliseconds(140)));
        }
    }

    private void TogglePage()
    {
        CloseManualEditor();
        ShowPage(settings.BubblePage == "talk");
        PetMedia.PlayEffect(false, settings.SoundEnabled);
    }

    private void ShowPage(bool quota)
    {
        settings.BubblePage = quota ? "quota" : "talk";
        settings.Save();
        Part<StackPanel>("QuotaPage").Visibility = quota ? Visibility.Visible : Visibility.Collapsed;
        Part<StackPanel>("TalkPage").Visibility = quota ? Visibility.Collapsed : Visibility.Visible;
        Part<TextBlock>("BubbleTitle").Text = quota ? "✦ Qoder 额度 ✧" : "✦ 千言问语 ✧";
        Part<TextBlock>("PageIndicator").Text = quota ? "1 / 2" : "2 / 2";
        lastActive = DateTime.UtcNow;

        if (quota)
            RenderQuota();
        else if (String.IsNullOrEmpty(currentLine))
            AdvanceLine("idle");
        else
            Part<TextBlock>("TalkText").Text = currentLine;
    }

    private void AdvanceLine(string mood)
    {
        currentMood = mood ?? "idle";
        currentLine = dialogue.Next(currentMood);
        Part<TextBlock>("TalkText").Text = currentLine;
        lastActive = DateTime.UtcNow;
    }

    private void ApplyExpressionFrame(string kind)
    {
        currentExpression = kind ?? "idle";
        portraitIdle.Opacity = currentExpression == "idle" ? 1 : 0;
        portraitProud.Opacity = currentExpression == "proud" ? 1 : 0;
        portraitSad.Opacity = currentExpression == "sad" ? 1 : 0;
    }

    private void TriggerExpression(string expression, string lineMood, bool openTalk)
    {
        ApplyExpressionFrame(expression);
        expressionTimer.Stop();
        if (expression != "idle")
            expressionTimer.Start();

        if (expression == "proud") ShowTransientEffect("sparkle");
        else if (expression == "sad") ShowTransientEffect("tear");

        if (openTalk)
        {
            if (!bubbleOpen) SetBubbleOpen(true);
            ShowPage(false);
        }
        if (!string.IsNullOrEmpty(lineMood) && settings.BubblePage == "talk")
            AdvanceLine(lineMood);
    }

    private void TriggerAmbientEasterEgg()
    {
        if (!settings.EasterEggs || !IsVisible || !bubbleOpen || dragging || reading) return;
        if (currentExpression != "idle") return;
        if (random.NextDouble() >= 0.35) return;

        string expr = random.NextDouble() < 0.55 ? "proud" : "sad";
        TriggerExpression(expr, settings.BubblePage == "talk" ? expr : null, false);
    }

    private void TriggerPettingReaction()
    {
        ApplyExpressionFrame("proud");
        expressionTimer.Stop();
        expressionTimer.Start();
        ShowTransientEffect("heart");
        if (!settings.ReducedMotion)
        {
            var wiggle = new DoubleAnimationUsingKeyFrames();
            wiggle.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            wiggle.KeyFrames.Add(new LinearDoubleKeyFrame(-2.4, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(140))));
            wiggle.KeyFrames.Add(new LinearDoubleKeyFrame(2.4, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(320))));
            wiggle.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(500))));
            portraitRotate.BeginAnimation(RotateTransform.AngleProperty, wiggle);
        }
        if (bubbleOpen && settings.BubblePage == "talk")
            AdvanceLine("petting");
        else if (!bubbleOpen)
        {
            SetBubbleOpen(true);
            ShowPage(false);
            AdvanceLine("petting");
        }
    }

    private void AnimateSquish(bool pressed)
    {
        double sign = facingLeft ? -1.0 : 1.0;
        if (settings.ReducedMotion)
        {
            portraitScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            portraitScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            portraitScale.ScaleX = sign;
            portraitScale.ScaleY = 1.0;
            return;
        }
        if (pressed)
        {
            var ease = new QuadraticEase { EasingMode = EasingMode.EaseOut };
            portraitScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(sign * 1.08, TimeSpan.FromMilliseconds(95)) { EasingFunction = ease });
            portraitScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.86, TimeSpan.FromMilliseconds(95)) { EasingFunction = ease });
        }
        else
        {
            var spring = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.55 };
            portraitScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(sign, TimeSpan.FromMilliseconds(260)) { EasingFunction = spring });
            portraitScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(260)) { EasingFunction = spring });
        }
    }

    private void Bounce()
    {
        if (settings.ReducedMotion) return;
        double sign = facingLeft ? -1.0 : 1.0;
        var pulseX = new DoubleAnimation(sign, sign * 1.05, TimeSpan.FromMilliseconds(120))
        {
            AutoReverse = true,
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
        var pulseY = new DoubleAnimation(1.0, 1.06, TimeSpan.FromMilliseconds(120))
        {
            AutoReverse = true,
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
        portraitScale.BeginAnimation(ScaleTransform.ScaleXProperty, pulseX);
        portraitScale.BeginAnimation(ScaleTransform.ScaleYProperty, pulseY);
    }

    private Rectangle ScreenRectOf(FrameworkElement element)
    {
        if (element == null || !element.IsVisible || element.ActualWidth <= 0 || element.ActualHeight <= 0) return Rectangle.Empty;
        try
        {
            var topLeft = element.PointToScreen(new System.Windows.Point(0, 0));
            var bottomRight = element.PointToScreen(new System.Windows.Point(element.ActualWidth, element.ActualHeight));
            return new Rectangle(
                (int)Math.Round(topLeft.X), (int)Math.Round(topLeft.Y),
                (int)Math.Round(bottomRight.X - topLeft.X), (int)Math.Round(bottomRight.Y - topLeft.Y));
        }
        catch (InvalidOperationException) { return Rectangle.Empty; }
    }

    private bool IsPointerInToolsRegion()
    {
        if (dragging) return true;
        if (petArea.IsMouseOver || widgetTools.IsMouseOver) return true;
        Rectangle area = ScreenRectOf(petArea);
        Rectangle tools = ScreenRectOf(widgetTools);
        if (tools.Width > 0 && tools.Height > 0)
            area = area.Width > 0 ? Rectangle.Union(area, tools) : tools;
        if (area.Width <= 0 || area.Height <= 0) return false;
        double scale = activeScale <= 0 ? 1.0 : activeScale;
        int margin = (int)Math.Ceiling(34 * scale);
        area.Inflate(margin, margin);
        System.Drawing.Point cursor = Forms.Control.MousePosition;
        return area.Contains(cursor.X, cursor.Y);
    }

    private void AnimateToolsOpacity(double targetOpacity)
    {
        if (Program.Diagnosing) Program.Trace("tools opacity->" + targetOpacity + "; petOver=" + petArea.IsMouseOver + " toolsOver=" + widgetTools.IsMouseOver);
        widgetTools.IsHitTestVisible = targetOpacity > 0.1;
        if (settings.ReducedMotion)
        {
            widgetTools.BeginAnimation(OpacityProperty, null);
            widgetTools.Opacity = targetOpacity;
            return;
        }
        widgetTools.BeginAnimation(OpacityProperty, new DoubleAnimation(targetOpacity, TimeSpan.FromMilliseconds(150)));
    }

    private void StartOrStopAmbientMotion()
    {
        if (settings.ReducedMotion)
        {
            portraitTranslate.BeginAnimation(TranslateTransform.YProperty, null);
            portraitTranslate.Y = 0;
            shimmerShift.BeginAnimation(TranslateTransform.XProperty, null);
            quotaShimmer.Visibility = Visibility.Collapsed;
            return;
        }
        var breath = new DoubleAnimation(0, -2.4, TimeSpan.FromSeconds(2.1))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        portraitTranslate.BeginAnimation(TranslateTransform.YProperty, breath);

        quotaShimmer.Visibility = Visibility.Visible;
        var shimmer = new DoubleAnimation(-60, 290, TimeSpan.FromSeconds(3.2))
        {
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        shimmerShift.BeginAnimation(TranslateTransform.XProperty, shimmer);
    }

    private void ClearTransientEffects()
    {
        effectThinking.Visibility = Visibility.Collapsed;
        effectSparkle.Visibility = Visibility.Collapsed;
        effectHeart.Visibility = Visibility.Collapsed;
        effectTear.Visibility = Visibility.Collapsed;
    }

    private void ShowTransientEffect(string kind)
    {
        ClearTransientEffects();
        if (kind == "thinking")
        {
            effectThinking.Visibility = Visibility.Visible;
            return;
        }
        if (kind == "sparkle") effectSparkle.Visibility = Visibility.Visible;
        else if (kind == "heart") effectHeart.Visibility = Visibility.Visible;
        else if (kind == "tear") effectTear.Visibility = Visibility.Visible;
        reactionTimer.Stop();
        reactionTimer.Start();
    }

    private DateTime nextPanelCheck;
    private DateTime nextAutoRead;
    private async void CheckPanel(DateTime now)
    {
        if (reading || now < nextPanelCheck || host == IntPtr.Zero) return;
        nextPanelCheck = now.AddMilliseconds(850);
        if (now < nextAutoRead) return;
        nextAutoRead = now.AddSeconds(60);
        await SyncAsync(true);
        if (sample != null && !sample.IsManual && status == null)
            nextAutoRead = now.AddSeconds(60);
    }

    private async Task SyncAsync(bool automatic = false)
    {
        if (reading) return;
        IntPtr target = host;
        if (target == IntPtr.Zero || !HostWindow.IsQoder(target))
            target = HostWindow.FindQoder();
        bool haveWindow = target != IntPtr.Zero;

        reading = true;
        syncButton.IsEnabled = false;
        if (haveWindow) host = target;
        status = "正在读取 Qoder 额度…";
        if (!automatic) ShowTransientEffect("thinking");
        RenderQuota();

        try
        {
            QoderQuotaSample result = await Task.Run(() => QuotaReader.ReadLog());
            bool usedWindow = false;
            if (result == null && haveWindow && !automatic)
            {
                if (HostWindow.FocusQoder(target, petHandle)) await Task.Delay(160);
                usedWindow = true;
                result = await Task.Run(() => QuotaReader.ReadWindow(target, petHandle));
            }

            if (result == null)
            {
                if (automatic)
                {
                    status = null;
                    return;
                }
                status = haveWindow
                    ? "没读到 Qoder 的额度记录；打开 Qoder 的用量页后再同步，或点「记一笔」。"
                    : "未检测到 Qoder 窗口，可先切到桌面模式或点「记一笔」。";
                TriggerExpression("sad", null, false);
            }
            else if (usedWindow && host != target && settings.HostWindowOnly)
            {
                status = "Qoder 窗口已切换，请重试。";
                TriggerExpression("sad", null, false);
            }
            else
            {
                bool changed = sample == null || sample.IsManual || sample.Summary != result.Summary ||
                    sample.AddOnSummary != result.AddOnSummary;
                sample = result;
                settings.LastRead = sample.ReadAt.ToString("o", CultureInfo.InvariantCulture);
                settings.LastRemaining = sample.RemainingPercent;
                settings.LastSummary = sample.Summary;
                settings.LastAddOnPercent = sample.AddOnPercent;
                settings.LastAddOnSummary = sample.AddOnSummary;
                if (automatic && !bubbleOpen && settings.BubblePage != "quota") ShowPage(true);
                settings.ManualRemainingPercent = double.NaN;
                settings.ManualNote = "";
                settings.Save();
                status = null;
                if (changed || !automatic)
                {
                    if (automatic && !bubbleOpen) SetBubbleOpen(true);
                    TriggerExpression(sample.RemainingPercent <= 20 ? "sad" : "proud", null, false);
                    Bounce();
                }
            }
        }
        catch (InvalidOperationException error)
        {
            status = error.Message;
            TriggerExpression("sad", null, false);
        }
        catch (Exception)
        {
            status = "本机读数失败，可点「记一笔」或「Qoder ↗」。";
            TriggerExpression("sad", null, false);
        }
        finally
        {
            reading = false;
            syncButton.IsEnabled = true;
            lastActive = DateTime.UtcNow;
            RenderQuota();
        }
    }

    private void RenderQuota()
    {
        var value = Part<TextBlock>("QuotaValue");
        var details = Part<TextBlock>("QuotaDetails");
        var note = Part<TextBlock>("QuotaStatus");
        var now = DateTimeOffset.Now;
        double trackWidth = quotaTrack.ActualWidth > 10 ? quotaTrack.ActualWidth : 260;
        bool showPack = sample != null && sample.HasAddOn && !sample.IsManual;
        Part<StackPanel>("PackPage").Visibility = showPack ? Visibility.Visible : Visibility.Collapsed;
        if (showPack)
        {
            Part<TextBlock>("PackValue").Text = FormatPercent(sample.AddOnPercent);
            Part<TextBlock>("PackDetails").Text = sample.AddOnSummary;
            Part<Border>("PackFill").Width = trackWidth * sample.AddOnPercent / 100;
        }

        if (sample == null)
        {
            value.Text = "—";
            value.Foreground = SolidBrush("#7E87B5");
            details.Text = "打开 Qoder 后会自动读取额度；读不到时点 Qoder 的用量页或手动记一笔。";
            note.Text = status ?? "尚未读取额度";
            quotaFill.Width = 0;
            quotaFill.Opacity = 0.25;
            quotaFill.Background = SolidBrush("#9BA5DE");
            return;
        }

        double remaining = Math.Max(0, Math.Min(100, sample.RemainingPercent));
        value.Text = FormatPercent(remaining);
        Part<TextBlock>("QuotaLabel").Text = sample.IsManual ? "手动剩余" : showPack ? "套餐内 Credits 剩余" : "Credits 剩余";
        details.Text = showPack ? sample.Summary.Replace("Credits 剩余", "剩余") : sample.Summary;
        note.Text = status ?? ((sample.IsManual ? "手动记录" : "上次读取") + " · " + sample.ReadAt.ToString("MM/dd HH:mm"));

        quotaFill.Opacity = 1.0;
        quotaFill.Width = trackWidth * remaining / 100.0;

        if (remaining <= 10)
        {
            value.Foreground = SolidBrush("#CE4F76");
            quotaFill.Background = GradientBrush("#E56B88", "#FFA2AC");
        }
        else if (remaining <= 30)
        {
            value.Foreground = SolidBrush("#B97B27");
            quotaFill.Background = GradientBrush("#ECAA47", "#FFD38B");
        }
        else
        {
            value.Foreground = SolidBrush("#4F62D4");
            quotaFill.Background = GradientBrush("#5E78F8", "#8778FF", "#B98FF7");
        }
    }

    private static MediaBrush SolidBrush(string hex)
    {
        return new SolidColorBrush((MediaColor)System.Windows.Media.ColorConverter.ConvertFromString(hex));
    }

    private static MediaBrush GradientBrush(string c1, string c2, string c3 = null)
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new System.Windows.Point(0, 0.5),
            EndPoint = new System.Windows.Point(1, 0.5)
        };
        brush.GradientStops.Add(new GradientStop((MediaColor)System.Windows.Media.ColorConverter.ConvertFromString(c1), 0));
        if (c3 != null)
        {
            brush.GradientStops.Add(new GradientStop((MediaColor)System.Windows.Media.ColorConverter.ConvertFromString(c2), 0.55));
            brush.GradientStops.Add(new GradientStop((MediaColor)System.Windows.Media.ColorConverter.ConvertFromString(c3), 1));
        }
        else
        {
            brush.GradientStops.Add(new GradientStop((MediaColor)System.Windows.Media.ColorConverter.ConvertFromString(c2), 1));
        }
        return brush;
    }

    private static string FormatPercent(double value)
    {
        return value.ToString("0.##", CultureInfo.InvariantCulture) + "%";
    }

    internal void OpenUsagePage()
    {
        try
        {
            Process.Start(new ProcessStartInfo(HostWindow.UsagePage) { UseShellExecute = true });
            status = "已打开 Qoder 官网，可在其中查看账户用量。";
        }
        catch (Exception) { status = "未能打开浏览器，可手动访问 qoder.cn。"; }
        RenderQuota();
    }
}

internal static class QoderWatcher
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValueName = "QoderGirlWatchdog";
    private const string WatcherMutexName = @"Local\QoderGirlWatchdog";
    private const string PetMutexName = @"Local\QoderGirlWindowCompanion";

    private static string WidgetDataDir
    {
        get
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "QoderGirlWidget");
        }
    }

    private static string WatcherExePath
    {
        get { return Path.Combine(WidgetDataDir, "QoderWatcher.exe"); }
    }

    private static string InstalledPetExePath
    {
        get { return Path.Combine(WidgetDataDir, "千问大小姐.exe"); }
    }

    private static string CurrentExePath()
    {
        return Assembly.GetExecutingAssembly().Location;
    }

    private static bool SyncCopy(string source, string destination)
    {
        if (string.Equals(source, destination, StringComparison.OrdinalIgnoreCase))
            return true;
        string dir = Path.GetDirectoryName(destination);
        if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        try
        {
            File.Copy(source, destination, true);
            return true;
        }
        catch
        {
            return File.Exists(destination);
        }
    }

    private static readonly string[] DesktopNames = { "Qoder CN", "Qoder", "Qoder IDE", "QoderWork" };

    private static bool MatchesClient(string path)
    {
        string file = Path.GetFileNameWithoutExtension(path);
        return string.Equals(Path.GetExtension(path), ".exe", StringComparison.OrdinalIgnoreCase) &&
            (Array.Exists(DesktopNames, n => string.Equals(n, file, StringComparison.OrdinalIgnoreCase)) ||
             string.Equals(file, "Qoder CN Launcher", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(file, "Qoder Launcher", StringComparison.OrdinalIgnoreCase));
    }

    internal static void OpenClient(string name)
    {
        DesktopLink.Launch(InstalledPetExePath, DesktopNames, MatchesClient, name);
    }

    internal static void EnableBinding(PetSettings settings, bool startWatcher, bool configureDesktop = true)
    {
        string current = CurrentExePath();
        string petTarget = SyncCopy(current, InstalledPetExePath) ? InstalledPetExePath : current;
        SaveBinding(settings, true, petTarget);

        string launchExe = SyncCopy(current, WatcherExePath) ? WatcherExePath : current;
        string expectedCmd = "\"" + launchExe + "\" --watch";
        using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKeyPath))
        {
            if (key != null && !string.Equals(key.GetValue(RunValueName) as string, expectedCmd, StringComparison.Ordinal))
                key.SetValue(RunValueName, expectedCmd);
        }

        if (startWatcher)
            StartWatcherProcess(launchExe);
        if (configureDesktop && File.Exists(InstalledPetExePath))
            DesktopLink.Configure(InstalledPetExePath, DesktopNames, MatchesClient, true);
    }

    internal static void DisableBinding(PetSettings settings)
    {
        DesktopLink.Configure(InstalledPetExePath, DesktopNames, MatchesClient, false);
        SaveBinding(settings, false, settings.TargetExePath);
        using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
        {
            if (key != null) key.DeleteValue(RunValueName, false);
        }
    }

    private static void SaveBinding(PetSettings settings, bool enabled, string target)
    {
        bool previousBinding = settings.LinkWithQoder;
        string previousTarget = settings.TargetExePath;
        settings.LinkWithQoder = enabled;
        settings.TargetExePath = target;
        if (settings.Save()) return;
        settings.LinkWithQoder = previousBinding;
        settings.TargetExePath = previousTarget;
        throw new IOException("暂时无法保存千问大小姐设置，请稍后重试。");
    }

    internal static void EnsureWatcherRunning(PetSettings settings)
    {
        try
        {
            EnableBinding(settings, true, false);
        }
        catch
        {
            try
            {
                string watcher = File.Exists(WatcherExePath) ? WatcherExePath : CurrentExePath();
                StartWatcherProcess(watcher);
            }
            catch { }
        }
    }

    private static void StartWatcherProcess(string watcherExe)
    {
        bool created;
        using (var probe = new Mutex(false, WatcherMutexName, out created))
        {
            if (!created) return;
        }
        Process.Start(new ProcessStartInfo(watcherExe, "--watch")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(watcherExe)
        });
    }

    internal static bool IsPetInstanceRunning()
    {
        bool created;
        using (var probe = new Mutex(false, PetMutexName, out created))
        {
            return !created;
        }
    }

    private static bool LaunchInstalledPet(PetSettings current)
    {
        if (IsPetInstanceRunning()) return true;
        string targetExe = current.TargetExePath;
        if (string.IsNullOrEmpty(targetExe) || !File.Exists(targetExe))
            targetExe = InstalledPetExePath;
        if (string.IsNullOrEmpty(targetExe) || !File.Exists(targetExe))
            return false;
        try
        {
            using (var process = Process.Start(new ProcessStartInfo(targetExe)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = Path.GetDirectoryName(targetExe)
            }))
            {
                if (process == null || (process.HasExited && process.ExitCode != 0)) return false;
                if (Program.Diagnosing) Program.Trace("Watch launched target");
                return true;
            }
        }
        catch (Exception ex)
        {
            if (Program.Diagnosing) Program.Trace("Watch launch error: " + ex);
            return false;
        }
    }

    internal static void WatchLoop()
    {
        bool created;
        using (var wake = new EventWaitHandle(false, EventResetMode.AutoReset, WatcherMutexName + ".Wake"))
        using (var mutex = new Mutex(true, WatcherMutexName, out created))
        {
            if (!created)
            {
                try
                {
                    if (!mutex.WaitOne(0))
                    {
                        wake.Set();
                        return;
                    }
                }
                catch (AbandonedMutexException) { }
            }

            Forms.Application.EnableVisualStyles();
            var retry = new LaunchRetry();
            var clock = Stopwatch.StartNew();
            Action openPet = delegate
            {
                PetSettings current;
                if (PetSettings.TryLoad(out current) && LaunchInstalledPet(current) && HostWindow.IsQoderProcessRunning())
                    retry.RecordAttempt(true, clock.ElapsedMilliseconds);
            };
            var watcherMenu = new Forms.ContextMenuStrip();
            watcherMenu.Items.Add("立即打开千问大小姐", null, delegate { openPet(); });
            watcherMenu.Items.Add("取消绑定 Qoder 启动", null, delegate
            {
                PetSettings current;
                try
                {
                    if (!PetSettings.TryLoad(out current))
                        throw new IOException("暂时无法读取千问大小姐设置，请稍后重试。");
                    DisableBinding(current);
                    Forms.Application.ExitThread();
                }
                catch (IOException error)
                {
                    Forms.MessageBox.Show(error.Message, "千问大小姐");
                }
            });
            watcherMenu.Items.Add(new Forms.ToolStripSeparator());
            watcherMenu.Items.Add("退出守护", null, delegate { Forms.Application.ExitThread(); });

            Icon trayIcon;
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("QwenIdle.png"))
                trayIcon = PetMedia.CreateTrayIcon(stream);

            var watcherTray = new Forms.NotifyIcon
            {
                Text = "千问大小姐 · 守护中（等待 Qoder 启动）",
                Icon = trayIcon,
                ContextMenuStrip = watcherMenu,
                Visible = !IsPetInstanceRunning()
            };
            watcherTray.DoubleClick += delegate { openPet(); };

            var timer = new Forms.Timer { Interval = 250 };
            long nextScan = 0;
            IntPtr lastForeground = IntPtr.Zero;
            Action tickAction = delegate
            {
                long now = clock.ElapsedMilliseconds;
                IntPtr foreground = HostWindow.GetForegroundWindow();
                if (wake.WaitOne(0)) retry.RequestLaunch();
                else if (now < nextScan)
                {
                    // Track fast task switches without reading settings on every timer tick.
                    if (foreground == lastForeground) return;
                    if (IsPetInstanceRunning())
                    {
                        lastForeground = foreground;
                        return;
                    }
                }
                lastForeground = foreground;
                nextScan = now + 2000;
                bool petRunning = IsPetInstanceRunning();
                watcherTray.Visible = !petRunning;
                PetSettings current;
                if (!PetSettings.TryLoad(out current)) return;
                if (!current.LinkWithQoder)
                {
                    Forms.Application.ExitThread();
                    return;
                }
                IntPtr host = HostWindow.IsQoder(foreground) ? foreground : HostWindow.FindQoder();
                if (retry.ShouldAttempt(host, host != IntPtr.Zero && HostWindow.IsHostForeground(host), petRunning, now))
                {
                    bool started = LaunchInstalledPet(current);
                    retry.RecordAttempt(started, clock.ElapsedMilliseconds);
                }
            };

            timer.Tick += delegate { tickAction(); };
            tickAction();
            timer.Start();

            try
            {
                Forms.Application.Run();
            }
            finally
            {
                timer.Stop();
                timer.Dispose();
                watcherTray.Visible = false;
                watcherTray.Dispose();
                watcherMenu.Dispose();
                trayIcon.Dispose();
            }
        }
    }

    internal static int SelfTest()
    {
        if (!AboutWindow.CheckResources()) return 13;
        if (!LaunchRetry.SelfTest()) return 1;
        if (!DesktopLink.SelfTest()) return 14;
        if (!ReleaseCheck.SelfTest()) return 15;

        var q1 = QuotaReader.ParseUsageLogLine("[2026-12-25T10:57:56.408Z] [INFO] [main] [Auth] [AccountUsage] 用量响应摘要 " + "{\"status\":200,\"qoderUsage\":{\"isQuotaExceeded\":false,\"userQuota\":{\"total\":500,\"used\":125,\"remaining\":375}}}");
        if (q1 == null || Math.Abs(q1.RemainingPercent - 75.0) > 0.01 || !q1.Summary.Contains("375 / 500")) return 4;
        if (QuotaReader.ParseUsageLogLine("[INFO] no marker here") != null) return 5;
        if (QuotaReader.ParseUsageSummary("{\"status\":500,\"qoderUsage\":{\"userQuota\":{\"total\":10,\"used\":0,\"remaining\":10}}}", DateTimeOffset.Now) != null) return 5;
        var q3 = QuotaReader.ParseManualInput("75%", DateTimeOffset.Now);
        if (q3 == null || Math.Abs(q3.RemainingPercent - 75.0) > 0.01) return 6;
        const string sampleLogJson = "{\"status\":200,\"displayMode\":\"qoder\",\"hasQoderUsage\":true,\"qoderUsage\":{\"userType\":\"pro\",\"usageType\":\"credits\",\"totalUsagePercentage\":40,\"isQuotaExceeded\":false,\"userQuota\":{\"total\":300,\"used\":120,\"remaining\":180,\"percentage\":40,\"unit\":\"credits\"}}}";
        const string withPack = @"{""qoderUsage"":{""userQuota"":{""total"":2000,""used"":425,""remaining"":1575},""addOnQuota"":{""total"":200,""used"":100,""remaining"":100}}}";
        var dual = QuotaReader.ParseUsageSummary(withPack, DateTimeOffset.Now);
        if (dual == null || !dual.HasAddOn || dual.AddOnPercent != 50 || !dual.AddOnSummary.Contains("100 / 200")
            || Math.Abs(dual.RemainingPercent - 78.75) > .001 || q1.HasAddOn) return 16;
        var exhausted = QuotaReader.ParseUsageSummary(withPack.Replace("\"used\":100,\"remaining\":100", "\"used\":200"), DateTimeOffset.Now);
        if (exhausted == null || !exhausted.HasAddOn || exhausted.AddOnPercent != 0) return 17;
        var invalid = QuotaReader.ParseUsageSummary(withPack.Replace("\"remaining\":100", "\"remaining\":101"), DateTimeOffset.Now);
        if (invalid == null || invalid.HasAddOn || !invalid.Summary.Contains("1575 / 2000")) return 18;
        var inferred = QuotaReader.ParseUsageSummary(sampleLogJson.Replace("\"remaining\":180,", ""), DateTimeOffset.Now);
        if (inferred == null || Math.Abs(inferred.RemainingPercent - 60) > 0.01) return 10;
        foreach (string bad in new[] { "null", "true", "\"bad\"", "-2", "301", "\"NaN\"", "50" })
            if (QuotaReader.ParseUsageSummary(sampleLogJson.Replace("\"remaining\":180", "\"remaining\":" + bad), DateTimeOffset.Now) != null) return 11;
        if (QuotaReader.ParseUsageSummary(sampleLogJson.Replace("\"used\":120,\"remaining\":180,", ""), DateTimeOffset.Now) != null ||
            QuotaReader.ParseVisibleText("第 1 / 10 页", DateTimeOffset.Now) != null) return 12;
        var q4 = QuotaReader.ParseUsageSummary(sampleLogJson, DateTimeOffset.Now);
        if (q4 == null || Math.Abs(q4.RemainingPercent - 60.0) > 0.01 || !q4.Summary.Contains("Credits 剩余 180 / 300") || !q4.Summary.Contains("已用 40%")) return 9;
        string emptyLogJson = "{\"status\":200,\"qoderUsage\":{\"userType\":\"invalid\",\"isQuotaExceeded\":true,\"userQuota\":{\"total\":0,\"used\":0,\"remaining\":0}}}";
        var q5 = QuotaReader.ParseUsageSummary(emptyLogJson, DateTimeOffset.Now);
        if (q5 == null || Math.Abs(q5.RemainingPercent) > 0.01 || !q5.Summary.Contains("0 / 0")) return 9;
        if (QuotaReader.ParseUsageSummary("not json", DateTimeOffset.Now) != null) return 9;
        var q6 = QuotaReader.ParseVisibleText("Credits 剩余 120 / 300", DateTimeOffset.Now);
        if (q6 == null || Math.Abs(q6.RemainingPercent - 40.0) > 0.01) return 9;
        var q7 = QuotaReader.ParseUsageLogLine("[2026-12-25T10:57:56.408Z] [INFO] [main] [Auth] [AccountUsage] 用量响应摘要 " + sampleLogJson);
        if (q7 == null || q7.ReadAt.Year < 2020) return 9;

        var original = new PetSettings
        {
            LinkWithQoder = true,
            TargetExePath = @"C:\Test\千问大小姐.exe",
            LastAddOnPercent = dual.AddOnPercent,
            LastAddOnSummary = dual.AddOnSummary,
            ManualRemainingPercent = 66.5,
            BubblePage = "talk"
        };
        string tempFile = Path.Combine(Path.GetTempPath(), "qoder-selftest-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            PetSettings parsed;
            if (!original.Save(tempFile) || !PetSettings.TryLoad(tempFile, out parsed) ||
                parsed.LastAddOnPercent != dual.AddOnPercent || parsed.LastAddOnSummary != dual.AddOnSummary ||
                !parsed.LinkWithQoder || parsed.TargetExePath != original.TargetExePath ||
                Math.Abs(parsed.ManualRemainingPercent - 66.5) > 0.01 || parsed.BubblePage != "talk") return 7;
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
        return 0;
    }
}

internal static class Program
{
    private static string diagnosticPath;
    internal static bool Diagnosing { get { return diagnosticPath != null; } }
    internal static void Trace(string issue)
    {
        if (diagnosticPath == null) return;
        System.IO.File.AppendAllText(diagnosticPath, DateTime.Now.ToString("HH:mm:ss.fff") + " " + issue + Environment.NewLine);
    }

    private static void LogCliError(string mode, Exception error)
    {
        try
        {
            string logPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "cli-error.tmp.log");
            System.IO.File.WriteAllText(logPath, mode + ": " + error.ToString());
        }
        catch { }
    }

    [STAThread]
    private static void Main(string[] args)
    {
        if (Array.IndexOf(args, "--diagnostic") >= 0)
            diagnosticPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "startup-check.tmp.log");
        if (Array.IndexOf(args, "--quota-test") >= 0)
        {
            var host = HostWindow.FindQoder();
            var cached = QuotaReader.ReadLog();
            Console.WriteLine(cached == null ? "No usage log" : cached.Summary + (cached.HasAddOn ? " | 资源包 " + cached.AddOnSummary : "") + " | at " + cached.ReadAt.ToString("yyyy-MM-dd HH:mm:ss"));
            try
            {
                var result = QuotaReader.ReadWindow(host, IntPtr.Zero);
                Console.WriteLine(result == null ? "No window text" : "Window: " + result.Summary);
            }
            catch (Exception ex) { Console.WriteLine("Window read: " + ex.GetType().Name); }
            return;
        }
        if (Array.IndexOf(args, "--self-test") >= 0)
        {
            Environment.ExitCode = QoderWatcher.SelfTest();
            return;
        }
        if (Array.IndexOf(args, "--watch") >= 0)
        {
            try { QoderWatcher.WatchLoop(); }
            catch (Exception ex) { LogCliError("watch", ex); Environment.ExitCode = 1; }
            return;
        }
        if (Array.IndexOf(args, "--bind") >= 0 || Array.IndexOf(args, "--bind-only") >= 0)
        {
            try
            {
                var cfg = PetSettings.Load();
                cfg.BubblePage = "quota";
                bool startNow = Array.IndexOf(args, "--bind-only") < 0;
                QoderWatcher.EnableBinding(cfg, startNow);
            }
            catch (Exception ex) { LogCliError("bind", ex); Environment.ExitCode = 1; }
            return;
        }
        if (Array.IndexOf(args, "--unbind") >= 0)
        {
            try
            {
                var cfg = PetSettings.Load();
                QoderWatcher.DisableBinding(cfg);
            }
            catch (Exception ex) { LogCliError("unbind", ex); Environment.ExitCode = 1; }
            return;
        }

        bool fromDesktop = args.Length == 2 && args[0] == "--launch-client";
        if (fromDesktop)
        {
            try
            {
                QoderWatcher.OpenClient(args[1]);
                PetSettings cfg;
                if (!PetSettings.TryLoad(out cfg) || !cfg.LinkWithQoder) return;
                if (QoderWatcher.IsPetInstanceRunning())
                {
                    QoderWatcher.EnsureWatcherRunning(cfg);
                    return;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "千问大小姐 · 桌面联动");
                Environment.ExitCode = 1;
                return;
            }
        }

        Trace("Process started");
        if (!Diagnosing && HostWindow.IsLowIntegrityProcess())
        {
            string installed = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "QoderGirlWidget", "千问大小姐.exe");
            MessageBox.Show(
                "当前进程以低权限（Low-IL）运行，Windows 会拦截系统托盘、置顶和跟随 Qoder。\n\n请改用同目录下的「启动千问大小姐.cmd」，或直接运行：\n" + installed,
                "千问大小姐 · 启动提示",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        bool created;
        using (new Mutex(true, @"Local\QoderGirlWindowCompanion", out created))
        {
            if (!created) { Trace("Existing companion instance"); return; }
            try
            {
                var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                application.MainWindow = new PetWindow(Array.IndexOf(args, "--settings") >= 0);
                Trace("View constructed");
                application.Run();
            }
            catch (Exception error)
            {
                Trace(error.ToString());
                MessageBox.Show(error.Message, "千问大小姐启动失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
