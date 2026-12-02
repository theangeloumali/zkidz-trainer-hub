using Hub.Core;

namespace Hub.Tests;

public static class TrainerWorkerTests
{
    sealed class RecordingTrainer : ITrainer
    {
        public int Ticks, Restores;
        public string? RestoreThread;
        public bool Throw;
        public string GameId => "fake";
        public string DisplayName => "Fake";
        public bool NeedsElevation => false;
        public IReadOnlyList<CheatDefinition> Definitions { get; } = [new ToggleCheat("God", "God mode", "", "Army", false)];
        public TrainerStatus Tick(CheatValues values)
        {
            Ticks++;
            if (Throw) throw new InvalidOperationException("boom");
            return new TrainerStatus(TrainerState.Active, "ok");
        }
        public void Restore() { Restores++; RestoreThread = Thread.CurrentThread.Name; }
    }

    public static void TestStopRestoresTheGameOnce()
    {
        var trainer = new RecordingTrainer();
        var worker = new TrainerWorker(trainer, CheatValues.FromDefaults(trainer.Definitions), tickMilliseconds: 10);
        worker.Start();
        SpinWait.SpinUntil(() => trainer.Ticks > 2, 2000);
        worker.StopAndRestore();
        Check.True(trainer.Ticks > 2, "worker ticked");
        Check.Equal(1, trainer.Restores, "restores");
    }

    public static void TestRestoreRunsOnTheWorkerAfterItsLastTick()
    {
        var trainer = new RecordingTrainer();
        var worker = new TrainerWorker(trainer, CheatValues.FromDefaults(trainer.Definitions), tickMilliseconds: 10);
        worker.Start();
        SpinWait.SpinUntil(() => trainer.Ticks > 0, 2000);
        worker.StopAndRestore();
        Check.Equal("fake trainer", trainer.RestoreThread, "never beside a tick still running");
        Check.Equal(1, trainer.Restores, "restored before StopAndRestore returns");
    }

    public static void TestATickThatThrowsIsReportedAndTheWorkerKeepsGoing()
    {
        var trainer = new RecordingTrainer { Throw = true };
        TrainerStatus? last = null;
        var worker = new TrainerWorker(trainer, CheatValues.FromDefaults(trainer.Definitions), tickMilliseconds: 10);
        worker.StatusChanged += status => last = status;
        worker.Start();
        SpinWait.SpinUntil(() => trainer.Ticks > 2, 2000);
        worker.StopAndRestore();
        Check.True(trainer.Ticks > 2, "kept ticking after a failure");
        Check.Equal(TrainerState.Error, last!.State, "reported state");
    }

    public static void TestValuesStartFromDefinitionDefaultsAndActionsFireOnce()
    {
        CheatDefinition[] definitions =
        [
            new ToggleCheat("Train", "Instant training", "", "Speed", true),
            new SliderCheat("Damage", "Damage", "", "Army", 1, 10, 0.5, 1, "×"),
            new ActionCheat("ResetPop", "Reset population", "", "Army", "Reset"),
        ];
        var values = CheatValues.FromDefaults(definitions);
        Check.True(values.IsOn("Train"), "toggle default");
        Check.Equal(1.0, values.Value("Damage"), "slider default");
        values.Request("ResetPop");
        Check.True(values.TakeRequest("ResetPop"), "first take");
        Check.True(!values.TakeRequest("ResetPop"), "second take");
    }
}
