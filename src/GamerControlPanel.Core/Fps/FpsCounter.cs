using System.Diagnostics;
using GamerControlPanel.Core.Diagnostics;
using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Session;

namespace GamerControlPanel.Core.Fps;

public enum FpsCounterState
{
    Off,
    Running,
    /// <summary>Windows refused the ETW session: administrator or "Performance Log Users" needed.</summary>
    NeedsPermission,
    Failed,
}

/// <summary>
/// Counts the game's frames with Windows Event Tracing (ETW), the method used by PresentMon and
/// NVIDIA FrameView: Direct3D reports every Present() call. Nothing touches the game's process.
/// Covers DirectX 9-12 games (DXGI and D3D9 providers); OpenGL and Vulkan games are not counted.
/// Windows allows this only for administrators and members of "Performance Log Users".
/// </summary>
public sealed class FpsCounter : IDisposable
{
    private const string SessionName = "GamerControlPanel-FPS";

    // Microsoft-Windows-DXGI: Present_Start (42), PresentMultiplaneOverlay_Start (55).
    private static readonly Guid DxgiProvider = new("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9");

    // Microsoft-Windows-D3D9: Present_Start (1).
    private static readonly Guid D3D9Provider = new("783ACA0A-790E-4D7F-8451-AA850511C6B9");

    private readonly object _gate = new();
    private TraceEventSession? _session;
    private Thread? _thread;
    private volatile int _processId;
    private long _lastArrivalTicks;

    /// <summary>
    /// Frame timestamps from the events themselves (milliseconds since the session started).
    /// Windows delivers real-time ETW events in batches about once per second, so arrival time
    /// would make the FPS jump; event time does not.
    /// </summary>
    public FrameStats Frames { get; } = new();

    public FpsCounterState State { get; private set; } = FpsCounterState.Off;

    /// <summary>
    /// FPS over the last second of frames, or null when no frame arrived recently (game paused,
    /// minimized, loading, or not a DirectX game).
    /// </summary>
    public double? CurrentFps()
    {
        var silentMs = (Stopwatch.GetTimestamp() - Interlocked.Read(ref _lastArrivalTicks)) * 1000.0 / Stopwatch.Frequency;
        return State == FpsCounterState.Running && silentMs < 2500 && Frames.Latest is { } latest ? Frames.Fps(latest) : null;
    }

    /// <summary>Starts counting the frames of <paramref name="processId"/>.</summary>
    public FpsCounterState Start(int processId)
    {
        lock (_gate)
        {
            if (State == FpsCounterState.Running)
            {
                _processId = processId;
                Frames.Clear();
                return State;
            }

            try
            {
                _processId = processId;
                Frames.Clear();
                var session = new TraceEventSession(SessionName) { StopOnDispose = true };
                session.EnableProvider(DxgiProvider, TraceEventLevel.Informational);
                session.EnableProvider(D3D9Provider, TraceEventLevel.Informational);
                session.Source.AllEvents += OnEvent;
                _session = session;

                _thread = new Thread(() => Process(session))
                {
                    IsBackground = true,
                    Name = "FPS (ETW)",
                    Priority = ThreadPriority.BelowNormal,
                };
                _thread.Start();
                State = FpsCounterState.Running;
            }
            catch (UnauthorizedAccessException)
            {
                Cleanup();
                State = FpsCounterState.NeedsPermission;
            }
            catch (Exception ex)
            {
                Log.Warn("Could not start the FPS counter.", ex);
                Cleanup();
                State = FpsCounterState.Failed;
            }

            return State;
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            Cleanup();
            State = FpsCounterState.Off;
            Frames.Clear();
        }
    }

    public void Dispose() => Stop();

    private void Process(TraceEventSession session)
    {
        try
        {
            session.Source.Process(); // returns when the session is disposed
        }
        catch (Exception ex)
        {
            Log.Warn("The FPS counter stopped.", ex);
        }
    }

    private void OnEvent(TraceEvent e)
    {
        if (e.ProcessID != _processId)
        {
            return;
        }

        var id = (int)e.ID;
        if ((e.ProviderGuid == DxgiProvider && (id == 42 || id == 55)) || (e.ProviderGuid == D3D9Provider && id == 1))
        {
            Frames.Add(e.TimeStampRelativeMSec);
            Interlocked.Exchange(ref _lastArrivalTicks, Stopwatch.GetTimestamp());
        }
    }

    private void Cleanup()
    {
        var session = _session;
        _session = null;
        if (session is not null)
        {
            try
            {
                session.Source.AllEvents -= OnEvent;
                session.Dispose();
            }
            catch (Exception ex)
            {
                Log.Warn("Stopping the FPS session failed.", ex);
            }
        }

        _thread = null;
    }
}
