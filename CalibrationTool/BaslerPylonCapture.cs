#if HAS_PYLON
using Basler.Pylon;
using OpenCvSharp;

namespace CalibrationTool;

public sealed class BaslerPylonCapture : IDisposable
{
    private readonly string? _serial;
    private readonly TextWriter _stderr;
    private Camera? _camera;

    public BaslerPylonCapture(string? serial, TextWriter stderr)
    {
        _serial = serial;
        _stderr = stderr;
    }

    public void Start()
    {
        if (_camera is not null)
        {
            return;
        }

        _camera = string.IsNullOrWhiteSpace(_serial)
            ? new Camera()
            : new Camera(CameraSelectionStrategy.SerialNumber, _serial);

        _camera.Open();
        _camera.Parameters[PLCamera.AcquisitionMode].SetValue(PLCamera.AcquisitionMode.Continuous);
        _camera.StreamGrabber.Start(GrabStrategy.LatestImages, GrabLoop.ProvidedByStreamGrabber);
    }

    public Mat? Grab()
    {
        if (_camera is null)
        {
            throw new InvalidOperationException("Camera not started.");
        }

        IGrabResult? result = null;
        try
        {
            result = _camera.StreamGrabber.RetrieveResult(5000, TimeoutHandling.ThrowException);
            if (!result.GrabSucceeded)
            {
                _stderr.WriteLine($"Grab failed: {result.ErrorCode} {result.ErrorDescription}");
                return null;
            }

            using var converter = new PixelDataConverter();
            converter.OutputPixelFormat = PixelType.BGR8packed;
            using var image = new Mat(result.Height, result.Width, MatType.CV_8UC3);
            converter.Convert(image.Data, (uint)(image.Step() * image.Rows), result);
            return image.Clone();
        }
        catch (Exception ex)
        {
            _stderr.WriteLine($"Grab error: {ex.Message}");
            return null;
        }
        finally
        {
            result?.Dispose();
        }
    }

    public void Dispose()
    {
        try
        {
            _camera?.StreamGrabber.Stop();
        }
        catch
        {
            // ignored
        }
        finally
        {
            _camera?.Dispose();
            _camera = null;
        }
    }
}
#endif
