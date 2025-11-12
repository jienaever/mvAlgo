using OpenCvSharp;

namespace CalibrationTool;

public sealed class Undistorter : IDisposable
{
    private readonly CalibrationParameters _parameters;
    private readonly bool _crop;
    private readonly TextWriter _stdout;
    private readonly Mat _newCameraMatrix;
    private readonly Rect _roi;
    private readonly Mat _map1 = new();
    private readonly Mat _map2 = new();
    private bool _mapsInitialized;

    public Undistorter(CalibrationParameters parameters, bool crop, TextWriter stdout)
    {
        _parameters = parameters;
        _crop = crop;
        _stdout = stdout;

        double alpha = double.IsNaN(parameters.Alpha) ? 0.0 : Math.Clamp(parameters.Alpha, 0.0, 1.0);

        if (!parameters.NewCameraMatrix.Empty() && Math.Abs(alpha - parameters.Alpha) < 1e-9)
        {
            _newCameraMatrix = parameters.NewCameraMatrix.Clone();
            _roi = parameters.ValidRoi;
        }
        else
        {
            _newCameraMatrix = Cv2.GetOptimalNewCameraMatrix(
                parameters.CameraMatrix,
                parameters.DistCoeffs,
                parameters.ImageSize,
                alpha,
                parameters.ImageSize,
                out _roi);
        }
    }

    public void Process(string inputPath, string outputPath)
    {
        if (File.Exists(inputPath))
        {
            ProcessFile(inputPath, outputPath);
            return;
        }

        if (Directory.Exists(inputPath))
        {
            Directory.CreateDirectory(outputPath);
            foreach (var file in Directory.EnumerateFiles(inputPath).Where(CalibrationRunner.IsImageFile))
            {
                string name = Path.GetFileName(file);
                string dest = Path.Combine(outputPath, name);
                ProcessFile(file, dest);
            }

            return;
        }

        throw new FileNotFoundException($"Input path not found: {inputPath}");
    }

    private void ProcessFile(string file, string dest)
    {
        using var image = Cv2.ImRead(file, ImreadModes.Color);
        if (image.Empty())
        {
            _stdout.WriteLine($"Skipping unreadable image {file}");
            return;
        }

        if (image.Size() != _parameters.ImageSize)
        {
            _stdout.WriteLine($"⚠ Image {file} resolution {image.Width}x{image.Height} differs from calibration {_parameters.ImageSize.Width}x{_parameters.ImageSize.Height}. Resizing to match.");
            Cv2.Resize(image, image, _parameters.ImageSize);
        }

        EnsureMaps();
        using var undistorted = new Mat();
        Cv2.Remap(image, undistorted, _map1, _map2, InterpolationFlags.Linear, BorderTypes.Constant);

        Mat output = undistorted;
        if (_crop && _roi.Width > 0 && _roi.Height > 0)
        {
            output = undistorted[_roi];
        }

        Cv2.ImWrite(dest, output);
        _stdout.WriteLine($"Undistorted {Path.GetFileName(file)} -> {dest}");
    }

    private void EnsureMaps()
    {
        if (_mapsInitialized)
        {
            return;
        }

        Cv2.InitUndistortRectifyMap(_parameters.CameraMatrix, _parameters.DistCoeffs, new Mat(), _newCameraMatrix, _parameters.ImageSize, MatType.CV_16SC2, _map1, _map2);
        _mapsInitialized = true;
    }

    public void Dispose()
    {
        _newCameraMatrix.Dispose();
        _map1.Dispose();
        _map2.Dispose();
    }
}
