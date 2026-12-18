using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Tramwatt {
  class Battery {
    public const int BinMinutes = 2, Bins = 30;
    public bool Present, OnAc, Charging;
    public int Percent;
    public double Watts;            // 0 while unknown
    public double ChargeWatts;
    public TimeSpan Left, FullCharge;

    public struct Bin { public double Wh, Hours; public bool GpuAwake; public double Watts { get { return Hours > 0.004 ? Wh / Hours : 0; } } }
    public readonly List<Bin> History = new List<Bin>();

    struct Sample { public DateTime At; public uint Mwh; }
    readonly Queue<Sample> samples = new Queue<Sample>();
    DateTime binStart; Sample last;

    public void Read(bool gpuAwake) {
      var s = new State();
      if (CallNtPowerInformation(5, IntPtr.Zero, 0, ref s, Marshal.SizeOf(typeof(State))) != 0) return;
      Present = s.Present != 0 && s.Max > 0; OnAc = s.OnAc != 0; Charging = s.Charging != 0;
      if (!Present) return;
      Percent = Math.Min(100, (int)Math.Round(100.0 * s.Remaining / s.Max));
      ChargeWatts = Charging && s.Rate < int.MaxValue ? s.Rate / 1000.0 : 0;
      if (OnAc) { Reset(); return; }

      // The instant discharge rate can stay stuck for a minute or two, so use the drop in capacity.
      var now = new Sample { At = DateTime.UtcNow, Mwh = s.Remaining };
      if ((now.At - last.At).TotalMinutes > 2) { samples.Clear(); last = new Sample(); Watts = 0; }   // the PC was asleep
      samples.Enqueue(now);
      while (samples.Count > 2 && (now.At - samples.Peek().At).TotalMinutes > 10) samples.Dequeue();
      var first = samples.Peek();
      double h = (now.At - first.At).TotalHours;
      if (h > 1.5 / 60 && first.Mwh > now.Mwh) {
        Watts = (first.Mwh - now.Mwh) / 1000.0 / h;
        if (Watts > 0.5) { Left = TimeSpan.FromHours(s.Remaining / 1000.0 / Watts); FullCharge = TimeSpan.FromHours(s.Max / 1000.0 / Watts); }
      }
      AddToHistory(now, gpuAwake);
    }

    void AddToHistory(Sample now, bool gpuAwake) {
      if (last.At != default(DateTime)) {
        if (History.Count == 0 || (now.At - binStart).TotalMinutes >= BinMinutes) {
          History.Add(new Bin()); binStart = now.At;
          if (History.Count > Bins) History.RemoveAt(0);
        }
        var b = History[History.Count - 1];
        b.Hours += (now.At - last.At).TotalHours;
        if (last.Mwh > now.Mwh) b.Wh += (last.Mwh - now.Mwh) / 1000.0;
        b.GpuAwake |= gpuAwake;
        History[History.Count - 1] = b;
      }
      last = now;
    }

    public void Reset() { samples.Clear(); History.Clear(); last = new Sample(); Watts = 0; Left = FullCharge = TimeSpan.Zero; }

    [StructLayout(LayoutKind.Sequential)] struct State {
      public byte OnAc, Present, Charging, Discharging, s1, s2, s3, Tag;
      public uint Max, Remaining, Rate, Estimated, Alert1, Alert2;
    }
    [DllImport("powrprof.dll")] static extern uint CallNtPowerInformation(int level, IntPtr i, int il, ref State o, int ol);
  }
}
