using Hub.Core;
using RotrTrainer.Core;
using RotrTrainer.Core.Features;
using HubStatus = Hub.Core.TrainerStatus;

namespace Trainers.Rotr;

/// <summary>C&amp;C Zero Hour: Rise of the Reds, the RoTR Trainer engine behind the hub's trainer contract.</summary>
public sealed class RotrHubTrainer : ITrainer
{
    readonly TrainerEngine engine;

    public RotrHubTrainer() : this(AttachToGame) { }

    public RotrHubTrainer(GameAttacher attach)
    {
        // same set and order as the standalone trainer (code patches stay out: they black out the picture)
        Features = [new MoneyFloor(), new GeneralPoints(), new FastBuild(), new FreeBuild(), new PowerBonus(), new SharedPowerCooldown()];
        engine = new TrainerEngine(Features, attach, NetworkEndpoints.OwnsAny);
        Definitions =
        [
            new ActionCheat("Arm", "Arm for this match", "Cheats apply only while armed. Each new match, load or rewind starts disarmed again.", "Match", "Arm / Disarm"),
            .. Features.Select(feature => new ToggleCheat(feature.GetType().Name, feature.Name, feature.Description, "Cheats", feature.Enabled)),
        ];
    }

    public IReadOnlyList<IFeature> Features { get; }
    public string GameId => "rotr";
    public bool NeedsElevation => true;
    public int TickMilliseconds => 100; // the standalone trainer's tick
    public IReadOnlyList<CheatDefinition> Definitions { get; }

    public HubStatus Tick(CheatValues values)
    {
        foreach (var feature in Features) feature.Enabled = values.IsOn(feature.GetType().Name);
        if (values.TakeRequest("Arm"))
        {
            if (engine.Status.IsArmed) engine.Disarm();
            else engine.Arm();
        }
        engine.Tick();
        var display = TrainerDisplay.From(engine.Status);
        var state = !engine.Status.IsAttached ? Hub.Core.TrainerState.Waiting
            : engine.Status.BuildName is null ? Hub.Core.TrainerState.Error
            : display.IsArmed ? Hub.Core.TrainerState.Active
            : Hub.Core.TrainerState.Waiting;
        return new HubStatus(state, display.StateDetail, $"{display.StateWord} · Money {display.Money} · General points {display.GeneralPoints} · Rank {display.Rank}");
    }

    public void Restore() => engine.Disarm();

    static AttachedGame? AttachToGame(out string failure)
    {
        var memory = Win32ProcessMemory.TryAttach(allowSuspend: false, out failure);
        return memory is null ? null : new AttachedGame(memory, memory.ExePath, memory.ProcessId, memory.StartTimeUtc);
    }
}
