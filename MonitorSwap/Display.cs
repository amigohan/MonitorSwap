using System.Runtime.InteropServices;

namespace MonitorSwap;

/// <summary>Windows'un ana ekranını değiştirir.</summary>
static class Display
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
        public int dmFields;
        public int dmPositionX, dmPositionY;
        public int dmDisplayOrientation, dmDisplayFixedOutput;
        public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
        public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2;
        public int dmPanningWidth, dmPanningHeight;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DISPLAY_DEVICE
    {
        public int cb;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
        public int StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevices(string device, int index, ref DISPLAY_DEVICE dd, int flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettings(string device, int mode, ref DEVMODE dm);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsEx(string device, ref DEVMODE dm, IntPtr hwnd, int flags, IntPtr param);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsEx(string device, IntPtr dm, IntPtr hwnd, int flags, IntPtr param);

    const int ENUM_CURRENT_SETTINGS = -1;
    const int DISPLAY_DEVICE_ATTACHED_TO_DESKTOP = 0x1, DISPLAY_DEVICE_PRIMARY_DEVICE = 0x4;
    const int DM_POSITION = 0x20;
    const int CDS_UPDATEREGISTRY = 0x1, CDS_SET_PRIMARY = 0x10, CDS_NORESET = 0x10000000;

    static List<(string Name, bool Primary)> Attached()
    {
        var list = new List<(string, bool)>();
        var dd = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
        for (int i = 0; EnumDisplayDevices(null, i, ref dd, 0); i++)
        {
            if ((dd.StateFlags & DISPLAY_DEVICE_ATTACHED_TO_DESKTOP) != 0)
                list.Add((dd.DeviceName, (dd.StateFlags & DISPLAY_DEVICE_PRIMARY_DEVICE) != 0));
            dd.cb = Marshal.SizeOf<DISPLAY_DEVICE>();
        }
        return list;
    }

    public static string PrimaryDevice() => Attached().FirstOrDefault(d => d.Primary).Name;

    /// <summary>
    /// Verilen ekranı ana ekran yapar. Ana ekran her zaman (0,0)'da olmak zorunda olduğu için
    /// tüm ekranlar aynı miktarda kaydırılır; birbirlerine göre yerleşimleri değişmez.
    /// </summary>
    public static bool SetPrimary(string device)
    {
        if (string.IsNullOrEmpty(device)) return false;
        var all = Attached();
        if (!all.Any(d => d.Name == device)) return false;
        if (all.Any(d => d.Name == device && d.Primary)) return true;

        var modes = new Dictionary<string, DEVMODE>();
        foreach (var (name, _) in all)
        {
            var dm = new DEVMODE { dmSize = (short)Marshal.SizeOf<DEVMODE>() };
            if (!EnumDisplaySettings(name, ENUM_CURRENT_SETTINGS, ref dm)) return false;
            modes[name] = dm;
        }

        int ox = modes[device].dmPositionX, oy = modes[device].dmPositionY;
        foreach (var (name, _) in all)
        {
            var dm = modes[name];
            dm.dmFields = DM_POSITION;
            dm.dmPositionX -= ox;
            dm.dmPositionY -= oy;
            int flags = CDS_UPDATEREGISTRY | CDS_NORESET | (name == device ? CDS_SET_PRIMARY : 0);
            int r = ChangeDisplaySettingsEx(name, ref dm, IntPtr.Zero, flags, IntPtr.Zero);
            if (r != 0) { Log.Write($"  ana ekran: {name} ayarlanamadı ({r})"); return false; }
        }
        return ChangeDisplaySettingsEx(null, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero) == 0;
    }
}
