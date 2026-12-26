using System;
using System.IO;
using System.Text.Json;

namespace StintikPlayer;

public sealed class AppSettings
{
    public double? Left { get; set; }
    public double? Top { get; set; }
    public double Width { get; set; } = 440;
    public bool Topmost { get; set; } = true;
    public bool HideHintShown { get; set; }

    private static string Folder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "StintikPlayer");

    private static string FilePath => Path.Combine(Folder, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var loaded = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath));
                if (loaded != null)
                {
                    if (double.IsNaN(loaded.Width) || loaded.Width < 330 || loaded.Width > 880)
                        loaded.Width = 440;
                    return loaded;
                }
            }
        }
        catch
        {
            // fall back to defaults
        }

        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
            // settings are nice to have; ignore failures
        }
    }
}
