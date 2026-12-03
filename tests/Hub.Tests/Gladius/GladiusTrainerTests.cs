using Hub.Core;
using Trainers.Gladius;

namespace Hub.Tests.Gladius;

public static class GladiusTrainerTests
{
    static readonly NetworkEndpoint[] SinglePlayerSockets = [new(true, 0, 0), new(true, 8, 443)];

    sealed class Harness
    {
        public FakeGladius Game = new();
        public IReadOnlyList<NetworkEndpoint>? Sockets = SinglePlayerSockets;
        public DateTime Now = new(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);
        public int DebugPanelOpens, AttachCalls;
        public bool Running = true, Elevated, AchievementsCallSkippedAtOpen;
        public readonly string ConfigPath = Path.Combine(Path.GetTempPath(), "hub-tests", Guid.NewGuid().ToString("N"), "Gladius.xml");
        public readonly GladiusTrainer Trainer;
        public readonly CheatValues Values;

        public Harness(FakeGladius? game = null)
        {
            if (game is not null) Game = game;
            Trainer = new GladiusTrainer(() =>
            {
                AttachCalls++;
                return Running ? Game.Memory : null;
            }, _ => Sockets, () =>
            {
                DebugPanelOpens++;
                AchievementsCallSkippedAtOpen = Game.AchievementsCallSkipped;
            }, () => Now, ConfigPath, () => Elevated);
            Values = CheatValues.FromDefaults(Trainer.Definitions);
        }

        public TrainerStatus Tick(double seconds = 0.25)
        {
            Now = Now.AddSeconds(seconds);
            return Trainer.Tick(Values);
        }
    }

    public static void TestKnownBuildIsIdentifiedFromThePeHeader()
    {
        Check.Equal("1.18.3", GladiusBuild.Identify(new FakeGladius().Memory)?.Version, "1.18.3 header");
        Check.True(GladiusBuild.Identify(new FakeGladius(timestamp: 0x12345678).Memory) is null, "unknown timestamp");
    }

    public static void TestUnknownBuildIsRefusedAndNothingIsWritten()
    {
        var harness = new Harness(new FakeGladius(timestamp: 0x12345678));
        harness.Values.Set("InfiniteResources", 1);
        var status = harness.Tick();
        Check.Equal(TrainerState.Error, status.State, "state");
        Check.True(status.Detail.Contains("1.18.3"), "names the supported version: " + status.Detail);
        Check.Equal(0, harness.Game.Memory.Writes, "writes");
    }

    public static void TestNoGameWaitsForGladius()
    {
        var harness = new Harness { Running = false };
        Check.Equal(TrainerState.Waiting, harness.Tick().State, "state");
    }

    public static void TestAClosedGladiusIsLookedForOnceASecond()
    {
        var harness = new Harness { Running = false };
        for (int tick = 0; tick < 8; tick++) harness.Tick();
        Check.Equal(2, harness.AttachCalls, "process lookups in 2 s of 250 ms ticks");
    }

    public static void TestGuardAllowsTheSinglePlayerSockets()
    {
        Check.True(SinglePlayerGuard.RefusalReason(SinglePlayerSockets) is null, "Bound socket + HTTPS update check");
        Check.True(SinglePlayerGuard.RefusalReason([]) is null, "no sockets");
    }

    public static void TestGuardRefusesAHostedLobby()
    {
        // what a hosted lobby showed on 1.18.3: Listen 6120, masterserver :6120, and UDP sockets
        NetworkEndpoint[] lobby = [.. SinglePlayerSockets, new(true, NetworkEndpoint.TcpListen, 0), new(true, NetworkEndpoint.TcpEstablished, 6120), new(false, 0, 0)];
        Check.True(SinglePlayerGuard.RefusalReason(lobby) is not null, "lobby");
        Check.True(SinglePlayerGuard.RefusalReason([new(true, NetworkEndpoint.TcpEstablished, 6120)]) is not null, "joined game");
        Check.True(SinglePlayerGuard.RefusalReason([new(false, 0, 0)]) is not null, "UDP left over from a lobby");
        Check.True(SinglePlayerGuard.RefusalReason(null) is not null, "unreadable socket table");
    }

    public static void TestMultiplayerSocketsStopEveryWrite()
    {
        var harness = new Harness();
        harness.Values.Set("InfiniteResources", 1);
        harness.Sockets = [new(true, NetworkEndpoint.TcpListen, 0)];
        var status = harness.Tick();
        Check.Equal(TrainerState.Error, status.State, "state");
        Check.True(status.Detail.Contains("ultiplayer"), status.Detail);
        Check.Equal(0, harness.Game.Memory.Writes, "writes");
    }

    public static void TestInfiniteResourcesTopsUpOnlyTheResourcesYourFactionUses()
    {
        var harness = new Harness();
        harness.Values.Set("InfiniteResources", 1);
        harness.Values.Set("ResourceAmount", 50000);
        var status = harness.Tick();
        Check.Equal(TrainerState.Active, status.State, "state " + status.Detail);
        var game = harness.Game;
        foreach (var used in new[] { "requisitions", "energy", "influence", "research" })
            Check.Equal(50000.0, game.Resource(game.YourResources, used), used);
        foreach (var unused in new[] { "food", "ore", "biomass" })
            Check.Equal(0.0, game.Resource(game.YourResources, unused), unused);
        Check.Equal(0.0, game.Resource(game.AiResources, "requisitions"), "AI untouched");
    }

    public static void TestInfiniteResourcesLeavesAStockpileAboveHalfAlone()
    {
        var harness = new Harness();
        harness.Values.Set("InfiniteResources", 1);
        harness.Values.Set("ResourceAmount", 50000);
        harness.Game.SetResource(harness.Game.YourResources, "energy", 30000);
        harness.Tick();
        Check.Equal(30000.0, harness.Game.Resource(harness.Game.YourResources, "energy"), "energy kept");
        Check.Equal(50000.0, harness.Game.Resource(harness.Game.YourResources, "requisitions"), "requisitions topped up");
    }

    public static void TestGiveResourcesAddsTheAmountOnce()
    {
        var harness = new Harness();
        harness.Values.Set("ResourceAmount", 1000);
        harness.Game.SetResource(harness.Game.YourResources, "energy", 37);
        harness.Values.Request("GiveResources");
        harness.Tick();
        harness.Tick();
        Check.Equal(1037.0, harness.Game.Resource(harness.Game.YourResources, "energy"), "energy");
        Check.Equal(0.0, harness.Game.Resource(harness.Game.YourResources, "ore"), "unused ore");
    }

    public static void TestGodModeRestoresHitpointsOfYourUnitsOnly()
    {
        var harness = new Harness();
        var game = harness.Game;
        long yours = game.AddUnit(game.You, hitpoints: 16), theirs = game.AddUnit(game.Ai, hitpoints: 16);
        game.AddEmptyUnitSlot();
        harness.Values.Set("GodMode", 1);
        harness.Tick();
        game.SetUnit(yours, hitpoints: 9, movement: 3, actionPoints: 1, morale: 10);
        game.SetUnit(theirs, hitpoints: 9, movement: 3, actionPoints: 1, morale: 10);
        harness.Tick();
        Check.Equal(16.0, game.Hitpoints(yours), "your unit healed");
        Check.Equal(9.0, game.Hitpoints(theirs), "AI unit keeps its damage");
    }

    public static void TestUnlimitedMovementAndActionsRefillAfterUse()
    {
        var harness = new Harness();
        var game = harness.Game;
        long unit = game.AddUnit(game.You, movement: 3, actionPoints: 1);
        harness.Values.Set("UnlimitedMovement", 1);
        harness.Values.Set("UnlimitedActions", 1);
        harness.Tick();
        game.SetUnit(unit, hitpoints: 16, movement: 0, actionPoints: 0, morale: 10);
        harness.Tick();
        Check.Equal(3.0, game.Movement(unit), "movement");
        Check.Equal(1.0, game.ActionPoints(unit), "action points");
    }

    public static void TestMaxMoraleRefillsMorale()
    {
        var harness = new Harness();
        var game = harness.Game;
        long unit = game.AddUnit(game.You, morale: 10);
        harness.Values.Set("MaxMorale", 1);
        harness.Tick();
        game.SetUnit(unit, hitpoints: 16, movement: 3, actionPoints: 1, morale: 2);
        harness.Tick();
        Check.Equal(10.0, game.Morale(unit), "morale");
    }

    public static void TestUnitCheatsOffLeaveUnitsAlone()
    {
        var harness = new Harness();
        var game = harness.Game;
        long unit = game.AddUnit(game.You);
        harness.Tick();
        int writes = game.Memory.Writes;
        game.SetUnit(unit, hitpoints: 1, movement: 0, actionPoints: 0, morale: 0);
        harness.Tick();
        Check.Equal(1.0, game.Hitpoints(unit), "hitpoints");
        Check.Equal(writes, game.Memory.Writes, "writes");
    }

    public static void TestANewGameIsFoundAgain()
    {
        var harness = new Harness();
        harness.Values.Set("InfiniteResources", 1);
        harness.Tick();
        harness.Game.ReplaceWorld();
        harness.Game.SetResource(harness.Game.YourResources, "energy", 0);
        harness.Tick(seconds: 10);
        Check.Equal(harness.Values.Value("ResourceAmount"), harness.Game.Resource(harness.Game.YourResources, "energy"), "topped up in the new game");
    }

    public static void TestTheDebugPanelIsNotOpenedInMultiplayer()
    {
        var harness = new Harness { Sockets = [new(true, NetworkEndpoint.TcpListen, 0)] };
        harness.Values.Request("OpenDebugPanel");
        harness.Tick();
        Check.Equal(0, harness.DebugPanelOpens, "opens");
    }

    public static void TestHostingALobbyStopsWritesOnTheNextTick()
    {
        var harness = new Harness();
        harness.Values.Set("InfiniteResources", 1);
        harness.Tick();
        harness.Game.SetResource(harness.Game.YourResources, "requisitions", 0);
        harness.Sockets = [new(true, NetworkEndpoint.TcpListen, 0)];
        Check.Equal(TrainerState.Error, harness.Tick().State, "state");
        Check.Equal(0.0, harness.Game.Resource(harness.Game.YourResources, "requisitions"), "not topped up after hosting");
    }

    public static void TestABuildReadBeforeTheGameWasReadyIsIdentifiedOnRetry()
    {
        var harness = new Harness(new FakeGladius(timestamp: 0x12345678));
        Check.Equal(TrainerState.Error, harness.Tick().State, "unknown header while loading");
        harness.Game.Memory.Poke(FakeGladius.ModuleBase + 0x100 + 8, BitConverter.GetBytes(FakeGladius.Timestamp));
        Check.True(harness.Tick(1).State != TrainerState.Error, "identified once the header is readable");
    }

    public static void TestTheDebugPanelOpensWithAchievementsKeptOn()
    {
        var harness = new Harness();
        harness.Values.Request("OpenDebugPanel");
        harness.Tick();
        Check.Equal(1, harness.DebugPanelOpens, "opens");
        Check.True(harness.AchievementsCallSkippedAtOpen, "disableAchievements call skipped before Ctrl+D");
    }

    public static void TestClosingTheTrainerPutsTheAchievementCheckBack()
    {
        var harness = new Harness();
        harness.Tick();
        Check.True(harness.Game.AchievementsCallSkipped, "skipped while attached");
        harness.Trainer.Restore();
        Check.True(harness.Game.AchievementsCallIntact, "original call restored");
    }

    public static void TestMultiplayerPutsTheAchievementCheckBack()
    {
        var harness = new Harness();
        harness.Tick();
        harness.Sockets = [new(true, NetworkEndpoint.TcpListen, 0)];
        harness.Tick();
        Check.True(harness.Game.AchievementsCallIntact, "original call restored in multiplayer");
    }

    public static void TestUnexpectedBytesAtTheAchievementCallAreLeftAlone()
    {
        var game = new FakeGladius();
        byte[] other = [0x90, 0x90, 0x90, 0x90, 0xc3];
        game.Memory.Poke(FakeGladius.AchievementsCall, other);
        new Harness(game).Tick();
        Check.True(game.Memory.Read(FakeGladius.AchievementsCall, 5).SequenceEqual(other), "not patched");
    }

    public static void TestTheDebugPanelIsNotOpenedOnAnUnknownBuild()
    {
        var harness = new Harness(new FakeGladius(timestamp: 0x12345678));
        harness.Values.Request("OpenDebugPanel");
        harness.Tick();
        Check.Equal(0, harness.DebugPanelOpens, "opens");
    }

    public static void TestMultiplayerSeenOnceKeepsTheTrainerOffUntilGladiusRestarts()
    {
        var harness = new Harness();
        harness.Values.Set("InfiniteResources", 1);
        harness.Sockets = [new(true, NetworkEndpoint.TcpListen, 0)];
        harness.Tick();
        harness.Sockets = SinglePlayerSockets;
        harness.Game.SetResource(harness.Game.YourResources, "requisitions", 0);
        var status = harness.Tick();
        Check.Equal(TrainerState.Error, status.State, "still refused");
        Check.True(status.Detail.Contains("Restart Gladius"), status.Detail);
        Check.Equal(0, harness.Game.Memory.Writes, "writes");
    }

    public static void TestAWorldWhoseControllerIsGoneIsLookedForAgain()
    {
        var harness = new Harness();
        Check.Equal(TrainerState.Active, harness.Tick().State, "active");
        harness.Game.Memory.Poke(harness.Game.World + 0x68, BitConverter.GetBytes(7));
        Check.Equal(TrainerState.Waiting, harness.Tick(6).State, "torn-down world");
    }

    public static void TestAnUnreadableProcessIsNotCalledAnUnsupportedVersion()
    {
        var game = new FakeGladius();
        game.Memory.Poke(FakeGladius.ModuleBase, [0, 0]);
        var status = new Harness(game).Tick();
        Check.Equal(TrainerState.Error, status.State, "state");
        Check.True(status.Detail.Contains("administrator"), status.Detail);
    }

    public static void TestOpenDebugPanelSendsTheKeyOncePerPress()
    {
        var harness = new Harness();
        harness.Values.Request("OpenDebugPanel");
        harness.Tick();
        harness.Tick();
        Check.Equal(1, harness.DebugPanelOpens, "opens");
    }

    const string LobbyConfig = """
        <?xml version="1.0" encoding="utf-8"?>
        <configuration>
        	<entry name="Audio/MasterVolume" value="1.0"/>
        	<entry name="World/Pace" value="2"/>
        	<entry name="World/ResearchCost" value="3"/>
        	<entry name="World/ResearchedTechnologyTier" value="0"/>
        	<entry name="World/StartingResource" value="3"/>
        </configuration>
        """;

    static Harness ClosedGameWithConfig(string config)
    {
        var harness = new Harness { Running = false };
        Directory.CreateDirectory(Path.GetDirectoryName(harness.ConfigPath)!);
        File.WriteAllText(harness.ConfigPath, config);
        return harness;
    }

    public static void TestEasyStartWritesThePresetWhileGladiusIsClosed()
    {
        var harness = ClosedGameWithConfig(LobbyConfig);
        harness.Values.Request("EasyStartRich");
        var status = harness.Tick();
        // lobby scale 0-6: 3 is Medium (100%), 6 is Extremely High (300%)
        string expected = LobbyConfig.Replace("StartingResource\" value=\"3", "StartingResource\" value=\"6");
        Check.Equal(expected, File.ReadAllText(harness.ConfigPath), "only StartingResource changes");
        Check.True(status.Activity?.Contains("Rich start") == true, "note: " + status.Activity);
        Check.True(harness.Tick(seconds: 10).Activity is null, "note fades");
    }

    public static void TestEasyStartHighTechSetsEveryLobbyValue()
    {
        var harness = ClosedGameWithConfig(LobbyConfig.Replace("StartingResource\" value=\"3", "StartingResource\" value=\"6"));
        harness.Values.Request("EasyStartHighTech");
        harness.Tick();
        string text = File.ReadAllText(harness.ConfigPath);
        Check.True(text.Contains("StartingResource\" value=\"3\""), "resources back to Medium");
        Check.True(text.Contains("ResearchedTechnologyTier\" value=\"3\""), "tier 3");
    }

    public static void TestEasyStartIsRefusedWhileGladiusRuns()
    {
        var harness = ClosedGameWithConfig(LobbyConfig);
        harness.Running = true;
        harness.Values.Request("EasyStartRich");
        var status = harness.Tick();
        Check.Equal(LobbyConfig, File.ReadAllText(harness.ConfigPath), "config untouched");
        Check.True(status.Activity?.Contains("Close Gladius") == true, "note: " + status.Activity);
    }

    public static void TestEasyStartIsRefusedWhileTheHubRunsAsAdministrator()
    {
        var harness = ClosedGameWithConfig(LobbyConfig);
        harness.Elevated = true;
        harness.Values.Request("EasyStartRich");
        var status = harness.Tick();
        Check.Equal(LobbyConfig, File.ReadAllText(harness.ConfigPath), "config untouched");
        Check.True(status.Activity?.Contains("administrator") == true, "note: " + status.Activity);
    }

    public static void TestAnUnreadableSocketTableRefusesOnlyUntilItReadsAgain()
    {
        var harness = new Harness { Sockets = null };
        Check.Equal(TrainerState.Error, harness.Tick().State, "unreadable");
        harness.Sockets = SinglePlayerSockets;
        Check.True(harness.Tick().State != TrainerState.Error, "single-player again");
    }

    public static void TestEasyStartIsRefusedForAGladiusThatJustStarted()
    {
        var harness = ClosedGameWithConfig(LobbyConfig);
        harness.Tick();
        harness.Running = true;
        harness.Values.Request("EasyStartRich");
        var status = harness.Tick();
        Check.Equal(LobbyConfig, File.ReadAllText(harness.ConfigPath), "config untouched");
        Check.True(status.Activity?.Contains("Close Gladius") == true, "note: " + status.Activity);
    }

    public static void TestEasyStartReportsAMissingConfig()
    {
        var missing = new Harness { Running = false };
        missing.Values.Request("EasyStartRich");
        Check.True(missing.Tick().Activity?.Contains("Start Gladius once") == true, "no file");

        var partial = ClosedGameWithConfig("<configuration/>");
        partial.Values.Request("EasyStartRich");
        Check.True(partial.Tick().Activity?.Contains("Start Gladius once") == true, "no lobby entries");
        Check.Equal("<configuration/>", File.ReadAllText(partial.ConfigPath), "partial file untouched");
    }

    public static void TestRestoreReleasesTheGame()
    {
        var harness = new Harness();
        harness.Tick();
        harness.Trainer.Restore();
        Check.True(harness.Game.Memory.Closed, "closed");
    }
}
