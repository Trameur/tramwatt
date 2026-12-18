using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Tramwatt {
  static class LaptopScreen {
    public static string Device() {
      uint np, nm;
      if (GetDisplayConfigBufferSizes(2, out np, out nm) != 0) return null;
      var paths = new PathInfo[np]; var modes = new ModeInfo[nm];
      if (QueryDisplayConfig(2, ref np, paths, ref nm, modes, IntPtr.Zero) != 0) return null;
      for (int i = 0; i < np; i++) {
        uint t = paths[i].Technology;
        // internal, LVDS, embedded DisplayPort, embedded UDI
        if (t != 0x80000000 && t != 6 && t != 11 && t != 13) continue;
        var n = new SourceName { Type = 1, Size = (uint)Marshal.SizeOf(typeof(SourceName)), Adapter = paths[i].SourceAdapter, Id = paths[i].SourceId };
        if (DisplayConfigGetDeviceInfo(ref n) == 0) return n.Device;
      }
      return null;
    }

    public static int Current(string dev) { var m = Mode(); return dev != null && EnumDisplaySettings(dev, -1, ref m) ? m.Hz : 0; }

    public static List<int> Rates(string dev) {
      var r = new List<int>(); var cur = Mode(); var m = Mode();
      if (dev == null || !EnumDisplaySettings(dev, -1, ref cur)) return r;
      for (int i = 0; EnumDisplaySettings(dev, i, ref m); i++)
        if (m.W == cur.W && m.H == cur.H && m.Hz >= 48 && !r.Contains(m.Hz)) r.Add(m.Hz);
      r.Sort();
      for (int i = r.Count - 2; i >= 0; i--) if (r[i + 1] - r[i] == 1) r.RemoveAt(i);
      return r;
    }

    public static void Set(string dev, int hz) {
      var m = Mode();
      if (dev == null || !EnumDisplaySettings(dev, -1, ref m) || m.Hz == hz) return;
      m.Hz = hz; m.Fields = 0x400000;
      if (ChangeDisplaySettingsEx(dev, ref m, IntPtr.Zero, 2, IntPtr.Zero) == 0) ChangeDisplaySettingsEx(dev, ref m, IntPtr.Zero, 1, IntPtr.Zero);
    }

    static DevMode Mode() { var m = new DevMode(); m.Size = (short)Marshal.SizeOf(typeof(DevMode)); return m; }

    [StructLayout(LayoutKind.Sequential)] struct PathInfo {
      public long SourceAdapter; public uint SourceId, SourceMode, SourceStatus;
      public uint TargetLow, TargetHigh, TargetId, TargetMode, Technology, Rotation, Scaling, RateNum, RateDen, Scan, Available, TargetStatus, Flags;
    }
    [StructLayout(LayoutKind.Sequential, Size = 64)] struct ModeInfo { public uint Type; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 4)] struct SourceName { public uint Type, Size; public long Adapter; public uint Id; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct DevMode {
      [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device; public short Spec, Driver, Size, Extra; public int Fields, X, Y, Orientation, FixedOutput; public short Color, Duplex, YRes, TT, Collate;
      [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Form; public short LogPixels; public int Bpp, W, H, Flags, Hz, r1, r2, r3, r4, r5, r6, r7, r8;
    }
    [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
    [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint flags, ref uint np, [Out] PathInfo[] p, ref uint nm, [Out] ModeInfo[] m, IntPtr topology);
    [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref SourceName n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettings(string d, int i, ref DevMode m);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsEx(string d, ref DevMode m, IntPtr w, uint f, IntPtr p);
  }
}
