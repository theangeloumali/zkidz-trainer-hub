using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Hub.App;
using Hub.Core;
using Hub.Core.Mods;
using Trainers.CoH3;
using Trainers.Dow4;
using Trainers.Gladius;
using Trainers.Rotr;

// Draws the hub's pages to PNG without showing a window, so the UI can be checked while a game has the screen.
// Usage: Hub.Render <output folder> [width] [height]
static class RenderProgram
{
    /// <summary>A real trainer's definitions with a fixed status; it never touches a game.</summary>
    sealed class Showcase(ITrainer real, TrainerStatus status) : ITrainer
    {
        public string GameId => real.GameId;
        public bool NeedsElevation => real.NeedsElevation;
        public IReadOnlyList<CheatDefinition> Definitions => real.Definitions;
        public TrainerStatus Tick(CheatValues values) => status;
        public void Restore() { }
    }

    [STAThread]
    static void Main(string[] args)
    {
        string output = args[0];
        int width = args.Length > 1 ? int.Parse(args[1]) : 1100, height = args.Length > 2 ? int.Parse(args[2]) : 720;
        Directory.CreateDirectory(output);
        string scratch = Path.Combine(Path.GetTempPath(), "hub-render-" + Guid.NewGuid().ToString("N"));
        var app = new Application();
        var releases = new ReleaseClient(new HttpClient());
        var session = new HubSession(
        [
            new Showcase(new Dow4Trainer(() => false), new TrainerStatus(TrainerState.Active, "Applied to your army (slot 1). Next rescan in 64 s.", "Finished instantly: 12 units · 4 buildings · 3 research · 2 upgrades")),
            new Showcase(new Coh3Trainer(), new TrainerStatus(TrainerState.Waiting, "Start Company of Heroes 3 with Play, then load a battle.")),
            new Showcase(new RotrHubTrainer((out string failure) => { failure = "no game"; return null; }), new TrainerStatus(TrainerState.Waiting, "Start the game.")),
            new Showcase(new GladiusTrainer(), new TrainerStatus(TrainerState.Active, "In a single-player game. Only your faction is changed; the AI plays by the normal rules.", "Your units: 4")),
        ], new Settings(Path.Combine(scratch, "settings.json")), releases, new ModService(releases, scratch, (_, _, _) => 0), SteamLibrary.Detect(), isElevated: false);
        session.Start();
        var window = new MainWindow(session, null);
        Thread.Sleep(600);
        Flush();
        // laid out off-screen: the window itself is never shown
        var root = (FrameworkElement)window.Content;
        window.Content = null;
        string[] trainers = ["dow4", "coh3", "rotr", "gladius"], modGames = ["gladius", "humankind", "civ7", "el2"];
        foreach (var key in trainers.Select(id => new MainWindow.NavKey(id, false)).Concat(modGames.Select(id => new MainWindow.NavKey(id, true))))
        {
            window.Select(key);
            Save(root, width, height, Path.Combine(output, $"{(key.IsMods ? "mods-" : "")}{key.GameId}-{width}x{height}.png"));
        }
        window.Select(new MainWindow.NavKey("dow4", false));
        window.Scroller.ScrollToEnd();
        Save(root, width, height, Path.Combine(output, $"dow4-end-{width}x{height}.png"));
        session.Shutdown();
        if (Directory.Exists(scratch)) Directory.Delete(scratch, recursive: true);
        app.Shutdown();
    }

    static void Flush() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    static void Save(FrameworkElement root, int width, int height, string path)
    {
        // twice: the first pass can switch the cheat columns, which needs a second layout
        for (int pass = 0; pass < 2; pass++)
        {
            root.Measure(new Size(width, height));
            root.Arrange(new Rect(0, 0, width, height));
            root.UpdateLayout();
            Flush();
        }
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(root);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
    }
}
