using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Shapes;
using Hub.Core.Mods;

namespace Hub.App;

/// <summary>A game's mods: install, update or remove each one.</summary>
static class ModsPage
{
    public static FrameworkElement Build(HubSession session, string gameId, FrameworkElement theme, Action changed)
    {
        var page = new StackPanel { MaxWidth = 760, HorizontalAlignment = HorizontalAlignment.Left };
        foreach (var mod in ModCatalog.All.Where(mod => mod.GameId == gameId)) page.Children.Add(Card(session, mod, theme, changed));
        page.Children.Add(new TextBlock
        {
            Style = theme.Style("RowHint"),
            Margin = new Thickness(4, 0, 4, 0),
            Text = "Each download is a fixed GitHub release, checked against the sha256 digest built into this version of the hub before it is used. Uninstall removes exactly the files the hub wrote and puts back any it replaced.",
        });
        return page;
    }

    static Border Card(HubSession session, ModEntry mod, FrameworkElement theme, Action changed)
    {
        var dot = new Ellipse { Width = 8, Height = 8, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        var state = new TextBlock { FontSize = 12, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        var stateRow = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
        DockPanel.SetDock(dot, Dock.Left);
        stateRow.Children.Add(dot);
        stateRow.Children.Add(state);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(20, 0, 0, 0) };

        void ShowState(string text, string dotBrush, bool alert = false)
        {
            state.Text = text;
            state.Foreground = theme.Brush(alert ? "AlertBrush" : "QuietBrush");
            dot.Fill = theme.Brush(dotBrush);
        }

        bool ShowActions()
        {
            actions.Children.Clear();
            bool installed = session.Mods.IsInstalled(mod);
            if (session.IsElevated || session.Mods.IsBusy(mod)) return installed;
            if (installed || session.Mods.HasRecords(mod))
            {
                actions.Children.Add(ActionButton(installed ? "Update" : "Install", installed ? "GlassButton" : "PrimaryButton", () => Run("Downloading and checking...", () => session.Mods.Install(mod))));
                actions.Children.Add(ActionButton("Uninstall", "GlassButton", () => Run("Removing...", () => Task.Run(() => session.Mods.Uninstall(mod)))));
            }
            else actions.Children.Add(ActionButton("Install", "PrimaryButton", () => Run("Downloading and checking...", () => session.Mods.Install(mod))));
            return installed;
        }

        Button ActionButton(string text, string style, Action click)
        {
            var button = new Button { Content = text, Style = theme.Style(style), Margin = new Thickness(8, 0, 0, 0) };
            AutomationProperties.SetName(button, $"{text} {mod.Title}");
            button.Click += (_, _) => click();
            return button;
        }

        // installs run off the UI thread: extracting a package or running an installer takes seconds
        async void Run(string working, Func<Task> work)
        {
            foreach (UIElement button in actions.Children) button.IsEnabled = false;
            ShowState(working, "GoldBrush");
            try { await Task.Run(work); }
            catch (Exception) { } // ModService keeps the reason; the rebuilt page shows it
            changed();
        }

        var text = new StackPanel();
        text.Children.Add(new TextBlock { Text = mod.Title, FontSize = 17, FontWeight = FontWeights.SemiBold });
        text.Children.Add(new TextBlock { Text = mod.Description, Style = theme.Style("RowHint"), FontSize = 13, Margin = new Thickness(0, 4, 0, 0) });
        text.Children.Add(stateRow);
        var layout = new Grid { Margin = new Thickness(16, 14, 16, 14) };
        layout.ColumnDefinitions.Add(new ColumnDefinition());
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        layout.Children.Add(text);
        Grid.SetColumn(actions, 1);
        layout.Children.Add(actions);
        bool installedNow = ShowActions();
        if (session.IsElevated) ShowState("The hub is running as administrator, so it leaves mods alone. Start it normally to change mods.", "RuleBrush");
        else if (session.Mods.IsBusy(mod)) ShowState("Still working on the last change...", "GoldBrush");
        else if (session.Mods.LastError(mod) is { } error) ShowState("Didn't finish: " + error, "AlertBrush", alert: true);
        else ShowState(installedNow ? "Installed" : "Not installed", installedNow ? "SteelBrush" : "RuleBrush");
        return new Border { Style = theme.Style("Card"), Child = layout };
    }
}
