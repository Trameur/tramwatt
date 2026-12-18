using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Tramwatt {
  // Broadcasts skip hidden windows that have an owner, which is the case of the panel
  class Listener : NativeWindow {
    static readonly int OpenMessage = RegisterWindowMessage("Tramwatt.Open");
    public Action Power, Open, Ending;

    public Listener() { CreateHandle(new CreateParams { Caption = "Tramwatt listener" }); }
    public static void OpenRunning() { AllowSetForegroundWindow(-1); PostMessage(new IntPtr(0xffff), OpenMessage, IntPtr.Zero, IntPtr.Zero); }

    protected override void WndProc(ref Message m) {
      const int WM_POWERBROADCAST = 0x218, PBT_APMPOWERSTATUSCHANGE = 0xA, PBT_APMRESUMEAUTOMATIC = 0x12, WM_ENDSESSION = 0x16;
      if (m.Msg == WM_POWERBROADCAST && ((int)m.WParam == PBT_APMPOWERSTATUSCHANGE || (int)m.WParam == PBT_APMRESUMEAUTOMATIC) && Power != null) Power();
      if (m.Msg == WM_ENDSESSION && m.WParam != IntPtr.Zero && Ending != null) Ending();
      if (m.Msg == OpenMessage && Open != null) Open();
      base.WndProc(ref m);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string name);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);
  }
}
