using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using Hub.Core;

namespace Hub.App;

/// <summary>A trainer's page, built from its cheat definitions, so no game needs XAML of its own.</summary>
sealed class GamePage(HubSession session, ITrainer trainer, FrameworkElement theme)
{
    const double TwoColumnMinWidth = 700;
    readonly string gameId = trainer.GameId;

    public FrameworkElement Build(Action? restartElevated)
    {
        var page = new StackPanel();
        if (restartElevated is not null) page.Children.Add(ElevationCard(restartElevated));
        var columns = CheatLayout.Columns(trainer.Definitions, 2).Select(Column).ToList();
        page.Children.Add(Responsive(columns));
        return page;
    }

    Style Style(string key) => theme.Style(key);

    // two columns when there is room, otherwise the second column follows the first
    static Grid Responsive(IReadOnlyList<FrameworkElement> columns)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        foreach (var column in columns) grid.Children.Add(column);
        void Arrange(bool twoColumns)
        {
            for (int index = 0; index < columns.Count; index++)
            {
                bool side = twoColumns && index == 1;
                Grid.SetColumn(columns[index], side ? 2 : 0);
                Grid.SetColumnSpan(columns[index], twoColumns && columns.Count > 1 ? 1 : 3);
                Grid.SetRow(columns[index], twoColumns ? 0 : index);
            }
        }
        Arrange(twoColumns: true);
        grid.SizeChanged += (_, change) => Arrange(change.NewSize.Width >= TwoColumnMinWidth);
        return grid;
    }

    StackPanel Column(IReadOnlyList<CheatGroup> groups)
    {
        var column = new StackPanel();
        foreach (var group in groups)
        {
            column.Children.Add(new TextBlock { Text = group.Name.ToUpperInvariant(), Style = Style("SectionLabel") });
            var rows = new StackPanel();
            foreach (var cheat in group.Cheats) rows.Children.Add(Row(cheat));
            column.Children.Add(new Border { Style = Style("Card"), Child = rows });
        }
        return column;
    }

    FrameworkElement Row(CheatDefinition cheat) => cheat switch
    {
        ToggleCheat toggle => Toggle(toggle),
        SliderCheat slider => Slider(slider),
        ActionCheat action => Action(action),
        _ => throw new ArgumentOutOfRangeException(nameof(cheat), cheat.GetType().Name),
    };

    StackPanel Labels(string title, string hint)
    {
        var labels = new StackPanel();
        labels.Children.Add(new TextBlock { Text = title, Style = Style("RowTitle") });
        if (hint.Length > 0) labels.Children.Add(new TextBlock { Text = hint, Style = Style("RowHint") });
        return labels;
    }

    CheckBox Toggle(ToggleCheat toggle)
    {
        var box = new CheckBox { Style = Style("SwitchRow"), IsChecked = session.IsOn(gameId, toggle.Id), Content = Labels(toggle.Title, toggle.Hint) };
        AutomationProperties.SetName(box, toggle.Title);
        box.Checked += (_, _) => session.SetValue(gameId, toggle.Id, 1);
        box.Unchecked += (_, _) => session.SetValue(gameId, toggle.Id, 0);
        return box;
    }

    StackPanel Slider(SliderCheat cheat)
    {
        var readout = new TextBlock { Style = Style("Readout") };
        var slider = new Slider
        {
            Style = Style("GlassSlider"),
            Minimum = cheat.Min,
            Maximum = cheat.Max,
            TickFrequency = cheat.Step,
            SmallChange = cheat.Step,
            LargeChange = cheat.Step,
            Value = session.Value(gameId, cheat.Id),
        };
        AutomationProperties.SetName(slider, cheat.Title);
        readout.Text = Format(slider.Value, cheat.Unit);
        slider.ValueChanged += (_, change) =>
        {
            readout.Text = Format(change.NewValue, cheat.Unit);
            session.SetValue(gameId, cheat.Id, change.NewValue);
        };
        var header = new Grid { Margin = new Thickness(0, 0, 0, 4) };
        header.Children.Add(Labels(cheat.Title, cheat.Hint));
        header.Children.Add(readout);
        readout.VerticalAlignment = VerticalAlignment.Top;
        var panel = new StackPanel { Margin = new Thickness(12, 8, 12, 10) };
        panel.Children.Add(header);
        panel.Children.Add(slider);
        return panel;
    }

    static string Format(double value, string unit) => value.ToString("#,0.##", CultureInfo.CurrentCulture) + unit;

    Grid Action(ActionCheat action)
    {
        var button = new Button { Style = Style("GlassButton"), Content = action.ButtonText, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(button, action.Title);
        button.Click += (_, _) =>
        {
            session.Request(gameId, action.Id);
            Acknowledge(button, action.ButtonText);
        };
        return LabelledButton(action.Title, action.Hint, button);
    }

    // the request is applied on the next tick; the button says so instead of looking ignored
    static void Acknowledge(Button button, string text)
    {
        button.Content = "Sent";
        button.IsEnabled = false;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.2) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            button.Content = text;
            button.IsEnabled = true;
        };
        timer.Start();
    }

    Grid LabelledButton(string title, string hint, Button button)
    {
        var grid = new Grid { Margin = new Thickness(12, 10, 12, 10) };
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var labels = Labels(title, hint);
        labels.Margin = new Thickness(0, 0, 14, 0);
        labels.VerticalAlignment = VerticalAlignment.Center;
        grid.Children.Add(labels);
        Grid.SetColumn(button, 1);
        grid.Children.Add(button);
        return grid;
    }

    Border ElevationCard(Action restartElevated)
    {
        var button = new Button { Style = Style("PrimaryButton"), Content = "Restart as administrator", VerticalAlignment = VerticalAlignment.Center };
        button.Click += (_, _) => restartElevated();
        return new Border
        {
            Style = Style("Card"),
            Margin = new Thickness(0, 6, 0, 14),
            Child = LabelledButton("Needs administrator",
                "Zero Hour runs as administrator, so the hub has to as well before it can reach the game. Your switches are saved and apply after the restart.",
                button),
        };
    }
}
