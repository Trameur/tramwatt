using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Tramwatt {
  class Panel : Form {
    static readonly bool Intel = (Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") ?? "").Contains("GenuineIntel");
    static readonly string[] PowerNames = { "SAVER", "BALANCED", "PERF", "CUSTOM" };
    const int Slowest = 22, NoLimit = 45;   // tenths of GHz
    const int Col = 310, W = Col * 2;
    readonly Battery bat; readonly Gpu gpu;
    struct Hit { public Rectangle Area; public Action Run; public string Hint; public Hit(Rectangle r, Action a, string h) { Area = r; Run = a; Hint = h ?? ""; } }
    readonly List<Hit> hits = new List<Hit>();
    public Action Changed, Quit;
    public List<int> Rates = new List<int>(); public int Hz;
    public DateTime ClosedAt;
    public readonly Sensors Sensors = new Sensors();
    public readonly List<double> Live = new List<double>();
    readonly Timer live = new Timer { Interval = 2000 };
    float s = 1; int hover = -1; double ox;
    class Bar { public Rectangle Area; public int Min, Max, Step, Value; public Action<int> Move; public Action Done; }
    readonly List<Bar> bars = new List<Bar>(); int held = -1, level = -1; DateTime lastSet;

    public Panel(Battery b, Gpu g) {
      bat = b; gpu = g;
      FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
      AutoScaleMode = AutoScaleMode.None; DoubleBuffered = true; base.Text = "Tramwatt"; KeyPreview = true;
      Deactivate += delegate { ClosedAt = DateTime.UtcNow; Hide(); };
      KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Hide(); };
      MouseMove += delegate(object o, MouseEventArgs e) { int h = At(e.Location); if (h != hover) { hover = h; Cursor = h < 0 ? Cursors.Default : Cursors.Hand; Invalidate(); } };
      MouseLeave += delegate { hover = -1; Invalidate(); };
      MouseDown += delegate(object o, MouseEventArgs e) { held = bars.FindIndex(b1 => b1.Area.Contains(e.Location)); if (held >= 0) Drag(e.X); };
      MouseMove += delegate(object o, MouseEventArgs e) { if (held >= 0) Drag(e.X); };
      MouseUp += delegate { if (held >= 0 && held < bars.Count) bars[held].Done(); held = -1; };
      MouseClick += delegate(object o, MouseEventArgs e) { int h = At(e.Location); if (h >= 0) { hits[h].Run(); Fit(); } };
      live.Tick += delegate { Sample(); Invalidate(); };
      VisibleChanged += delegate { if (Visible) { Sample(); live.Start(); } else { live.Stop(); Live.Clear(); Sensors.Close(); FanSpeed.Close(); } };
      CreateHandle();
    }

    void Sample() {
      CpuHeat.Read(); FanSpeed.Read();
      Sensors.Read(bat.OnAc && gpu.Awake);
      if (Sensors.CpuWatts <= 0) return;
      Live.Add(Sensors.CpuWatts + Sensors.GpuWatts); if (Live.Count > Battery.Bins) Live.RemoveAt(0);
    }

    void Drag(int x) {
      if (held >= bars.Count) return;
      var b = bars[held];
      int v = (int)Math.Round((b.Min + (double)(b.Max - b.Min) * (x - b.Area.X) / b.Area.Width) / b.Step) * b.Step; v = Math.Max(b.Min, Math.Min(b.Max, v));
      if (v == b.Value) return;
      b.Value = v; b.Move(v); Invalidate();
    }

    void Dim(int v) {
      level = v;
      if ((DateTime.UtcNow - lastSet).TotalMilliseconds > 250) { lastSet = DateTime.UtcNow; PowerPlan.SetBrightness(bat.OnAc, v); }
    }

    void SendPower() { Settings.Save(); HpMode.Renew(); if (Changed != null) Changed(); }

    int At(Point p) { return hits.FindIndex(h => h.Area.Contains(p)); }
    public void SetScale(float scale) { s = scale; Size = new Size(S(W), Draw(null)); }

    public void ShowNear(Point p) {
      uint x = 96, y;
      GetDpiForMonitor(MonitorFromPoint(p, 2), 0, out x, out y);
      SetScale(x / 96f);
      var a = System.Windows.Forms.Screen.FromPoint(p).WorkingArea;
      Location = new Point(Math.Max(a.Left, Math.Min(p.X - Width / 2, a.Right - Width - S(12))), p.Y > a.Top + a.Height / 2 ? a.Bottom - Height - S(12) : a.Top + S(12));
      Show(); Activate();
    }

    int S(double v) { return (int)Math.Round(v * s); }
    Rectangle R(double x, double y, double w, double h) { return new Rectangle(S(ox + x), S(y), S(w), S(h)); }
    static Font F(string family, double px, float s, FontStyle st) { return new Font(family, (float)(px * s), st, GraphicsUnit.Pixel); }
    Font Display(double px) { return F("Bahnschrift Condensed", px, s, FontStyle.Bold); }
    Font Mono(double px) { return F("Cascadia Mono", px, s, FontStyle.Regular); }

    protected override void OnPaint(PaintEventArgs e) { Draw(e.Graphics); }

    // Draws when g is set, and always returns the height
    int Draw(Graphics g) {
      hits.Clear(); bars.Clear(); ox = 0;
      if (g != null) { g.Clear(Ink.Bg); g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit; }
      double l = LeftColumn(g), r; ox = Col; r = RightColumn(g); ox = 0;
      double bottom = Math.Max(l, r + 50); int h = S(bottom); DrawHint(g, bottom - 46);
      if (g != null) using (var p = new Pen(Ink.Line)) { g.DrawLine(p, S(Col), 0, S(Col), h); g.DrawRectangle(p, 0, 0, S(W) - 1, h - 1); }
      return h;
    }

    double LeftColumn(Graphics g) {
      DrawBattery(g); double y = 148;
      if (bat.Present) {
        if (bat.OnAc) {
          Figure(g, 18, y + 14, Watt(Sensors.CpuWatts), "CPU");
          DrawCpuHeat(g, 86, y + 14);
          Figure(g, 154, y + 14, Watt(Sensors.GpuWatts), "GPU");
          Figure(g, 222, y + 14, Sensors.GpuTemp > 0 ? Sensors.GpuTemp + "\u00b0C" : "...", "GPU heat");
        } else {
          Figure(g, 18, y + 14, Watt(bat.Watts), bat.Watts > 0.5 ? "draw" : "measuring");
          Figure(g, 88, y + 14, bat.Watts > 0.5 ? Time(bat.Left) : "...", "left");
          Figure(g, 152, y + 14, bat.Watts > 0.5 ? Time(bat.FullCharge) : "...", "full charge");
          DrawCpuHeat(g, 236, y + 14);
        }
        y += 58;
        Figure(g, HpMode.On ? 154 : 18, y + 14, Sensors.CpuGhz > 0 ? Sensors.CpuGhz.ToString("0.0", CultureInfo.InvariantCulture) + " GHz" : "...", "CPU speed");
        if (HpMode.On) {
          Figure(g, 18, y + 14, FanSpeed.Rpm < 0 ? "..." : FanSpeed.Percent + "%", "fans");
          Figure(g, 86, y + 14, FanSpeed.Rpm < 0 ? "..." : FanSpeed.Rpm.ToString(), "rpm");
        }
        y += 74; DrawHistory(g, y); y += 68;

        Rule(g, y); y += 14;
        Label(g, 18, y, bat.ChargeWatts > 0.5 ? "Charging, " + Watt(bat.ChargeWatts) : "Battery", Ink.Dim);
        if (Health.Percent > 0) Aside(g, y, Health.Percent + "% of new, " + Health.Cycles + " cycles");
        y += 22;
        if (ChargeLimit.Supported) { Switch(g, y, "Stop charging at 80%", ChargeLimit.On, "Better for the battery if you stay plugged in. Windows asks for admin rights.", delegate { ChargeLimit.Toggle(Redraw); }); y += 26; }
        else { Switch(g, y, "Tell me at 80% when charging", Settings.TellAt80, "Shows a message so you can unplug. Good for the battery.", delegate { Settings.TellAt80 = !Settings.TellAt80; }); y += 26; }
      } else y += 14;
      Switch(g, y, "Never sleep for now", KeepAwake.On, "The PC and the screen stay on until you turn this off or quit.", delegate { KeepAwake.On = !KeepAwake.On; }); y += 26;
      Switch(g, y, "Start with Windows", Settings.StartWithWindows, "Opens in the tray when you log in.", delegate { Settings.StartWithWindows = !Settings.StartWithWindows; }); y += 32;
      Link(g, 18, y, "Quit", "Closes Tramwatt. Your apps get their old GPU setting back.", delegate { if (Quit != null) Quit(); });
      return y + 30;
    }

    double RightColumn(Graphics g) {
      double y = 0;
      if (gpu.Found) {
        y = 14;
        Label(g, 18, y, gpu.Name, Ink.Dim);
        Write(g, gpu.Awake ? "AWAKE" : "ASLEEP", Display(27), gpu.Awake ? Ink.Hot : Ink.Fg, 18, y + 14);
        if (gpu.Awake) Write(g, gpu.Users.Count > 0 ? string.Join(", ", gpu.Users.ToArray()) : "no app found", Mono(10.5), Ink.Dim, 100, y + 28, Col - 118);
        y += 56;
        Switch(g, y, "Keep it asleep on battery", Settings.HoldGpu, "On battery, apps that wake this GPU are moved to the integrated one. Open them again to apply.", delegate { Settings.HoldGpu = !Settings.HoldGpu; }); y += 26;
        if (Intel) { Switch(g, y, "Close Intel Graphics Software", Settings.CloseIntel, "Closes it when you are on battery. It can keep the NVIDIA GPU awake and drain the battery.", delegate { Settings.CloseIntel = !Settings.CloseIntel; }); y += 26; }
        int n = Gpu.HeldCount;
        if (n > 0) { Link(g, 18, y + 1, n + (n == 1 ? " app" : " apps") + " sent to the integrated GPU", "Opens the list. Put # in front of a line to let this app use the GPU.", delegate { Process.Start("notepad.exe", "\"" + Gpu.HeldFile + "\""); }); y += 24; }
        y += 10; Rule(g, y);
      }

      y += 14;
      string source = bat.OnAc ? "on AC" : "on battery";
      Label(g, 18, y, "Laptop screen, " + source, Ink.Dim); y += 22;
      if (held < 0) level = PowerPlan.Brightness(bat.OnAc);
      if (level >= 0) { Aside(g, y - 22, level + "%"); Slider(g, y, 0, 100, level, Dim, delegate { PowerPlan.SetBrightness(bat.OnAc, level); }); y += 26; }
      if (Rates.Count > 1) {
        var names = Rates.ConvertAll(x => x.ToString()).ToArray();
        Chips(g, y, names, Rates.IndexOf(Hz), "Times per second the screen refreshes. Low saves battery, high is smoother.", delegate(int i) { if (bat.OnAc) Settings.AcHz = Rates[i]; else Settings.BatteryHz = Rates[i]; LaptopScreen.Set(LaptopScreen.Device(), Rates[i]); }); y += 36;
        Switch(g, y, "Switch the rate when I unplug", Settings.AutoRate, "Uses the rate you picked for battery, and the one you picked for AC.", delegate { Settings.AutoRate = !Settings.AutoRate; }); y += 26;
      }
      y += 10; Rule(g, y); y += 14;

      Label(g, 18, y, "Processor, " + source, Ink.Dim); y += 22;
      int mode = PowerPlan.Mode;
      bool power = HpMode.On && bat.OnAc, custom = power && mode == 2 && Settings.Custom;
      if (mode >= 0) { Chips(g, y, power ? PowerNames : PowerPlan.ModeNames, custom ? 3 : mode, power ? "Windows and HP power mode together. Perf gives all the power and gets hot. In Custom you pick the watts and the speed." : "Windows power mode. Saver is cooler and quieter, Performance is faster.", delegate(int i) { if (power) Settings.Custom = i == 3; PowerPlan.Mode = Math.Min(i, 2); }); y += 36; }
      if (custom) {
        Label(g, 18, y, "Power, long load", Ink.Dim); Aside(g, y, CpuPower.Clamp(Settings.CpuLong) + " W"); y += 18;
        Slider(g, y, CpuPower.Min, CpuPower.Max, CpuPower.Clamp(Settings.CpuLong), delegate(int v) { Settings.CpuLong = v; Settings.CpuShort = Math.Max(v, Settings.CpuShort); }, SendPower); y += 26;
        Label(g, 18, y, "Power, short burst", Ink.Dim); Aside(g, y, CpuPower.Clamp(Settings.CpuShort) + " W"); y += 18;
        Slider(g, y, CpuPower.Min, CpuPower.Max, CpuPower.Clamp(Settings.CpuShort), delegate(int v) { Settings.CpuShort = v; Settings.CpuLong = Math.Min(v, Settings.CpuLong); }, SendPower); y += 26;
        int ghz = Settings.CpuSpeed == 0 ? NoLimit : Math.Max(Slowest, Math.Min(NoLimit, Settings.CpuSpeed));
        Label(g, 18, y, "Speed, long load", Ink.Dim); Aside(g, y, ghz == NoLimit ? "no limit" : (ghz / 10.0).ToString("0.0", CultureInfo.InvariantCulture) + " GHz"); y += 18;
        Slider(g, y, Slowest, NoLimit, ghz, delegate(int v) { Settings.CpuSpeed = v == NoLimit ? 0 : v; }, Settings.Save, 1); y += 28;
      }
      if (power) {
        bool cap = FanCap.On;
        Label(g, 18, y, "Fan cap, all modes", Ink.Fg); Aside(g, y, cap ? FanCap.Goal * 100 + " rpm, " + FanCap.Goal * 100 / Fans.Max + "%" : "no cap"); y += 18;
        Slider(g, y, FanCap.Min, Fans.Max, FanCap.Goal, delegate(int v) { Settings.FanCap = v; }, Settings.Save, 1); y += 22;
        Label(g, 18, y, "The loudest you want to hear. When it", Ink.Dim); y += 14;
        Label(g, 18, y, "gets hot, power goes down, not fans up.", Ink.Dim); y += 14;
        if (cap && FanSpeed.CpuLimit > 0) { Label(g, 18, y, "Now: processor " + FanSpeed.CpuLimit + " W, GPU " + (FanSpeed.GpuLimit == 0 ? "free" : FanSpeed.GpuLimit + " MHz"), Ink.Fg); y += 14; }
        y += 12;
      }
      bool locked = TurboLock.On, paused = bat.OnAc && Settings.TurboPaused;
      Switch(g, y, locked ? "Turbo, locked by " + (HpMode.Supported ? "OMEN Hub" : "the laptop") : paused ? "Turbo, paused, too hot" : "Turbo", PowerPlan.Turbo(bat.OnAc) && !locked, locked ? "The app of your laptop is in Eco mode. Pick another mode there. If nothing changes, end it in Task Manager and open it again." : paused ? "Paused because the processor stayed at " + HeatGuard.Limit + "\u00b0C. It comes back when it is cool." : "Lets the processor go above its base speed when it needs to. Off is slower, but cooler and quieter. On AC it pauses if the processor stays at 100\u00b0C.", delegate { PowerPlan.SetTurbo(bat.OnAc, !PowerPlan.Turbo(bat.OnAc)); }); y += 26;
      if (HpMode.Supported) { Switch(g, y, "HP power modes", HpMode.On, "On AC, Performance gives the GPU its full power, and the fans go faster when it is hot. Close that app first. Windows asks for admin rights once.", delegate { HpMode.Toggle(Redraw); }); y += 26; }
      return y + 10;
    }

    void Redraw() { if (IsHandleCreated) BeginInvoke(new Action(delegate { if (Visible) Fit(); })); }

    // The height changes with the mode. Near the taskbar the panel grows up, not under it.
    void Fit() {
      int h = Draw(null), bottom = Bottom; var a = System.Windows.Forms.Screen.FromControl(this).WorkingArea;
      if (h != Height) SetBounds(Left, Top > a.Top + S(12) ? Math.Max(a.Top, bottom - h) : Top, S(W), h);
      Invalidate();
    }

    void Aside(Graphics g, double y, string t) {
      if (g == null) return;
      float w; using (var f = Mono(10)) w = g.MeasureString(t, f, 9999, StringFormat.GenericTypographic).Width / s;
      Write(g, t, Mono(10), Ink.Dim, Col - 18 - w, y);
    }

    void Slider(Graphics g, double y, int min, int max, int value, Action<int> move, Action done, int step = 5) {
      var r = R(18, y, Col - 36, 16);
      bars.Add(new Bar { Area = r, Min = min, Max = max, Step = step, Value = value, Move = move, Done = done }); if (g == null) return;
      int cell = Math.Max(1, S(2)); double edge = r.Width / cell * (value - min) / (double)(max - min);
      Dither.Fill(g, r, cell, (x, yy) => x < edge ? 0.25 + 0.75 * x / Math.Max(1, edge) : 0, x => Ink.Fg);
      using (var p = new Pen(Ink.Line)) g.DrawRectangle(p, r);
    }

    void Chips(Graphics g, double y, string[] names, int on, string hint, Action<int> pick) {
      double w = (Col - 36.0) / names.Length;
      for (int i = 0; i < names.Length; i++) { int k = i; Chip(g, R(18 + i * w, y, w, 26), names[i], i == on, i == names.Length - 1, hint, delegate { pick(k); }); }
    }

    void DrawCpuHeat(Graphics g, double x, double y) {
      if (CpuHeat.State == CpuHeat.Access.Missing) return;
      bool ask = CpuHeat.State == CpuHeat.Access.Denied;
      if (ask) { hits.Add(new Hit(R(x - 4, y, 62, 46), CpuHeat.Ask, "Shows the processor temperature. Windows asks for admin rights, one time only.")); }
      Figure(g, x, y, ask ? "SHOW" : CpuHeat.Temp > 0 ? CpuHeat.Temp + "\u00b0C" : "...", "CPU heat");
      if (ask && g != null) using (var p = new Pen(Ink.Fg)) g.DrawLine(p, S(x), S(y + 31), S(x + 50), S(y + 31));
    }

    void DrawHint(Graphics g, double y) {
      if (g == null) return;
      string t = hover >= 0 && hover < hits.Count ? hits[hover].Hint : "Hover a setting to see what it does.";
      using (var f = Mono(10)) using (var b = new SolidBrush(Ink.Dim)) g.DrawString(t, f, b, new RectangleF(S(Col + 18), S(y), S(Col - 32), S(44)), StringFormat.GenericTypographic);
    }

    void DrawBattery(Graphics g) {
      if (g == null) return;
      var r = R(0, 0, Col, 148); int cell = Math.Max(2, S(3)), cols = r.Width / cell;
      double full = cols * bat.Percent / 100.0, fade = Math.Max(6, cols * 0.26);
      Color c = gpu.Awake && !bat.OnAc ? Ink.Hot : Ink.Acid;
      if (bat.Present) Dither.Fill(g, r, cell, (x, y) => bat.Percent >= 100 ? 1 : x >= full ? 0 : (full - x) / fade, x => c);
      bool left = bat.Percent >= 50;
      using (var f = Display(118)) using (var b = new SolidBrush(left && bat.Present ? Ink.Black : Ink.Fg)) {
        string t = bat.Present ? bat.Percent.ToString() : "AC";
        float w = g.MeasureString(t, f, 9999, StringFormat.GenericTypographic).Width;
        g.TextRenderingHint = TextRenderingHint.AntiAlias;
        g.DrawString(t, f, b, left ? S(16) : S(Col - 20) - w, S(6), StringFormat.GenericTypographic);
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
      }
      using (var p = new Pen(Ink.Line)) g.DrawLine(p, 0, S(148), S(Col), S(148));
    }

    void DrawHistory(Graphics g, double y) {
      if (g == null) return;
      var r = R(18, y, Col - 36, 40); int cell = Math.Max(1, S(2));
      var h = new List<KeyValuePair<double, bool>>(); double max = 15;
      if (bat.OnAc) foreach (var w in Live) h.Add(new KeyValuePair<double, bool>(w, false));
      else foreach (var b in bat.History) h.Add(new KeyValuePair<double, bool>(b.Watts, b.GpuAwake));
      foreach (var b in h) max = Math.Max(max, b.Key * 1.1);
      double per = (double)r.Width / cell / Battery.Bins; int rows = r.Height / cell, skip = Battery.Bins - h.Count;
      Func<int, int> bin = x => (int)(x / per) - skip;
      Dither.Fill(g, r, cell, (x, yy) => {
        int i = bin(x); if (i < 0 || i >= h.Count) return yy == rows - 1 ? 0.4 : 0;
        double top = rows - h[i].Key / max * rows; return yy < top ? 0 : yy < top + 1 ? 1 : 0.62 - 0.45 * (yy - top) / rows;
      }, x => { int i = bin(x); return i >= 0 && i < h.Count && h[i].Value ? Ink.Hot : Ink.Fg; });
      Label(g, 18, y + 44, bat.OnAc ? "last minute, processor + GPU" : "last hour", Ink.Dim);
      Aside(g, y + 44, "0 to " + max.ToString("0") + " W");
    }

    static string Watt(double w) { return w <= 0.5 ? "..." : w.ToString(w < 20 ? "0.0" : "0", CultureInfo.InvariantCulture) + " W"; }
    static string Time(TimeSpan t) { return (int)t.TotalHours + "h" + t.Minutes.ToString("00"); }

    void Figure(Graphics g, double x, double y, string v, string label) { Write(g, v, Display(27), Ink.Fg, x, y); Label(g, x, y + 33, label, Ink.Dim); }
    void Label(Graphics g, double x, double y, string t, Color c) { Write(g, t, Mono(10), c, x, y); }
    void Rule(Graphics g, double y) { if (g != null) using (var p = new Pen(Ink.Line)) g.DrawLine(p, S(ox), S(y), S(ox + Col), S(y)); }

    void Write(Graphics g, string t, Font f, Color c, double x, double y, double width = 0) {
      using (f) if (g != null) using (var b = new SolidBrush(c)) using (var sf = new StringFormat(StringFormat.GenericTypographic)) {
        sf.FormatFlags |= StringFormatFlags.NoWrap; sf.Trimming = StringTrimming.EllipsisCharacter;
        g.DrawString(t, f, b, new RectangleF(S(ox + x), S(y), S(width > 0 ? width : Col), f.Height * 1.2f), sf);
      }
    }

    int AddHit(Rectangle r, Action a, string hint) { hits.Add(new Hit(r, delegate { a(); Settings.Save(); if (Changed != null) Changed(); }, hint)); return hits.Count - 1; }

    void Switch(Graphics g, double y, string label, bool on, string hint, Action a) {
      int h = AddHit(R(0, y - 3, Col, 25), a, hint); if (g == null) return;
      Write(g, label, Mono(11), h == hover ? Ink.Fg : on ? Ink.Fg : Ink.Dim, 18, y + 1);
      var r = R(Col - 50, y + 1, 32, 15); int half = r.Width / 2;
      using (var p = new Pen(h == hover ? Ink.Fg : Ink.Dim)) g.DrawRectangle(p, r);
      if (on) Dither.Fill(g, new Rectangle(r.X + 1, r.Y + 1, half, r.Height - 1), Math.Max(1, S(1.5)), (x, yy) => 0.4, x => Ink.Fg);
      using (var b = new SolidBrush(on ? Ink.Acid : Ink.Dim)) g.FillRectangle(b, on ? r.X + half + 1 : r.X + 1, r.Y + 1, half - 1, r.Height - 1);
    }

    void Chip(Graphics g, Rectangle r, string t, bool on, bool last, string hint, Action a) {
      int h = AddHit(r, a, hint); if (g == null) return;
      if (on) using (var b = new SolidBrush(Ink.Acid)) g.FillRectangle(b, r);
      else if (h == hover) Dither.Fill(g, r, Math.Max(1, S(1.5)), (x, y) => 0.2, x => Ink.Dim);
      using (var p = new Pen(Ink.Line)) g.DrawRectangle(p, r.X, r.Y, last ? r.Width - 1 : r.Width, r.Height);
      using (var f = Display(14)) using (var b = new SolidBrush(on ? Ink.Black : Ink.Fg)) using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) g.DrawString(t, f, b, r, sf);
    }

    void Link(Graphics g, double x, double y, string t, string hint, Action a) {
      int w; using (var f = Mono(11)) w = TextRenderer.MeasureText(t, f).Width;
      var r = new Rectangle(S(ox + x), S(y) - S(3), w, S(21));
      hits.Add(new Hit(r, a, hint)); bool h = hits.Count - 1 == hover;
      if (g == null) return;
      using (var f = F("Cascadia Mono", 11, s, FontStyle.Underline)) using (var b = new SolidBrush(h ? Ink.Fg : Ink.Dim)) g.DrawString(t, f, b, S(ox + x), S(y), StringFormat.GenericTypographic);
    }

    protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x80; c.ClassStyle |= 0x20000; return c; } }

    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr m, int type, out uint x, out uint y);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point p, uint f);
  }
}
