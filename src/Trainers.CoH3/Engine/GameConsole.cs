using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Hub.Core;

namespace Trainers.CoH3;

// Types SCAR into the game's own console (Alt+Shift+` with -dev; key from App.ini consoleKey_SCAR).
public static class GameConsole {
  const string ProcessName = "RelicCoH3";
  const int SteamAppId = 1677280;
  const ushort VkShift = 0x10, VkAlt = 0x12, VkReturn = 0x0D, VkOem3 = 0xC0;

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
    if (!GameKeyboard.BringForward(game.MainWindowHandle)) return false;
    Thread.Sleep(150);
    ToggleConsole();
    Thread.Sleep(200);
    foreach (var line in lines) {
      GameKeyboard.TypeText(line);
      GameKeyboard.Press(VkReturn);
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

  static void ToggleConsole() { GameKeyboard.Press(VkAlt, VkShift, VkOem3); }
}
