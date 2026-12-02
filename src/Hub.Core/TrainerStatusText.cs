namespace Hub.Core;

public enum StatusTone { Idle, Live, Busy, Alert }

public static class TrainerStatusText
{
    /// <summary>The sidebar's few words and colour for a trainer; the page shows the full detail.</summary>
    public static (string Text, StatusTone Tone) Describe(TrainerStatus? status, bool elevationMissing) => elevationMissing
        ? ("Needs administrator", StatusTone.Alert)
        : status?.State switch
        {
            TrainerState.Active => ("Active", StatusTone.Live),
            TrainerState.Waiting => ("Waiting for the game", StatusTone.Idle),
            TrainerState.Scanning => ("Scanning", StatusTone.Busy),
            TrainerState.Error => ("Needs attention", StatusTone.Alert),
            _ => ("Starting", StatusTone.Idle),
        };
}
