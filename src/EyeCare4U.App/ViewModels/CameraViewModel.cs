using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using EyeCare4U.Camera;

namespace EyeCare4U.App.ViewModels;

public sealed class CameraViewModel : INotifyPropertyChanged,IAsyncDisposable
{
    private readonly CameraPrototype _prototype;
    private readonly ICameraCatalog _catalog;
    private readonly CancellationTokenSource _listingCancellation=new();
    private Task _listing=Task.CompletedTask;
    private bool _inView,_sessionAvailable,_disposed,_listingBusy;
    private CameraDevice? _selected;
    private CameraState _lastState=CameraState.Stopped;
    private long _lastProcessed=-1;
    private string _previewNote="";
    private string _catalogStatus="Camera is off. List cameras to choose a device; capture starts only after Start camera prototype.";
    public CameraViewModel(CameraPrototype prototype,ICameraCatalog catalog)
    {
        _prototype=prototype; _catalog=catalog;
        ListCommand=new(()=>_listing=ListAsync(),()=>!_disposed&&!_listingBusy&&!_prototype.IsActive);
        StartCommand=new(()=>{if(_prototype.Start(Selected)) Refresh();},()=>!_disposed&&!_listingBusy&&Selected is not null&&_prototype.CanStart);
        StopCommand=new(()=>_ = StopAsync("Stopped by you."),()=>_prototype.IsActive);
    }
    public event PropertyChangedEventHandler? PropertyChanged;
    public ObservableCollection<CameraDevice> Devices { get; }=[];
    public CameraDevice? Selected
    {
        get=>_selected;
        set { if(_prototype.IsActive || _disposed)return; _selected=value; Notify(); }
    }
    public RelayCommand ListCommand { get; }
    public RelayCommand StartCommand { get; }
    public RelayCommand StopCommand { get; }
    public ImageSource? Preview { get; private set; }
    public bool PreviewEnabled
    {
        get=>_prototype.PreviewEnabled;
        set { _previewNote=""; _prototype.PreviewEnabled=value&&CanPreview; if(!value) Preview=null; Notify(); }
    }
    public bool CanSelect=>!_disposed&&!_listingBusy&&!_prototype.IsActive;
    public bool CanPreview=>!_disposed&&_prototype.Snapshot.State==CameraState.Running;
    public string Status=>_prototype.Snapshot.Status+_previewNote;
    public string CatalogStatus=>_catalogStatus;
    public string Observation=>_prototype.Snapshot.State switch
    {
        CameraState.Stopped=>"Camera stopped — no observation.",
        CameraState.Unavailable=>"Camera unavailable/error — Unknown.",
        CameraState.Starting or CameraState.Stopping=>"Unknown — camera is starting or releasing.",
        _=>_prototype.Snapshot.Observation switch
        {
            FaceObservation.FaceDetected=>"Face detected — does not establish presence or attention.",
            FaceObservation.NoFaceDetected=>"No face detected — does not mean user absent.",
            FaceObservation.MultipleFacesDetected=>"Multiple faces detected — observation is ambiguous.",
            _=>"Unknown — baseline, stale, low-quality or unreliable observation."
        }
    };
    public string Metrics
    {
        get { var s=_prototype.Snapshot; return $"Accepted samples: {s.Processed}; skipped callbacks: {s.Dropped}; last processing: {s.LastProcessingMilliseconds:F1} ms. Target ≤1 sample/second."; }
    }
    public string StartAvailability=>_inView&&_sessionAvailable?"Start is explicit; no camera state or selection is restored after restart.":
        "Keep the camera controls in view and the Windows session available/unlocked to Start. Returning never resumes capture.";
    public string Announcement { get; private set; }="";
    public void SetInView(bool inView)
    {
        _inView=inView; UpdateAllowance("Prototype hidden, minimized or scrolled out of view.");
    }
    public void SetSessionAvailable(bool available)
    {
        _sessionAvailable=available; UpdateAllowance("Windows session or monitoring unavailable.");
    }
    private void UpdateAllowance(string reason) { _prototype.SetAllowed(!_disposed&&_inView&&_sessionAvailable,reason); Refresh(); }
    public Task StopAsync(string reason)
    {
        Preview=null; _prototype.PreviewEnabled=false;
        var result=_prototype.StopAsync(reason); Refresh(); return result;
    }
    private async Task ListAsync()
    {
        _listingBusy=true; _catalogStatus="Listing camera metadata; capture remains off."; Notify();
        try
        {
            var found=await _catalog.ListAsync(_listingCancellation.Token);
            if(_disposed)return;
            Devices.Clear(); Selected=null;
            foreach(var device in found) Devices.Add(device);
            _catalogStatus=Devices.Count==0?"No cameras found. Ordinary reminders remain available.":"Select the intended camera, then explicitly Start. No automatic camera fallback.";
        }
        catch(OperationCanceledException) when(_listingCancellation.IsCancellationRequested) { }
        catch(Exception) { _catalogStatus="Camera list unavailable. Check the device/permission and try List cameras again; reminders are unaffected."; }
        finally { _listingBusy=false; Notify(); }
    }
    public Task WaitForListingAsync()=>_listing;
    public void Refresh()
    {
        if(_disposed)return;
        _prototype.Tick(); var snapshot=_prototype.Snapshot;
        var bytes=_prototype.TakePreview();
        try
        {
            if(!CanPreview || !PreviewEnabled) { Preview=null; _prototype.PreviewEnabled=false; }
            else if(bytes is not null)
            {
                using var stream=new MemoryStream(bytes,false);
                var bitmap=new BitmapImage(); bitmap.BeginInit(); bitmap.CacheOption=BitmapCacheOption.OnLoad;
                bitmap.DecodePixelWidth=320; bitmap.StreamSource=stream; bitmap.EndInit(); bitmap.Freeze(); Preview=bitmap;
            }
            else if(snapshot.Observation==FaceObservation.Unknown || snapshot.Processed!=_lastProcessed) Preview=null;
        }
        catch(Exception) { Preview=null; _prototype.PreviewEnabled=false; _previewNote=" Preview could not be displayed and was turned off; ordinary reminders are unaffected."; }
        finally { if(bytes is not null) Array.Clear(bytes); }
        _lastProcessed=snapshot.Processed;
        if(_lastState!=snapshot.State)
        {
            _lastState=snapshot.State;
            Announcement=$"Experimental camera: {snapshot.State}.";
            PropertyChanged?.Invoke(this,new(nameof(Announcement)));
        }
        Notify();
    }
    private void Notify()
    {
        PropertyChanged?.Invoke(this,new(null));
        ListCommand.NotifyCanExecuteChanged(); StartCommand.NotifyCanExecuteChanged(); StopCommand.NotifyCanExecuteChanged();
    }
    public async ValueTask DisposeAsync()
    {
        if(_disposed)return; _disposed=true; Preview=null; _listingCancellation.Cancel();
        await _listing;
        await _prototype.DisposeAsync();
        _listingCancellation.Dispose();
    }
}
