using System;
using System.Runtime.InteropServices;

namespace Tramwatt {
  // OMEN Gaming Hub in Eco mode locks turbo inside Intel processors, and Windows still shows it as allowed.
  // The processor tells it itself (CPUID leaf 6, bit 1). This only reads, unlocking needs a driver.
  static class TurboLock {
    static readonly Func read = Make();
    static bool? before;

    public static bool On { get { try { return read != null && (read() & 2) == 0; } catch (Exception) { return false; } } }
    // True once, when turbo was fine and is now locked
    public static bool JustLocked() { bool now = On, told = now && before == false; before = now; return told; }

    static Func Make() {
      if (IntPtr.Size != 8 || (Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") ?? "").IndexOf("GenuineIntel") < 0) return null;
      byte[] code = { 0x53, 0xB8, 6, 0, 0, 0, 0x31, 0xC9, 0x0F, 0xA2, 0x5B, 0xC3 };   // push rbx, eax = 6, ecx = 0, cpuid, pop rbx, ret
      IntPtr p = VirtualAlloc(IntPtr.Zero, (UIntPtr)4096, 0x3000, 4); uint old;
      if (p == IntPtr.Zero) return null;
      Marshal.Copy(code, 0, p, code.Length);
      return VirtualProtect(p, (UIntPtr)4096, 0x20, out old) ? (Func)Marshal.GetDelegateForFunctionPointer(p, typeof(Func)) : null;
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate uint Func();
    [DllImport("kernel32.dll")] static extern IntPtr VirtualAlloc(IntPtr at, UIntPtr size, uint type, uint protect);
    [DllImport("kernel32.dll")] static extern bool VirtualProtect(IntPtr p, UIntPtr size, uint protect, out uint old);
  }
}
