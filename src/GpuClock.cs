using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Tramwatt {
  // Highest clock the NVIDIA GPU may use. Laptop drivers refuse a power limit, but they take this one. Runs in the elevated copy.
  // The driver keeps it until the next boot, so a small file remembers that it must be removed.
  static class GpuClock {
    const uint Lowest = 210;
    static readonly string Mark = Path.Combine(HpMode.Folder, "gpu-limit");
    static int now;

    public static bool Set(int mhz) {
      if (mhz <= 0) return Release();   // first, a limit can be left from a copy that was killed
      if (mhz == now) return true;
      File.WriteAllText(Mark, "");
      if (!With(d => nvmlDeviceSetGpuLockedClocks(d, Lowest, (uint)mhz))) return false;
      now = mhz; return true;
    }

    public static bool Release() {
      if (now == 0 && !File.Exists(Mark)) return true;
      if (!With(nvmlDeviceResetGpuLockedClocks)) return false;
      now = 0; File.Delete(Mark); return true;
    }

    static bool With(Func<IntPtr, int> order) {
      try {
        if (nvmlInit_v2() != 0) return false;
        try { IntPtr d; return nvmlDeviceGetHandleByIndex_v2(0, out d) == 0 && order(d) == 0; } finally { nvmlShutdown(); }
      } catch (DllNotFoundException) { return false; }
    }

    [DllImport("nvml.dll")] static extern int nvmlInit_v2();
    [DllImport("nvml.dll")] static extern int nvmlShutdown();
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr d);
    [DllImport("nvml.dll")] static extern int nvmlDeviceSetGpuLockedClocks(IntPtr d, uint min, uint max);
    [DllImport("nvml.dll")] static extern int nvmlDeviceResetGpuLockedClocks(IntPtr d);
  }
}
