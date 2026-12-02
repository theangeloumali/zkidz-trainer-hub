using System;
using System.IO;
using System.Text;

namespace Trainers.CoH3;

public sealed class GameLogState {
  public bool DevMode, InGame;
  public string Scenario = "";
  public int GameStarts;

  // The main menu backdrop is a live "Game" scenario too; cheats there would be wasted keystrokes.
  public bool IsPlayable { get { return InGame && Scenario.IndexOf("\\frontend\\", StringComparison.OrdinalIgnoreCase) < 0; } }
  public bool IsCampaignMap { get { return IsPlayable && Scenario.IndexOf("scenarios\\campaign\\", StringComparison.OrdinalIgnoreCase) >= 0; } }
}

// Follows Documents/My Games/Company of Heroes 3/warnings.log, which the game rewrites on every launch.
public sealed class GameLog {
  const string ScenarioMarker = "GAME -- Scenario: ", StateMarker = "GameApp::SetState : new (";
  readonly string path;
  long position;
  public GameLogState State { get; private set; }

  public GameLog(string path) { this.path = path; State = new GameLogState(); }

  public static string DefaultPath {
    get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "My Games", "Company of Heroes 3", "warnings.log"); }
  }

  public static void Read(GameLogState state, string line) {
    if (line.StartsWith("RUN-OPTIONS [")) state.DevMode = Array.IndexOf(line.Substring(13).TrimEnd(']').Split(' '), "-dev") >= 0;
    int at = line.IndexOf(ScenarioMarker, StringComparison.Ordinal);
    if (at >= 0) state.Scenario = line.Substring(at + ScenarioMarker.Length).Trim();
    at = line.IndexOf(StateMarker, StringComparison.Ordinal);
    if (at < 0) return;
    bool inGame = line.Substring(at + StateMarker.Length).StartsWith("Game)");
    if (inGame && !state.InGame) state.GameStarts++;
    state.InGame = inGame;
  }

  // Reads lines appended since the last poll; a shorter file means a new launch, so state starts over.
  public void Poll() {
    if (!File.Exists(path)) return;
    using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) {
      if (stream.Length < position) { position = 0; State = new GameLogState(); }
      stream.Seek(position, SeekOrigin.Begin);
      var reader = new StreamReader(stream, Encoding.UTF8);
      string line;
      while ((line = reader.ReadLine()) != null) Read(State, line);
      position = stream.Length;
    }
  }
}
