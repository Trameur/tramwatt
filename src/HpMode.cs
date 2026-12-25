using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Tramwatt {
  // HP thermal mode, same command as OMEN Gaming Hub and the Linux hp-wmi driver. Only the modes below, only on boards that were tested.
  // It needs admin rights, so Setup() runs once elevated: it puts a copy in Program Files and makes one scheduled task per mode, and one for the fans.
  static class HpMode {
    static readonly string[] Boards = { "8D41" };
    static readonly string[] Names = { "balanced", "performance", "custom" }, All = { "balanced", "performance", "custom", "fans" };
    static readonly byte[] Codes = { 0x30, 0x31, 0x31 };
    public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Tramwatt");
    static readonly string Helper = Path.Combine(Folder, "Tramwatt.exe");
    static volatile int last = -1; static bool? ready; static readonly object gate = new object();

    public static readonly bool Supported = Array.IndexOf(Boards, Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\BIOS", "BaseBoardProduct", "") as string) >= 0;
    public static bool On { get { return Supported && Settings.HpModes && Ready; } }
    // After an update the admin copy is the old one, so the switch shows off until it is turned on again
    static bool Ready { get { if (ready == null) ready = File.Exists(Helper) && FileVersionInfo.GetVersionInfo(Helper).FileVersion == Application.ProductVersion; return ready.Value; } }

    public static void Apply(bool performance, bool force) {
      int want = !performance ? 0 : Settings.Custom ? 2 : 1;
      if (!On || (!force && want == last)) return;
      last = want;
      // One order at a time and only the last one asked, or an old mode could arrive after the new one
      ThreadPool.QueueUserWorkItem(delegate { lock (gate) { if (want != last) return; Tasks("/run /tn \"Tramwatt\\" + Names[want] + "\""); Thread.Sleep(1500); } });
    }

    // Sends the mode again at the next refresh, for new slider values
    public static void Renew() { last = -1; }

    public static bool Powered { get { return On && last > 0; } }

    public static void Leave() { if (On && last > 0) Tasks("/run /tn \"Tramwatt\\" + Names[0] + "\""); }

    public static void StartFans() { if (On) ThreadPool.QueueUserWorkItem(delegate { Tasks("/run /tn \"Tramwatt\\fans\""); }); }

    public static void Toggle(Action done) {
      bool want = !On;
      ThreadPool.QueueUserWorkItem(delegate {
        try {
          using (var p = Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--hp-modes " + (want ? "on" : "off")) { Verb = "runas", UseShellExecute = true })) {
            p.WaitForExit();
            if (p.ExitCode == 0) { Settings.HpModes = want; last = -1; ready = null; Settings.Save(); }
          }
        } catch (Win32Exception) { }
        if (done != null) done();
      });
    }

    // The methods below run in the elevated copy

    public static int Set() { return Set(Settings.Custom ? "custom" : "performance"); }
    public static int Set(string name) {
      int i = Array.IndexOf(Names, name);
      if (!Supported || i < 0) return 2;
      using (var turn = new Mutex(false, "Tramwatt.Mode")) try {
        try { if (!turn.WaitOne(20000)) return 7; } catch (AbandonedMutexException) { }
        Settings.Load(); Settings.Custom = i == 2;
        if (i > 0 && !KeepAlive()) return 8;
        if (Send(0x1A, new byte[] { 0xFF, Codes[i], 0, 0 }) == null) return 3;
        // Extra GPU power, only for performance. The last byte is the GPU temperature limit of the laptop, it must stay the same.
        var gpu = Send(0x21, new byte[4]);
        if (gpu == null || gpu.Length < 4 || gpu[3] < 60 || gpu[3] > 100) return 4;
        byte more = (byte)(i > 0 && SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Online ? 1 : 0);
        if (Send(0x22, new byte[] { more, more, 1, gpu[3] }) == null) return 5;
        // The mode alone does not change the processor power
        CpuPower.Full = more == 1;
        return CpuPower.Start() ? 0 : 6;
      } catch (Exception) { return 1; }
      finally { try { turn.ReleaseMutex(); } catch (ApplicationException) { } }
    }

    // The laptop only listens to power and fan orders for two minutes after this one, then it goes back to about 45 W
    public static bool KeepAlive() { return Send(0x10, new byte[4]) != null; }

    public static byte[] Send(uint type, byte[] bytes) {
      using (var c = new ManagementClass(@"root\wmi", "hpqBDataIn", null)) using (var data = c.CreateInstance())
      using (var s = new ManagementObjectSearcher(@"root\wmi", "SELECT * FROM hpqBIntM")) using (var list = s.Get())
        foreach (ManagementObject o in list) using (o) using (var a = o.GetMethodParameters("hpqBIOSInt128")) {
          data["Sign"] = new byte[] { 0x53, 0x45, 0x43, 0x55 }; data["Command"] = 0x20008u; data["CommandType"] = type;
          data["Size"] = (uint)bytes.Length; data["hpqBData"] = bytes;
          a["InData"] = data;
          using (var r = o.InvokeMethod("hpqBIOSInt128", a, null)) {
            var result = (ManagementBaseObject)r["OutData"];
            return Convert.ToInt32(result["rwReturnCode"]) == 0 ? (byte[])result["Data"] ?? new byte[0] : null;
          }
        }
      return null;
    }

    public static int Setup(bool on) {
      string error = null;
      try {
        if (!Supported) error = "this model was not tested";
        else {
          StopFans();
          if (on) {
            if (CpuHeat.Allow() != 0) return 1;
            Lock(); File.Copy(Application.ExecutablePath, Helper, true); OwnByAdmins(Helper);
            if (Set(Names[0]) != 0) error = "the laptop did not accept the command";
            else foreach (var n in All) if (error == null && !Create(n)) error = "Windows did not create the scheduled task";
          }
        }
        if (!on || error != null) Remove();
      } catch (Exception e) { error = e.Message; }
      if (error == null) return 0;
      MessageBox.Show("HP modes are not available: " + error + ".", "Tramwatt");
      return 1;
    }

    // The fan loop runs from the locked copy, and Windows does not delete a program that is running
    static void StopFans() {
      foreach (var p in Process.GetProcessesByName("Tramwatt")) using (p) try {
        if (string.Equals(p.MainModule.FileName, Helper, StringComparison.OrdinalIgnoreCase)) { p.Kill(); p.WaitForExit(5000); }
      } catch (InvalidOperationException) { } catch (Win32Exception) { }
      GpuClock.Release();
    }

    // The tasks run this copy as admin, so only admins may change it
    static void Lock() {
      var admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
      var rights = new DirectorySecurity();
      rights.SetAccessRuleProtection(true, false); rights.SetOwner(admins);
      var all = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
      rights.AddAccessRule(new FileSystemAccessRule(admins, FileSystemRights.FullControl, all, PropagationFlags.None, AccessControlType.Allow));
      rights.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), FileSystemRights.FullControl, all, PropagationFlags.None, AccessControlType.Allow));
      rights.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null), FileSystemRights.ReadAndExecute, all, PropagationFlags.None, AccessControlType.Allow));
      if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
      Directory.CreateDirectory(Folder, rights);
    }

    static void OwnByAdmins(string file) {
      var f = new FileSecurity(); f.SetOwner(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null)); File.SetAccessControl(file, f);
    }

    static void Remove() {
      if (Supported) Set(Names[0]);
      foreach (var n in All) Tasks("/delete /f /tn \"Tramwatt\\" + n + "\"");
      if (File.Exists(Helper)) File.Delete(Helper);
      if (Directory.Exists(Folder) && Directory.GetFileSystemEntries(Folder).Length == 0) Directory.Delete(Folder);
    }

    static bool Create(string name) {
      string xml = Path.Combine(Folder, name + ".xml");
      File.WriteAllText(xml, @"<?xml version=""1.0"" encoding=""UTF-16""?>
<Task version=""1.2"" xmlns=""http://schemas.microsoft.com/windows/2004/02/mit/task"">
  <Principals><Principal id=""Author""><UserId>" + WindowsIdentity.GetCurrent().User.Value + @"</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>
  <Settings><MultipleInstancesPolicy>" + (name == "fans" ? "IgnoreNew" : "Queue") + @"</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><ExecutionTimeLimit>" + (name == "fans" ? "PT0S" : "PT1M") + @"</ExecutionTimeLimit><Priority>5</Priority></Settings>
  <Actions Context=""Author""><Exec><Command>" + System.Security.SecurityElement.Escape("\"" + Helper + "\"") + @"</Command><Arguments>" + (name == "fans" ? "--hp-fans" : "--hp-mode " + name) + @"</Arguments></Exec></Actions>
</Task>", System.Text.Encoding.Unicode);
      bool ok = Tasks("/create /f /tn \"Tramwatt\\" + name + "\" /xml \"" + xml + "\"");
      File.Delete(xml);
      return ok;
    }

    static bool Tasks(string args) {
      string exe = Path.Combine(Environment.SystemDirectory, "schtasks.exe");
      using (var p = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true })) { p.WaitForExit(); return p.ExitCode == 0; }
    }
  }
}
