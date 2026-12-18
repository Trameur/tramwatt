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
  // HP thermal mode, same command as OMEN Gaming Hub and the Linux hp-wmi driver. Only two modes, only on boards that were tested.
  // It needs admin rights, so Setup() runs once elevated: it puts a copy in Program Files and makes one scheduled task per mode.
  static class HpMode {
    static readonly string[] Boards = { "8D41" };
    static readonly string[] Names = { "balanced", "performance" };
    static readonly byte[] Codes = { 0x30, 0x31 };
    static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Tramwatt"), Helper = Path.Combine(Folder, "Tramwatt.exe");
    static int last = -1;

    public static readonly bool Supported = Array.IndexOf(Boards, Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\BIOS", "BaseBoardProduct", "") as string) >= 0;
    public static bool On { get { return Supported && Settings.HpModes; } }

    public static void Apply(bool performance, bool force) {
      int want = performance ? 1 : 0;
      if (!On || (!force && want == last)) return;
      last = want;
      ThreadPool.QueueUserWorkItem(delegate { Tasks("/run /tn \"Tramwatt\\" + Names[want] + "\""); });
    }

    public static void Toggle(Action done) {
      bool want = !Settings.HpModes;
      ThreadPool.QueueUserWorkItem(delegate {
        try {
          using (var p = Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--hp-modes " + (want ? "on" : "off")) { Verb = "runas", UseShellExecute = true })) {
            p.WaitForExit();
            if (p.ExitCode == 0) { Settings.HpModes = want; last = -1; Settings.Save(); }
          }
        } catch (Win32Exception) { }
        if (done != null) done();
      });
    }

    // The methods below run in the elevated copy

    public static int Set(string name) {
      int i = Array.IndexOf(Names, name);
      if (!Supported || i < 0) return 2;
      try {
        using (var c = new ManagementClass(@"root\wmi", "hpqBDataIn", null)) using (var data = c.CreateInstance())
        using (var s = new ManagementObjectSearcher(@"root\wmi", "SELECT * FROM hpqBIntM")) using (var list = s.Get())
          foreach (ManagementObject o in list) using (o) using (var a = o.GetMethodParameters("hpqBIOSInt128")) {
            data["Sign"] = new byte[] { 0x53, 0x45, 0x43, 0x55 }; data["Command"] = 0x20008u; data["CommandType"] = 0x1Au;
            data["Size"] = 4u; data["hpqBData"] = new byte[] { 0xFF, Codes[i], 0, 0 };
            a["InData"] = data;
            using (var r = o.InvokeMethod("hpqBIOSInt128", a, null)) return Convert.ToInt32(((ManagementBaseObject)r["OutData"])["rwReturnCode"]) == 0 ? 0 : 3;
          }
      } catch (Exception) { }
      return 1;
    }

    public static int Setup(bool on) {
      string error = null;
      try {
        if (!Supported) error = "this model was not tested";
        else if (on) {
          Lock(); File.Copy(Application.ExecutablePath, Helper, true); OwnByAdmins(Helper);
          if (Set(Names[0]) != 0) error = "the laptop did not accept the command";
          else foreach (var n in Names) if (error == null && !Create(n)) error = "Windows did not create the scheduled task";
        }
        if (!on || error != null) Remove();
      } catch (Exception e) { error = e.Message; }
      if (error == null) return 0;
      MessageBox.Show("HP modes are not available: " + error + ".", "Tramwatt");
      return 1;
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
      foreach (var n in Names) Tasks("/delete /f /tn \"Tramwatt\\" + n + "\"");
      if (File.Exists(Helper)) File.Delete(Helper);
      if (Directory.Exists(Folder) && Directory.GetFileSystemEntries(Folder).Length == 0) Directory.Delete(Folder);
    }

    static bool Create(string name) {
      string xml = Path.Combine(Folder, name + ".xml");
      File.WriteAllText(xml, @"<?xml version=""1.0"" encoding=""UTF-16""?>
<Task version=""1.2"" xmlns=""http://schemas.microsoft.com/windows/2004/02/mit/task"">
  <Principals><Principal id=""Author""><UserId>" + WindowsIdentity.GetCurrent().User.Value + @"</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>
  <Settings><MultipleInstancesPolicy>Queue</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><ExecutionTimeLimit>PT1M</ExecutionTimeLimit></Settings>
  <Actions Context=""Author""><Exec><Command>" + System.Security.SecurityElement.Escape("\"" + Helper + "\"") + @"</Command><Arguments>--hp-mode " + name + @"</Arguments></Exec></Actions>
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
