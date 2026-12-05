namespace EyeCare4U.Camera;

public enum CameraState { Stopped, Starting, Running, Stopping, Unavailable }
public enum FaceObservation { Unknown, FaceDetected, NoFaceDetected, MultipleFacesDetected }
public sealed record CameraDevice(string Id,string Name)
{
    public override string ToString()=>Name;
}
public sealed record CameraSnapshot(CameraState State,FaceObservation Observation,string Status,long Processed,long Dropped,double LastProcessingMilliseconds);

/// <summary>Owned, encoded in-memory image. No file path, identity or persistent observation.</summary>
public sealed class CameraFrame(byte[] data,long arrivalTimestamp,long sequence,TimeSpan sourceTime) : IDisposable
{
    public byte[] Data { get; }=data;
    public long ArrivalTimestamp { get; }=arrivalTimestamp;
    public long Sequence { get; }=sequence;
    public TimeSpan SourceTime { get; }=sourceTime;
    public void Dispose()=>Array.Clear(Data);
}
public sealed record FaceAnalysis(FaceObservation Observation,byte[]? Preview=null);
public interface ICameraCatalog { Task<IReadOnlyList<CameraDevice>> ListAsync(CancellationToken cancellationToken); }
public interface ICameraCapture : IAsyncDisposable
{
    string FormatDescription=>"format not reported";
    Task StartAsync(Func<bool> reserve,Action<CameraFrame> frame,Action failed,CancellationToken cancellationToken);
    Task StopAsync();
}
public interface ICameraCaptureFactory { Task<ICameraCapture> OpenAsync(CameraDevice selected,CancellationToken cancellationToken); }
public interface IFaceAnalyzer : IDisposable { FaceAnalysis Analyze(CameraFrame frame,bool preview); }
