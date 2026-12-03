using System.Diagnostics;
using Hub.Core;

namespace Trainers.Gladius;

internal static class DebugPanel
{
    const ushort VkControl = 0x11, VkD = 0x44;

    /// <summary>Ctrl+D in the game window, which opens (or closes) the game's own Debug Panel.</summary>
    public static void Toggle()
    {
        var running = Process.GetProcessesByName(GladiusTrainer.ProcessName);
        try
        {
            var game = running.FirstOrDefault();
            if (game is null || game.MainWindowHandle == IntPtr.Zero || !GameKeyboard.BringForward(game.MainWindowHandle)) return;
            Thread.Sleep(150);
            GameKeyboard.Press(VkControl, VkD);
        }
        finally
        {
            foreach (var process in running) process.Dispose();
        }
    }
}
