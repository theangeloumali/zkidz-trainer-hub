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
    // under Documents; Easy Start writes its Configuration/Gladius.xml
    public static readonly string GladiusFolder = Path.Combine("Proxy Studios", "Gladius");

    // Pinned per hub build: a digest published by the same release only proves the bytes arrived intact.
    static AssetSource HubPackage(string game, string sha256) => new(Owner, UpdateCheck.Repo, HubPackagesTag, $"mods-{game}-", sha256);

    const string NewGameOnly = "Start a new game after installing; saves made with it won't load without it.";

    static ModEntry GladiusMod(string id, string title, string description, string sha256) =>
        new(id, title, "gladius", description, [new ExtractStep("mod", new AssetSource(Owner, "wh40k-gladius-mods", "v1.1.0", $"mods-{id}-", sha256), _ => DocumentsMods(GladiusFolder, "Mods"))]);

    static string? DocumentsMods(string gameFolder, string modsFolder = "mods") =>
        DocumentsMods(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), gameFolder, modsFolder);

    // Skipped when the game already has a loader, so a player's own BepInEx is never replaced
    static ExtractStep BepInEx(int appId) =>
        new("bepinex", new AssetSource("BepInEx", "BepInEx", "v5.4.23.6", "BepInEx_win_x64_", BepInExSha256),
            library => library?.FindInstallFolder(appId), SkipIfExists: "winhttp.dll");

    // Anno and Gladius load mods from a folder under Documents that exists once the game has run
    internal static string? DocumentsMods(string documents, string gameFolder, string modsFolder)
    {
        string folder = Path.Combine(documents, gameFolder);
        return Directory.Exists(folder) ? Path.Combine(folder, modsFolder) : null;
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
        GladiusMod("gladius-command-console", "Command Console",
            "The game's Debug Panel (Ctrl+D) adds 100,000 by default and shows its hidden Set Faction row. Restart the game after installing.",
            "5280818167bb3e52e2f81d826b51680c6e620b7c78e6f3ae85d64f1e9727a0aa"),
        GladiusMod("gladius-cheat-pack", "Cheat Pack",
            "Free operations for every faction, once per turn: Resource Drop (+5,000 of each resource), Deep Strike (an elite squad on an empty tile) and Field Promotion (+1 level). " + NewGameOnly,
            "d06a9cc956709f4d82e1537bf83346abcb802e68efad30c3dfabb6186d328d51"),
        GladiusMod("gladius-full-squads", "Full Squads",
            "Infantry squads field 60% more models in their vanilla formation; squad HP and firepower stay at vanilla. Giant infantry keeps its size. " + NewGameOnly,
            "d1eef43491a9e0529a5b54ef0b91087083160b025e18a7c4f992c3e289540d2b"),
        GladiusMod("gladius-armoured-squadrons", "Armoured Squadrons",
            "Battle tanks up to Leman Russ size deploy as squadrons of three with vanilla HP and firepower in total. " + NewGameOnly,
            "807ba7ea9cb8ef5f76dd581f9b097a9270063b0b02d12c08ed6fb39b70608995"),
        GladiusMod("gladius-reinforce-squad", "Reinforce Squad",
            "Damaged squads get a Reinforce action that adds one model back for the price of one model; a squad already at full size still pays. " + NewGameOnly,
            "566da1beec039b9d8d823c21ed2c2b206853b66316608207b7548c3bf7b4830d"),
        GladiusMod("gladius-siege-warfare", "Siege Warfare",
            "Barrage weapons (artillery, missiles, spore mines) deal 50% more damage to fortifications, city headquarters included. " + NewGameOnly,
            "9d117a1ad270f8eeea8ac5b661ee8c99e0463b59bd902da9f3db924418827d14"),
        GladiusMod("gladius-hive-cities", "Hive Cities",
            "Headquarters, housing and enclaves raise the population limit by half again as much. " + NewGameOnly,
            "8f101036982311139f639a9704259185eb9add254b41e02302609f2c27fd0b3b"),
        GladiusMod("gladius-apocalypse", "Apocalypse",
            "Superheavies (Baneblade, Imperial Knights, Thunderhawk and the other factions' giants) unlock three research tiers earlier. " + NewGameOnly,
            "ebf1a56f7fa6498af7f0568f7bc04ff57cbffc26115224c501328ee088e0622f"),
        GladiusMod("gladius-orbital-reinforcements", "Orbital Reinforcements",
            "Once your faction researches its elite unit, an operation drops one onto any empty land tile for its normal price, every five turns. " + NewGameOnly,
            "a1920a9150319e8453d3042359133c65ce5c6520bd2b69826ac388ead4edffce"),
    ];
}
