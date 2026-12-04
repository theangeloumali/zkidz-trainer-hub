namespace Hub.Core.Mods;

/// <summary>Every mod the hub installs. Packages without a release of their own ship on the hub's release.</summary>
public static class ModCatalog
{
    const string Owner = UpdateCheck.Owner;
    static readonly int HumankindAppId = GameCatalog.Get("humankind").SteamAppId!.Value;
    static readonly int El2AppId = GameCatalog.Get("el2").SteamAppId!.Value;
    const string BepInExSha256 = "6c57a714a892efb4e9e1fef63d608a3391f30ec984031c465404e4ee381a0755";
    const string Civ7InstallerSha256 = "d06d4d5b813daf768530a57478ec1f0dc9583772804c5508f033ea696c8fe13f";
    const string DevConsoleSha256 = "83b923ebf8814e2498fd44fab2c59787e24e1bba90ab7019151b95d3e788b8c5";
    const string HubPackagesTag = "v1.0.0";

    // Pinned per hub build: a digest published by the same release only proves the bytes arrived intact.
    static AssetSource HubPackage(string game, string sha256) => new(Owner, UpdateCheck.Repo, HubPackagesTag, $"mods-{game}-", sha256);

    // Skipped when the game already has a loader, so a player's own BepInEx is never replaced
    static ExtractStep BepInEx(int appId) =>
        new("bepinex", new AssetSource("BepInEx", "BepInEx", "v5.4.23.6", "BepInEx_win_x64_", BepInExSha256),
            library => library?.FindInstallFolder(appId), SkipIfExists: "winhttp.dll");

    // Anno loads mods from Documents/<game>/mods; the Documents folder exists once the game has run
    static string? DocumentsMods(string game)
    {
        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), game);
        return Directory.Exists(folder) ? Path.Combine(folder, "mods") : null;
    }

    public static IReadOnlyList<ModEntry> All { get; } =
    [
        new("civ7-unit-visuals", "Unit Visuals", "civ7",
            "Bigger units, more figures per unit and new formations. Visual only; your game files are never changed.",
            [new InstallerStep("installer", new AssetSource(Owner, "civ7-unit-visuals", "v1.0.1", "zk-unit-visuals-installer-", Civ7InstallerSha256), "ZKidz Unit Visuals/zk-unit-visuals.exe", "install", "uninstall")]),
        new("humankind-fixes", "Late-game fixes", "humankind",
            "Buildings stop vanishing on big maps and two turn-blocking crashes are fixed. Installs BepInEx 5 if it is missing.",
        [
            BepInEx(HumankindAppId),
            new ExtractStep("plugins", HubPackage("humankind", "b1af3c79e7b0071fb15d0e0e442297db646b0a946a9e550cd3e2bff2dcecf3c4"), library => library?.FindInstallFolder(HumankindAppId)),
        ]),
        new("anno1800-tiered-buildings", "Tiered Buildings", "anno1800",
            "Five stronger copies of every building, Blessed to Divine, each with its own build-menu tab. Single-player only.",
            [new ExtractStep("mods", HubPackage("anno1800", "b4014039bc7173d5a076e2ab9b18e5e0c1b37eddd1c707b241b0f059e01a83f5"), _ => DocumentsMods("Anno 1800"))]),
        new("anno117-tiered-buildings", "Tiered Buildings", "anno117",
            "Divine copies of every building with their own build-menu tab. Single-player only.",
            [new ExtractStep("mods", HubPackage("anno117", "d3f14883e2e421dbac356fbf077d3645403ac8685651e8574b510a4fd3cc34ee"), _ => DocumentsMods("Anno 117 - Pax Romana"))]),
        new("el2-dev-console", "Dev Console", "el2",
            "GeloDGreat Dev Console 2.0: press Insert in a game for resources, instant builds, heroes, units and a world editor. Single-player only. Installs BepInEx 5 if it is missing.",
        [
            BepInEx(El2AppId),
            new ExtractStep("console", new AssetSource(Owner, "endless-legend-2-dev-console", "v2.0.0", "DevConsole", DevConsoleSha256),
                library => library?.FindInstallFolder(El2AppId) is { } game ? Path.Combine(game, "BepInEx", "plugins") : null),
        ]),
    ];
}
