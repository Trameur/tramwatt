using System;
using System.Threading;
using System.Windows.Forms;

namespace Tramwatt {
  // The laptop keeps its fans slow even at 100 degrees, OMEN Gaming Hub is what makes them go faster.
  // Runs elevated, while it is hot on AC, while the panel is open, with a fan cap, or in HP performance and custom to keep the processor power. On battery it only reads. Without a cap it never goes under the speed picked by the laptop.
  // To give the fans back, stop sending orders: the laptop takes them after two minutes. Never send 0, it stops the fans.
  static class Fans {
    public const int StartAt = 78;
    public const int Max = 60;
    const int Laptop = 38;   // the fastest this laptop goes by itself
    const int Every = 4000, KeepAlive = 45000, Cool = 70, CapCool = 60, Hot = 75;
    static readonly int[] Degrees = { 50, 55, 60, 65, 70, 75, 80, 85, 90 };
    static readonly int[] Cpu = { 19, 19, 21, 25, 29, 34, 39, 45, 60 }, Gpu = { 19, 21, 24, 27, 30, 36, 42, 51, 60 };   // hundreds of rpm

    public static int Curve(int[] speeds, double t) {
      if (t <= Degrees[0]) return speeds[0];
      for (int i = 1; i < Degrees.Length; i++)
        if (t < Degrees[i]) return (int)Math.Ceiling(speeds[i - 1] + (speeds[i] - speeds[i - 1]) * (t - Degrees[i - 1]) / (Degrees[i] - Degrees[i - 1]));
      return Max;
    }
    public static int Want(double cpu, double gpu) { return Math.Max(Curve(Cpu, cpu), gpu > 0 ? Curve(Gpu, gpu) : 0); }

    // Up at once, down slowly
    public static int Next(int now, int want, int down = 1) { return want >= now ? want : Math.Max(want, now - down); }

    public static int Run() {
      if (!HpMode.Supported) return 2;
      bool first;
      using (new Mutex(true, "Tramwatt.Fans", out first)) {
        if (!first) return 0;
        bool manual = false, power = false, capped = false; DateTime alive = DateTime.MinValue;
        var sensors = new Sensors(); var gpu = new Gpu();
        try {
          using (var shared = FanSpeed.Create()) {
            int floor = 0, speed = 0, calm = 0; double cpu = 0; DateTime sent = DateTime.MinValue;
            while (AppRunning()) {
              bool watched = FanSpeed.Watched, ac = SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Online;
              if (!ac && !watched) return 0;
              var now = HpMode.Send(0x2D, new byte[4]);
              if (now == null || now.Length < 2) return 4;
              int real = Math.Max(now[0], now[1]);
              if (watched) FanSpeed.Write(shared, real, capped ? Math.Min(FanCap.Cpu, CpuPower.Target) : 0, capped ? FanCap.Gpu : 0);

              if (!ac) { manual = capped = false; GpuClock.Release(); }
              else {
                int t = CpuHeat.Now();
                if (t <= 0) return 3;
                bool full = PowerMode(), cap = FanCap.On;
                CpuPower.Full = full;
                if (full) {
                  if (!power) { if (HpMode.Set() != 0) return 6; power = true; alive = DateTime.UtcNow; CpuPower.Forget(); }
                  else if ((DateTime.UtcNow - alive).TotalMilliseconds > KeepAlive) { if (!HpMode.KeepAlive()) return 6; alive = DateTime.UtcNow; }
                } else if (power) { power = false; CpuPower.Forget(); }
                if (cap != capped) { capped = cap; FanCap.Reset(); CpuPower.Forget(); if (!CpuPower.Start()) return 5; }
                if (!cap) GpuClock.Release();
                cpu = cpu == 0 || t >= 95 ? t : (cpu + t) / 2;
                gpu.ReadState(); sensors.Read(gpu.Awake && (cpu >= 65 || FanCap.Gpu > 0));
                int want = Want(cpu, sensors.GpuTemp), most = CpuPower.Max;
                if (cap) {
                  want = FanCap.Fan(want, FanCap.Goal, cpu, sensors.GpuTemp);
                  FanCap.Step(cpu, sensors.GpuTemp, sensors.GpuLoad, sensors.GpuMhz, sensors.GpuMaxMhz, sensors.CpuWatts, real, FanCap.Goal);
                  if (!GpuClock.Set(FanCap.Gpu)) return 7;
                  most = FanCap.Cpu;
                }
                if ((full || cap) && !CpuPower.Watch(t, sensors.CpuGhz, sensors.CpuWatts, most)) return 5;

                if (!manual) {
                  floor = Math.Min(real, Laptop);
                  if ((want > floor + 1 && Math.Max(cpu, sensors.GpuTemp) >= Hot) || (cap && real > FanCap.Goal)) { manual = true; speed = Math.Min(Max, real); calm = 0; }
                  else if (cpu > Cool || watched || power || cap) calm = 0;
                  else if (++calm >= 30) return 0;
                }
                if (manual) {
                  int low = cap ? Cpu[0] : floor, next = Math.Max(low, Next(speed, want, cap && speed > FanCap.Goal ? 3 : 1));   // quicker while it is louder than the cap
                  if (next != speed || (cap && real > speed + 2) || (DateTime.UtcNow - sent).TotalMilliseconds > KeepAlive) {
                    if (!Set(next)) return 5;
                    speed = next; sent = DateTime.UtcNow;
                  }
                  calm = want < low || Math.Max(cpu, sensors.GpuTemp) < (cap ? CapCool : Cool) ? calm + 1 : 0;
                  if (calm >= 8) { manual = false; calm = 0; }
                }
              }
              Thread.Sleep(Every);
            }
          }
          return 0;
        } catch (Exception) { return 1; }
        finally { sensors.Close(); GpuClock.Release(); if (!AppRunning()) HpMode.Set("balanced"); else if (SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Online) { CpuPower.Full = PowerMode(); CpuPower.Release(); } }
      }
    }

    static bool Set(int speed) {
      if (speed < Cpu[0] || speed > Max) return false;
      return HpMode.KeepAlive() && HpMode.Send(0x27, new byte[4]) != null && HpMode.Send(0x2E, new byte[] { (byte)speed, (byte)speed, 0, 0 }) != null;
    }

    // HP performance or custom, and the heat guard did not take over
    static bool PowerMode() {
      try { Settings.Load(); } catch (System.IO.IOException) { }
      return SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Online && PowerPlan.Mode == 2 && PowerPlan.Turbo(true) && !Settings.TurboPaused;
    }

    // Asked by the normal copy
    public static bool Running { get { try { using (Mutex.OpenExisting("Tramwatt.Fans", System.Security.AccessControl.MutexRights.Synchronize)) return true; } catch (WaitHandleCannotBeOpenedException) { return false; } catch (UnauthorizedAccessException) { return true; } } }

    static bool AppRunning() { try { using (Mutex.OpenExisting("Tramwatt.Trameur")) return true; } catch (WaitHandleCannotBeOpenedException) { return false; } }
  }
}
