using System.Runtime.InteropServices;
using System.Text;
using static MonitorSwap.Native;

namespace MonitorSwap;

/// <summary>
/// Switch moduna geçerken ana monitördeki pencereleri laptop ekranına taşır,
/// bilgisayara dönünce eski yerlerine koyar.
/// </summary>
static class WindowMover
{
    /// <summary>Taşınan pencere. Konumlar monitörün sol üst köşesine göredir (ana ekran değişince koordinatlar kayar).</summary>
    sealed class Item
    {
        public IntPtr Hwnd;
        public RECT Normal;      // simge/tam ekran durumundan çıkınca alacağı konum
        public RECT Frame;       // normal durumdaki gerçek konumu (yana yaslanmış pencerede Normal'den farklıdır)
        public bool Maximized;
        public RECT Placed;      // laptop ekranında bırakıldığı yer
        public bool Skip;
    }

    static readonly List<Item> Saved = new();

    static readonly HashSet<string> SkipClasses = new()
    {
        "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd",
        "Windows.UI.Core.CoreWindow", "XamlExplorerHostIslandWindow",
        "TopLevelWindowForOverflowXamlIsland", "NotifyIconOverflowWindow",
    };

    /// <summary>Taşınabilir üst düzey pencereler; en alttakinden en üsttekine doğru (z-sırası korunsun diye).</summary>
    static List<IntPtr> Candidates()
    {
        uint myPid = (uint)Environment.ProcessId;
        var list = new List<IntPtr>();
        var cls = new StringBuilder(256);
        EnumWindows((h, _) =>
        {
            if (!IsWindowVisible(h)) return true;
            GetWindowThreadProcessId(h, out uint pid);
            if (pid == myPid) return true;
            long ex = GetWindowLongPtr(h, GWL_EXSTYLE).ToInt64();
            if ((ex & WS_EX_TOOLWINDOW) != 0 && (ex & WS_EX_APPWINDOW) == 0) return true;
            if ((ex & WS_EX_NOACTIVATE) != 0 && (ex & WS_EX_APPWINDOW) == 0) return true;
            if (DwmGetWindowAttribute(h, DWMWA_CLOAKED, out int cloaked, 4) == 0 && cloaked != 0) return true;
            if (GetWindowTextLength(h) == 0) return true;
            cls.Clear();
            GetClassName(h, cls, cls.Capacity);
            if (SkipClasses.Contains(cls.ToString())) return true;
            list.Add(h);
            return true;
        }, IntPtr.Zero);
        list.Reverse();
        return list;
    }

    /// <summary>GetWindowPlacement "çalışma alanı" koordinatı kullanır; ekran koordinatına çevirme farkı.</summary>
    static (int X, int Y) WorkspaceOffset()
    {
        var mi = MonitorInfo(MonitorFromPoint(new POINT(), MONITOR_DEFAULTTOPRIMARY));
        return (mi.rcWork.Left - mi.rcMonitor.Left, mi.rcWork.Top - mi.rcMonitor.Top);
    }

    static IntPtr MonitorOf(IntPtr h, RECT normalScreen)
        => IsIconic(h) ? MonitorFromRect(ref normalScreen, MONITOR_DEFAULTTONEAREST)
                       : MonitorFromWindow(h, MONITOR_DEFAULTTONEAREST);

    /// <summary>Kaynak çalışma alanındaki konumu oransal olarak hedefe taşır, sığmazsa küçültür.</summary>
    static RECT Fit(RECT r, RECT src, RECT dst)
    {
        int w = Math.Min(r.Width, dst.Width), h = Math.Min(r.Height, dst.Height);
        double fx = src.Width > r.Width ? (double)(r.Left - src.Left) / (src.Width - r.Width) : 0;
        double fy = src.Height > r.Height ? (double)(r.Top - src.Top) / (src.Height - r.Height) : 0;
        fx = Math.Clamp(fx, 0, 1);
        fy = Math.Clamp(fy, 0, 1);
        int x = dst.Left + (int)Math.Round(fx * (dst.Width - w));
        int y = dst.Top + (int)Math.Round(fy * (dst.Height - h));
        return new RECT(x, y, x + w, y + h);
    }

    static RECT Relative(RECT r, RECT mon) => r.Offset(-mon.Left, -mon.Top);

    static bool Near(RECT a, RECT b) =>
        Math.Abs(a.Left - b.Left) <= 8 && Math.Abs(a.Top - b.Top) <= 8 &&
        Math.Abs(a.Width - b.Width) <= 8 && Math.Abs(a.Height - b.Height) <= 8;

    static bool Covers(RECT r, RECT mon) =>
        r.Left <= mon.Left && r.Top <= mon.Top && r.Right >= mon.Right && r.Bottom >= mon.Bottom;

    /// <summary>Pencere ekranın yüzde kaçını kaplıyorsa hedefte de o kadarını kaplayacak konum.</summary>
    static RECT Scale(RECT r, MONITORINFOEX from, MONITORINFOEX to)
    {
        if (Covers(r, from.rcMonitor)) return to.rcMonitor; // kenarlıksız tam ekran
        RECT a = from.rcWork, b = to.rcWork;
        int X(int v) => b.Left + (int)Math.Round((double)(v - a.Left) * b.Width / a.Width);
        int Y(int v) => b.Top + (int)Math.Round((double)(v - a.Top) * b.Height / a.Height);
        return new RECT(X(r.Left), Y(r.Top), X(r.Right), Y(r.Bottom));
    }

    /// <summary>Pencereyi verilen ekran konumuna koyar; simge durumundaysa öyle kalır.</summary>
    static bool Place(IntPtr h, RECT normal, RECT frame, bool maximized)
    {
        var (ox, oy) = WorkspaceOffset();
        var wp = new WINDOWPLACEMENT { length = Marshal.SizeOf<WINDOWPLACEMENT>() };
        if (!GetWindowPlacement(h, ref wp)) return false;
        wp.rcNormalPosition = normal.Offset(-ox, -oy);
        wp.flags &= WPF_RESTORETOMAXIMIZED;

        if (IsIconic(h))
        {
            wp.showCmd = SW_SHOWMINNOACTIVE;
            return SetWindowPlacement(h, ref wp);
        }
        wp.showCmd = SW_SHOWNOACTIVATE;
        if (!SetWindowPlacement(h, ref wp)) return false;
        // Ölçeği (DPI) farklı ekrana geçen pencereyi Windows yeniden boyutlandırır; artık hedef ekranda
        // olduğu için ikinci kez verilen boyut aynen kalır.
        SetFrame(h, maximized ? normal : frame);
        if (maximized) ShowWindow(h, SW_MAXIMIZE); // önce yeni yere "normal" alındı, sonra büyütüldü
        return true;
    }

    static void SetFrame(IntPtr h, RECT r) =>
        SetWindowPos(h, IntPtr.Zero, r.Left, r.Top, r.Width, r.Height, SWP_NOZORDER | SWP_NOACTIVATE);

    /// <summary>Bazı uygulamalar ölçek değişimine gecikmeli tepki verip boyutunu bozar; bir kez daha düzelt.</summary>
    static void Settle(List<(IntPtr Hwnd, RECT Frame)> normals)
    {
        Thread.Sleep(300);
        foreach (var (h, frame) in normals)
        {
            if (!IsWindow(h) || IsHungAppWindow(h) || IsIconic(h) || IsZoomed(h)) continue;
            if (GetWindowRect(h, out var r) && !Near(r, frame)) SetFrame(h, frame);
        }
    }

    /// <summary>windows: yalnızca bu pencereleri taşı (test için); boşsa tüm uygun pencereler.</summary>
    public static int MoveAll(IntPtr fromMon, IntPtr toMon, List<IntPtr> windows = null)
    {
        Saved.Clear();
        if (fromMon == IntPtr.Zero || toMon == IntPtr.Zero || fromMon == toMon) return 0;
        var src = MonitorInfo(fromMon);
        var dst = MonitorInfo(toMon);
        var (ox, oy) = WorkspaceOffset();
        var normals = new List<(IntPtr, RECT)>();

        foreach (var h in windows ?? Candidates())
        {
            try
            {
                if (IsHungAppWindow(h)) continue;
                var wp = new WINDOWPLACEMENT { length = Marshal.SizeOf<WINDOWPLACEMENT>() };
                if (!GetWindowPlacement(h, ref wp)) continue;
                var normal = wp.rcNormalPosition.Offset(ox, oy);
                if (MonitorOf(h, normal) != fromMon) continue;

                bool maximized = IsZoomed(h), isNormal = !maximized && !IsIconic(h);
                var frame = normal;
                if (isNormal && GetWindowRect(h, out var r)) frame = r;

                var target = Covers(frame, src.rcMonitor) ? dst.rcMonitor : Fit(frame, src.rcWork, dst.rcWork);
                if (!Place(h, target, target, maximized)) continue;
                Saved.Add(new Item
                {
                    Hwnd = h, Maximized = maximized, Placed = Relative(target, dst.rcMonitor),
                    Normal = Relative(normal, src.rcMonitor), Frame = Relative(frame, src.rcMonitor),
                });
                if (isNormal) normals.Add((h, target));
            }
            catch { /* yönetici olarak çalışan pencereler vb. taşınamayabilir */ }
        }

        Settle(normals);
        // Uygulama istenen boyutu kabul etmemiş olabilir (en küçük boyut vb.); gerçekte durduğu yeri kaydet.
        foreach (var it in Saved)
            if (!IsIconic(it.Hwnd) && !IsZoomed(it.Hwnd) && GetWindowRect(it.Hwnd, out var r))
                it.Placed = Relative(r, dst.rcMonitor);
        return Saved.Count;
    }

    /// <summary>
    /// Dönüşten hemen önce: kullanıcı laptop ekranındayken pencereyi büyüttüyse ya da boyutunu değiştirdiyse
    /// ana ekrana o haliyle (oransal) dönsün. Ana ekran değiştirilmeden önce çağrılmalı.
    /// </summary>
    public static void Snapshot(IntPtr laptopMon, IntPtr mainMon)
    {
        if (laptopMon == IntPtr.Zero || mainMon == IntPtr.Zero) return;
        var lap = MonitorInfo(laptopMon);
        var main = MonitorInfo(mainMon);
        foreach (var it in Saved)
        {
            if (!IsWindow(it.Hwnd) || IsIconic(it.Hwnd)) continue;
            var mon = MonitorFromWindow(it.Hwnd, MONITOR_DEFAULTTONEAREST);
            if (mon != laptopMon)
            {
                it.Skip = mon != mainMon; // üçüncü ekrana taşınmışsa dokunma
                continue;
            }
            it.Maximized = IsZoomed(it.Hwnd);
            if (it.Maximized || !GetWindowRect(it.Hwnd, out var r) || Near(Relative(r, lap.rcMonitor), it.Placed)) continue;
            it.Normal = it.Frame = Relative(Scale(r, lap, main), main.rcMonitor);
        }
    }

    /// <summary>Taşınan pencereleri ana monitöre geri koyar.</summary>
    public static int RestoreAll(IntPtr mainMon)
    {
        int n = 0;
        if (mainMon == IntPtr.Zero) mainMon = MonitorFromPoint(new POINT(), MONITOR_DEFAULTTOPRIMARY);
        var mon = MonitorInfo(mainMon).rcMonitor;
        var normals = new List<(IntPtr, RECT)>();
        foreach (var it in Saved)
        {
            try
            {
                if (it.Skip || !IsWindow(it.Hwnd) || IsHungAppWindow(it.Hwnd)) continue;
                var frame = it.Frame.Offset(mon.Left, mon.Top);
                if (!Place(it.Hwnd, it.Normal.Offset(mon.Left, mon.Top), frame, it.Maximized)) continue;
                n++;
                if (!it.Maximized) normals.Add((it.Hwnd, frame));
            }
            catch { }
        }
        Settle(normals);
        Saved.Clear();
        return n;
    }
}
