using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace StintikPlayer;

/// <summary>
/// Обход «Оптимизации полного экрана» (Fullscreen Optimizations) Windows 10/11 без хуков в игры.
/// В полноэкранном режиме Windows может переводить игру в режим «как эксклюзивный», и тогда
/// обычные topmost-окна (в том числе плеер) не рисуются поверх неё, хотя z-order и Topmost у них
/// верные. Отключение оптимизации для exe игры (стандартный флаг совместимости Windows
/// DISABLEDXMAXIMIZEDWINDOWEDMODE в HKCU\...\AppCompatFlags\Layers) оставляет игру в обычном
/// безрамочном окне — плеер остаётся поверх и сквозным для мыши. Настройка per-user, обратимая,
/// файлы игры не изменяются, действует после полного перезапуска игры.
/// </summary>
internal static class FullscreenOptimization
{
    private const string LayersKeyPath = @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers";
    private const string Flag = "DISABLEDXMAXIMIZEDWINDOWEDMODE";
    private const string Tilde = "~";

    // Окна не-игр: браузеры, проводник, консоли, видеоплееры, лаунчеры и системные/UWP-приложения —
    // их оптимизацию не трогаем (иначе, например, «Ножницы» при выделении экрана получили бы флаг игры).
    private static readonly HashSet<string> SkippedExeNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "explorer", "ApplicationFrameHost", "chrome", "msedge", "msedgewebview2", "firefox", "opera",
        "brave", "browser", "yandex", "vivaldi", "iexplore", "vlc", "mpv", "wmplayer", "Music.UI",
        "Microsoft.Media.Player", "powershell", "pwsh", "cmd", "conhost", "WindowsTerminal", "wscript",
        "cscript", "OpenWith", "Video.UI", "Microsoft.Photos", "Photos", "steam", "steamwebhelper",
        "EpicGamesLauncher", "EpicWebHelper", "GalaxyClient", "SnippingTool", "ScreenClippingHost",
        "ScreenClippingWindow", "ScreenSketch", "GameBar", "GameBarFTServer", "GameBarElevatedFT",
        "XboxGameBarWidgets", "LockApp", "LogonUI", "SearchHost", "StartMenuExperienceHost",
        "ShellExperienceHost", "TextInputHost", "SystemSettings", "CalculatorApp", "WinStore.App",
        "HxOutlook", "HxTsr", "Teams", "ms-teams", "Widgets", "WidgetService",
    };

    private static readonly HashSet<string> SkippedClasses = new(StringComparer.Ordinal)
    {
        "MozillaWindowClass", "ApplicationFrameWindow", "CabinetWClass", "ConsoleWindowClass",
        "CASCADIA_HOSTING_WINDOW_CLASS",
    };

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassNameW(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowTextW(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    /// <summary>Возвращает exe и человекочитаемое имя приложения для окна; false — если это не игра/не удалось.</summary>
    public static bool TryGetWindowProcess(IntPtr hwnd, out string exePath, out string displayName)
    {
        exePath = "";
        displayName = "";
        try
        {
            if (hwnd == IntPtr.Zero) return false;

            string cls = GetClassName(hwnd);
            if (cls.StartsWith("Chrome_WidgetWin", StringComparison.Ordinal) || SkippedClasses.Contains(cls))
                return false;

            GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid == 0) return false;

            using var process = Process.GetProcessById((int)pid);
            string? path = process.MainModule?.FileName;
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return false;
            if (IsSystemPath(path)) return false;

            string exeName = Path.GetFileNameWithoutExtension(path);
            if (SkippedExeNames.Contains(exeName)) return false;

            exePath = path;
            string title = GetWindowText(hwnd);
            if (string.IsNullOrWhiteSpace(title)) title = Path.GetFileName(path);
            if (title.Length > 32) title = title.Substring(0, 31) + "…";
            displayName = title;
            return true;
        }
        catch
        {
            // например, игра запущена с правами администратора — доступа к модулю процесса нет
            return false;
        }
    }

    public static bool HasFlag(string exePath)
    {
        try
        {
            string[] tokens = SplitTokens(ReadRaw(exePath));
            foreach (string token in tokens)
                if (token.Equals(Flag, StringComparison.OrdinalIgnoreCase)) return true;
        }
        catch
        {
            // ignore
        }
        return false;
    }

    /// <summary>Добавляет флаг отключения оптимизации полного экрана, сохраняя остальные флаги.
    /// true — если значение в реестре было изменено.</summary>
    public static bool SetFlag(string exePath)
    {
        try
        {
            if (string.IsNullOrEmpty(exePath)) return false;
            var tokens = new List<string>(SplitTokens(ReadRaw(exePath)));
            foreach (string token in tokens)
                if (token.Equals(Flag, StringComparison.OrdinalIgnoreCase)) return false;

            if (!tokens.Contains(Tilde)) tokens.Insert(0, Tilde);
            tokens.Add(Flag);
            WriteRaw(exePath, string.Join(" ", tokens));
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Убирает только наш флаг, сохраняя остальные флаги (RUNASADMIN и т.п.).
    /// true — если значение в реестре было изменено.</summary>
    public static bool RemoveFlag(string exePath)
    {
        try
        {
            if (string.IsNullOrEmpty(exePath)) return false;
            var tokens = new List<string>(SplitTokens(ReadRaw(exePath)));
            int removed = tokens.RemoveAll(t => t.Equals(Flag, StringComparison.OrdinalIgnoreCase));
            if (removed == 0) return false;

            tokens.RemoveAll(t => t.Equals(Tilde));
            if (tokens.Count == 0) DeleteValue(exePath);
            else WriteRaw(exePath, Tilde + " " + string.Join(" ", tokens));
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string? ReadRaw(string exePath)
    {
        using var key = Registry.CurrentUser.OpenSubKey(LayersKeyPath);
        return key?.GetValue(exePath) as string;
    }

    private static void WriteRaw(string exePath, string value)
    {
        using var key = Registry.CurrentUser.CreateSubKey(LayersKeyPath);
        key?.SetValue(exePath, value, RegistryValueKind.String);
    }

    private static void DeleteValue(string exePath)
    {
        using var key = Registry.CurrentUser.OpenSubKey(LayersKeyPath, writable: true);
        key?.DeleteValue(exePath, throwOnMissingValue: false);
    }

    private static string[] SplitTokens(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return Array.Empty<string>();
        return raw.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>Системные приложения и встроенные UWP-приложения (Windows, WindowsApps) — не игры:
    /// их флаги совместимости не трогаем (в WindowsApps живут «Ножницы», Game Bar, Проводник и т.п.).</summary>
    private static bool IsSystemPath(string path)
    {
        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        if (!string.IsNullOrEmpty(windows) &&
            path.StartsWith(windows.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))
            return true;

        string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        if (!string.IsNullOrEmpty(programFiles) &&
            path.StartsWith(programFiles.TrimEnd('\\') + "\\WindowsApps\\", StringComparison.OrdinalIgnoreCase))
            return true;

        string localApps = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WindowsApps");
        if (path.StartsWith(localApps.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))
            return true;

        return false;
    }

    private static string GetClassName(IntPtr hwnd)
    {
        var sb = new StringBuilder(128);
        int len = GetClassNameW(hwnd, sb, sb.Capacity);
        return len > 0 ? sb.ToString(0, len) : "";
    }

    private static string GetWindowText(IntPtr hwnd)
    {
        var sb = new StringBuilder(512);
        int len = GetWindowTextW(hwnd, sb, sb.Capacity);
        return len > 0 ? sb.ToString(0, len) : "";
    }
}
