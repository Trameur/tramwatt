using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Tramwatt {
  // Intel laptops only: temperature from the Intel thermal driver, through WMI. Windows keeps it for administrators,
  // so Allow() runs once in an elevated copy and gives read access to this one WMI class.
  static class CpuHeat {
    const string Scope = @"root\wmi", Class = "EsifDeviceInformation";
    public enum Access { Unknown, Ok, Denied, Missing }
    public static Access State; public static int Temp;
    static int busy;

    public static void Read() {
      if (State == Access.Missing || Interlocked.Exchange(ref busy, 1) == 1) return;
      ThreadPool.QueueUserWorkItem(delegate {
        try {
          int max = Now();
          Temp = max; State = max > 0 ? Access.Ok : Access.Missing;
        } catch (ManagementException e) { State = e.ErrorCode == ManagementStatus.AccessDenied ? Access.Denied : Access.Missing; }
        catch (Exception) { State = Access.Missing; }
        busy = 0;
      });
    }

    public static int Now() {
      int max = 0;
      using (var s = new ManagementObjectSearcher(Scope, "SELECT Temperature FROM " + Class)) using (var list = s.Get())
        foreach (ManagementObject o in list) using (o) { int t = Convert.ToInt32(o["Temperature"]); if (t > max && t < 130) max = t; }
      return max;
    }

    public static void Ask() {
      ThreadPool.QueueUserWorkItem(delegate {
        try { using (var p = Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--allow-cpu-heat") { Verb = "runas", UseShellExecute = true })) p.WaitForExit(); } catch (Win32Exception) { }
        Read();
      });
    }

    // Runs in the elevated copy
    public static int Allow() {
      string error;
      try {
        Guid g; using (var c = new ManagementClass(Scope, Class, null)) g = new Guid((string)c.Qualifiers["guid"].Value);
        var sid = new System.Security.Principal.SecurityIdentifier(System.Security.Principal.WellKnownSidType.BuiltinUsersSid, null);
        var b = new byte[sid.BinaryLength]; sid.GetBinaryForm(b, 0);
        const uint AddDacl = 2, Query = 1;
        int code = EventAccessControl(ref g, AddDacl, b, Query, true);
        if (code == 0) return 0;
        error = new Win32Exception(code).Message;
      } catch (Exception e) { error = e.Message; }
      MessageBox.Show("Windows refused: " + error, "Tramwatt");
      return 1;
    }

    [DllImport("advapi32.dll")] static extern int EventAccessControl(ref Guid g, uint operation, byte[] sid, uint rights, [MarshalAs(UnmanagedType.U1)] bool allow);
  }
}
