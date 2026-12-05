using System.Security.Cryptography;
using OpenCvSharp;

namespace EyeCare4U.Camera;

public sealed class OpenCvFaceAnalyzer : IFaceAnalyzer
{
    public const string ModelSha256="0f7d4527844eb514d4a4948e822da90fbb16a34a0bbbbc6adc6498747a5aafb0";
    private readonly CascadeClassifier _detector;
    public OpenCvFaceAnalyzer(string modelPath)
    {
        using var stream=File.OpenRead(modelPath);
        if(!Convert.ToHexString(SHA256.HashData(stream)).Equals(ModelSha256,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Local model checksum mismatch.");
        Cv2.SetNumThreads(1); // CPU Mat processing, one OpenCV worker; no GPU execution provider or UMat.
        _detector=new CascadeClassifier(modelPath);
        if(_detector.Empty()) { _detector.Dispose(); throw new InvalidDataException("Local cascade unavailable."); }
    }
    public FaceAnalysis Analyze(CameraFrame frame,bool preview)
    {
        using var decoded=Cv2.ImDecode(frame.Data,ImreadModes.Grayscale);
        if(decoded.Empty() || decoded.Width>640 || decoded.Height>480) return new(FaceObservation.Unknown);
        using var image=new Mat();
        var scale=Math.Min(1.0,320.0/decoded.Width);
        Cv2.Resize(decoded,image,new Size(Math.Max(1,(int)(decoded.Width*scale)),Math.Max(1,(int)(decoded.Height*scale))));
        Cv2.MeanStdDev(image,out var mean,out var deviation);
        // Conservative, uncalibrated image-quality guard, not a model confidence or accuracy score.
        var usable=mean.Val0 is >=25 and <=230 && deviation.Val0>=8;
        var observation=FaceObservation.Unknown;
        if(usable)
        {
            var faces=_detector.DetectMultiScale(image,1.1,5,HaarDetectionTypes.ScaleImage,new Size(30,30));
            observation=faces.Length switch {0=>FaceObservation.NoFaceDetected,1=>FaceObservation.FaceDetected,_=>FaceObservation.MultipleFacesDetected};
        }
        byte[]? bitmap=null;
        if(preview) Cv2.ImEncode(".bmp",image,out bitmap);
        return new(observation,bitmap);
    }
    public void Dispose()=>_detector.Dispose();
}
