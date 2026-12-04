using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Hub.Core;

/// <summary>Sends real key presses to a game window (SendInput), for trainers that drive a game's own UI.</summary>
public static class GameKeyboard {
  const uint KeyUp = 0x0002, Unicode = 0x0004;
  const int SwRestore = 9;

  // Windows only lets the foreground thread hand focus over; trainers call from a worker thread, so it borrows that thread's input queue.
  public static bool BringForward(IntPtr window) {
    uint self = GetCurrentThreadId(), foreground = GetWindowThreadProcessId(GetForegroundWindow(), IntPtr.Zero);
    bool attached = self != foreground && AttachThreadInput(self, foreground, true);
    if (IsIconic(window)) ShowWindow(window, SwRestore);
    bool ok = SetForegroundWindow(window);
    if (attached) AttachThreadInput(self, foreground, false);
    return ok;
  }

  /// <summary>Brings the named process's main window forward and lets it settle; false when it has none or Windows refuses.</summary>
  public static bool FocusProcessWindow(string processName) {
    var running = Process.GetProcessesByName(processName);
    try {
      var game = running.FirstOrDefault();
      if (game == null || game.MainWindowHandle == IntPtr.Zero || !BringForward(game.MainWindowHandle)) return false;
      // activation is asynchronous and a busy game can take well over 150 ms; keys must not land in another app
      IntPtr window = game.MainWindowHandle;
      if (!WaitUntil(() => GetForegroundWindow() == window, 1500, Thread.Sleep)) return false;
      Thread.Sleep(150);
      return GetForegroundWindow() == window;
    } finally {
      foreach (var process in running) process.Dispose();
    }
  }

  internal static bool WaitUntil(Func<bool> ready, int timeoutMs, Action<int> sleep) {
    for (int waited = 0; !ready(); waited += 25) {
      if (waited >= timeoutMs) return false;
      sleep(25);
    }
    return true;
  }

  /// <summary>A chord: every key down in order, then up in reverse (Press(Ctrl, D) is Ctrl+D).</summary>
  public static void Press(params ushort[] keys) {
    Send(keys.Select(vk => Key(vk, 0)).Concat(keys.Reverse().Select(vk => Key(vk, KeyUp))).ToArray());
  }

  public static void TypeText(string text) {
    Send(text.SelectMany(c => new[] { Char(c, 0), Char(c, KeyUp) }).ToArray());
  }

  static Input Key(ushort vk, uint flags) {
    return new Input { Type = 1, Keyboard = new KeyboardInput { Vk = vk, Scan = (ushort)MapVirtualKey(vk, 0), Flags = flags } };
  }

  static Input Char(char c, uint flags) {
    return new Input { Type = 1, Keyboard = new KeyboardInput { Scan = c, Flags = Unicode | flags } };
  }

  static void Send(Input[] inputs) { SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(Input))); }

  [StructLayout(LayoutKind.Sequential)]
  struct KeyboardInput { public ushort Vk, Scan; public uint Flags, Time; public IntPtr ExtraInfo; }

  // INPUT is a union sized by its largest member (MOUSEINPUT, 32 bytes on x64).
  [StructLayout(LayoutKind.Explicit, Size = 40)]
  struct Input { [FieldOffset(0)] public uint Type; [FieldOffset(8)] public KeyboardInput Keyboard; }

  [DllImport("user32.dll")] static extern uint SendInput(uint count, Input[] inputs, int size);
  [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint mapType);
  [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, IntPtr processId);
  [DllImport("user32.dll")] static extern bool AttachThreadInput(uint attach, uint attachTo, bool on);
  [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
  [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window, int command);
  [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
}
