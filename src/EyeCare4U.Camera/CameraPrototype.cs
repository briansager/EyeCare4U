using System.Diagnostics;

namespace EyeCare4U.Camera;

/// <summary>Separate experiment. Has no reference to Core, storage, reminders or WPF.</summary>
public sealed class CameraPrototype(ICameraCaptureFactory captureFactory,Func<IFaceAnalyzer> analyzerFactory,TimeProvider? clock=null) : IAsyncDisposable
{
    public static readonly TimeSpan Cadence=TimeSpan.FromSeconds(1);
    public static readonly TimeSpan StaleAfter=TimeSpan.FromSeconds(3);
    public static readonly TimeSpan WatchdogAfter=TimeSpan.FromSeconds(10);
    private readonly TimeProvider _clock=clock??TimeProvider.System;
    private readonly object _gate=new();
    private CameraSnapshot _snapshot=new(CameraState.Stopped,FaceObservation.Unknown,"Camera stopped. Start is always explicit.",0,0,0);
    private CancellationTokenSource? _cancellation;
    private Task _run=Task.CompletedTask, _processing=Task.CompletedTask;
    private TaskCompletionSource<bool> _startup=new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool _allowed, _busy, _previewEnabled, _disposed, _cleanupUnconfirmed;
    private byte[]? _preview;
    private long _generation, _lastResult;
    private long? _lastReserved, _lastSourceArrival, _lastSequence;
    private TimeSpan? _lastSourceTime;
    private bool _unavailable;
    private string _stopReason="Camera stopped.";
    public CameraSnapshot Snapshot { get { lock(_gate) return _snapshot; } }
    public bool CanStart { get { lock(_gate) return !_disposed && !_cleanupUnconfirmed && _allowed && _run.IsCompleted; } }
    public bool IsActive { get { lock(_gate) return !_run.IsCompleted; } }
    public bool PreviewEnabled
    {
        get { lock(_gate) return _previewEnabled; }
        set { lock(_gate) { _previewEnabled=value; if(!value) ClearPreview(); } }
    }
    public byte[]? TakePreview() { lock(_gate) { var result=_preview; _preview=null; return result; } }
    private void ClearPreview() { if(_preview is not null) Array.Clear(_preview); _preview=null; }
    public void SetAllowed(bool allowed,string reason="Prototype out of view or session unavailable.")
    {
        lock(_gate) _allowed=allowed;
        if(!allowed) _=StopAsync(reason);
    }
    /// <summary>Returns immediately; initialization and lifetime are owned by _run, off the UI thread.</summary>
    public bool Start(CameraDevice? selected)
    {
        lock(_gate)
        {
            if(selected is null || _disposed || _cleanupUnconfirmed || !_allowed || !_run.IsCompleted) return false;
            _cancellation?.Dispose(); _cancellation=new();
            var cancellation=_cancellation; var generation=++_generation;
            _startup=new(TaskCreationOptions.RunContinuationsAsynchronously);
            _lastResult=_clock.GetTimestamp(); _lastReserved=null; _lastSourceTime=null; _lastSourceArrival=null; _lastSequence=null;
            _busy=false; _unavailable=false; ClearPreview();
            _snapshot=new(CameraState.Starting,FaceObservation.Unknown,"Starting selected camera locally…",0,0,0);
            _run=Task.Run(()=>RunAsync(selected,generation,cancellation.Token));
            return true;
        }
    }
    private async Task RunAsync(CameraDevice selected,long generation,CancellationToken token)
    {
        ICameraCapture? capture=null; IFaceAnalyzer? analyzer=null;
        try
        {
            // Model/native availability is checked before any capture device is opened.
            analyzer=analyzerFactory(); token.ThrowIfCancellationRequested();
            capture=await captureFactory.OpenAsync(selected,token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            await capture.StartAsync(()=>Reserve(generation),frame=>Submit(frame,analyzer,generation,token),
                ()=>Fail("Camera unavailable or disconnected. Stop/reconnect, then explicitly Start."),token).ConfigureAwait(false);
            lock(_gate) if(!token.IsCancellationRequested)
            {
                _lastResult=_clock.GetTimestamp();
                _snapshot=_snapshot with { State=CameraState.Running,Status=$"Camera running — {capture.FormatDescription}; local experimental processing. Stop releases capture." };
                _startup.TrySetResult(true);
            }
            await Task.Delay(Timeout.Infinite,token).ConfigureAwait(false);
        }
        catch(OperationCanceledException) when(token.IsCancellationRequested) { }
        catch(Exception) { Fail("Camera unavailable. Check camera permission, device use, connection and local model/native files; explicitly Start to retry."); }
        finally
        {
            lock(_gate) _snapshot=_snapshot with { State=CameraState.Stopping,Observation=FaceObservation.Unknown };
            if(capture is not null)
            {
                try { await capture.StopAsync().ConfigureAwait(false); }
                catch(Exception) { CleanupFailed(); }
            }
            Task processing; lock(_gate) processing=_processing;
            try { await processing.ConfigureAwait(false); } catch(Exception) { CleanupFailed(); }
            try { analyzer?.Dispose(); } catch(Exception) { CleanupFailed(); }
            if(capture is not null)
                try { await capture.DisposeAsync().ConfigureAwait(false); } catch(Exception) { CleanupFailed(); }
            lock(_gate)
            {
                ClearPreview(); _busy=false;
                _snapshot=_snapshot with { State=_unavailable?CameraState.Unavailable:CameraState.Stopped,
                    Observation=FaceObservation.Unknown,Status=_stopReason+" Explicit Start is required." };
                _startup.TrySetResult(false);
            }
        }
    }
    private void CleanupFailed()
    {
        lock(_gate) { _unavailable=true; _cleanupUnconfirmed=true; _stopReason="Camera cleanup failed; release could not be confirmed. Close the app before retrying."; _allowed=false; }
    }
    private void Fail(string reason) { _=StopAsync(reason,true); }
    public Task StopAsync(string reason="Camera stopped.",bool unavailable=false)
    {
        CancellationTokenSource? cancellation; Task run;
        lock(_gate)
        {
            run=_run; cancellation=_cancellation;
            if(run.IsCompleted) return run;
            if(_snapshot.State!=CameraState.Stopping || unavailable)
            {
                _stopReason=reason; _unavailable|=unavailable;
                _snapshot=_snapshot with { State=CameraState.Stopping,Observation=FaceObservation.Unknown,Status=reason+" Releasing camera…" };
            }
            ClearPreview();
        }
        try { cancellation?.Cancel(); } catch(Exception) { CleanupFailed(); }
        return run;
    }
    private bool Reserve(long generation)
    {
        lock(_gate)
        {
            if(generation!=_generation || _snapshot.State!=CameraState.Running || _cancellation!.IsCancellationRequested) return false;
            var now=_clock.GetTimestamp();
            if(_busy || (_lastReserved is { } last && _clock.GetElapsedTime(last,now)<Cadence))
            { _snapshot=_snapshot with { Dropped=_snapshot.Dropped+1 }; return false; }
            _busy=true; _lastReserved=now; return true;
        }
    }
    private void Submit(CameraFrame frame,IFaceAnalyzer analyzer,long generation,CancellationToken token)
    {
        lock(_gate)
        {
            if(token.IsCancellationRequested || generation!=_generation) { frame.Dispose(); _busy=false; return; }
            _processing=Task.Run(()=>Process(frame,analyzer,generation,token));
        }
    }
    private void Process(CameraFrame frame,IFaceAnalyzer analyzer,long generation,CancellationToken token)
    {
        byte[]? preview=null;
        try
        {
            bool enabled; bool reliable;
            lock(_gate)
            {
                enabled=_previewEnabled;
                var age=_clock.GetElapsedTime(frame.ArrivalTimestamp,_clock.GetTimestamp());
                reliable=age>=TimeSpan.Zero && age<=StaleAfter && frame.Data.Length is >0 and <=4*1024*1024;
                if(_lastSequence is { } sequence)
                    reliable&=frame.Sequence>sequence && frame.SourceTime>_lastSourceTime &&
                        (frame.SourceTime-_lastSourceTime!.Value-_clock.GetElapsedTime(_lastSourceArrival!.Value,frame.ArrivalTimestamp)).Duration()<=TimeSpan.FromSeconds(1);
                else reliable=false; // First source timestamp is a baseline, not a reliable observation.
                _lastSequence=frame.Sequence; _lastSourceTime=frame.SourceTime; _lastSourceArrival=frame.ArrivalTimestamp;
            }
            var watch=Stopwatch.StartNew();
            var analysis=reliable&&!token.IsCancellationRequested?analyzer.Analyze(frame,enabled):new FaceAnalysis(FaceObservation.Unknown);
            watch.Stop(); preview=analysis.Preview;
            lock(_gate)
            {
                var age=_clock.GetElapsedTime(frame.ArrivalTimestamp,_clock.GetTimestamp());
                if(token.IsCancellationRequested || generation!=_generation || _snapshot.State!=CameraState.Running) return;
                var fresh=age>=TimeSpan.Zero && age<=StaleAfter;
                _lastResult=fresh?frame.ArrivalTimestamp:_lastResult;
                _snapshot=_snapshot with { Observation=fresh?analysis.Observation:FaceObservation.Unknown,
                    Processed=_snapshot.Processed+1,LastProcessingMilliseconds=watch.Elapsed.TotalMilliseconds };
                ClearPreview();
                if(fresh && _previewEnabled) { _preview=preview; preview=null; }
            }
        }
        catch(Exception) { Fail("Camera processing unavailable. Local model, frame or native runtime failed; explicitly Start to retry."); }
        finally { if(preview is not null) Array.Clear(preview); frame.Dispose(); lock(_gate) _busy=false; }
    }
    public async ValueTask DisposeAsync()
    {
        lock(_gate) { _disposed=true; _allowed=false; }
        await StopAsync("Application closing.").ConfigureAwait(false);
        lock(_gate) { _cancellation?.Dispose(); _cancellation=null; ClearPreview(); }
    }
    public Task<bool> WaitForStartupAsync() { lock(_gate) return _startup.Task; }
    public Task WaitForProcessingAsync() { lock(_gate) return _processing; }
    public Task WaitForStopAsync() { lock(_gate) return _run; }
    public void Tick()
    {
        bool timeout=false;
        lock(_gate)
        {
            if(_snapshot.State is not (CameraState.Running or CameraState.Starting)) return;
            var age=_clock.GetElapsedTime(_lastResult,_clock.GetTimestamp());
            if(age<TimeSpan.Zero || age>StaleAfter)
            { _snapshot=_snapshot with { Observation=FaceObservation.Unknown }; ClearPreview(); }
            timeout=age<TimeSpan.Zero || age>WatchdogAfter;
        }
        if(timeout) Fail("Camera unavailable or observations timed out. Capture is stopping; explicitly Start after checking the device.");
    }
}
