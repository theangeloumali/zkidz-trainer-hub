using Hub.Core;
using RotrTrainer.Core;
using Trainers.Rotr;

namespace Hub.Tests;

public static class RotrHubTrainerTests
{
    static RotrHubTrainer NoGame() => new((out string failure) => { failure = "no game running"; return null; });

    public static void TestEveryFeatureIsASwitchAndArmingIsAButton()
    {
        var trainer = NoGame();
        Check.Equal(6, trainer.Definitions.OfType<ToggleCheat>().Count(), "feature switches");
        Check.True(trainer.Definitions.OfType<ActionCheat>().Any(action => action.Id == "Arm"), "arm button");
        Check.True(trainer.NeedsElevation, "needs administrator");
    }

    public static void TestWithoutTheGameItWaitsAndAsksToStartIt()
    {
        var trainer = NoGame();
        var status = trainer.Tick(CheatValues.FromDefaults(trainer.Definitions));
        Check.Equal(Hub.Core.TrainerState.Waiting, status.State, "state");
        Check.True(status.Detail.Contains("Start the game"), status.Detail);
    }

    public static void TestSwitchesReachTheFeatures()
    {
        var trainer = NoGame();
        var values = CheatValues.FromDefaults(trainer.Definitions);
        foreach (var toggle in trainer.Definitions.OfType<ToggleCheat>()) values.Set(toggle.Id, 0);
        trainer.Tick(values);
        Check.True(trainer.Features.All(feature => !feature.Enabled), "all off");
        values.Set(trainer.Definitions.OfType<ToggleCheat>().First().Id, 1);
        trainer.Tick(values);
        Check.True(trainer.Features[0].Enabled, "first on");
    }
}
