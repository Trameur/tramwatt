using System;

namespace Tramwatt {
  // The loudest fan speed you want, in any mode. When it gets hot the power goes down until the heat fits with it.
  // The processor gives power first, then the GPU clock, because in a game the GPU is what makes the frames.
  static class FanCap {
    public const int Min = 25;
    const int CpuHot = 90, GpuHot = 83;
    const int CpuDanger = 96, GpuDanger = 86, DangerReads = 2, CalmReads = 3, IdleReads = 8;
    const int GameFloor = 45, GpuFair = 1900, GpuLowest = 900;
    public static int Cpu, Gpu;   // watts, and MHz (0 = no limit)
    static int calm, danger, idle, last, wait; static bool loud; static double avg;

    public static int Goal { get { return Math.Max(Min, Math.Min(Fans.Max, Settings.FanCap)); } }
    public static bool On { get { return Goal < Fans.Max; } }
    // About what fits on this laptop, 50 W at 2500 rpm and 100 W at 5500
    public static int Start { get { return 50 + (Goal - Min) * 5 / 3; } }
    static int GpuStart { get { return 1700 + (Goal - Min) * 17; } }
    public static void Reset() { Cpu = Start; Gpu = 0; calm = danger = idle = wait = 0; last = Goal; loud = false; avg = 0; }

    // Safety first: when it stays too hot the fans go over the goal, until it is fine again
    public static int Fan(int want, int goal, double cpu, int gpu) {
      danger = cpu >= CpuDanger || gpu >= GpuDanger ? danger + 1 : 0;
      if (danger >= DangerReads) loud = true;
      else if (cpu <= CpuHot && gpu <= GpuHot) loud = false;
      return loud ? want : Math.Min(want, goal);
    }

    public static void Step(double cpu, int gpu, int load, int clock, int gpuMax, double watts, int fan, int goal) {
      bool game = load >= 30, full = load >= 85;
      if (goal < last) Cpu = Math.Min(Cpu, Start);
      last = goal;
      idle = load < 10 ? idle + 1 : 0;
      if (idle >= IdleReads) Gpu = 0;
      // The processor jumps by 5 degrees from one read to the next, so small moves are judged on the average
      avg = avg == 0 ? cpu : avg + (cpu - avg) * 0.4;
      double over = Math.Max((cpu >= CpuHot + 3 ? cpu : avg) - CpuHot, gpu - GpuHot);

      if (over > 0) {
        calm = 0;
        if (fan < goal - 1 && over < 5) return;   // the fans still have room
        int floor = game && (Gpu == 0 || Gpu > GpuFair) ? GameFloor : CpuPower.Min;   // a slow GPU costs more frames than the last 10 watts
        bool gpuFirst = game && !full && gpu > GpuHot;
        if (gpuFirst || (game && Cpu <= floor)) {
          // When only the processor is hot, its lower power needs a moment to show before the GPU has to pay
          if (gpu <= GpuHot - 5 && cpu < CpuDanger && ++wait < 4) return;
          wait = 0;
          // First time, straight to about what fits: going there step by step is too slow and ends in a fan alert
          if (Gpu == 0 && full && clock > GpuStart) { Gpu = GpuStart; return; }
          int from = Gpu == 0 ? Math.Max(clock, GpuFair) : Math.Min(Gpu, Math.Max(clock, GpuLowest) + 30);
          if (clock > 0) Gpu = Math.Max(GpuLowest, from - (over >= 6 ? 200 : over >= 3 ? 120 : 60));
        } else {
          int from = watts > 0 ? Math.Min(Cpu, (int)watts + 5) : Cpu;
          Cpu = Math.Max(floor, from - (over >= 6 ? 20 : over >= 3 ? 10 : 5));
        }
        return;
      }

      wait = 0;
      int near = fan < goal - 1 ? 1 : 4;   // while the fans have room, go closer to the hot point
      if (avg > CpuHot - 2 || gpu > GpuHot - near) { calm = 0; return; }
      if (fan > goal + 1) { calm = 0; return; }   // cool only because the fans are still loud
      bool cold = cpu <= CpuHot - 10 && gpu <= GpuHot - 10;   // far from hot, go back up quicker
      if (++calm < (cold ? 2 : CalmReads)) return;
      calm = 0;
      bool more = Cpu < CpuPower.Max && watts >= Cpu - 8, gpuTurn = Gpu > 0 && (full || !more);
      if (gpuTurn) { Gpu += gpu <= GpuHot - 10 ? 150 : 60; if (gpuMax > 0 && Gpu >= gpuMax) Gpu = 0; }
      else if (more) Cpu = Math.Min(CpuPower.Max, Cpu + (cold ? 10 : 5));
    }
  }
}
