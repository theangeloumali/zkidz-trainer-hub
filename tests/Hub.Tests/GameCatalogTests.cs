using Hub.Core;

namespace Hub.Tests;

public static class GameCatalogTests
{
    public static void TestEveryGameHasAUniqueIdAndTheConfirmedSteamAppIds()
    {
        var ids = GameCatalog.All.Select(game => game.Id).ToList();
        Check.Equal(ids.Count, ids.Distinct().Count(), "unique ids");
        Check.Equal<int?>(2272360, GameCatalog.Get("dow4").SteamAppId, "DoW4");
        Check.Equal<int?>(1677280, GameCatalog.Get("coh3").SteamAppId, "CoH3");
        Check.Equal<int?>(null, GameCatalog.Get("rotr").SteamAppId, "RoTR runs from GenLauncher");
        Check.Equal<int?>(3274580, GameCatalog.Get("anno117").SteamAppId, "Anno 117");
        Check.Equal<int?>(489630, GameCatalog.Get("gladius").SteamAppId, "Gladius");
        Check.Equal<int?>(3407390, GameCatalog.Get("el2").SteamAppId, "Endless Legend 2");
    }
}
