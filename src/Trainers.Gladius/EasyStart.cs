using System.Text;
using System.Text.RegularExpressions;

namespace Trainers.Gladius;

/// <summary>Lobby presets for the next new game, written to Gladius.xml. A running Gladius writes its own copy back mid-game, so it must be closed.</summary>
internal static class EasyStart
{
    internal sealed record Preset(string Title, int StartingResource, int ResearchCost, int ResearchedTechnologyTier);

    public const string CloseGladiusFirst = "Close Gladius first: while it runs it writes its own settings back over Easy Start.";
    const string ConfigMissing = "Gladius settings not found. Start Gladius once and open New Game, then try again.";

    // lobby scale 0-6 = 25%, 50%, 75%, 100% (Medium), 150%, 200%, 300%
    public static readonly IReadOnlyDictionary<string, Preset> Presets = new Dictionary<string, Preset>
    {
        ["EasyStartRich"] = new("Rich start", 6, 3, 0),
        ["EasyStartFastResearch"] = new("Fast research", 3, 0, 0),
        ["EasyStartHighTech"] = new("High-tech start", 3, 3, 3),
        ["EasyStartStandard"] = new("Standard", 3, 3, 0),
    };

    public static string DefaultConfigPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Proxy Studios", "Gladius", "Configuration", "Gladius.xml");

    /// <summary>Rewrites only the three lobby values, so every other setting stays byte-for-byte.</summary>
    public static string Apply(string configPath, string presetId)
    {
        var preset = Presets[presetId];
        if (!File.Exists(configPath)) return ConfigMissing;
        string text = File.ReadAllText(configPath);
        foreach (var (name, value) in new[]
        {
            ("StartingResource", preset.StartingResource),
            ("ResearchCost", preset.ResearchCost),
            ("ResearchedTechnologyTier", preset.ResearchedTechnologyTier),
        })
        {
            var entry = new Regex($"(<entry name=\"World/{name}\" value=\")[^\"]*(\")");
            if (!entry.IsMatch(text)) return ConfigMissing;
            text = entry.Replace(text, match => match.Groups[1].Value + value + match.Groups[2].Value, 1);
        }
        string staging = configPath + ".zkidz";
        File.WriteAllText(staging, text, new UTF8Encoding(false));
        File.Move(staging, configPath, overwrite: true);
        return $"{preset.Title} is set for your next new game.";
    }
}
