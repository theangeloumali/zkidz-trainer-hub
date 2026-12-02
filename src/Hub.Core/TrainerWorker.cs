namespace Hub.Core;

/// <summary>Drives one trainer on a background thread every tick until stopped, then restores the game there.</summary>
public sealed class TrainerWorker(ITrainer trainer, CheatValues values, int? tickMilliseconds = null)
{
    volatile bool stopping;
    Thread? thread;

    public event Action<TrainerStatus>? StatusChanged;

    public void Start()
    {
        thread = new Thread(Run) { IsBackground = true, Name = trainer.GameId + " trainer" };
        thread.Start();
    }

    public void StopAndRestore()
    {
        stopping = true;
        if (thread is null) RestoreGame();
        else thread.Join(); // exiting first would kill the restore and leave the cheats in the game
    }

    void Run()
    {
        while (!stopping)
        {
            TrainerStatus status;
            try { status = trainer.Tick(values); }
            catch (Exception error) { status = new TrainerStatus(TrainerState.Error, "Lost the game data (" + error.Message + "). Retrying..."); }
            StatusChanged?.Invoke(status);
            if (!stopping) Thread.Sleep(tickMilliseconds ?? trainer.TickMilliseconds);
        }
        RestoreGame(); // on this thread, so it never runs beside a tick
    }

    void RestoreGame()
    {
        try { trainer.Restore(); }
        catch (Exception error) { StatusChanged?.Invoke(new TrainerStatus(TrainerState.Error, "Couldn't restore the game: " + error.Message)); }
    }
}
