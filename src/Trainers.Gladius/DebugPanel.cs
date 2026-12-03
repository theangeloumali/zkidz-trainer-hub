using Hub.Core;

namespace Trainers.Gladius;

internal static class DebugPanel
{
    const ushort VkControl = 0x11, VkD = 0x44;

    /// <summary>Ctrl+D in the game window, which opens (or closes) the game's own Debug Panel.</summary>
    public static void Toggle()
    {
        if (GameKeyboard.FocusProcessWindow(GladiusTrainer.ProcessName)) GameKeyboard.Press(VkControl, VkD);
    }
}
