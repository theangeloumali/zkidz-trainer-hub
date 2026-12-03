using System.Text;
using System.Text.RegularExpressions;

namespace Trainers.Gladius;

/// <summary>Lobby presets for the next new game, written to Gladius.xml. The game saves that file on exit, so it must be closed.</summary>
internal static class EasyStart
{
    internal sealed record Preset(string Title, int StartingResource, int ResearchCost, int ResearchedTechnologyTier);

    public const string CloseGladiusFirst = "Close Gladius first: it saves its own settings over Easy Start when it exits.";
    const string ConfigMissing = "Gladius settings not found. Start Gladius once and open New Game, then try again.";

    public static readonly IReadOnlyDictionary<string, Preset> Presets = new Dictionary<string, Preset>
    {
        ["EasyStartRich"] = new("Rich start", 4, 2, 0),
        ["EasyStartFastResearch"] = new("Fast research", 2, 0, 0),
        ["EasyStartHighTech"] = new("High-tech start", 2, 2, 3),
        ["EasyStartStandard"] = new("Standard", 2, 2, 0),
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
