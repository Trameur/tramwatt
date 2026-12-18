using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Management;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Tramwatt {
  // HP only: documented BIOS settings interface, same setting as "Battery Health Manager" in the F10 setup. HP caps the charge at 80%.
  // HP lets only administrators read it, so the last known state is kept in settings.ini.
  static class ChargeLimit {
    const string Scope = @"root\HP\InstrumentedBIOS", Name = "Battery Health Manager", OnValue = "Maximize my battery health On", OffValue = "Maximize my battery health Off";
    const int Done = 0, Refused = 1, Missing = 2;

    static readonly bool hp = ((Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\BIOS", "SystemManufacturer", "") as string) ?? "").StartsWith("HP", StringComparison.OrdinalIgnoreCase);
    public static bool Supported { get { return hp && !Settings.NoChargeLimit; } }
    public static bool On { get { return Settings.ChargeLimit; } }

    public static void Toggle(Action done) {
      bool want = !On;
      ThreadPool.QueueUserWorkItem(delegate {
        try {
          using (var p = Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--charge-limit " + (want ? "on" : "off")) { Verb = "runas", UseShellExecute = true })) {
            p.WaitForExit();
            if (p.ExitCode == Done) Settings.ChargeLimit = want;
            if (p.ExitCode == Missing) Settings.NoChargeLimit = true;
            Settings.Save();
          }
        } catch (Win32Exception) { }
        if (done != null) done();
      });
    }

    // Runs in the elevated copy
    public static int Write(bool on) {
      string error = null; bool found = false;
      try {
        using (var s = new ManagementObjectSearcher(Scope, "SELECT PossibleValues FROM HP_BIOSEnumeration WHERE Name='" + Name + "'")) using (var list = s.Get())
          foreach (ManagementObject o in list) using (o) { var v = o["PossibleValues"] as string[] ?? new string[0]; found = Array.IndexOf(v, OnValue) >= 0 && Array.IndexOf(v, OffValue) >= 0; }
        if (found)
          using (var s = new ManagementObjectSearcher(Scope, "SELECT * FROM HP_BIOSSettingInterface")) using (var list = s.Get())
            foreach (ManagementObject o in list) using (o) using (var a = o.GetMethodParameters("SetBIOSSetting")) {
              a["Name"] = Name; a["Value"] = on ? OnValue : OffValue; a["Password"] = "<utf-16/>";
              using (var r = o.InvokeMethod("SetBIOSSetting", a, null)) {
                int code = Convert.ToInt32(r["Return"]);
                if (code == 0) return Done;
                error = code == 6 ? "access denied, is there a BIOS password?" : "HP code " + code;
              }
            }
      } catch (ManagementException e) { if (e.ErrorCode == ManagementStatus.InvalidNamespace || e.ErrorCode == ManagementStatus.InvalidClass) found = false; else { found = true; error = e.Message; } }
      MessageBox.Show(found ? "The BIOS refused the change: " + (error ?? "no answer") + "\nYou can also change it in the BIOS setup (F10 at boot), under Battery Health Manager." : "This laptop has no 80% charge limit that Windows can reach.", "Tramwatt");
      return found ? Refused : Missing;
    }
  }
}
