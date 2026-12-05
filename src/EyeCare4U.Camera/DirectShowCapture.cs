using FlashCap;
using FlashCap.Devices;

namespace EyeCare4U.Camera;

public sealed class DirectShowCaptureFactory : ICameraCaptureFactory
{
    public Task<ICameraCapture> OpenAsync(CameraDevice selected,CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<ICameraCapture>(new Session(selected));
    }
    private sealed class Session(CameraDevice selected) : ICameraCapture
    {
        private CaptureDevice? _device;
        public string FormatDescription { get; private set; }="format not selected";
        public async Task StartAsync(Func<bool> reserve,Action<CameraFrame> frame,Action failed,CancellationToken cancellationToken)
        {
            // Executed only after explicit Start, on the prototype's worker. No numeric camera index or default-device fallback.
            var descriptor=new DirectShowDevices().EnumerateDescriptors().FirstOrDefault(d=>
                d.Identity is string id && id.Equals(selected.Id,StringComparison.OrdinalIgnoreCase))
                ??throw new InvalidOperationException("Selected camera is unavailable.");
            var format=descriptor.Characteristics.Where(c=>c.Width is >=160 and <=640 && c.Height is >=120 and <=480 &&
                c.PixelFormat is PixelFormats.RGB24 or PixelFormats.RGB32 or PixelFormats.ARGB32 or PixelFormats.JPEG or PixelFormats.YUYV or PixelFormats.NV12)
                .OrderBy(c=>Math.Abs(c.Width-320)+Math.Abs(c.Height-240)).ThenBy(c=>(double)c.FramesPerSecond).FirstOrDefault()
                ??throw new NotSupportedException("No bounded supported camera format.");
            FormatDescription=format.ToString();
            void Receive(PixelBufferScope scope)
            {
                if(cancellationToken.IsCancellationRequested || !reserve()) return;
                try
                {
                    var arrival=TimeProvider.System.GetTimestamp();
                    var bytes=scope.Buffer.ExtractImage(); // Owned copy; the library releases its single callback buffer on return.
                    frame(new(bytes,arrival,scope.Buffer.FrameIndex,scope.Buffer.Timestamp));
                }
                catch(Exception) { failed(); } // Never throw across the native callback boundary or log frames/device IDs.
            }
            // Default library processing is non-scattering, maximum one queued callback; all extra frames are discarded.
            _device=await descriptor.OpenAsync(format,(PixelBufferArrivedDelegate)Receive,cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            await _device.StartAsync(cancellationToken).ConfigureAwait(false);
        }
        public async Task StopAsync()
        {
            if(_device is not null) await _device.StopAsync().ConfigureAwait(false);
        }
        public async ValueTask DisposeAsync()
        {
            if(_device is not null) { var device=_device; _device=null; await device.DisposeAsync().ConfigureAwait(false); }
        }
    }
}
