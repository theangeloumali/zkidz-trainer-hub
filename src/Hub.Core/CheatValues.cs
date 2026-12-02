using System.Collections.Concurrent;

namespace Hub.Core;

/// <summary>Current cheat values, written by the UI thread and read by the worker. Toggles are 1 or 0.</summary>
public sealed class CheatValues
{
    readonly ConcurrentDictionary<string, double> values = new();
    readonly ConcurrentDictionary<string, bool> requests = new();

    /// <summary>Each toggle and slider at its saved value when there is one, otherwise its default.</summary>
    public static CheatValues FromDefaults(IEnumerable<CheatDefinition> definitions, Func<CheatDefinition, double?>? saved = null)
    {
        var result = new CheatValues();
        foreach (var definition in definitions)
        {
            if (definition is ToggleCheat toggle) result.Set(toggle.Id, saved?.Invoke(toggle) ?? (toggle.Default ? 1 : 0));
            else if (definition is SliderCheat slider) result.Set(slider.Id, Math.Clamp(saved?.Invoke(slider) ?? slider.Default, slider.Min, slider.Max));
        }
        return result;
    }

    public void Set(string id, double value) => values[id] = value;
    public double Value(string id) => values.TryGetValue(id, out double value) ? value : 0;
    public bool IsOn(string id) => Value(id) != 0;

    public void Request(string id) => requests[id] = true;

    /// <summary>True once per button press.</summary>
    public bool TakeRequest(string id) => requests.TryRemove(id, out _);
}
