using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Text;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Tramwatt")]
[assembly: AssemblyProduct("Tramwatt")]
[assembly: AssemblyCompany("Trameur")]
[assembly: AssemblyVersion("1.5.0.0")]

namespace Tramwatt {
  static class Program {
    [STAThread] static int Main(string[] args) {
      if (args.Length == 2 && args[0] == "--charge-limit") return ChargeLimit.Write(args[1] == "on");
      if (args.Length == 1 && args[0] == "--allow-cpu-heat") return CpuHeat.Allow();
      if (args.Length == 2 && args[0] == "--hp-modes") return HpMode.Setup(args[1] == "on");
      if (args.Length == 2 && args[0] == "--hp-mode") return HpMode.Set(args[1]);
      if (args.Length == 1 && args[0] == "--hp-fans") return Fans.Run();
      bool first;
      using (new Mutex(true, "Tramwatt.Trameur", out first)) {
        if (!first) { Listener.OpenRunning(); return 0; }
        Application.EnableVisualStyles();
        Application.Run(new Tray());
      }
      return 0;
    }
  }

  class Tray : ApplicationContext {
    readonly NotifyIcon icon = new NotifyIcon();
    readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer { Interval = 20000 }, settle = new System.Windows.Forms.Timer { Interval = 3000 }, heat = new System.Windows.Forms.Timer { Interval = 5000 };
    readonly Battery bat = new Battery();
    readonly Gpu gpu = new Gpu();
    readonly Listener listener = new Listener();
    readonly Panel panel;
    bool onAc, told, opening, hpAgain = true; DateTime fansAt; bool? rateFor; string drawn; IntPtr handle;

    public Tray() {
      Settings.Load();
      panel = new Panel(bat, gpu);
      panel.Changed = Apply;
      panel.Quit = Quit;
      listener.Ending = gpu.Release;
      listener.Power = delegate { settle.Stop(); settle.Start(); };
      listener.Open = delegate { var a = Screen.PrimaryScreen.WorkingArea; Show(new Point(a.Right, a.Bottom)); };
      gpu.NewApp += delegate(string app) {
        icon.ShowBalloonTip(8000, app + " is using the " + gpu.Name, "Close it and open it again: it will run on the integrated GPU while you are on battery.", ToolTipIcon.None);
      };
      icon.MouseUp += delegate {
        if (panel.Visible || (DateTime.UtcNow - panel.ClosedAt).TotalMilliseconds < 250) { panel.Hide(); return; }
        Show(Cursor.Position);
      };
      tick.Tick += delegate { Refresh(); if (bat.OnAc != onAc) Apply(); };
      settle.Tick += delegate { settle.Stop(); hpAgain = true; Apply(); };
      heat.Tick += delegate { Heat(); };
      HeatGuard.ResumeTurbo(); CpuHeat.Read();
      Health.Read();
      Refresh(); icon.Visible = true; tick.Start(); heat.Start(); Apply(); settle.Start();
    }

    void Apply() {
      bat.Read(gpu.Awake); onAc = bat.OnAc;
      if (!Settings.AutoRate) rateFor = null;
      else if (rateFor != onAc) {
        string dev = LaptopScreen.Device(); var rates = LaptopScreen.Rates(dev);
        if (rates.Count > 1) {
          int want = onAc ? Settings.AcHz : Settings.BatteryHz;
          LaptopScreen.Set(dev, rates.Contains(want) ? want : onAc ? rates[rates.Count - 1] : rates[0]);
          rateFor = onAc;
        }
      }
      bool battery = bat.Present && !onAc;
      if (gpu.Found) { if (battery && Settings.HoldGpu) gpu.Hold(); else gpu.Release(); }
      if (battery && Settings.CloseIntel)
        foreach (var p in Process.GetProcessesByName("IntelGraphicsSoftware")) using (p) try { p.Kill(); } catch { }
      if (panel.Visible) ReadScreen();
      Refresh();
    }

    void Heat() {
      if (!bat.OnAc || !(HpMode.On || HeatGuard.Level > 0 || PowerPlan.Turbo(true))) return;
      if (HpMode.On && (CpuHeat.Temp >= Fans.StartAt || HpMode.Powered || FanCap.On) && (DateTime.UtcNow - fansAt).TotalSeconds > 30 && !Fans.Running) { fansAt = DateTime.UtcNow; HpMode.StartFans(); }
      if (CpuHeat.State == CpuHeat.Access.Ok && HeatGuard.Step(CpuHeat.Temp)) {
        if (HeatGuard.Level == 0) HeatGuard.ResumeTurbo(); else HeatGuard.PauseTurbo();
        if (HeatGuard.Level == 1) icon.ShowBalloonTip(8000, "Processor at " + CpuHeat.Temp + "\u00b0C", "Turbo is paused until it cools down. Check what is using the processor.", ToolTipIcon.None);
        Refresh();
      }
      if (Settings.TurboPaused && PowerPlan.Turbo(true)) { Settings.TurboPaused = false; Settings.Save(); }
      CpuHeat.Read();
    }

    void Refresh() {
      using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
        Ink.Dark = k == null || Convert.ToInt32(k.GetValue("SystemUsesLightTheme") ?? 0) == 0;
      gpu.ReadState();
      bat.Read(gpu.Awake);
      bool hold = bat.Present && !bat.OnAc && Settings.HoldGpu;
      if (hold || panel.Visible || opening) gpu.ReadUsers(hold);
      if (panel.Visible) panel.Invalidate();

      // Windows mode decides the HP mode. Performance only on AC, and only if the processor heat can be watched.
      if (!bat.OnAc || CpuHeat.State != CpuHeat.Access.Unknown) {
        HpMode.Apply(bat.OnAc && PowerPlan.Mode == 2 && CpuHeat.State == CpuHeat.Access.Ok && HeatGuard.Level < 2, hpAgain); hpAgain = false;
      }

      if (TurboLock.JustLocked() && bat.OnAc) icon.ShowBalloonTip(8000, "Turbo is locked", "The app of your laptop went to Eco mode. Pick another mode there to get the full speed back.", ToolTipIcon.None);

      if (!bat.OnAc) told = false;
      else if (Settings.TellAt80 && !ChargeLimit.Supported && !told && bat.Percent >= 80) { told = true; icon.ShowBalloonTip(8000, "Battery at " + bat.Percent + "%", "You can unplug now to keep it in good shape.", ToolTipIcon.None); }

      string t = !bat.Present ? "No battery" : bat.OnAc ? bat.Percent + "%, plugged in"
        : bat.Watts > 0.5 ? string.Format("{0}%, {1:0} W, {2}h{3:00} left", bat.Percent, bat.Watts, (int)bat.Left.TotalHours, bat.Left.Minutes) : bat.Percent + "%";
      if (gpu.Found) t += "\n" + gpu.Name + (gpu.Awake ? " awake" : " asleep");
      icon.Text = t.Length > 63 ? t.Substring(0, 63) : t;
      DrawIcon(bat.Present ? bat.Percent.ToString() : "AC", bat.OnAc ? Ink.Acid : gpu.Awake ? Ink.Hot : Ink.Fg);
    }

    void Show(Point p) { opening = true; Refresh(); opening = false; ReadScreen(); panel.ShowNear(p); }

    void ReadScreen() { string dev = LaptopScreen.Device(); panel.Hz = LaptopScreen.Current(dev); panel.Rates = LaptopScreen.Rates(dev); }

    void DrawIcon(string t, Color c) {
      if (drawn == t + c) return;
      drawn = t + c;
      int n = Math.Max(16, GetSystemMetrics(49) * 2);
      using (var bmp = new Bitmap(n, n)) {
        using (var g = Graphics.FromImage(bmp)) using (var f = new Font("Bahnschrift Condensed", n * (t.Length > 2 ? 0.72f : 0.98f), FontStyle.Bold, GraphicsUnit.Pixel)) using (var b = new SolidBrush(c)) {
          g.TextRenderingHint = TextRenderingHint.AntiAlias;
          var size = g.MeasureString(t, f, 999, StringFormat.GenericTypographic);
          g.DrawString(t, f, b, (n - size.Width) / 2, (n - size.Height) / 2 + n * 0.04f, StringFormat.GenericTypographic);
        }
        IntPtr h = bmp.GetHicon(); icon.Icon = Icon.FromHandle(h);
        if (handle != IntPtr.Zero) DestroyIcon(handle);
        handle = h;
      }
    }

    void Quit() { HpMode.Leave(); HeatGuard.ResumeTurbo(); gpu.Release(); icon.Visible = false; ExitThread(); }

    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
  }
}
