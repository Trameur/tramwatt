using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace Tramwatt {
  // Only sampled while the panel is open. NVML wakes the GPU, so it is never loaded on battery.
  class Sensors {
    public double CpuWatts, CpuGhz, GpuWatts; public int GpuTemp;
    PerformanceCounter cpu, speed; bool starting, nvml; IntPtr dev;

    public void Read(bool gpuToo) {
      if (!starting) {
        starting = true;
        ThreadPool.QueueUserWorkItem(delegate { try { var c = new PerformanceCounter("Energy Meter", "Power", "RAPL_Package0_PKG", true); c.NextValue(); cpu = c; } catch { } });
        // Average of all cores with turbo. Task Manager can stay at the base speed on some laptops.
        ThreadPool.QueueUserWorkItem(delegate { try { var c = new PerformanceCounter("Processor Information", "Actual Frequency", "_Total", true); c.NextValue(); speed = c; } catch { } });
      }
      if (cpu != null) try { CpuWatts = cpu.NextValue() / 1000; } catch { CpuWatts = 0; }
      if (speed != null) try { CpuGhz = speed.NextValue() / 1000; } catch { CpuGhz = 0; }
      if (!gpuToo) { Close(); return; }
      try {
        if (!nvml) { if (nvmlInit_v2() != 0) return; nvml = true; if (nvmlDeviceGetHandleByIndex_v2(0, out dev) != 0) { Close(); return; } }
        uint v; GpuWatts = nvmlDeviceGetPowerUsage(dev, out v) == 0 ? v / 1000.0 : 0;
        GpuTemp = nvmlDeviceGetTemperature(dev, 0, out v) == 0 ? (int)v : 0;
      } catch (DllNotFoundException) { }
    }

    public void Close() { if (nvml) { nvmlShutdown(); nvml = false; } GpuWatts = 0; GpuTemp = 0; }

    [DllImport("nvml.dll")] static extern int nvmlInit_v2();
    [DllImport("nvml.dll")] static extern int nvmlShutdown();
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr d);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetPowerUsage(IntPtr d, out uint mw);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetTemperature(IntPtr d, int s, out uint c);
  }
}
