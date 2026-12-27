using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace StintikPlayer;

public sealed class AppSettings
{
    public const int ModeNormal = 0;
    public const int ModeAlwaysOnTop = 1;
    public const int ModeExceptFullscreen = 2;

    public double? Left { get; set; }
    public double? Top { get; set; }
    public double Width { get; set; } = 440;

    /// <summary>Режим окна: 0 — не поверх окон, 1 — поверх всех, 2 — поверх всех, кроме полноэкранных.</summary>
    public int? TopmostMode { get; set; }

    /// <summary>Старое поле (bool) из версии 0.1.0 — читается только для миграции.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Topmost { get; set; }

    public bool HideHintShown { get; set; }

    /// <summary>Сворачивать окно в трей, когда музыка остановлена/на паузе, и плавно показывать при возобновлении.</summary>
    public bool AutoHideOnStop { get; set; } = true;

    /// <summary>В режиме 1 отключать «Оптимизацию полного экрана» Windows для игр, чтобы плеер был виден поверх них.</summary>
    public bool DisableFullscreenOptimizations { get; set; } = true;

    /// <summary>Exe игр, для которых приложение добавило флаг DISABLEDXMAXIMIZEDWINDOWEDMODE (чтобы вернуть как было).</summary>
    public List<string>? FullscreenOptimizationExes { get; set; }

    private static string Folder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "StintikPlayer");

    private static string FilePath => Path.Combine(Folder, "settings.json");

    /// <summary>Возвращает актуальный режим окна с учётом старого формата настроек.</summary>
    public int ResolveTopmostMode()
    {
        if (TopmostMode is int mode && mode >= ModeNormal && mode <= ModeExceptFullscreen)
            return mode;

        // Миграция с v0.1.0: Topmost=false означал обычный режим; true — теперь «умный» режим.
        return Topmost == false ? ModeNormal : ModeExceptFullscreen;
    }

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
                    loaded.TopmostMode = loaded.ResolveTopmostMode();
                    loaded.Topmost = null;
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
            Topmost = null;
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
            // settings are nice to have; ignore failures
        }
    }
}
