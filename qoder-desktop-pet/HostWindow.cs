using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

internal static class HostWindow
{
    internal const int LogicalWindowWidth = 360;
    internal const int LogicalWindowHeight = 480;

    internal static int WindowHeightFor(int characterSize)
    {
        double characterHeight = Math.Round(characterSize * 929.0 / 886.0);
        return Math.Max(LogicalWindowHeight, (int)Math.Ceiling(characterHeight) + 352);
    }
    private const int MinHostWidth = 340;
    private const int MinHostHeight = 260;

    private const uint NoActivate = 0x0010;
    private const uint NoOwnerZOrder = 0x0200;
    private const uint NoMove = 0x0002;
    private const uint NoSize = 0x0001;
    private const uint NoZOrder = 0x0004;
    private const uint PreviousWindow = 3;
    private const long Topmost = 0x0008;
    private const long TransparentStyle = 0x00000020;
    private const long NoActivateStyle = 0x08000000;
    private const long ToolWindowStyle = 0x00000080;

    private static readonly IntPtr HwndTopmost = new IntPtr(-1);
    private static readonly IntPtr HwndNotTopmost = new IntPtr(-2);

    internal static readonly string UsagePage = "https://www.qoder.cn";

    private static readonly string[] QoderProcessNames = { "Qoder CN", "Qoder", "Qoder IDE", "QoderWork" };

    internal static bool MatchesQoderExecutable(string executable)
    {
        if (string.IsNullOrEmpty(executable)) return false;
        string fileName = Path.GetFileNameWithoutExtension(executable);
        for (int i = 0; i < QoderProcessNames.Length; i++)
        {
            if (string.Equals(QoderProcessNames[i], fileName, StringComparison.OrdinalIgnoreCase)) return true;
        }
        string programs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs") + "\\";
        return executable.StartsWith(programs + "Qoder", StringComparison.OrdinalIgnoreCase) &&
            fileName.StartsWith("Qoder", StringComparison.OrdinalIgnoreCase);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X, Y; }
    private delegate bool EnumWindow(IntPtr window, IntPtr parameter);

    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindow callback, IntPtr parameter);
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr window, StringBuilder text, int count);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr window, out Rect bounds);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out Rect bounds);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr window, ref Point point);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr window, uint command);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowStyle(IntPtr window, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetWindowStyle(IntPtr window, int index, IntPtr value);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr window);
    [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);
    [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, uint processId);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder path, ref int count);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
    [DllImport("advapi32.dll", SetLastError = true)] private static extern bool OpenProcessToken(IntPtr processHandle, uint desiredAccess, out IntPtr tokenHandle);
    [DllImport("advapi32.dll", SetLastError = true)] private static extern bool GetTokenInformation(IntPtr tokenHandle, int tokenInformationClass, IntPtr tokenInformation, int tokenInformationLength, out int returnLength);
    [DllImport("advapi32.dll", SetLastError = true)] private static extern IntPtr GetSidSubAuthority(IntPtr pSid, int nSubAuthority);
    [DllImport("advapi32.dll", SetLastError = true)] private static extern IntPtr GetSidSubAuthorityCount(IntPtr pSid);

    internal struct PlacementResult
    {
        public Rectangle WindowBounds;
        public double ArtShiftDip;
        public bool FacingLeft;
        public bool HostTooSmall;
    }

    internal static bool IsQoder(IntPtr window)
    {
        if (window == IntPtr.Zero || !IsWindow(window) || !IsWindowVisible(window) || IsIconic(window)) return false;
        if (GetWindow(window, 4 /* GW_OWNER */) != IntPtr.Zero) return false;
        int cloaked;
        if (DwmGetWindowAttribute(window, 14, out cloaked, 4) == 0 && cloaked != 0) return false;

        var title = new StringBuilder(160);
        GetWindowText(window, title, title.Capacity);
        string text = title.ToString().Trim();
        if (text.Length == 0 || text.IndexOf("Qoder", StringComparison.OrdinalIgnoreCase) < 0)
            return false;

        Rect client;
        if (!GetClientRect(window, out client) || (client.Right - client.Left) < 300 || (client.Bottom - client.Top) < 200)
            return false;

        uint processId;
        GetWindowThreadProcessId(window, out processId);
        if (processId == 0) return false;
        var process = OpenProcess(0x1000, false, processId);
        if (process == IntPtr.Zero) return false;
        try
        {
            var path = new StringBuilder(1024);
            int count = path.Capacity;
            if (!QueryFullProcessImageName(process, 0, path, ref count)) return false;
            return MatchesQoderExecutable(path.ToString());
        }
        finally { CloseHandle(process); }
    }

    internal static System.Collections.Generic.List<IntPtr> Panels(IntPtr host)
    {
        var result = new System.Collections.Generic.List<IntPtr>();
        if (!IsQoder(host)) return result;
        uint pid;
        GetWindowThreadProcessId(host, out pid);
        EnumWindows(delegate(IntPtr w, IntPtr unused) {
            uint other;
            GetWindowThreadProcessId(w, out other);
            Rect r;
            if (w != host && pid == other && IsWindowVisible(w) && !IsIconic(w) &&
                GetClientRect(w, out r) && r.Right > 350 && r.Bottom > 250) result.Add(w);
            return true;
        }, IntPtr.Zero);
        return result;
    }

    internal static IntPtr FindQoder()
    {
        IntPtr match = IntPtr.Zero;
        long largestArea = 0;
        EnumWindows(delegate(IntPtr candidate, IntPtr unused)
        {
            if (!IsQoder(candidate)) return true;
            Rect rect;
            if (GetClientRect(candidate, out rect))
            {
                long area = (long)(rect.Right - rect.Left) * (rect.Bottom - rect.Top);
                if (area > largestArea)
                {
                    largestArea = area;
                    match = candidate;
                }
            }
            return true;
        }, IntPtr.Zero);
        return match;
    }

    internal static Rectangle ClientBounds(IntPtr window)
    {
        Rect area;
        Point origin = new Point();
        if (!GetClientRect(window, out area) || !ClientToScreen(window, ref origin)) return Rectangle.Empty;
        return new Rectangle(origin.X, origin.Y, area.Right - area.Left, area.Bottom - area.Top);
    }

    internal static double Scale(IntPtr window)
    {
        if (window == IntPtr.Zero) return 1;
        uint dpi = GetDpiForWindow(window);
        return dpi == 0 ? 1 : dpi / 96.0;
    }

    internal static void ConfigurePetStyles(IntPtr window, bool clickThrough, bool allowFocus = false)
    {
        if (window == IntPtr.Zero) return;
        long style = GetWindowStyle(window, -20).ToInt64();
        style |= ToolWindowStyle;
        if (allowFocus) style &= ~NoActivateStyle;
        else style |= NoActivateStyle;
        if (clickThrough) style |= TransparentStyle;
        else style &= ~TransparentStyle;
        SetWindowStyle(window, -20, new IntPtr(style));
    }

    internal static Rectangle GetWindowRectPx(IntPtr window)
    {
        Rect rect;
        if (window == IntPtr.Zero || !GetWindowRect(window, out rect)) return Rectangle.Empty;
        return new Rectangle(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top);
    }

    internal static PlacementResult ComputeHostPlacement(
        Rectangle host, Rectangle screen, double scale, PetSettings settings)
    {
        int winWidth = (int)Math.Round(LogicalWindowWidth * scale);
        int winHeight = (int)Math.Round(WindowHeightFor(settings.CharacterSize) * scale);
        int charWidth = (int)Math.Round(settings.CharacterSize * scale);

        if (host.Width < (int)Math.Round(MinHostWidth * scale) ||
            host.Height < (int)Math.Round(MinHostHeight * scale))
        {
            return new PlacementResult { HostTooSmall = true };
        }

        double visualLeft;
        double top;
        if (settings.DockSide == "left")
        {
            visualLeft = host.Left;
            top = Math.Min(host.Bottom, screen.Bottom) - winHeight;
        }
        else if (settings.DockSide == "right")
        {
            visualLeft = Math.Min(host.Right, screen.Right) - charWidth;
            top = Math.Min(host.Bottom, screen.Bottom) - winHeight;
        }
        else if (settings.DockSide == "custom")
        {
            visualLeft = host.Right - charWidth - settings.HostOffsetX * scale;
            top = host.Bottom - winHeight - settings.HostOffsetY * scale;
        }
        else // "auto": flush to the bottom-right corner inside Qoder
        {
            visualLeft = Math.Min(host.Right, screen.Right) - charWidth;
            top = Math.Min(host.Bottom, screen.Bottom) - winHeight;
        }

        return ClampCharacterIntoArea(host, screen, scale, winWidth, winHeight, charWidth, visualLeft, top);
    }

    internal static PlacementResult ClampCharacterIntoArea(
        Rectangle area, Rectangle screenClamp, double scale,
        int winWidth, int winHeight, int charWidth,
        double desiredVisualLeft, double desiredTop)
    {
        int minVisualLeft = Math.Max(area.Left, screenClamp.Left);
        int maxVisualLeft = Math.Min(area.Right, screenClamp.Right) - charWidth;
        if (maxVisualLeft < minVisualLeft) maxVisualLeft = minVisualLeft;

        int visualX = (int)Math.Round(Math.Max(minVisualLeft, Math.Min(maxVisualLeft, desiredVisualLeft)));

        double centerGap = (winWidth - charWidth) / 2.0;
        int minWinX = Math.Max(area.Left, screenClamp.Left);
        int maxWinX = Math.Min(area.Right, screenClamp.Right) - winWidth;
        if (maxWinX < minWinX)
        {
            minWinX = screenClamp.Left;
            maxWinX = screenClamp.Right - winWidth;
        }
        int winX = (int)Math.Round(Math.Max(minWinX, Math.Min(maxWinX, visualX - centerGap)));

        int minWinY = screenClamp.Top;
        int maxWinY = Math.Min(area.Bottom, screenClamp.Bottom) - winHeight;
        if (maxWinY < minWinY) maxWinY = screenClamp.Top;
        int winY = (int)Math.Round(Math.Max(minWinY, Math.Min(maxWinY, desiredTop)));

        double artShiftPx = visualX - winX - centerGap;
        double maxShiftPx = centerGap;
        if (artShiftPx > maxShiftPx) artShiftPx = maxShiftPx;
        if (artShiftPx < -maxShiftPx) artShiftPx = -maxShiftPx;

        bool facingLeft = (visualX + charWidth / 2.0) < (area.Left + area.Width / 2.0);
        return new PlacementResult
        {
            WindowBounds = new Rectangle(winX, winY, winWidth, winHeight),
            ArtShiftDip = artShiftPx / scale,
            FacingLeft = facingLeft,
            HostTooSmall = false
        };
    }

    internal static PlacementResult ComputeDesktopPlacement(IntPtr pet, double scale, PetSettings settings)
    {
        int winWidth = (int)Math.Round(LogicalWindowWidth * scale);
        int winHeight = (int)Math.Round(WindowHeightFor(settings.CharacterSize) * scale);
        int charWidth = (int)Math.Round(settings.CharacterSize * scale);

        Screen targetScreen = pet != IntPtr.Zero ? Screen.FromHandle(pet) : Screen.PrimaryScreen;
        Rectangle workArea = targetScreen.WorkingArea;
        if (!double.IsNaN(settings.DesktopX) && !double.IsNaN(settings.DesktopY))
        {
            targetScreen = Screen.FromPoint(new System.Drawing.Point(
                (int)Math.Round(settings.DesktopX + winWidth / 2.0),
                (int)Math.Round(settings.DesktopY + winHeight / 2.0)));
            workArea = targetScreen.WorkingArea;
        }

        double desiredVisualLeft;
        double desiredTop;
        if (settings.DockSide == "left")
        {
            desiredVisualLeft = workArea.Left;
            desiredTop = workArea.Bottom - winHeight;
        }
        else if (settings.DockSide == "right" || double.IsNaN(settings.DesktopX) || double.IsNaN(settings.DesktopY))
        {
            desiredVisualLeft = workArea.Right - charWidth;
            desiredTop = workArea.Bottom - winHeight;
        }
        else
        {
            desiredVisualLeft = settings.DesktopX + (winWidth - charWidth) / 2.0;
            desiredTop = settings.DesktopY;
        }

        return ClampCharacterIntoArea(workArea, workArea, scale, winWidth, winHeight, charWidth, desiredVisualLeft, desiredTop);
    }

    internal static void ApplyWindowBounds(IntPtr pet, Rectangle area)
    {
        if (pet == IntPtr.Zero || area.IsEmpty) return;
        Rect actual;
        if (!GetWindowRect(pet, out actual) || actual.Left != area.Left || actual.Top != area.Top ||
            actual.Right - actual.Left != area.Width || actual.Bottom - actual.Top != area.Height)
        {
            SetWindowPos(pet, IntPtr.Zero, area.Left, area.Top, area.Width, area.Height, NoActivate | NoZOrder | NoOwnerZOrder);
        }
    }

    internal static void SyncZOrderWithHost(IntPtr pet, IntPtr host)
    {
        if (pet == IntPtr.Zero || host == IntPtr.Zero) return;
        if ((GetWindowStyle(pet, -20).ToInt64() & Topmost) != 0)
            SetWindowPos(pet, HwndNotTopmost, 0, 0, 0, 0, NoActivate | NoOwnerZOrder | NoMove | NoSize);

        var above = GetWindow(host, PreviousWindow);
        if (above == pet) return;
        if (GetForegroundWindow() == host) above = IntPtr.Zero;
        if (above != IntPtr.Zero && (GetWindowStyle(above, -20).ToInt64() & Topmost) != 0)
            above = IntPtr.Zero;
        SetWindowPos(pet, above, 0, 0, 0, 0, NoActivate | NoOwnerZOrder | NoMove | NoSize);
    }

    internal static void SyncDesktopZOrder(IntPtr pet, bool alwaysOnTop)
    {
        if (pet == IntPtr.Zero) return;
        bool isTopmost = (GetWindowStyle(pet, -20).ToInt64() & Topmost) != 0;
        if (alwaysOnTop && !isTopmost)
            SetWindowPos(pet, HwndTopmost, 0, 0, 0, 0, NoActivate | NoOwnerZOrder | NoMove | NoSize);
        else if (!alwaysOnTop && isTopmost)
            SetWindowPos(pet, HwndNotTopmost, 0, 0, 0, 0, NoActivate | NoOwnerZOrder | NoMove | NoSize);
    }

    internal static bool IsQoderProcessRunning()
    {
        return FindQoder() != IntPtr.Zero;
    }

    internal static bool IsHostForeground(IntPtr host)
    {
        IntPtr foreground = GetForegroundWindow();
        if (foreground == IntPtr.Zero) return false;
        if (foreground == host) return true;
        uint hostProcess, foregroundProcess;
        GetWindowThreadProcessId(host, out hostProcess);
        GetWindowThreadProcessId(foreground, out foregroundProcess);
        if (foregroundProcess == hostProcess) return true;
        return foregroundProcess == (uint)Process.GetCurrentProcess().Id;
    }

    internal static bool IsLowIntegrityProcess()
    {
        IntPtr token = IntPtr.Zero;
        if (!OpenProcessToken(Process.GetCurrentProcess().Handle, 0x0008, out token)) return false;
        try
        {
            int length = 0;
            GetTokenInformation(token, 25, IntPtr.Zero, 0, out length);
            if (length <= 0) return false;
            IntPtr buffer = Marshal.AllocHGlobal(length);
            try
            {
                if (!GetTokenInformation(token, 25, buffer, length, out length)) return false;
                IntPtr sid = Marshal.ReadIntPtr(buffer);
                if (sid == IntPtr.Zero) return false;
                int count = Marshal.ReadByte(GetSidSubAuthorityCount(sid));
                if (count <= 0) return false;
                uint rid = (uint)Marshal.ReadInt32(GetSidSubAuthority(sid, count - 1));
                return rid < 0x2000;
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }
        finally { CloseHandle(token); }
    }

    internal static bool FocusQoder(IntPtr host, IntPtr companion)
    {
        return GetForegroundWindow() == companion && IsQoder(host) && SetForegroundWindow(host);
    }
}
