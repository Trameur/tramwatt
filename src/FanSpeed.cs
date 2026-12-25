using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;

namespace Tramwatt {
  // Reading the fans needs admin rights, so the elevated copy reads them and shares the numbers in memory while the panel is open
  static class FanSpeed {
    const string Shared = "Tramwatt.FanSpeed", Open = "Tramwatt.PanelOpen";
    static EventWaitHandle open; static DateTime asked;
    public static int Rpm, Percent, CpuLimit, GpuLimit;   // the limits are for the fan cap

    // Normal copy

    public static void Read() {
      Rpm = Percent = CpuLimit = GpuLimit = 0;
      if (!HpMode.On) return;
      if (open == null) open = new EventWaitHandle(false, EventResetMode.ManualReset, Open);
      try {
        using (var m = MemoryMappedFile.OpenExisting(Shared, MemoryMappedFileRights.Read)) using (var v = m.CreateViewAccessor(0, 16, MemoryMappedFileAccess.Read)) {
          int speed = v.ReadInt32(0);
          if (speed >= 0 && speed <= 100 && (DateTime.UtcNow - new DateTime(v.ReadInt64(8))).TotalSeconds < 12) { Rpm = speed * 100; Percent = Math.Min(100, speed * 100 / Fans.Max); int limits = v.ReadInt32(4); CpuLimit = limits & 0xFFFF; GpuLimit = limits >> 16; return; }
        }
      } catch (FileNotFoundException) { } catch (UnauthorizedAccessException) { }
      Rpm = -1;
      if ((DateTime.UtcNow - asked).TotalSeconds > 15) { asked = DateTime.UtcNow; HpMode.StartFans(); }
    }

    public static void Close() { if (open != null) { open.Dispose(); open = null; } }

    // Elevated copy

    public static bool Watched { get { try { using (EventWaitHandle.OpenExisting(Open, EventWaitHandleRights.Synchronize)) return true; } catch (WaitHandleCannotBeOpenedException) { return false; } } }

    public static MemoryMappedFile Create() {
      var rights = new MemoryMappedFileSecurity();
      rights.AddAccessRule(new AccessRule<MemoryMappedFileRights>(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), MemoryMappedFileRights.FullControl, AccessControlType.Allow));
      rights.AddAccessRule(new AccessRule<MemoryMappedFileRights>(new SecurityIdentifier(WellKnownSidType.InteractiveSid, null), MemoryMappedFileRights.Read, AccessControlType.Allow));
      return MemoryMappedFile.CreateNew(Shared, 16, MemoryMappedFileAccess.ReadWrite, MemoryMappedFileOptions.None, rights, HandleInheritability.None);
    }

    public static void Write(MemoryMappedFile m, int speed, int cpu, int gpu) {
      using (var v = m.CreateViewAccessor(0, 16)) { v.Write(0, speed); v.Write(4, cpu | gpu << 16); v.Write(8, DateTime.UtcNow.Ticks); }
    }
  }
}
