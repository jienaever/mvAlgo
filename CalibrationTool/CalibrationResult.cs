using OpenCvSharp;

namespace CalibrationTool;

public sealed record CalibrationResult(
    DateTimeOffset Timestamp,
    CalibrationBoardSpec Board,
    Size ImageSize,
    double Alpha,
    double Rms,
    Mat CameraMatrix,
    Mat DistCoeffs,
    Mat NewCameraMatrix,
    Rect ValidRoi,
    string[] ImageFiles);
