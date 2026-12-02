using Hub.Core;
using Trainers.CoH3;

namespace Hub.Tests;

public static class Coh3TrainerTests
{
    public static void TestDefaultsMatchTheStandaloneApp()
    {
        var trainer = new Coh3Trainer(Path.Combine(TempFolder.Create(), "warnings.log"));
        var options = Coh3Trainer.ToOptions(CheatValues.FromDefaults(trainer.Definitions));
        Check.True(options.InfiniteResources && options.InstantTrain && options.InstantBuild && options.InstantResearch && options.NoUpkeep, "on by default");
        Check.True(!options.RaisePopCap, "pop cap off");
        Check.Equal(999999, options.ResourceAmount, "amount");
        Check.Equal(500, options.PopCap, "pop cap");
    }

    public static void TestWithoutTheGameItAsksToLaunchIt()
    {
        var trainer = new Coh3Trainer(Path.Combine(TempFolder.Create(), "warnings.log"), isRunning: () => false);
        var status = trainer.Tick(CheatValues.FromDefaults(trainer.Definitions));
        Check.Equal(TrainerState.Waiting, status.State, "state");
        Check.True(status.Detail.Contains("Launch"), status.Detail);
    }

    public static void TestAMapLoadedInDevModeIsAutoAppliedOnceAfterTheDelay()
    {
        string log = Path.Combine(TempFolder.Create(), "warnings.log");
        File.WriteAllLines(log, ["RUN-OPTIONS [-dev]", "GAME -- Scenario: data:scenarios\\missions\\italy\\anzio", "GameApp::SetState : new (Game) old (LoadingGame)"]);
        var sent = new List<List<string>>();
        var clock = new DateTime(2026, 12, 2, 12, 0, 0);
        var trainer = new Coh3Trainer(log, isRunning: () => true, send: lines => { sent.Add(lines); return true; }, now: () => clock);
        var values = CheatValues.FromDefaults(trainer.Definitions);

        Check.Equal(TrainerState.Active, trainer.Tick(values).State, "in a battle");
        Check.Equal(0, sent.Count, "waits for the map's own scripts");
        clock = clock.AddSeconds(5);
        trainer.Tick(values);
        Check.Equal(1, sent.Count, "applied after the delay");
        Check.True(sent[0].Any(line => line.Contains("production_speed_player_modifier")), "sends the cheat script");
        clock = clock.AddSeconds(5);
        trainer.Tick(values);
        Check.Equal(1, sent.Count, "only once per map");
    }

    public static void TestAutoApplyFiresAgainAfterTheGameIsRelaunched()
    {
        string log = Path.Combine(TempFolder.Create(), "warnings.log");
        const string Battle = "GAME -- Scenario: data:scenarios\\missions\\italy\\anzio", InGame = "GameApp::SetState : new (Game) old (LoadingGame)";
        File.WriteAllLines(log, ["RUN-OPTIONS [-dev]", Battle, InGame, "GameApp::SetState : new (FrontEnd) old (Game)", InGame]);
        var sent = new List<List<string>>();
        var clock = new DateTime(2026, 12, 2, 12, 0, 0);
        var trainer = new Coh3Trainer(log, isRunning: () => true, send: lines => { sent.Add(lines); return true; }, now: () => clock);
        var values = CheatValues.FromDefaults(trainer.Definitions);
        trainer.Tick(values);
        clock = clock.AddSeconds(5);
        trainer.Tick(values);
        File.WriteAllLines(log, ["RUN-OPTIONS [-dev]", Battle, InGame]); // the game rewrites its log on launch
        trainer.Tick(values);
        clock = clock.AddSeconds(5);
        trainer.Tick(values);
        Check.Equal(2, sent.Count, "applied in the first battle after the relaunch");
    }

    public static void TestAnElevatedHubWontLaunchTheGame()
    {
        var trainer = new Coh3Trainer(Path.Combine(TempFolder.Create(), "warnings.log"), isRunning: () => false, isElevated: () => true);
        var values = CheatValues.FromDefaults(trainer.Definitions);
        values.Request("Launch");
        Check.True(trainer.Tick(values).Activity!.Contains("administrator"), "refused with the reason");
    }

    public static void TestCampaignButtonsOnlySendOnTheCampaignMap()
    {
        string log = Path.Combine(TempFolder.Create(), "warnings.log");
        File.WriteAllLines(log, ["RUN-OPTIONS [-dev]", "GAME -- Scenario: data:scenarios\\missions\\italy\\anzio", "GameApp::SetState : new (Game) old (LoadingGame)"]);
        var sent = new List<List<string>>();
        var trainer = new Coh3Trainer(log, isRunning: () => true, send: lines => { sent.Add(lines); return true; });
        var values = CheatValues.FromDefaults(trainer.Definitions);
        values.Set("AutoApply", 0);
        values.Request("RefillCampaign");
        var status = trainer.Tick(values);
        Check.Equal(0, sent.Count, "not sent in a battle");
        Check.True(status.Activity!.Contains("campaign map"), status.Activity);
    }
}
