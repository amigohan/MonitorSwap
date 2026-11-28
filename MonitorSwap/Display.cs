using System.Runtime.InteropServices;

namespace MonitorSwap;

/// <summary>Windows'un ana ekranını değiştirir.</summary>
static class Display
{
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

    const int DISPLAY_DEVICE_ATTACHED_TO_DESKTOP = 0x1, DISPLAY_DEVICE_PRIMARY_DEVICE = 0x4;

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

    // ---- Yeni ekran yapılandırma API'si (QueryDisplayConfig / SetDisplayConfig) ----

    [StructLayout(LayoutKind.Sequential)]
    struct PATH_INFO
    {
        public uint srcAdapterLow; public int srcAdapterHigh; public uint srcId, srcModeIdx, srcFlags;
        public uint tgtAdapterLow; public int tgtAdapterHigh; public uint tgtId, tgtModeIdx, outputTech, rotation, scaling;
        public uint refreshNum, refreshDen, scanLine; public int targetAvailable; public uint tgtFlags;
        public uint flags;
    }

    [StructLayout(LayoutKind.Explicit, Size = 64)]
    struct MODE_INFO
    {
        [FieldOffset(0)] public uint infoType;
        [FieldOffset(4)] public uint id;
        [FieldOffset(8)] public uint adapterLow;
        [FieldOffset(12)] public int adapterHigh;
        [FieldOffset(28)] public int posX;   // kaynak modu: width@16, height@20, format@24, position@28
        [FieldOffset(32)] public int posY;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct SOURCE_NAME
    {
        public uint type, size, adapterLow; public int adapterHigh; public uint id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string gdiName;
    }

    [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
    [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint flags, ref uint numPaths, [Out] PATH_INFO[] paths, ref uint numModes, [Out] MODE_INFO[] modes, IntPtr topology);
    [DllImport("user32.dll")] static extern int SetDisplayConfig(uint numPaths, PATH_INFO[] paths, uint numModes, MODE_INFO[] modes, uint flags);
    [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref SOURCE_NAME info);

    const uint QDC_ONLY_ACTIVE_PATHS = 2, MODE_SOURCE = 1, GET_SOURCE_NAME = 1;
    const uint SDC_USE_SUPPLIED = 0x20, SDC_APPLY = 0x80, SDC_SAVE = 0x200, SDC_ALLOW_CHANGES = 0x400;

    /// <summary>
    /// Verilen ekranı ana ekran yapar. Ana ekran her zaman (0,0)'dadır; tüm ekranlar aynı miktarda
    /// kaydırılır, birbirlerine göre yerleşimleri değişmez.
    /// </summary>
    public static bool SetPrimary(string device)
    {
        if (string.IsNullOrEmpty(device)) return false;
        if (PrimaryDevice() == device) return true;

        int r = GetDisplayConfigBufferSizes(QDC_ONLY_ACTIVE_PATHS, out uint np, out uint nm);
        if (r != 0) { Log.Write($"  ana ekran: yapılandırma okunamadı ({r})"); return false; }
        var paths = new PATH_INFO[np];
        var modes = new MODE_INFO[nm];
        r = QueryDisplayConfig(QDC_ONLY_ACTIVE_PATHS, ref np, paths, ref nm, modes, IntPtr.Zero);
        if (r != 0) { Log.Write($"  ana ekran: yapılandırma okunamadı ({r})"); return false; }

        int target = -1;
        for (int i = 0; i < np && target < 0; i++)
        {
            var n = new SOURCE_NAME
            {
                type = GET_SOURCE_NAME, size = (uint)Marshal.SizeOf<SOURCE_NAME>(),
                adapterLow = paths[i].srcAdapterLow, adapterHigh = paths[i].srcAdapterHigh, id = paths[i].srcId,
            };
            if (DisplayConfigGetDeviceInfo(ref n) == 0 && n.gdiName == device && paths[i].srcModeIdx < nm)
                target = (int)paths[i].srcModeIdx;
        }
        if (target < 0) { Log.Write($"  ana ekran: {device} bulunamadı"); return false; }

        int ox = modes[target].posX, oy = modes[target].posY;
        for (int i = 0; i < nm; i++)
            if (modes[i].infoType == MODE_SOURCE) { modes[i].posX -= ox; modes[i].posY -= oy; }

        r = SetDisplayConfig(np, paths, nm, modes, SDC_APPLY | SDC_USE_SUPPLIED | SDC_SAVE | SDC_ALLOW_CHANGES);
        if (r != 0) Log.Write($"  ana ekran: {device} ayarlanamadı ({r})");
        return r == 0;
    }
}
