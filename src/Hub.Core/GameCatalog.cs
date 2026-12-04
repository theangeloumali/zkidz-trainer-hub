namespace Hub.Core;

/// <summary>A game the hub knows; SteamAppId is null for games not installed through Steam.</summary>
public sealed record GameEntry(string Id, string DisplayName, int? SteamAppId);

public static class GameCatalog
{
    // app ids confirmed against this PC's appmanifests (2026-12-02)
    public static IReadOnlyList<GameEntry> All { get; } =
    [
        new("dow4", "Dawn of War IV", 2272360),
        new("coh3", "Company of Heroes 3", 1677280),
        new("rotr", "C&C Zero Hour: Rise of the Reds", null),
        new("civ7", "Sid Meier's Civilization VII", 1295660),
        new("humankind", "Humankind", 1124300),
        new("anno1800", "Anno 1800", 916440),
        new("anno117", "Anno 117: Pax Romana", 3274580),
        new("gladius", "Gladius – Relics of War", 489630),
        new("el2", "Endless Legend 2", 3407390),
    ];

    public static GameEntry Get(string id) => All.Single(game => game.Id == id);
}
