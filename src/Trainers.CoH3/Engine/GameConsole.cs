using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace Trainers.CoH3;

// Types SCAR into the game's own console (Alt+Shift+` with -dev; key from App.ini consoleKey_SCAR).
public static class GameConsole {
  const string ProcessName = "RelicCoH3";
  const int SteamAppId = 1677280;
  const ushort VkShift = 0x10, VkAlt = 0x12, VkReturn = 0x0D, VkOem3 = 0xC0;
  const uint KeyUp = 0x0002, Unicode = 0x0004;

  public static bool IsRunning {
    get {
      var games = Process.GetProcessesByName(ProcessName);
      foreach (var game in games) game.Dispose();
      return games.Length > 0;
    }
  }

  // Returns false when the game window can't be brought forward (e.g. minimised by Windows' focus guard).
  public static bool Send(System.Collections.Generic.IEnumerable<string> lines) {
    var game = Process.GetProcessesByName(ProcessName).FirstOrDefault();
    if (game == null || game.MainWindowHandle == IntPtr.Zero) return false;
    if (!BringForward(game.MainWindowHandle)) return false;
    Thread.Sleep(150);
    ToggleConsole();
    Thread.Sleep(200);
    foreach (var line in lines) {
      Type(line);
      Press(VkReturn);
      Thread.Sleep(60);
    }
    ToggleConsole();
    return true;
  }

  public static string Launch() {
    string exe = FindGameExe();
    if (exe == null) return "Couldn't find Company of Heroes 3 in your Steam libraries.";
    Process.Start(new ProcessStartInfo(exe, "-dev") { WorkingDirectory = Path.GetDirectoryName(exe), UseShellExecute = false });
    return null;
  }

  static string FindGameExe() {
    var steam = Hub.Core.SteamLibrary.Detect();
    string folder = steam == null ? null : steam.FindInstallFolder(SteamAppId);
    string exe = folder == null ? null : Path.Combine(folder, ProcessName + ".exe");
    return exe != null && File.Exists(exe) ? exe : null;
  }

  // Windows only lets the foreground thread hand focus over, so borrow its input queue for the call.
  static bool BringForward(IntPtr window) {
    uint target = GetWindowThreadProcessId(window, IntPtr.Zero), current = GetWindowThreadProcessId(GetForegroundWindow(), IntPtr.Zero);
    bool attached = target != current && AttachThreadInput(current, target, true);
    bool ok = SetForegroundWindow(window);
    if (attached) AttachThreadInput(current, target, false);
    return ok;
  }

  static void ToggleConsole() {
    Send(Key(VkAlt, 0), Key(VkShift, 0), Key(VkOem3, 0), Key(VkOem3, KeyUp), Key(VkShift, KeyUp), Key(VkAlt, KeyUp));
  }

  static void Press(ushort vk) { Send(Key(vk, 0), Key(vk, KeyUp)); }

  static void Type(string text) {
    Send(text.SelectMany(c => new[] { Char(c, 0), Char(c, KeyUp) }).ToArray());
  }

  static Input Key(ushort vk, uint flags) {
    return new Input { Type = 1, Keyboard = new KeyboardInput { Vk = vk, Scan = (ushort)MapVirtualKey(vk, 0), Flags = flags } };
  }

  static Input Char(char c, uint flags) {
    return new Input { Type = 1, Keyboard = new KeyboardInput { Scan = c, Flags = Unicode | flags } };
  }

  static void Send(params Input[] inputs) { SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(Input))); }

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
}
