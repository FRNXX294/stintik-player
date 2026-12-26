using System;
using System.Runtime.InteropServices;
using System.Text;

namespace StintikPlayer;

/// <summary>
/// Определяет, что на переднем плане сейчас полноэкранное приложение
/// (игра, видеоплеер, браузер в F11 и т.п.). Используется режимом
/// «поверх всех, кроме полноэкранных»: в этот момент плеер уходит под полноэкранное окно
/// (снимается Topmost) и становится «сквозным» для мыши. Режим «поверх всех окон»
/// полноэкранный режим игнорирует и остаётся поверх.
/// </summary>
internal static class FullscreenDetector
{
    private const uint MonitorDefaultToNearest = 2;
    private const int TolerancePx = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int CbSize;
        public Rect RcMonitor;
        public Rect RcWork;
        public uint DwFlags;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr hWnd, out Rect lpRect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfo lpmi);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    /// <summary>
    /// true, если сейчас на переднем плане полноэкранное приложение и оно находится
    /// на том же мониторе, что и наше окно <paramref name="ourWindow"/>.
    /// Пока у окна ещё нет HWND (ourWindow == Zero), считаем, что перекрываемся.
    /// </summary>
    public static bool IsForegroundFullscreenForWindow(IntPtr ourWindow)
        => TryGetForegroundFullscreenForWindow(ourWindow, out _);

    /// <summary>
    /// То же, что <see cref="IsForegroundFullscreenForWindow"/>, но при совпадении возвращает
    /// HWND полноэкранного окна: под него нужно опустить окно плеера, чтобы оно было реально скрыто,
    /// а не оставалось поверх него (снятие Topmost само по себе ставит окно в начало не-topmost слоя).
    /// </summary>
    public static bool TryGetForegroundFullscreenForWindow(IntPtr ourWindow, out IntPtr foregroundWindow)
    {
        foregroundWindow = IntPtr.Zero;
        try
        {
            IntPtr foreground = GetForegroundWindow();
            if (foreground == IntPtr.Zero) return false;
            if (!IsWindowVisible(foreground) || IsIconic(foreground)) return false;

            uint pid;
            GetWindowThreadProcessId(foreground, out pid);
            if (pid == (uint)Environment.ProcessId) return false;

            string cls = GetClassName(foreground);
            if (cls is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd"
                or "ForegroundStaging" or "MultitaskingViewFrame")
                return false;

            if (!GetWindowRect(foreground, out Rect windowRect)) return false;

            IntPtr monitor = MonitorFromWindow(foreground, MonitorDefaultToNearest);
            if (monitor == IntPtr.Zero) return false;

            var info = new MonitorInfo { CbSize = Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfo(monitor, ref info)) return false;

            Rect screen = info.RcMonitor;
            // Окно занимает весь монитор (с небольшим допуском на тени/округления).
            bool coversMonitor = windowRect.Left <= screen.Left + TolerancePx
                && windowRect.Top <= screen.Top + TolerancePx
                && windowRect.Right >= screen.Right - TolerancePx
                && windowRect.Bottom >= screen.Bottom - TolerancePx;
            if (!coversMonitor) return false;

            if (ourWindow != IntPtr.Zero)
            {
                IntPtr ourMonitor = MonitorFromWindow(ourWindow, MonitorDefaultToNearest);
                if (ourMonitor != monitor) return false;
            }

            foregroundWindow = foreground;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string GetClassName(IntPtr hWnd)
    {
        var sb = new StringBuilder(128);
        int len = GetClassName(hWnd, sb, sb.Capacity);
        return len > 0 ? sb.ToString(0, len) : "";
    }
}
