using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Net.Http;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Hub.Core;
using Hub.Core.Mods;

namespace Hub.App;

public partial class MainWindow : Window
{
    const string ReleasesPage = "https://github.com/" + UpdateCheck.Owner + "/" + UpdateCheck.Repo + "/releases/latest";
    static readonly Color GlassTint = Color.FromArgb(0xB3, 0x0C, 0x11, 0x17);

    readonly HubSession session;
    readonly Dictionary<NavKey, NavEntry> nav = [];
    readonly Dictionary<string, (BitmapImage? Hero, BitmapImage? Logo)> art = []; // decoded once per game, not per click
    readonly TrayIcon tray;
    NavKey selected;

    sealed record NavEntry(RadioButton Button, TextBlock Subtitle, Ellipse Dot);

    /// <summary>A game's trainer page, or its mods page.</summary>
    internal readonly record struct NavKey(string GameId, bool IsMods);

    public MainWindow(HubSession session, string? openGameId)
    {
        this.session = session;
        InitializeComponent();
        foreach (var trainer in session.Trainers) AddNav(TrainerNav, new(trainer.GameId, false), trainer.DisplayName);
        foreach (string gameId in session.ModGames) AddNav(ModNav, new(gameId, true), GameCatalog.Get(gameId).DisplayName);
        foreach (var key in nav.Keys) RefreshNav(key);

        var version = typeof(MainWindow).Assembly.GetName().Version ?? new Version(1, 0, 0);
        VersionButton.Content = $"v{version.ToString(3)}";
        VersionButton.Click += (_, _) => OpenReleasesPage();
        session.StatusChanged += gameId => Dispatcher.BeginInvoke(() => Refresh(new NavKey(gameId, false)));

        tray = new TrayIcon(Application.GetResourceStream(new Uri("pack://application:,,,/ZKidzTrainerHub;component/Assets/app.ico")).Stream, ShowFromTray, Close);
        TrayButton.Click += (_, _) => { Hide(); tray.Show(); };
        CloseButton.Click += (_, _) => Close();
        Hero.MouseLeftButtonDown += DragWindow;
        Brand.MouseLeftButtonDown += DragWindow;
        SourceInitialized += (_, _) => { if (GlassBackdrop.TryApply(this)) Tint.Color = GlassTint; };
        Loaded += async (_, _) => await ShowUpdate(version);

        // a game id opens its trainer, or its mods page when it has no trainer
        NavKey trainerPage = new(openGameId ?? "", false), modsPage = new(openGameId ?? "", true);
        Select(nav.ContainsKey(trainerPage) ? trainerPage : nav.ContainsKey(modsPage) ? modsPage : new NavKey(session.Trainers[0].GameId, false));
    }

    internal void Select(NavKey key)
    {
        selected = key;
        nav[key].Button.IsChecked = true;
        var (gameId, trainer) = (key.GameId, TrainerOf(key));
        ShowArt(GameCatalog.Get(gameId));
        Pill.Visibility = trainer is null ? Visibility.Collapsed : Visibility.Visible;
        Page.Content = trainer is null
            ? ModsPage.Build(session, gameId, Root, () => ModsChanged(key))
            : new GamePage(session, trainer, Root).Build(session.ElevationMissing(trainer) ? () => RestartElevated(gameId) : null);
        Scroller.ScrollToTop();
        Refresh(key);
    }

    ITrainer? TrainerOf(NavKey key) => key.IsMods ? null : session.TrainerFor(key.GameId);

    void AddNav(Panel panel, NavKey key, string title)
    {
        var titleText = new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
        var subtitle = new TextBlock { FontSize = 12, Foreground = Root.Brush("QuietBrush"), TextTrimming = TextTrimming.CharacterEllipsis };
        var dot = new Ellipse { Width = 8, Height = 8, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 2, 0) };
        var text = new StackPanel();
        text.Children.Add(titleText);
        text.Children.Add(subtitle);
        var content = new DockPanel();
        DockPanel.SetDock(dot, Dock.Right);
        content.Children.Add(dot);
        content.Children.Add(text);
        var button = new RadioButton { Style = Root.Style("NavItem"), GroupName = "games", Content = content };
        AutomationProperties.SetName(button, title);
        button.Checked += (_, _) => { if (selected != key) Select(key); };
        panel.Children.Add(button);
        nav[key] = new NavEntry(button, subtitle, dot);
    }

    void Refresh(NavKey key)
    {
        RefreshNav(key);
        if (key != selected) return;
        var (gameId, trainer) = (key.GameId, TrainerOf(key));
        if (trainer is null)
        {
            Detail.Text = ModsDetail(GameCatalog.Get(gameId));
            Detail.Visibility = Visibility.Visible;
            Activity.Visibility = Visibility.Collapsed;
            return;
        }
        var status = session.Status(gameId);
        bool elevationMissing = session.ElevationMissing(trainer);
        (PillText.Text, var tone) = TrainerStatusText.Describe(status, elevationMissing);
        PillDot.Fill = ToneBrush(tone);
        // the administrator card on the page already explains a missing elevation
        Detail.Text = elevationMissing ? "" : status?.Detail ?? "Starting...";
        Detail.Visibility = Detail.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        Activity.Text = elevationMissing ? "" : status?.Activity ?? "";
        Activity.Visibility = Activity.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    // the card that started a change may have been rebuilt since, so show the outcome on a fresh page
    void ModsChanged(NavKey key)
    {
        RefreshNav(key);
        if (key == selected) Select(key);
    }

    void RefreshNav(NavKey key)
    {
        var entry = nav[key];
        var (gameId, trainer) = (key.GameId, TrainerOf(key));
        if (trainer is not null)
        {
            (entry.Subtitle.Text, var tone) = TrainerStatusText.Describe(session.Status(gameId), session.ElevationMissing(trainer));
            entry.Dot.Fill = ToneBrush(tone);
            return;
        }
        var mods = ModCatalog.All.Where(mod => mod.GameId == gameId).ToList();
        entry.Subtitle.Text = session.Mods.InstalledSummary(mods);
        entry.Dot.Fill = Root.Brush(mods.Any(session.Mods.IsInstalled) ? "SteelBrush" : "RuleBrush");
    }

    Brush ToneBrush(StatusTone tone) => Root.Brush(tone switch
    {
        StatusTone.Live => "GoldBrush",
        StatusTone.Busy => "SteelBrush",
        StatusTone.Alert => "AlertBrush",
        _ => "QuietBrush",
    });

    string ModsDetail(GameEntry game)
    {
        string? folder = game.SteamAppId is { } appId ? session.Steam?.FindInstallFolder(appId) : null;
        return folder is null
            ? $"{game.DisplayName} was not found in your Steam library. Install it first."
            : $"Found in {folder}. Close the game before installing.";
    }

    // Steam's own hero and logo art when it is on this PC; otherwise the title on a plain tile
    void ShowArt(GameEntry game)
    {
        if (!art.TryGetValue(game.Id, out var images))
        {
            BitmapImage? Art(string fileName, int decodeWidth) =>
                game.SteamAppId is { } appId && session.Steam?.FindLibraryArt(appId, fileName) is { } path ? Load(path, decodeWidth) : null;
            art[game.Id] = images = (Art("library_hero.jpg", 1920), Art("logo.png", 640));
        }
        HeroArt.Source = images.Hero;
        HeroLogo.Source = images.Logo;
        HeroLogo.Visibility = images.Logo is null ? Visibility.Collapsed : Visibility.Visible;
        AutomationProperties.SetName(HeroLogo, game.DisplayName);
        HeroTitle.Text = game.DisplayName;
        HeroTitle.Visibility = images.Logo is null ? Visibility.Visible : Visibility.Collapsed;
    }

    static BitmapImage? Load(string path, int decodeWidth)
    {
        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.UriSource = new Uri(path);
            image.DecodePixelWidth = decodeWidth;
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception error) when (error is IOException or NotSupportedException) { return null; } // unreadable cache file: plain tile
    }

    async Task ShowUpdate(Version current)
    {
        try
        {
            string latest = await session.Releases.LatestTag(UpdateCheck.Owner, UpdateCheck.Repo);
            if (UpdateCheck.IsNewer(latest, current)) VersionButton.Content = $"Update available: {latest}";
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or KeyNotFoundException) { } // offline or no release yet: stay quiet
    }

    // An elevated hub would start the browser as administrator, through per-user registry keys any program can change.
    void OpenReleasesPage()
    {
        if (!session.IsElevated)
        {
            Process.Start(new ProcessStartInfo(ReleasesPage) { UseShellExecute = true });
            return;
        }
        // another app holding the clipboard throws, and a crash here would skip the game's restore
        try
        {
            Clipboard.SetText(ReleasesPage);
            VersionButton.Content = "Link copied";
        }
        catch (COMException) { VersionButton.Content = "github.com/" + UpdateCheck.Owner + "/" + UpdateCheck.Repo; }
    }

    void RestartElevated(string gameId)
    {
        try
        {
            Process.Start(new ProcessStartInfo(Environment.ProcessPath!, $"{Program.OpenFlag} {gameId}") { UseShellExecute = true, Verb = "runas" });
            Close();
        }
        catch (Win32Exception) { } // the UAC prompt was declined: keep running as before
    }

    void DragWindow(object sender, MouseButtonEventArgs click)
    {
        if (click.OriginalSource is DependencyObject source && FindButton(source)) return;
        if (click.ClickCount == 2) WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        else DragMove();
    }

    static bool FindButton(DependencyObject element)
    {
        for (DependencyObject? current = element; current is not null; current = VisualTreeHelper.GetParent(current))
            if (current is ButtonBase) return true;
        return false;
    }

    void ShowFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
        tray.Hide();
    }

    protected override void OnClosed(EventArgs closed)
    {
        tray.Dispose();
        session.Shutdown();
        base.OnClosed(closed);
    }
}
