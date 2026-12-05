using EyeCare4U.Camera;

namespace EyeCare4U.Camera.Tests;

public sealed class CameraPrototypeTests
{
    private static readonly CameraDevice Device=new("exact-device-path","Synthetic camera");
    private sealed class Clock : TimeProvider
    {
        public long Ticks;
        public override long TimestampFrequency=>TimeSpan.TicksPerSecond;
        public override long GetTimestamp()=>Ticks;
        public void Advance(double seconds)=>Ticks+=TimeSpan.FromSeconds(seconds).Ticks;
    }
    private sealed class Capture : ICameraCapture
    {
        public Func<bool>? Reserve; public Action<CameraFrame>? Submit; public Action? Fail;
        public int Stops,Disposals;
        public bool FailStart,FailDispose;
        public Task StartAsync(Func<bool> reserve,Action<CameraFrame> frame,Action failed,CancellationToken ct)
        {
            Reserve=reserve; Submit=frame; Fail=failed;
            return FailStart?Task.FromException(new UnauthorizedAccessException("sensitive native details")):Task.CompletedTask;
        }
        public Task StopAsync() { Stops++; return Task.CompletedTask; }
        public ValueTask DisposeAsync() { Disposals++; return FailDispose?ValueTask.FromException(new IOException("test")):ValueTask.CompletedTask; }
        public byte[]? Send(Clock clock,long sequence=1,TimeSpan? sourceTime=null)
        {
            if(Reserve?.Invoke()!=true)return null;
            byte[] bytes=[1,2,3,4]; Submit!(new(bytes,clock.Ticks,sequence,sourceTime??TimeSpan.FromTicks(clock.Ticks))); return bytes;
        }
    }
    private sealed class Factory(Capture capture) : ICameraCaptureFactory
    {
        public int Opens; public CameraDevice? Selected; public bool Fail;
        public TaskCompletionSource? Delay;
        public async Task<ICameraCapture> OpenAsync(CameraDevice selected,CancellationToken ct)
        {
            Opens++; Selected=selected;
            if(Delay is not null)await Delay.Task.WaitAsync(ct);
            if(Fail)throw new IOException("Private device path must not escape");
            return capture;
        }
    }
    private sealed class Analyzer : IFaceAnalyzer
    {
        public int Calls,Disposals;
        public bool Throw;
        public FaceObservation Result=FaceObservation.FaceDetected;
        public ManualResetEventSlim? Block;
        public TaskCompletionSource Entered=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public FaceAnalysis Analyze(CameraFrame frame,bool preview)
        {
            Interlocked.Increment(ref Calls); Entered.TrySetResult(); Block?.Wait();
            if(Throw)throw new InvalidDataException("private frame details");
            return new(Result,preview?[9,8,7]:null);
        }
        public void Dispose()=>Disposals++;
    }
    private sealed class Setup : IAsyncDisposable
    {
        public Clock Clock=new(); public Capture Capture=new(); public Analyzer Analyzer=new();
        public Factory Factory; public CameraPrototype Camera;
        public Setup() { Factory=new(Capture); Camera=new(Factory,()=>Analyzer,Clock); }
        public async Task Start()
        {
            Camera.SetAllowed(true); Assert.True(Camera.Start(Device));
            Assert.True(await Camera.WaitForStartupAsync().WaitAsync(TimeSpan.FromSeconds(5)));
        }
        public async Task Baseline()
        {
            var bytes=Capture.Send(Clock); Assert.NotNull(bytes); await Camera.WaitForProcessingAsync(); Assert.All(bytes,b=>Assert.Equal(0,b));
            Clock.Advance(1);
        }
        public async ValueTask DisposeAsync() { Analyzer.Block?.Set(); await Camera.DisposeAsync(); Analyzer.Block?.Dispose(); }
    }
    [Fact]
    public async Task OffByDefaultExplicitStartUsesExactSelectionAndStopRequiresAnotherStart()
    {
        await using var s=new Setup(); Assert.Equal(CameraState.Stopped,s.Camera.Snapshot.State); Assert.Equal(0,s.Factory.Opens);
        Assert.False(s.Camera.Start(Device)); s.Camera.SetAllowed(true); Assert.False(s.Camera.Start(null));
        await s.Start(); Assert.Equal(Device,s.Factory.Selected); Assert.False(s.Camera.Start(Device));
        await s.Camera.StopAsync("Stopped by you."); Assert.Equal(CameraState.Stopped,s.Camera.Snapshot.State);
        Assert.Equal(FaceObservation.Unknown,s.Camera.Snapshot.Observation); Assert.Equal(1,s.Capture.Stops); Assert.Equal(1,s.Capture.Disposals); Assert.Equal(1,s.Analyzer.Disposals);
        s.Camera.SetAllowed(true); Assert.Equal(1,s.Factory.Opens); Assert.False(s.Camera.IsActive);
    }
    [Theory]
    [InlineData(FaceObservation.FaceDetected)] [InlineData(FaceObservation.NoFaceDetected)]
    [InlineData(FaceObservation.MultipleFacesDetected)] [InlineData(FaceObservation.Unknown)]
    public async Task StatesAreSeparateAndFirstFrameIsOnlyABaseline(FaceObservation result)
    {
        await using var s=new Setup(); await s.Start(); s.Analyzer.Result=result;
        await s.Baseline(); Assert.Equal(FaceObservation.Unknown,s.Camera.Snapshot.Observation); Assert.Equal(0,s.Analyzer.Calls);
        s.Capture.Send(s.Clock,2); await s.Camera.WaitForProcessingAsync();
        Assert.Equal(result,s.Camera.Snapshot.Observation); Assert.Equal(1,s.Analyzer.Calls);
    }
    [Fact]
    public async Task CadenceAndBusyWorkerDropInsteadOfQueuingAndClearOwnedBuffers()
    {
        await using var s=new Setup(); await s.Start(); await s.Baseline();
        s.Analyzer.Block=new(false); var bytes=s.Capture.Send(s.Clock,2);
        await s.Analyzer.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        s.Clock.Advance(1); for(var i=0;i<100;i++)Assert.Null(s.Capture.Send(s.Clock,3+i));
        Assert.Equal(1,s.Analyzer.Calls); Assert.Equal(100,s.Camera.Snapshot.Dropped);
        s.Analyzer.Block.Set(); await s.Camera.WaitForProcessingAsync(); Assert.All(bytes!,b=>Assert.Equal(0,b));
        Assert.Equal(2,s.Camera.Snapshot.Processed);
        Assert.NotNull(s.Capture.Send(s.Clock,103)); await s.Camera.WaitForProcessingAsync();
        Assert.Null(s.Capture.Send(s.Clock,104)); // Same timestamp cannot run another sample.
    }
    [Fact]
    public async Task StaleBecomesUnknownAndNoFramesWatchdogReleasesCapture()
    {
        await using var s=new Setup(); await s.Start(); await s.Baseline();
        s.Camera.PreviewEnabled=true; s.Capture.Send(s.Clock,2); await s.Camera.WaitForProcessingAsync(); Assert.NotNull(s.Camera.TakePreview());
        s.Clock.Advance(3.1); s.Camera.Tick(); Assert.Equal(FaceObservation.Unknown,s.Camera.Snapshot.Observation); Assert.Null(s.Camera.TakePreview());
        s.Clock.Advance(7); s.Camera.Tick(); await s.Camera.WaitForStopAsync();
        Assert.Equal(CameraState.Unavailable,s.Camera.Snapshot.State); Assert.Equal(1,s.Capture.Disposals);
    }
    [Fact]
    public async Task HideOrSessionBoundaryCancelsPendingStartAndNeverResumes()
    {
        await using var s=new Setup(); s.Factory.Delay=new(TaskCreationOptions.RunContinuationsAsynchronously);
        s.Camera.SetAllowed(true); Assert.True(s.Camera.Start(Device));
        s.Camera.SetAllowed(false,"Hidden or session transition"); await s.Camera.WaitForStopAsync();
        Assert.False(await s.Camera.WaitForStartupAsync()); Assert.Equal(CameraState.Stopped,s.Camera.Snapshot.State);
        s.Camera.SetAllowed(true); Assert.False(s.Camera.IsActive); Assert.Equal(FaceObservation.Unknown,s.Camera.Snapshot.Observation);
    }
    [Theory]
    [InlineData(true)] [InlineData(false)]
    public async Task AbsenceDenialAndInitializationFailureRemainUnavailableWithoutPrivateDetails(bool openFailure)
    {
        await using var s=new Setup(); s.Factory.Fail=openFailure; s.Capture.FailStart=!openFailure;
        s.Camera.SetAllowed(true); s.Camera.Start(Device); await s.Camera.WaitForStopAsync();
        Assert.Equal(CameraState.Unavailable,s.Camera.Snapshot.State); Assert.Contains("unavailable",s.Camera.Snapshot.Status);
        Assert.DoesNotContain("Private",s.Camera.Snapshot.Status); Assert.DoesNotContain("sensitive",s.Camera.Snapshot.Status);
        Assert.Equal(1,s.Analyzer.Disposals);
    }
    [Fact]
    public async Task InferenceFailureAndDisconnectionReleaseResources()
    {
        await using var s=new Setup(); await s.Start(); await s.Baseline(); s.Analyzer.Throw=true;
        s.Capture.Send(s.Clock,2); await s.Camera.WaitForStopAsync();
        Assert.Equal(CameraState.Unavailable,s.Camera.Snapshot.State); Assert.Equal(1,s.Capture.Disposals);
        Assert.DoesNotContain("private",s.Camera.Snapshot.Status);
    }
    [Fact]
    public async Task DisconnectSignalStopsEvenWithARecentObservation()
    {
        await using var s=new Setup(); await s.Start(); s.Capture.Fail!(); await s.Camera.WaitForStopAsync();
        Assert.Equal(CameraState.Unavailable,s.Camera.Snapshot.State); Assert.Equal(1,s.Capture.Stops);
    }
    [Fact]
    public async Task StopDuringInferenceInvalidatesLateObservationAndPreview()
    {
        await using var s=new Setup(); await s.Start(); await s.Baseline();
        s.Camera.PreviewEnabled=true; s.Analyzer.Block=new(false); s.Capture.Send(s.Clock,2);
        await s.Analyzer.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5)); var stop=s.Camera.StopAsync();
        Assert.Equal(FaceObservation.Unknown,s.Camera.Snapshot.Observation); Assert.False(stop.IsCompleted);
        s.Analyzer.Block.Set(); await stop; Assert.Null(s.Camera.TakePreview()); Assert.Equal(FaceObservation.Unknown,s.Camera.Snapshot.Observation);
    }
    [Fact]
    public async Task ResultThatAgesDuringInferenceCannotPublishAnObservationOrPreview()
    {
        await using var s=new Setup(); await s.Start(); await s.Baseline();
        s.Camera.PreviewEnabled=true; s.Analyzer.Block=new(false); var bytes=s.Capture.Send(s.Clock,2);
        await s.Analyzer.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        s.Clock.Advance(3.1); s.Analyzer.Block.Set(); await s.Camera.WaitForProcessingAsync();
        Assert.Equal(FaceObservation.Unknown,s.Camera.Snapshot.Observation); Assert.Null(s.Camera.TakePreview());
        Assert.All(bytes!,b=>Assert.Equal(0,b)); Assert.Equal(CameraState.Running,s.Camera.Snapshot.State);
    }
    [Fact]
    public async Task CleanupFailureBlocksFurtherStartUntilProcessExit()
    {
        await using var s=new Setup(); s.Capture.FailDispose=true; await s.Start(); await s.Camera.StopAsync();
        s.Camera.SetAllowed(true); Assert.False(s.Camera.CanStart); Assert.False(s.Camera.Start(Device));
        Assert.Equal(CameraState.Unavailable,s.Camera.Snapshot.State); Assert.Contains("could not be confirmed",s.Camera.Snapshot.Status);
    }
    [Fact]
    public async Task RepeatedSourceTimestampIsUnknownAndNotTreatedAsANewFaceResult()
    {
        await using var s=new Setup(); await s.Start(); await s.Baseline();
        s.Capture.Send(s.Clock,1,TimeSpan.Zero); await s.Camera.WaitForProcessingAsync();
        Assert.Equal(0,s.Analyzer.Calls); Assert.Equal(FaceObservation.Unknown,s.Camera.Snapshot.Observation);
    }
}
