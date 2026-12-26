using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace StintikPlayer;

/// <summary>
/// Слушает системный звук (WASAPI loopback) и ловит «сильные басы»: низкочастотную
/// составляющую (ниже ~150 Гц) с резким фронтом. На каждый такой удар выдаёт импульс
/// 0..1 через <see cref="TakePulse"/>, а UI плавно гасит его и чуть «подкидывает» обложку.
///
/// Звук может идти не на устройство по умолчанию (SteelSeries Sonar, наушники, несколько
/// выходов), поэтому фоновый наблюдатель опрашивает уровни всех активных устройств
/// воспроизведения и цепляет loopback к тому, где реально есть звук.
/// Если звук недоступен — молча работает как «без басов».
/// </summary>
public sealed class BassReactor : IDisposable
{
    // Срез ниже ~150 Гц: 4 каскадных однополюсных ФНЧ (24 дБ/окт).
    private const float LowPassHz = 115f;

    // Порог «это уже бас, а не тишина/шум» (RMS после ФНЧ, 0..1). Дальше всё адаптивно:
    // пороги считаются от собственного недавнего фона баса, поэтому работают при любой громкости.
    private const double TriggerFloorRms = 0.0012;

    // Бас должен быть заметно громче своего же недавнего фона...
    private const double RelativeFactor = 1.30;

    // ...и резко вырасти за последний блок (атака удара, а не плавный подъём).
    private const double MinRiseAbs = 0.0004;
    private const double MinRiseRelativeToBaseline = 0.08;

    private const double EnvelopeAttackSeconds = 0.018;
    private const double EnvelopeReleaseSeconds = 0.16;
    private const double BaselineReleaseSeconds = 1.8;
    private const double BaselineFastDropSeconds = 0.35;
    private const double MinTriggerIntervalSeconds = 0.11;

    // Как часто и как долго замеряем уровни устройств, чтобы выбрать, откуда слушать звук.
    private const float SignalThreshold = 0.004f;
    private const float SwitchRatio = 1.4f;
    private const float SwitchMargin = 0.02f;

    private readonly object _sync = new();
    private Thread? _watchThread;
    private volatile bool _disposed;

    // Всё ниже — под _sync.
    private WasapiLoopbackCapture? _capture;
    private EventHandler<WaveInEventArgs>? _dataHandler;
    private EventHandler<StoppedEventArgs>? _stoppedHandler;
    private MMDevice? _currentDevice;
    private string _currentId = "";
    private WasapiLoopbackCapture? _stoppedCapture;

    private int _pulsePercent;
    private volatile bool _available;
    private volatile string _currentDeviceName = "";

    // Диагностика (для отладочных замеров, в UI не используется).
    private double _envSnapshot;
    private double _baselineSnapshot;
    private double _rawSnapshot;
    private double _lowSnapshot;
    private int _blockCount;
    private int _candidateWins;

    public bool IsAvailable => _available;
    public string CurrentDeviceName => _currentDeviceName;
    public double CurrentEnvelope => Volatile.Read(ref _envSnapshot);
    public double CurrentBaseline => Volatile.Read(ref _baselineSnapshot);
    public double CurrentRawRms => Volatile.Read(ref _rawSnapshot);
    public double CurrentLowRms => Volatile.Read(ref _lowSnapshot);
    public int BlockCount => Volatile.Read(ref _blockCount);

    /// <summary>Запускает фоновое прослушивание. Безопасно вызывать повторно.</summary>
    public void Start()
    {
        lock (_sync)
        {
            if (_disposed || _watchThread != null) return;
            _watchThread = new Thread(WatchLoop)
            {
                IsBackground = true,
                Name = "BassReactorWatch",
            };
            _watchThread.Start();
        }
    }

    /// <summary>Забирает накопленный импульс (0..1) и обнуляет его. Вызывается из UI-потока.</summary>
    public double TakePulse()
    {
        int v = Interlocked.Exchange(ref _pulsePercent, 0);
        return v <= 0 ? 0.0 : Math.Min(1.0, v / 100.0);
    }

    // ==================== Выбор устройства и захват ====================

    private void WatchLoop()
    {
        MMDeviceEnumerator? enumerator = null;
        var devices = new List<MMDevice>();
        var peaks = new float[0];
        long nextEnum = 0;
        long windowStart = Stopwatch.GetTimestamp();

        try
        {
            enumerator = new MMDeviceEnumerator();

            while (!_disposed)
            {
                long now = Stopwatch.GetTimestamp();

                if (devices.Count == 0 || now >= nextEnum)
                {
                    RefreshDevices(enumerator, devices, ref peaks);
                    nextEnum = now + (long)(Stopwatch.Frequency * 2.0);
                    windowStart = now;
                }

                if (peaks.Length != devices.Count)
                {
                    peaks = new float[devices.Count];
                    windowStart = now;
                }

                for (int i = 0; i < devices.Count; i++)
                {
                    float pk = SafePeak(devices[i]);
                    if (pk > peaks[i]) peaks[i] = pk;
                }

                if ((now - windowStart) >= (long)(Stopwatch.Frequency * 0.55))
                {
                    HandleStoppedCapture();
                    ChooseDevice(enumerator, devices, peaks);
                    Array.Clear(peaks, 0, peaks.Length);
                    windowStart = now;
                }

                Thread.Sleep(40);
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine("BassReactor watch loop failed: " + ex.Message);
        }
        finally
        {
            CleanupCapture();
            foreach (var d in devices)
            {
                try { d.Dispose(); } catch { }
            }
            devices.Clear();
            try { enumerator?.Dispose(); } catch { }
            _available = false;
        }
    }

    private void RefreshDevices(MMDeviceEnumerator enumerator, List<MMDevice> devices, ref float[] peaks)
    {
        var old = devices.ToList();
        var oldById = new Dictionary<string, MMDevice>(StringComparer.OrdinalIgnoreCase);
        foreach (var d in old) oldById[d.ID] = d;

        var next = new List<MMDevice>();
        try
        {
            foreach (MMDevice d in enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
            {
                if (oldById.TryGetValue(d.ID, out var existing))
                {
                    try { d.Dispose(); } catch { }
                    next.Add(existing);
                    oldById.Remove(existing.ID);
                }
                else
                {
                    next.Add(d);
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine("BassReactor enumerate failed: " + ex.Message);
        }

        // Устройство, с которого сейчас идёт захват, не выбрасываем, даже если оно пропало из списка.
        MMDevice? current;
        lock (_sync) current = _currentDevice;

        if (current != null && !next.Contains(current))
            next.Add(current);

        foreach (var d in oldById.Values)
        {
            if (ReferenceEquals(d, current)) continue;
            try { d.Dispose(); } catch { }
        }

        devices.Clear();
        devices.AddRange(next);
        peaks = new float[devices.Count];
    }

    private static float SafePeak(MMDevice device)
    {
        try { return device.AudioMeterInformation.MasterPeakValue; }
        catch { return 0f; }
    }

    private void ChooseDevice(MMDeviceEnumerator enumerator, List<MMDevice> devices, float[] peaks)
    {
        string currentId;
        bool hasCapture;
        lock (_sync)
        {
            currentId = _currentId;
            hasCapture = _capture != null && !_disposed;
        }

        int currentIdx = -1;
        int bestIdx = -1;
        float bestPeak = 0f;

        for (int i = 0; i < devices.Count && i < peaks.Length; i++)
        {
            if (currentId.Length > 0 && string.Equals(devices[i].ID, currentId, StringComparison.OrdinalIgnoreCase))
                currentIdx = i;
            if (peaks[i] > bestPeak)
            {
                bestPeak = peaks[i];
                bestIdx = i;
            }
        }

        float currentPeak = currentIdx >= 0 ? peaks[currentIdx] : 0f;

        if (bestIdx >= 0 && bestPeak >= SignalThreshold)
        {
            bool better = bestIdx != currentIdx
                && (!hasCapture || bestPeak > currentPeak * SwitchRatio + SwitchMargin);
            if (!hasCapture)
            {
                _candidateWins = 0;
                SwitchCapture(devices[bestIdx]);
            }
            else if (better)
            {
                // Меняем устройство только если оно громче два окна подряд — иначе кратковременные
                // всплески на соседних виртуальных выходах (Sonar) дёргали бы захват туда-сюда.
                _candidateWins++;
                if (_candidateWins >= 2)
                {
                    _candidateWins = 0;
                    SwitchCapture(devices[bestIdx]);
                }
            }
            else
            {
                _candidateWins = 0;
            }
            return;
        }

        _candidateWins = 0;

        // Пока ничего не звучит, но захват ещё не запущен — цепляемся к устройству по умолчанию,
        // чтобы не ждать первого звука (уровни всё равно будут нулевыми до начала музыки).
        if (!hasCapture)
        {
            MMDevice? fallback = null;
            try
            {
                MMDevice? def = null;
                try { def = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia); } catch { }
                if (def != null)
                {
                    string defId = def.ID;
                    fallback = devices.FirstOrDefault(d => string.Equals(d.ID, defId, StringComparison.OrdinalIgnoreCase));
                    if (fallback != null && !ReferenceEquals(fallback, def))
                    {
                        try { def.Dispose(); } catch { }
                    }
                    else if (fallback == null)
                    {
                        fallback = def;
                    }
                }
                fallback ??= devices.FirstOrDefault();
            }
            catch
            {
                fallback ??= devices.FirstOrDefault();
            }

            if (fallback != null)
            {
                if (!devices.Contains(fallback)) devices.Add(fallback);
                SwitchCapture(fallback);
            }
        }
    }

    private void SwitchCapture(MMDevice device)
    {
        CleanupCapture();

        WasapiLoopbackCapture? capture = null;
        try
        {
            capture = new WasapiLoopbackCapture(device);
            var fmt = capture.WaveFormat;
            if (fmt.Encoding != WaveFormatEncoding.IeeeFloat || fmt.BitsPerSample != 32 || fmt.Channels < 1)
            {
                capture.Dispose();
                return;
            }

            var dsp = new Dsp(this, fmt.SampleRate, fmt.Channels);
            var cap = capture;
            EventHandler<WaveInEventArgs> onData = (_, e) => dsp.Process(e.Buffer, e.BytesRecorded);
            EventHandler<StoppedEventArgs> onStopped = (_, _) => OnCaptureStopped(cap);
            capture.DataAvailable += onData;
            capture.RecordingStopped += onStopped;
            capture.StartRecording();

            lock (_sync)
            {
                if (_disposed)
                {
                    try { capture.StopRecording(); } catch { }
                    try { capture.Dispose(); } catch { }
                    return;
                }
                _capture = capture;
                _dataHandler = onData;
                _stoppedHandler = onStopped;
                _currentDevice = device;
                _currentId = device.ID;
                _stoppedCapture = null;
            }
            _currentDeviceName = device.FriendlyName;
            _available = true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine("BassReactor capture start failed: " + ex.Message);
            try { capture?.Dispose(); } catch { }
            _available = false;
        }
    }

    private void OnCaptureStopped(WasapiLoopbackCapture capture)
    {
        lock (_sync)
        {
            if (_disposed) return;
            if (ReferenceEquals(_capture, capture))
                _stoppedCapture = capture;
            _available = false;
        }
    }

    private void HandleStoppedCapture()
    {
        lock (_sync)
        {
            if (_stoppedCapture == null) return;
        }

        // Захват умер (устройство выключили/сменили) — освобождаем и дадим ChooseDevice выбрать заново.
        CleanupCapture();
    }

    private void CleanupCapture()
    {
        WasapiLoopbackCapture? capture;
        EventHandler<WaveInEventArgs>? onData;
        EventHandler<StoppedEventArgs>? onStopped;

        lock (_sync)
        {
            capture = _capture;
            onData = _dataHandler;
            onStopped = _stoppedHandler;
            _capture = null;
            _dataHandler = null;
            _stoppedHandler = null;
            _stoppedCapture = null;
            _currentDevice = null;
            _currentId = "";
            _currentDeviceName = "";
            if (capture != null) _available = false;
        }

        if (capture != null)
        {
            try
            {
                if (onData != null) capture.DataAvailable -= onData;
                if (onStopped != null) capture.RecordingStopped -= onStopped;
                capture.StopRecording();
                capture.Dispose();
            }
            catch
            {
                // ignore
            }
        }
    }

    // ==================== DSP ====================

    private void EmitPulse(int percent)
    {
        int cur = Volatile.Read(ref _pulsePercent);
        while (percent > cur)
        {
            int prev = Interlocked.CompareExchange(ref _pulsePercent, percent, cur);
            if (prev == cur) break;
            cur = prev;
        }
    }

    private sealed class Dsp
    {
        private readonly BassReactor _owner;
        private readonly double _alpha;
        private readonly int _channels;
        private readonly int _sampleRate;

        private double _lp1, _lp2, _lp3, _lp4;
        private double _envelope;
        private double _baseline;
        private long _lastBlockTicks;
        private long _lastTriggerTicks;

        public Dsp(BassReactor owner, int sampleRate, int channels)
        {
            _owner = owner;
            _sampleRate = Math.Max(8000, sampleRate);
            _channels = Math.Max(1, channels);
            _alpha = 1.0 - Math.Exp(-2.0 * Math.PI * LowPassHz / _sampleRate);
        }

        public void Process(byte[] buf, int bytes)
        {
            try
            {
                int channels = _channels;
                int frames = bytes / (4 * channels);
                if (frames <= 0) return;

                double a = _alpha;
                double lp1 = _lp1, lp2 = _lp2, lp3 = _lp3, lp4 = _lp4;
                double sumSq = 0;
                double rawSq = 0;

                for (int frame = 0; frame < frames; frame++)
                {
                    int offset = frame * channels * 4;
                    double mono = 0;
                    for (int c = 0; c < channels; c++)
                        mono += BitConverter.ToSingle(buf, offset + c * 4);
                    mono /= channels;
                    rawSq += mono * mono;

                    lp1 += a * (mono - lp1);
                    lp2 += a * (lp1 - lp2);
                    lp3 += a * (lp2 - lp3);
                    lp4 += a * (lp3 - lp4);
                    sumSq += lp4 * lp4;
                }

                _lp1 = lp1;
                _lp2 = lp2;
                _lp3 = lp3;
                _lp4 = lp4;

                Volatile.Write(ref _owner._rawSnapshot, Math.Sqrt(rawSq / frames));
                Interlocked.Increment(ref _owner._blockCount);

                double rms = Math.Sqrt(sumSq / frames);
                Volatile.Write(ref _owner._lowSnapshot, rms);
                ProcessLevel(rms, frames);
            }
            catch (Exception ex)
            {
                Debug.WriteLine("BassReactor data error: " + ex.Message);
            }
        }

        private void ProcessLevel(double rms, int frames)
        {
            long now = Stopwatch.GetTimestamp();
            double dt = _lastBlockTicks == 0
                ? frames / (double)_sampleRate
                : (now - _lastBlockTicks) / (double)Stopwatch.Frequency;
            _lastBlockTicks = now;
            if (dt <= 0 || dt > 0.5 || double.IsNaN(dt)) dt = frames / (double)_sampleRate;

            double prevEnv = _envelope;

            // Огибающая: быстро вверх на ударе, плавно вниз после него.
            double envTau = rms > _envelope ? EnvelopeAttackSeconds : EnvelopeReleaseSeconds;
            _envelope += (rms - _envelope) * (1.0 - Math.Exp(-dt / envTau));

            // «Фон» баса: медленно подтягивается к огибающей, быстро падает на тишине.
            double baseTau = _envelope < _baseline ? BaselineFastDropSeconds : BaselineReleaseSeconds;
            _baseline += (_envelope - _baseline) * (1.0 - Math.Exp(-dt / baseTau));

            Volatile.Write(ref _owner._envSnapshot, _envelope);
            Volatile.Write(ref _owner._baselineSnapshot, _baseline);

            double sinceTrigger = _lastTriggerTicks == 0
                ? double.MaxValue
                : (now - _lastTriggerTicks) / (double)Stopwatch.Frequency;

            bool loudBass = _envelope >= TriggerFloorRms;
            bool aboveBackground = _envelope >= _baseline * RelativeFactor;
            double minRise = Math.Max(MinRiseAbs, _baseline * MinRiseRelativeToBaseline);
            bool rising = _envelope - prevEnv >= minRise;

            if (!(loudBass && aboveBackground && rising && sinceTrigger >= MinTriggerIntervalSeconds))
                return;

            _lastTriggerTicks = now;

            // Сила удара: насколько бас превысил свой фон.
            double ratio = _envelope / Math.Max(TriggerFloorRms, _baseline);
            double strength = Math.Clamp((ratio - 1.10) / 1.20, 0.35, 1.0);
            _owner.EmitPulse((int)Math.Round(strength * 100.0));
        }
    }

    public void Dispose()
    {
        Thread? thread;
        lock (_sync)
        {
            if (_disposed) return;
            _disposed = true;
            thread = _watchThread;
            _watchThread = null;
        }

        if (thread != null && thread != Thread.CurrentThread)
        {
            try { thread.Join(2000); } catch { }
        }

        _available = false;
    }
}
