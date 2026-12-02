using Trainers.CoH3;

namespace Hub.Tests;

public static class Coh3GameLogTests {
  // Lines copied from a real warnings.log (CoH3 v3.0.4.52755, launched with -dev).
  const string DevRunOptions = "RUN-OPTIONS [-dev]";
  const string PlainRunOptions = "RUN-OPTIONS [-print_turn_action_log_continuously -turn_soft_lock_detection_seconds 60]";
  const string MenuScenario = "(I) [11:46:33.259] [000009056]: GAME -- Scenario: data:scenarios\\frontend\\showcase\\italy\\showcase_italy";
  const string CampaignScenario = "(I) [12:01:10.000] [000009056]: GAME -- Scenario: data:scenarios\\campaign\\italy\\italy";
  const string MissionScenario = "(I) [12:20:00.000] [000009056]: GAME -- Scenario: data:scenarios\\missions\\italy\\major\\anzio\\anzio_invasion\\anzio_invasion";
  const string GameStarted = "(I) [11:46:45.160] [000009056]: GameApp::SetState : new (Game) old (LoadingGame)";
  const string GameUnloading = "(I) [11:47:38.205] [000009056]: GameApp::SetState : new (UnloadingGame) old (Game)";

  static GameLogState Feed(params string[] lines) {
    var state = new GameLogState();
    foreach (var line in lines) GameLog.Read(state, line);
    return state;
  }

  public static void TestDevModeComesFromTheRunOptionsLine() {
    Check.True(Feed(DevRunOptions).DevMode, "-dev seen");
    Check.True(!Feed(PlainRunOptions).DevMode, "no -dev");
  }

  public static void TestScenarioPathIsCaptured() {
    Check.Equal("data:scenarios\\campaign\\italy\\italy", Feed(CampaignScenario).Scenario, "scenario");
  }

  public static void TestAMapCountsAsStartedOnlyOnceTheGameStateIsGame() {
    Check.True(!Feed(CampaignScenario).InGame, "loading is not in game");
    var state = Feed(CampaignScenario, GameStarted);
    Check.True(state.InGame, "in game");
    Check.Equal(1, state.GameStarts, "one start");
    Check.True(!Feed(CampaignScenario, GameStarted, GameUnloading).InGame, "unloading leaves the game");
  }

  public static void TestTheMainMenuBackdropIsNotPlayable() {
    Check.True(!Feed(MenuScenario, GameStarted).IsPlayable, "menu backdrop");
    Check.True(Feed(MissionScenario, GameStarted).IsPlayable, "a mission is playable");
  }

  public static void TestTheCampaignMapIsRecognisedSeparatelyFromItsBattles() {
    Check.True(Feed(CampaignScenario, GameStarted).IsCampaignMap, "campaign map");
    Check.True(!Feed(MissionScenario, GameStarted).IsCampaignMap, "a mission is a battle");
  }
}
