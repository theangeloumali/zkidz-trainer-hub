using Hub.Core;

namespace Hub.Tests;

public static class SettingsTests
{
    public static void TestValuesSurviveSaveAndLoad()
    {
        string path = Path.Combine(TempFolder.Create(), "settings.json");
        var settings = new Settings(path);
        settings.Remember("dow4", "InstantTrain", 0);
        settings.Remember("dow4", "Damage", 2.5);
        Check.True(!File.Exists(path), "nothing written before Save");
        settings.Save();

        var loaded = new Settings(path);
        Check.Equal(0.0, loaded.Recall("dow4", "InstantTrain"), "toggle");
        Check.Equal(2.5, loaded.Recall("dow4", "Damage"), "slider");
        Check.Equal<double?>(null, loaded.Recall("coh3", "Damage"), "other game");
    }

    public static void TestAFailedSaveIsRetriedOnTheNextSave()
    {
        string path = Path.Combine(TempFolder.Create(), "settings.json");
        var settings = new Settings(path);
        settings.Remember("dow4", "Damage", 3);
        Directory.CreateDirectory(path + ".tmp"); // the write fails
        settings.Save();
        Directory.Delete(path + ".tmp");
        settings.Save();
        Check.Equal(3.0, new Settings(path).Recall("dow4", "Damage"), "saved on the retry");
    }

    public static void TestUnreadableFileStartsFromDefaults()
    {
        string path = Path.Combine(TempFolder.Create(), "settings.json");
        File.WriteAllText(path, "{ not json");
        Check.Equal<double?>(null, new Settings(path).Recall("dow4", "Damage"), "corrupt file");
    }
}
