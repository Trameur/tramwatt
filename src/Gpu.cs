using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Tramwatt {
  // The GPU is never disabled in Device Manager: without its driver it can stay fully powered and use more than asleep.
  class Gpu {
    const string Prefs = @"Software\Microsoft\DirectX\UserGpuPreferences", Integrated = "GpuPreference=1;", Choice = @"(GpuPreference=\d+|SpecificAdapter=[^;]*);";
    static readonly string Held = Settings.File("held.txt"), Before = Settings.File("before.txt");

    readonly string id;
    public readonly string Name;
    public bool Awake;
    public List<string> Users = new List<string>();
    public event Action<string> NewApp;

    public Gpu() { id = Find(out Name); }
    public bool Found { get { return id != null; } }
    public static int HeldCount { get { return HeldApps().Count; } }
    public static string HeldFile { get { if (!File.Exists(Held)) SaveList(Held, new List<string>()); return Held; } }

    // Reading the power state does not wake the GPU, unlike nvidia-smi or NVML
    public void ReadState() {
      Awake = false; uint node, type, len = 256; var buf = new byte[256];
      if (id == null || CM_Locate_DevNode(out node, id, 0) != 0) return;
      var key = new PropKey { Fmt = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), Pid = 32 };
      if (CM_Get_DevNode_Property(node, ref key, out type, buf, ref len, 0) == 0) Awake = BitConverter.ToInt32(buf, 4) == 1;
    }

    public void ReadUsers(bool hold) {
      Users.Clear();
      if (!Awake) return;
      string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
      foreach (int pid in Pids()) {
        try {
          using (var p = Process.GetProcessById(pid)) {
            if (p.ProcessName == "dwm" || p.ProcessName == "csrss" || pid <= 4) continue;
            if (!Users.Contains(p.ProcessName)) Users.Add(p.ProcessName);
            if (!hold) continue;
            string exe = p.MainModule.FileName;
            if (exe.StartsWith(windows, StringComparison.OrdinalIgnoreCase)) continue;
            var list = ReadList(Held);
            if (list.Exists(x => x.TrimStart('#', ' ').Equals(exe, StringComparison.OrdinalIgnoreCase))) continue;
            list.Add(exe); SaveList(Held, list);
            Hold();
            if (NewApp != null) NewApp(p.ProcessName);
          }
        } catch { }
      }
    }

    public void Hold() {
      var held = HeldApps(); var before = ReadList(Before); int count = before.Count;
      foreach (var l in before.ToArray()) if (!held.Exists(x => l.StartsWith(x + "|", StringComparison.OrdinalIgnoreCase))) { Restore(l); before.Remove(l); }
      bool changed = before.Count != count;
      using (var k = Registry.CurrentUser.CreateSubKey(Prefs))
        foreach (var exe in held) {
          string v = k.GetValue(exe) as string ?? "";
          // Already recorded but not ours anymore: changed by hand in Windows, leave it
          if (v.Contains(Integrated) || before.Exists(l => l.StartsWith(exe + "|", StringComparison.OrdinalIgnoreCase))) continue;
          before.Add(exe + "|" + v); SaveList(Before, before); changed = false;
          k.SetValue(exe, Regex.Replace(v, Choice, "") + Integrated);
        }
      if (changed) SaveList(Before, before);
    }

    public void Release() {
      if (!File.Exists(Before)) return;
      foreach (var l in ReadList(Before)) Restore(l);
      File.Delete(Before);
    }

    static void Restore(string line) {
      int i = line.IndexOf('|'); if (i < 1) return;
      string exe = line.Substring(0, i), old = line.Substring(i + 1);
      using (var k = Registry.CurrentUser.CreateSubKey(Prefs)) {
        string now = k.GetValue(exe) as string ?? "";
        if (!now.Contains(Integrated)) return;
        string v = now.Replace(Integrated, "");
        foreach (Match m in Regex.Matches(old, Choice)) v += m.Value;
        if (v == "") k.DeleteValue(exe, false); else k.SetValue(exe, v);
      }
    }

    // A line that starts with # is an app allowed to use the GPU
    static List<string> HeldApps() { return ReadList(Held).FindAll(x => !x.StartsWith("#")); }

    static List<string> ReadList(string path) {
      var l = new List<string>();
      if (File.Exists(path)) foreach (var x in File.ReadAllLines(path)) if (x.Trim() != "") l.Add(x.Trim());
      return l;
    }

    static void SaveList(string path, List<string> lines) {
      File.WriteAllLines(path + ".new", lines.ToArray());
      if (File.Exists(path)) File.Replace(path + ".new", path, null); else File.Move(path + ".new", path);
    }

    static List<int> Pids() {
      var pids = new List<int>(); string[] all;
      try { all = new PerformanceCounterCategory("GPU Process Memory").GetInstanceNames(); } catch { return pids; }
      foreach (var luid in Luids())
        foreach (var n in all) {
          if (n.IndexOf(luid, StringComparison.OrdinalIgnoreCase) < 0) continue;
          try {
            using (var c = new PerformanceCounter("GPU Process Memory", "Total Committed", n, true))
              if (c.RawValue > 8 << 20) pids.Add(int.Parse(n.Split('_')[1]));
          } catch { }
        }
      return pids;
    }

    static List<string> Luids() {
      var r = new List<string>();
      using (var dx = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\DirectX")) {
        if (dx == null) return r;
        foreach (var n in dx.GetSubKeyNames()) using (var a = dx.OpenSubKey(n)) {
          if (a.GetValue("AdapterLuid") == null || Convert.ToInt64(a.GetValue("VendorId") ?? 0) != 0x10DE) continue;
          long v = Convert.ToInt64(a.GetValue("AdapterLuid"));
          r.Add(string.Format("luid_0x{0:X8}_0x{1:X8}", v >> 32, v & 0xffffffff));
        }
      }
      return r;
    }

    static string Find(out string name) {
      name = null;
      using (var pci = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\PCI"))
        foreach (var dev in pci.GetSubKeyNames()) {
          if (!dev.StartsWith("VEN_10DE")) continue;
          using (var k = pci.OpenSubKey(dev)) foreach (var inst in k.GetSubKeyNames()) using (var i = k.OpenSubKey(inst)) {
            if (!"{4d36e968-e325-11ce-bfc1-08002be10318}".Equals(i.GetValue("ClassGUID") as string, StringComparison.OrdinalIgnoreCase)) continue;
            uint node; string path = "PCI\\" + dev + "\\" + inst;
            if (CM_Locate_DevNode(out node, path, 0) != 0) continue;
            string d = i.GetValue("DeviceDesc") as string ?? "NVIDIA GPU";
            name = Regex.Replace(d.Substring(d.LastIndexOf(';') + 1), "NVIDIA GeForce | GPU$", "");
            return path;
          }
        }
      return null;
    }

    [StructLayout(LayoutKind.Sequential)] struct PropKey { public Guid Fmt; public uint Pid; }
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Locate_DevNodeW")] static extern uint CM_Locate_DevNode(out uint node, string id, uint flags);
    [DllImport("cfgmgr32.dll", EntryPoint = "CM_Get_DevNode_PropertyW")] static extern uint CM_Get_DevNode_Property(uint node, ref PropKey key, out uint type, byte[] buf, ref uint len, uint flags);
  }
}
