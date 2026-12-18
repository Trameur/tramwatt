using System;
using System.Runtime.InteropServices;

namespace Tramwatt {
  // Windows keeps one value per setting for AC and one for battery
  static class PowerPlan {
    static Guid Processor = new Guid("54533251-82be-4824-96c1-47b60b740d00"), Boost = new Guid("be337238-0d82-4146-a960-4f3749d470c7");
    static Guid Video = new Guid("7516b95f-f776-4464-8c53-06167f40cc99"), Level = new Guid("aded5e82-b909-4619-9949-f5d71dac0bcb");
    static readonly Guid[] Modes = { new Guid("961cc777-2547-4f9d-8174-7d86181b8a7a"), Guid.Empty, new Guid("ded574b5-45a0-4f42-8737-46345c09c238") };
    public static readonly string[] ModeNames = { "SAVER", "BALANCED", "PERFORMANCE" };

    public static int Mode {
      get { Guid g; try { return PowerGetEffectiveOverlayScheme(out g) == 0 ? Array.IndexOf(Modes, g) : -1; } catch (EntryPointNotFoundException) { return -1; } }
      set { PowerSetActiveOverlayScheme(Modes[value]); }
    }

    public static bool Turbo(bool ac) { return Read(Processor, Boost, ac) != 0; }
    public static void SetTurbo(bool ac, bool on) {
      int now = Read(Processor, Boost, ac);
      if (!on && now > 0) { if (ac) Settings.TurboAc = now; else Settings.TurboBattery = now; }
      Write(Processor, Boost, ac, on ? (ac ? Settings.TurboAc : Settings.TurboBattery) : 0);
    }

    public static int Brightness(bool ac) { return Read(Video, Level, ac); }
    public static void SetBrightness(bool ac, int v) { Write(Video, Level, ac, Math.Max(0, Math.Min(100, v))); }

    static int Read(Guid sub, Guid setting, bool ac) {
      IntPtr p; uint v; if (PowerGetActiveScheme(IntPtr.Zero, out p) != 0) return -1;
      uint r = ac ? PowerReadACValueIndex(IntPtr.Zero, p, ref sub, ref setting, out v) : PowerReadDCValueIndex(IntPtr.Zero, p, ref sub, ref setting, out v);
      LocalFree(p); return r == 0 ? (int)v : -1;
    }
    static void Write(Guid sub, Guid setting, bool ac, int v) {
      IntPtr p; if (PowerGetActiveScheme(IntPtr.Zero, out p) != 0) return;
      if (ac) PowerWriteACValueIndex(IntPtr.Zero, p, ref sub, ref setting, (uint)v); else PowerWriteDCValueIndex(IntPtr.Zero, p, ref sub, ref setting, (uint)v);
      PowerSetActiveScheme(IntPtr.Zero, p); LocalFree(p);
    }

    [DllImport("powrprof.dll")] static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr scheme);
    [DllImport("powrprof.dll")] static extern uint PowerSetActiveScheme(IntPtr root, IntPtr scheme);
    [DllImport("powrprof.dll")] static extern uint PowerReadACValueIndex(IntPtr root, IntPtr scheme, ref Guid sub, ref Guid set, out uint v);
    [DllImport("powrprof.dll")] static extern uint PowerReadDCValueIndex(IntPtr root, IntPtr scheme, ref Guid sub, ref Guid set, out uint v);
    [DllImport("powrprof.dll")] static extern uint PowerWriteACValueIndex(IntPtr root, IntPtr scheme, ref Guid sub, ref Guid set, uint v);
    [DllImport("powrprof.dll")] static extern uint PowerWriteDCValueIndex(IntPtr root, IntPtr scheme, ref Guid sub, ref Guid set, uint v);
    [DllImport("powrprof.dll")] static extern uint PowerGetEffectiveOverlayScheme(out Guid g);
    [DllImport("powrprof.dll")] static extern uint PowerSetActiveOverlayScheme(Guid g);
    [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);
  }

  static class KeepAwake {
    static bool on;
    public static bool On { get { return on; } set { on = value; SetThreadExecutionState(on ? 0x80000003 : 0x80000000); } }
    [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint f);
  }
}
