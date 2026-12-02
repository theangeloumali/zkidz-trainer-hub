namespace Hub.Core;

/// <summary>One cheat as the UI shows it; the UI is built from these, so games need no XAML of their own.</summary>
public abstract record CheatDefinition(string Id, string Title, string Hint, string Group);

public sealed record ToggleCheat(string Id, string Title, string Hint, string Group, bool Default)
    : CheatDefinition(Id, Title, Hint, Group);

public sealed record SliderCheat(string Id, string Title, string Hint, string Group, double Min, double Max, double Step, double Default, string Unit)
    : CheatDefinition(Id, Title, Hint, Group);

public sealed record ActionCheat(string Id, string Title, string Hint, string Group, string ButtonText)
    : CheatDefinition(Id, Title, Hint, Group);

public enum TrainerState { Waiting, Scanning, Active, Error }

public sealed record TrainerStatus(TrainerState State, string Detail, string? Activity = null);

public interface ITrainer
{
    string GameId { get; }
    string DisplayName => GameCatalog.Get(GameId).DisplayName;
    bool NeedsElevation { get; }
    int TickMilliseconds => 250;
    IReadOnlyList<CheatDefinition> Definitions { get; }

    /// <summary>Attaches when needed and applies the values; called every tick on the worker thread.</summary>
    TrainerStatus Tick(CheatValues values);

    /// <summary>Puts the game back to normal; called once when the trainer stops.</summary>
    void Restore();
}
