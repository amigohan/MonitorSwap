using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace MonitorSwap;

/// <summary>
/// Monitör girişi değişince Windows monitörü bir anlığına "çıkarılmış" sayabiliyor. Görev çubuğu
/// laptop ekranına geçince aynı kenarda iki otomatik gizlenen çubuk oluyor; Windows bir uyarı
/// gösterip otomatik gizlemeyi kapatıyor. Bu sınıf o uyarıyı kapatır ve ayarı geri açar.
/// </summary>
static class Taskbar
{
    [StructLayout(LayoutKind.Sequential)]
    struct APPBARDATA
    {
        public int cbSize;
        public IntPtr hWnd;
        public uint uCallbackMessage;
        public uint uEdge;
        public Native.RECT rc;
        public IntPtr lParam;
    }

    [DllImport("shell32.dll")] static extern UIntPtr SHAppBarMessage(uint msg, ref APPBARDATA data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string title);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent, Native.EnumWindowsProc cb, IntPtr data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, StringBuilder l);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

    const uint ABM_GETSTATE = 4, ABM_SETSTATE = 10, ABS_AUTOHIDE = 1;
    const int WM_GETTEXT = 0x000D, WM_COMMAND = 0x0111, IDOK = 1;

    static APPBARDATA Data() => new()
    {
        cbSize = Marshal.SizeOf<APPBARDATA>(),
        hWnd = FindWindow("Shell_TrayWnd", null),
    };

    public static bool IsAutoHide()
    {
        var d = Data();
        return ((uint)SHAppBarMessage(ABM_GETSTATE, ref d) & ABS_AUTOHIDE) != 0;
    }

    public static void SetAutoHide(bool on)
    {
        var d = Data();
        d.lParam = (IntPtr)(on ? ABS_AUTOHIDE : 0);
        SHAppBarMessage(ABM_SETSTATE, ref d);
    }

    /// <summary>
    /// Geçişten sonra birkaç saniye bekler: Windows'un "otomatik gizlenen araç çubuğu" uyarısını kapatır,
    /// <paramref name="restore"/> ise sonunda otomatik gizlemeyi geri açar.
    /// </summary>
    public static void Guard(bool restore, int ms = 6000)
    {
        var sw = Stopwatch.StartNew();
        int closed = 0;
        while (sw.ElapsedMilliseconds < ms)
        {
            closed += CloseWarnings();
            Thread.Sleep(250);
        }
        if (closed > 0) Log.Write($"  görev çubuğu uyarısı kapatıldı ({closed})");

        if (restore && !IsAutoHide())
        {
            SetAutoHide(true);
            Thread.Sleep(1000);
            CloseWarnings();
            Log.Write($"  görev çubuğu otomatik gizleme geri açıldı: {IsAutoHide()}");
        }
    }

    static int CloseWarnings()
    {
        int n = 0;
        var cls = new StringBuilder(64);
        Native.EnumWindows((h, _) =>
        {
            if (!Native.IsWindowVisible(h)) return true;
            cls.Clear();
            Native.GetClassName(h, cls, cls.Capacity);
            if (cls.ToString() != "#32770") return true;
            if (!IsExplorer(h) || !MentionsAutoHide(h)) return true;
            PostMessage(h, WM_COMMAND, (IntPtr)IDOK, IntPtr.Zero);
            n++;
            return true;
        }, IntPtr.Zero);
        return n;
    }

    static bool IsExplorer(IntPtr h)
    {
        Native.GetWindowThreadProcessId(h, out uint pid);
        try { using var p = Process.GetProcessById((int)pid); return p.ProcessName.Equals("explorer", StringComparison.OrdinalIgnoreCase); }
        catch { return false; }
    }

    static bool MentionsAutoHide(IntPtr dialog)
    {
        bool found = false;
        var sb = new StringBuilder(512);
        EnumChildWindows(dialog, (c, _) =>
        {
            sb.Clear();
            SendMessage(c, WM_GETTEXT, (IntPtr)sb.Capacity, sb);
            var t = sb.ToString().ToLowerInvariant();
            if (t.Contains("auto-hide") || t.Contains("otomatik gizle")) { found = true; return false; }
            return true;
        }, IntPtr.Zero);
        return found;
    }
}
