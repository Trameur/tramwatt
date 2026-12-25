using System;

namespace Tramwatt {
  // Processor power limit, same order as OMEN Gaming Hub and the Linux hp-wmi driver. Runs in the elevated copy.
  // On this laptop the Hub gives 160 W in Performance and 55 W, 160 W for a short time, in Balanced. Nothing here goes above that.
  // Changing the HP mode does not change the limit, and 0 (default on other models) does nothing, so the values are always sent.
  static class CpuPower {
    public const int Min = 35, Max = 160;
    const int Balanced = 55;
    const int Up = 5, Hot = 97, Cool = 90, Idle = 70, Lowest = 45, CoolReads = 5;
    const byte Same = 0xFF;
    static int now, last, cool, sent, speed, top; static DateTime at;
    public static bool Full;   // HP performance, and not balanced

    public static int Clamp(int w) { return Math.Max(Min, Math.Min(Max, w)); }
    public static int Target { get { return !Full ? Balanced : Settings.Custom ? Clamp(Settings.CpuLong) : Max; } }
    static int Burst { get { return Full && Settings.Custom ? Math.Max(Target, Clamp(Settings.CpuShort)) : Max; } }

    // With a fan cap it starts low, and goes up if the heat is fine
    public static bool Start() { return Order(FanCap.On ? Math.Min(Target, FanCap.Start) : Target, More); }

    // Down fast, up slowly. Keeps the processor just under its limit, so turbo does not have to be paused.
    public static int Next(int limit, int target, int temp) {
      if (limit <= 0 || limit > target) limit = target;
      cool = temp <= Cool ? cool + 1 : 0;
      if (temp >= Hot) return Math.Min(target, Math.Max(Lowest, limit - (limit > 100 ? 20 : 10)));
      if (cool >= CoolReads) { cool = 0; return temp <= Idle ? target : Math.Min(target, limit + Up); }
      return limit;
    }

    // This laptop ignores the frequency limit of Windows, so the speed is held with the watts. One or two busy cores can still go faster.
    public static int ForSpeed(int limit, double goal, double ghz, double watts, int max) {
      if (ghz <= 0 || watts <= 0 || Math.Abs(ghz - goal) <= 0.1) return limit;
      if (ghz < goal && watts < limit - 10) return limit;   // not enough work to need more
      double from = Math.Min(limit, watts + 3), ideal = watts * (goal / ghz) * (goal / ghz);
      double move = Math.Max(-15, Math.Min(10, (ideal - from) / 2));   // half of the way each time, or it swings around the goal
      return Math.Min(max, Clamp((int)Math.Round(from + move)));
    }

    // most: what the fan cap allows
    public static bool Watch(int temp, double ghz, double watts, int most) {
      if (Target != last) { Forget(); last = Target; }
      speed = Full && Settings.Custom && Settings.CpuSpeed > 0 ? ForSpeed(speed == 0 ? Target : speed, Settings.CpuSpeed / 10.0, ghz, watts, Target) : 0;
      int limit = speed > 0 ? speed : Target;
      now = Next(now >= top ? 0 : now, limit, temp); top = limit;
      int next = Math.Min(now, most);
      // The order of a mode change can arrive after this one and win, so it is sent again when the watts do not follow
      if (next == sent && watts <= next + More + 3 && (watts <= next + 3 || !FanCap.On) && (DateTime.UtcNow - at).TotalSeconds < 45) return true;
      if (!Order(next, speed > 0 ? 5 : More)) return false;
      sent = next; at = DateTime.UtcNow; return true;
    }

    const int More = 15;
    static bool Order(int watts, int more) { return Send(watts, watts == Target && !FanCap.On ? Burst : Math.Min(Burst, watts + more)); }

    // The fan loop stops watching, so the limit goes back to what was picked
    public static void Release() { if (sent > 0) Start(); Forget(); }
    public static void Forget() { now = cool = sent = speed = top = 0; }

    static bool Send(int sustained, int burst) { return HpMode.Send(0x29, new byte[] { (byte)sustained, (byte)burst, Same, Same }) != null; }
  }
}
