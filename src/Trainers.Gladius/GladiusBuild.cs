using Hub.Core;

namespace Trainers.Gladius;

/// <summary>A Gladius.exe build whose offsets were read from its Gladius.pdb and checked in a live game.</summary>
/// <param name="AchievementsCallRva">DebugPanel::setVisible's call to WorldHUD::disableAchievements, whose bytes are <paramref name="AchievementsCall"/>.</param>
internal sealed record GladiusBuild(string Version, uint TimeDateStamp, uint SizeOfImage, long WorldVtableRva, long AchievementsCallRva, byte[] AchievementsCall)
{
    public static readonly GladiusBuild[] Known = [new("1.18.3", 0x6a78519d, 0xcd2000, 0x6e7bd8, 0xb2530, [0xe8, 0x8b, 0x9e, 0x03, 0x00])];

    public static string SupportedVersions => string.Join(", ", Known.Select(build => build.Version));

    /// <summary>Matches the PE header's link timestamp and image size; null for any other build.</summary>
    public static GladiusBuild? Identify(IGameMemory memory)
    {
        long header = memory.ModuleBase + memory.Int(memory.ModuleBase + 0x3c);
        uint timestamp = (uint)memory.Int(header + 8), sizeOfImage = (uint)memory.Int(header + 0x50);
        return Known.FirstOrDefault(build => build.TimeDateStamp == timestamp && build.SizeOfImage == sizeOfImage);
    }
}
