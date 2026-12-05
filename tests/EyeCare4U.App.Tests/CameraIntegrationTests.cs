using EyeCare4U.App.ViewModels;
using EyeCare4U.Camera;
using EyeCare4U.Core;

namespace EyeCare4U.App.Tests;

public sealed class CameraIntegrationTests
{
    private sealed class Clock : TimeProvider
    {
        public long Ticks;
        public override long TimestampFrequency=>TimeSpan.TicksPerSecond;
        public override long GetTimestamp()=>Ticks;
        public void Advance()=>Ticks+=TimeSpan.TicksPerSecond;
    }
    private sealed class Source(Clock clock) : IActivitySource
    {
        public ActivityReading Read()=>new(true,TimeSpan.Zero,(ulong)(clock.Ticks/10000),false);
    }
    private sealed class Capture : ICameraCapture,ICameraCaptureFactory
    {
        public int Opens,Stops,Disposals;
        public Func<bool>? Reserve; public Action<CameraFrame>? Frame;
        public Task<ICameraCapture> OpenAsync(CameraDevice selected,CancellationToken ct) { Opens++; return Task.FromResult<ICameraCapture>(this); }
        public Task StartAsync(Func<bool> reserve,Action<CameraFrame> frame,Action failure,CancellationToken ct) { Reserve=reserve;Frame=frame;return Task.CompletedTask; }
        public Task StopAsync() { Stops++;return Task.CompletedTask; }
        public ValueTask DisposeAsync() { Disposals++;return ValueTask.CompletedTask; }
        public void Send(Clock clock) { if(Reserve?.Invoke()==true)Frame!(new([1,2,3],clock.Ticks,clock.Ticks,TimeSpan.FromTicks(clock.Ticks))); }
    }
    private sealed class Analyzer : IFaceAnalyzer
    {
        public FaceObservation Observation;
        public FaceAnalysis Analyze(CameraFrame frame,bool preview)=>new(Observation,preview?[1,2,3]:null);
        public void Dispose() { }
    }
    private sealed class Catalog : ICameraCatalog
    {
        public int Lists;
        public Task<IReadOnlyList<CameraDevice>> ListAsync(CancellationToken ct) { Lists++;return Task.FromResult<IReadOnlyList<CameraDevice>>([new("selected-only","Synthetic camera")]); }
    }
    private sealed class Notifications : IReminderNotifications { public void ShowDue(){} public void Clear(){} public void Dispose(){} }
    private sealed class Sounds : IReminderSounds { public void Play(SoundCue cue){} public void Stop(){} public void Dispose(){} }
    [Fact]
    public async Task ListingAndReturningToViewNeverStartCaptureAndHideStopsIt()
    {
        var clock=new Clock();var capture=new Capture();var catalog=new Catalog();var prototype=new CameraPrototype(capture,()=>new Analyzer(),clock);
        await using var vm=new CameraViewModel(prototype,catalog);
        Assert.Equal(0,catalog.Lists);Assert.Equal(0,capture.Opens);Assert.False(vm.PreviewEnabled);
        vm.SetInView(true);vm.SetSessionAvailable(true);vm.ListCommand.Execute(null);await vm.WaitForListingAsync();
        Assert.Equal(0,capture.Opens);Assert.False(vm.StartCommand.CanExecute(null));
        vm.Selected=Assert.Single(vm.Devices);vm.StartCommand.Execute(null);Assert.True(await prototype.WaitForStartupAsync());
        vm.SetInView(false);await prototype.WaitForStopAsync();Assert.Equal(1,capture.Disposals);
        vm.SetInView(true);vm.Refresh();Assert.False(prototype.IsActive);Assert.Equal(1,capture.Opens);
    }
    [Fact]
    public async Task CameraObservationsNeverChangeUsageHoldsSnoozeOrBreakCompletion()
    {
        var clock=new Clock();var production=new ActivitySession(new Source(clock),clock);var reference=new ActivitySession(new Source(clock),clock);
        production.Timer.SetInterval(1);reference.Timer.SetInterval(1);
        using var experience=new ReminderExperience(production,new Notifications(),new Sounds(),clock);
        using var control=new ReminderExperience(reference,new Notifications(),new Sounds(),clock);
        var capture=new Capture();var analyzer=new Analyzer();var prototype=new CameraPrototype(capture,()=>analyzer,clock);
        await using var vm=new CameraViewModel(prototype,new Catalog());
        vm.SetInView(true);vm.SetSessionAvailable(true);vm.Selected=new("test","Synthetic");vm.StartCommand.Execute(null);
        Assert.True(await prototype.WaitForStartupAsync());experience.Start();control.Start();
        async Task Step(int i)
        {
            clock.Advance();experience.Refresh();control.Refresh();analyzer.Observation=(FaceObservation)(i%4);capture.Send(clock);
            await prototype.WaitForProcessingAsync();vm.Refresh();
            Assert.Equal(reference.EstimatedActiveTime,production.EstimatedActiveTime);Assert.Equal(reference.IsHeld,production.IsHeld);
            Assert.Equal(control.Mode,experience.Mode);Assert.Equal(control.Remaining,experience.Remaining);Assert.Equal(control.BreakState,experience.BreakState);
        }
        for(var i=0;i<60;i++)await Step(i);
        experience.StartBreak();control.StartBreak();for(var i=0;i<20;i++)await Step(i);
        Assert.Equal(BreakState.Finished,experience.BreakState);Assert.Equal(TimerState.Ready,production.Timer.State);
        experience.Start();control.Start();for(var i=0;i<60;i++)await Step(i);
        experience.Snooze(1);control.Snooze(1);for(var i=0;i<5;i++)await Step(i);
        experience.Pause();control.Pause();for(var i=0;i<5;i++)await Step(i);
        Assert.Equal(TimerState.Paused,experience.SnoozeState);Assert.Equal(TimeSpan.FromSeconds(150),production.EstimatedActiveTime);
    }
    [Fact]
    public async Task PreviewDecodeFailureTurnsPreviewOffWithoutAffectingOrdinaryUse()
    {
        var clock=new Clock();var capture=new Capture();var prototype=new CameraPrototype(capture,()=>new Analyzer(),clock);
        await using var vm=new CameraViewModel(prototype,new Catalog());
        vm.SetInView(true);vm.SetSessionAvailable(true);vm.Selected=new("test","Synthetic");vm.StartCommand.Execute(null);
        Assert.True(await prototype.WaitForStartupAsync());capture.Send(clock);await prototype.WaitForProcessingAsync();
        clock.Advance();vm.PreviewEnabled=true;capture.Send(clock);await prototype.WaitForProcessingAsync();vm.Refresh();
        Assert.False(vm.PreviewEnabled);Assert.Null(vm.Preview);Assert.Contains("Preview could not",vm.Status);
        Assert.Equal(CameraState.Running,prototype.Snapshot.State);
    }
}
