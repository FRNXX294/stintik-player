using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace StintikPlayer;

public partial class App : Application
{
    private const string MutexName = @"Local\StintikPlayer.SingleInstance";
    private const string ShowEventName = @"Local\StintikPlayer.ShowWindow";

    private Mutex? _instanceMutex;
    private EventWaitHandle? _showEvent;
    private Thread? _showListener;
    private bool _ownsMutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Защита от двойного запуска: второй экземпляр просто просит показать уже открытое окно и выходит.
        _instanceMutex = new Mutex(true, MutexName, out bool createdNew);
        if (!createdNew)
        {
            SignalExistingInstance();
            _instanceMutex.Dispose();
            _instanceMutex = null;
            Shutdown(0);
            return;
        }
        _ownsMutex = true;

        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        _showListener = new Thread(ShowListenerLoop) { IsBackground = true, Name = "SingleInstanceListener" };
        _showListener.Start();

        DispatcherUnhandledException += OnUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) => LogError(args.ExceptionObject?.ToString());

        var settings = AppSettings.Load();
        var window = new MainWindow(settings);
        MainWindow = window;
        window.Show();
        window.ApplyInitialPosition();

        _ = window.InitializeAsync();
    }

    private static void SignalExistingInstance()
    {
        // Первый экземпляр мог ещё не успеть создать событие — даём ему пару попыток.
        for (int attempt = 0; attempt < 6; attempt++)
        {
            try
            {
                if (EventWaitHandle.TryOpenExisting(ShowEventName, out var handle))
                {
                    handle.Set();
                    handle.Dispose();
                    return;
                }
            }
            catch
            {
                return;
            }
            Thread.Sleep(90);
        }
    }

    private void ShowListenerLoop()
    {
        while (true)
        {
            try
            {
                var ev = _showEvent;
                if (ev == null) return;
                if (!ev.WaitOne()) continue;
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (MainWindow is MainWindow window)
                        window.BringToFrontFromSecondInstance();
                }));
            }
            catch
            {
                return;
            }
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try { _showEvent?.Dispose(); } catch { }
        if (_ownsMutex)
        {
            try { _instanceMutex?.ReleaseMutex(); } catch { }
        }
        try { _instanceMutex?.Dispose(); } catch { }
        base.OnExit(e);
    }

    private static void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        LogError(e.Exception.ToString());
        e.Handled = true;
    }

    private static void LogError(string? text)
    {
        try
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "StintikPlayer");
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, "error.log"), $"[{DateTime.Now:O}] {text}{Environment.NewLine}");
        }
        catch
        {
            // ignore logging failures
        }
    }
}
