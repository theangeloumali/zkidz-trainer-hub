using System.Text.Json;

namespace Hub.Core;

/// <summary>Each game's last cheat values, so the next start (and the next match) uses the player's setup.</summary>
public sealed class Settings
{
    readonly string path;
    readonly object gate = new(), writing = new();
    readonly Dictionary<string, Dictionary<string, double>> games;
    long changes, saved;

    public Settings(string path)
    {
        this.path = path;
        games = Load(path);
    }

    public static string DefaultPath => Path.Combine(HubPaths.AppData, "settings.json");

    public double? Recall(string gameId, string cheatId)
    {
        lock (gate) return games.TryGetValue(gameId, out var cheats) && cheats.TryGetValue(cheatId, out double value) ? value : null;
    }

    /// <summary>Kept in memory until Save, so a slider drag costs one write instead of dozens.</summary>
    public void Remember(string gameId, string cheatId, double value)
    {
        lock (gate)
        {
            if (!games.TryGetValue(gameId, out var cheats)) games[gameId] = cheats = [];
            cheats[cheatId] = value;
            changes++;
        }
    }

    /// <summary>Writes a temp file and moves it over, so a crash mid-write never leaves half a file.</summary>
    public void Save()
    {
        lock (writing) // the debounced save and the one at shutdown never write at once
        {
            string json;
            long version;
            lock (gate)
            {
                if (changes == saved) return;
                json = JsonSerializer.Serialize(games);
                version = changes;
            }
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path + ".tmp", json);
                File.Move(path + ".tmp", path, overwrite: true);
                saved = version;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { } // kept dirty, so the next Save retries
        }
    }

    static Dictionary<string, Dictionary<string, double>> Load(string path)
    {
        try { return JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, double>>>(File.ReadAllText(path)) ?? []; }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException) { return []; } // first start or unreadable: defaults
    }
}
