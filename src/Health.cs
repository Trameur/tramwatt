using System;
using System.Runtime.InteropServices;

namespace Tramwatt {
  static class Health {
    public static int Percent, Cycles;

    public static void Read() {
      var g = new Guid("72631e54-78a4-11d0-bcf7-00aa00b7b32a");
      IntPtr set = SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, 0x12);
      if (set == new IntPtr(-1)) return;
      var d = new IfData { Size = Marshal.SizeOf(typeof(IfData)) };
      if (SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, 0, ref d)) {
        IntPtr buf = Marshal.AllocHGlobal(1024); Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6); int need;
        if (SetupDiGetDeviceInterfaceDetail(set, ref d, buf, 1024, out need, IntPtr.Zero)) {
          IntPtr h = CreateFile(Marshal.PtrToStringUni(new IntPtr(buf.ToInt64() + 4)), 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
          if (h != new IntPtr(-1)) {
            uint wait = 0, tag; int n; var q = new Query(); var info = new Info();
            if (DeviceIoControl(h, 0x294040, ref wait, 4, out tag, 4, out n, IntPtr.Zero) && tag != 0) {
              q.Tag = tag;
              if (DeviceIoControl(h, 0x294044, ref q, Marshal.SizeOf(typeof(Query)), ref info, Marshal.SizeOf(typeof(Info)), out n, IntPtr.Zero) && info.Designed > 0) {
                Percent = Math.Min(100, (int)Math.Round(100.0 * info.Full / info.Designed)); Cycles = (int)info.Cycles;
              }
            }
            CloseHandle(h);
          }
        }
        Marshal.FreeHGlobal(buf);
      }
      SetupDiDestroyDeviceInfoList(set);
    }

    [StructLayout(LayoutKind.Sequential)] struct IfData { public int Size; public Guid G; public int Flags; public IntPtr R; }
    [StructLayout(LayoutKind.Sequential)] struct Query { public uint Tag; public int Level, AtRate; }
    [StructLayout(LayoutKind.Sequential)] struct Info { public uint Caps; public byte Tech, r1, r2, r3; public uint Chemistry, Designed, Full, Alert1, Alert2, Bias, Cycles; }
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr e, IntPtr w, int f);
    [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInterfaces(IntPtr s, IntPtr d, ref Guid g, int i, ref IfData o);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr s, ref IfData d, IntPtr o, int n, out int need, IntPtr x);
    [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr s);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateFile(string n, uint a, int s, IntPtr x, int c, int f, IntPtr t);
    [DllImport("kernel32.dll")] static extern bool DeviceIoControl(IntPtr h, uint c, ref uint i, int il, out uint o, int ol, out int n, IntPtr x);
    [DllImport("kernel32.dll")] static extern bool DeviceIoControl(IntPtr h, uint c, ref Query i, int il, ref Info o, int ol, out int n, IntPtr x);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
  }
}
