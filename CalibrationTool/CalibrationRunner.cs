using OpenCvSharp;
using System.Linq;

namespace CalibrationTool;

public sealed class CalibrationRunner
{
    private readonly CalibrationBoardSpec _board;
    private readonly double _alpha;
    private readonly TextWriter _stdout;
    private readonly TextWriter _stderr;

    public CalibrationRunner(CalibrationBoardSpec board, double alpha, TextWriter stdout, TextWriter stderr)
    {
        _board = board;
        _alpha = alpha;
        _stdout = stdout;
        _stderr = stderr;
    }

    public CalibrationDataset LoadFromDirectory(string directory)
    {
        if (!Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException(directory);
        }

        var dataset = new CalibrationDataset();
        var imageFiles = Directory.EnumerateFiles(directory)
            .Where(f => IsImageFile(f))
            .OrderBy(f => f)
            .ToList();

        foreach (string file in imageFiles)
        {
            using var image = Cv2.ImRead(file, ImreadModes.Color);
            if (image.Empty())
            {
                continue;
            }

            if (TryDetectCorners(image, out Point2f[]? corners))
            {
                dataset.ImagePoints.Add(corners);
                dataset.ObjectPoints.Add(CreateObjectPoints());
                dataset.ImageFiles.Add(file);
                dataset.ImageSize = image.Size();
                _stdout.WriteLine($"✔ Detected corners in {Path.GetFileName(file)}");
            }
            else
            {
                _stderr.WriteLine($"⚠ Failed to detect corners in {Path.GetFileName(file)}");
            }
        }

        return dataset;
    }

#if HAS_PYLON
    public CalibrationDataset CaptureFromBasler(string? serial, int targetCount, string? saveDirectory)
    {
        if (targetCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(targetCount));
        }

        if (!string.IsNullOrWhiteSpace(saveDirectory))
        {
            Directory.CreateDirectory(saveDirectory);
        }

        using var capture = new BaslerPylonCapture(serial, _stderr);
        capture.Start();

        var dataset = new CalibrationDataset();
        var templateObjectPoints = CreateObjectPoints();

        using var window = new Window("Calibration capture", WindowFlags.Normal);

        while (dataset.ImagePoints.Count < targetCount)
        {
            var grabbed = capture.Grab();
            if (grabbed is null || grabbed.Empty())
            {
                grabbed?.Dispose();
                continue;
            }

            using var frame = grabbed;

            var preview = frame.Clone();
            if (TryDetectCorners(frame, out Point2f[]? corners))
            {
                Cv2.DrawChessboardCorners(preview, new Size(_board.InnerCornersCols, _board.InnerCornersRows), corners, true);
                Cv2.PutText(preview, "Press SPACE to accept", new Point(30, 40), HersheyFonts.HersheySimplex, 1.0, Scalar.LimeGreen, 2);
            }
            else
            {
                Cv2.PutText(preview, "Chessboard not detected", new Point(30, 40), HersheyFonts.HersheySimplex, 1.0, Scalar.Yellow, 2);
            }

            Cv2.PutText(preview, $"Captured: {dataset.ImagePoints.Count}/{targetCount}", new Point(30, 80), HersheyFonts.HersheySimplex, 1.0, Scalar.Cyan, 2);
            Cv2.PutText(preview, "Press ESC to abort", new Point(30, 120), HersheyFonts.HersheySimplex, 1.0, Scalar.LightGray, 2);
            Cv2.ImShow("Calibration capture", preview);

            int key = Cv2.WaitKey(1) & 0xFF;
            if (key == 27)
            {
                break;
            }

            if (key == ' ' && corners is not null)
            {
                dataset.ImagePoints.Add(corners);
                dataset.ObjectPoints.Add((Point3f[])templateObjectPoints.Clone());
                dataset.ImageSize = frame.Size();

                string? filePath = null;
                if (!string.IsNullOrWhiteSpace(saveDirectory))
                {
                    filePath = Path.Combine(saveDirectory!, $"calib_{dataset.ImagePoints.Count:00}.png");
                    Cv2.ImWrite(filePath, frame);
                    dataset.ImageFiles.Add(filePath);
                }
                else
                {
                    dataset.ImageFiles.Add($"Frame {dataset.ImagePoints.Count}");
                }

                _stdout.WriteLine($"Captured frame {dataset.ImagePoints.Count} {(filePath is null ? string.Empty : $"-> {filePath}")}");
            }
        }

        Cv2.DestroyWindow("Calibration capture");

        return dataset;
    }
#endif

    public CalibrationResult Calibrate(CalibrationDataset dataset)
    {
        if (dataset.ImagePoints.Count != dataset.ObjectPoints.Count)
        {
            throw new InvalidOperationException("Dataset mismatch between image and object points.");
        }

        using var cameraMatrix = Mat.Eye(3, 3, MatType.CV_64FC1);
        using var distCoeffs = new Mat(8, 1, MatType.CV_64FC1, Scalar.All(0));

        var criteria = new TermCriteria(CriteriaTypes.MaxIter | CriteriaTypes.Eps, 100, 1e-6);

        double rms = Cv2.CalibrateCamera(
            dataset.ObjectPoints.Select(arr => arr.ToArray()).ToArray(),
            dataset.ImagePoints.Select(arr => arr.ToArray()).ToArray(),
            dataset.ImageSize,
            cameraMatrix,
            distCoeffs,
            out var rvecs,
            out var tvecs,
            CalibrationFlags.FixK4 | CalibrationFlags.FixK5 | CalibrationFlags.FixK6,
            criteria);

        _stdout.WriteLine($"Calibration RMS error: {rms:F4} px");

        using var newCameraMatrix = Cv2.GetOptimalNewCameraMatrix(cameraMatrix, distCoeffs, dataset.ImageSize, _alpha, dataset.ImageSize, out Rect roi);

        return new CalibrationResult(
            DateTimeOffset.UtcNow,
            _board,
            dataset.ImageSize,
            _alpha,
            rms,
            cameraMatrix.Clone(),
            distCoeffs.Clone(),
            newCameraMatrix.Clone(),
            roi,
            dataset.ImageFiles.ToArray());
    }

    private bool TryDetectCorners(Mat image, out Point2f[]? corners)
    {
        using var gray = image.Channels() == 1 ? image.Clone() : image.CvtColor(ColorConversionCodes.BGR2GRAY);
        var patternSize = new Size(_board.InnerCornersCols, _board.InnerCornersRows);

        bool found = Cv2.FindChessboardCorners(gray, patternSize, out corners, ChessboardFlags.AdaptiveThresh | ChessboardFlags.NormalizeImage);
        if (!found || corners is null)
        {
            corners = null;
            return false;
        }

        var criteria = new TermCriteria(CriteriaTypes.Eps | CriteriaTypes.MaxIter, 60, 0.001);
        Cv2.CornerSubPix(gray, corners, new Size(11, 11), new Size(-1, -1), criteria);
        return true;
    }

    public static bool IsImageFile(string path)
    {
        string ext = Path.GetExtension(path).ToLowerInvariant();
        return ext is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".tif" or ".tiff";
    }

    private Point3f[] CreateObjectPoints()
    {
        var points = new List<Point3f>(_board.InnerCornersCols * _board.InnerCornersRows);
        for (int row = 0; row < _board.InnerCornersRows; row++)
        {
            for (int col = 0; col < _board.InnerCornersCols; col++)
            {
                points.Add(new Point3f((float)(col * _board.SquareSizeMillimetres), (float)(row * _board.SquareSizeMillimetres), 0f));
            }
        }

        return points.ToArray();
    }
}
