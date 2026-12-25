using System;
using System.IO;
using Microsoft.Win32;
using System.Windows.Forms;

namespace Tramwatt {
  static class Settings {
    const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Tramwatt");

    public static bool HoldGpu = true, AutoRate = true, CloseIntel = false, TellAt80 = false, ChargeLimit = false, NoChargeLimit = false, HpModes = false, TurboPaused = false, Custom = false;
    public static int TurboBattery = 2, TurboAc = 2;
    public static int CpuLong = 90, CpuShort = 120;   // watts, for the custom mode
    public static int CpuSpeed = 0, FanCap = Fans.Max;   // tenths of GHz for the custom mode (0 = no limit), hundreds of rpm for all the modes (highest = no cap)
    public static int BatteryHz = 0, AcHz = 0;   // 0 = lowest on battery, highest on AC

    public static string File(string name) { Directory.CreateDirectory(Dir); return Path.Combine(Dir, name); }

    public static void Load() {
      string f = File("settings.ini"); if (!System.IO.File.Exists(f)) return;
      foreach (var l in System.IO.File.ReadAllLines(f)) {
        int i = l.IndexOf('='), v; if (i < 1 || !int.TryParse(l.Substring(i + 1), out v)) continue;
        switch (l.Substring(0, i)) {
          case "hold_gpu": HoldGpu = v == 1; break;
          case "auto_rate": AutoRate = v == 1; break;
          case "close_intel": CloseIntel = v == 1; break;
          case "tell_at_80": TellAt80 = v == 1; break;
          case "charge_limit": ChargeLimit = v == 1; break;
          case "no_charge_limit": NoChargeLimit = v == 1; break;
          case "hp_modes": HpModes = v == 1; break;
          case "turbo_paused": TurboPaused = v == 1; break;
          case "custom": Custom = v == 1; break;
          case "cpu_speed": CpuSpeed = v; break;
          case "fan_cap": FanCap = v; break;
          case "cpu_long": CpuLong = v; break;
          case "cpu_short": CpuShort = v; break;
          case "turbo_battery": TurboBattery = v; break;
          case "turbo_ac": TurboAc = v; break;
          case "battery_hz": BatteryHz = v; break;
          case "ac_hz": AcHz = v; break;
        }
      }
    }

    public static void Save() {
      System.IO.File.WriteAllLines(File("settings.ini"), new[] {
        "hold_gpu=" + (HoldGpu ? 1 : 0), "auto_rate=" + (AutoRate ? 1 : 0), "close_intel=" + (CloseIntel ? 1 : 0), "tell_at_80=" + (TellAt80 ? 1 : 0), "charge_limit=" + (ChargeLimit ? 1 : 0), "no_charge_limit=" + (NoChargeLimit ? 1 : 0), "hp_modes=" + (HpModes ? 1 : 0), "turbo_paused=" + (TurboPaused ? 1 : 0), "custom=" + (Custom ? 1 : 0), "cpu_speed=" + CpuSpeed, "fan_cap=" + FanCap, "cpu_long=" + CpuLong, "cpu_short=" + CpuShort, "turbo_battery=" + TurboBattery, "turbo_ac=" + TurboAc, "battery_hz=" + BatteryHz, "ac_hz=" + AcHz });
    }

    public static bool StartWithWindows {
      get { using (var k = Registry.CurrentUser.OpenSubKey(Run)) return k != null && k.GetValue("Tramwatt") != null; }
      set { using (var k = Registry.CurrentUser.CreateSubKey(Run)) if (value) k.SetValue("Tramwatt", "\"" + Application.ExecutablePath + "\""); else k.DeleteValue("Tramwatt", false); }
    }
  }
}
