using System;

namespace Tramwatt {
  // Last resort, when the fans at full speed and less processor power are not enough: turbo goes off, then HP performance too. Both come back after one minute of cool.
  static class HeatGuard {
    public const int Limit = 100, Safe = 80;
    const int HotReads = 6, CoolReads = 12, Wait = 3;   // one read every 5 seconds
    static int hot, cool, wait;
    public static int Level;

    // Returns true when the level changed
    public static bool Step(int temp) {
      if (temp <= 0) return false;
      cool = temp <= Safe ? cool + 1 : 0;
      if (wait > 0) wait--;
      hot = temp >= Limit && wait == 0 ? hot + 1 : 0;
      if (Level < 2 && hot >= HotReads) { Level++; hot = 0; wait = Wait; return true; }
      if (Level > 0 && cool >= CoolReads) { Level = 0; cool = 0; return true; }
      return false;
    }

    public static void PauseTurbo() {
      if (Settings.TurboPaused || !PowerPlan.Turbo(true)) return;
      PowerPlan.SetTurbo(true, false); Settings.TurboPaused = true; Settings.Save();
    }

    public static void ResumeTurbo() {
      if (!Settings.TurboPaused) return;
      PowerPlan.SetTurbo(true, true); Settings.TurboPaused = false; Settings.Save();
    }
  }
}
