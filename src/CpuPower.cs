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
    static int now, last, cool;

    public static int Clamp(int w) { return Math.Max(Min, Math.Min(Max, w)); }
    public static int Target { get { return Settings.Custom ? Clamp(Settings.CpuLong) : Max; } }
    static int Burst { get { return Settings.Custom ? Math.Max(Target, Clamp(Settings.CpuShort)) : Max; } }

    public static bool Reset() { return Send(Balanced, Max); }
    public static bool Start() { return Send(Target, Burst); }

    // Down fast, up slowly. Keeps the processor just under its limit, so turbo does not have to be paused.
    public static int Next(int limit, int target, int temp) {
      if (limit <= 0 || limit > target) limit = target;
      cool = temp <= Cool ? cool + 1 : 0;
      if (temp >= Hot) return Math.Min(target, Math.Max(Lowest, limit - (limit > 100 ? 20 : 10)));
      if (cool >= CoolReads) { cool = 0; return temp <= Idle ? target : Math.Min(target, limit + Up); }
      return limit;
    }

    public static bool Watch(int temp) {
      int target = Target; if (target != last) { Forget(); last = target; }
      int next = Next(now, target, temp);
      if (next == now || (now == 0 && next == target)) { now = next; return true; }
      now = next;
      return next == target ? Start() : Send(next, Math.Min(Burst, next + 15));
    }
    // The fan loop stops watching, so the limit goes back to what was picked
    public static void Release() { if (now > 0 && now < Target) Start(); Forget(); }
    public static void Forget() { now = 0; cool = 0; }

    static bool Send(int sustained, int burst) { return HpMode.Send(0x29, new byte[] { (byte)sustained, (byte)burst, Same, Same }) != null; }
  }
}
