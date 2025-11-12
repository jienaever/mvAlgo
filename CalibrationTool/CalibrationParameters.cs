using OpenCvSharp;
using System.Linq;

namespace CalibrationTool;

public sealed record CalibrationParameters(
    Size ImageSize,
    CalibrationBoardSpec Board,
    double Alpha,
    double Rms,
    Mat CameraMatrix,
    Mat DistCoeffs,
    Mat NewCameraMatrix,
    Rect ValidRoi,
    string Timestamp) 
{
    public static CalibrationParameters Load(string path)
    {
        using var storage = new FileStorage(path, FileStorage.Mode.Read);
        if (!storage.IsOpened())
        {
            throw new InvalidOperationException($"Failed to open calibration file: {path}");
        }

        int width = storage["image_width"].ReadInt();
        int height = storage["image_height"].ReadInt();
        int cols = storage["board_cols"].ReadInt();
        int rows = storage["board_rows"].ReadInt();
        double square = storage["square_size_mm"].ReadDouble();
        double alpha = storage["alpha"].ReadDouble();
        double rms = storage["rms_error"].ReadDouble();
        string timestamp = storage["timestamp"].ReadString();

        var roiArray = storage["roi"].ReadIntVector().ToArray();
        var roi = roiArray.Length >= 4 ? new Rect(roiArray[0], roiArray[1], roiArray[2], roiArray[3]) : new Rect();

        var cameraMatrix = storage["camera_matrix"].ReadMat();
        var distCoeffs = storage["distortion_coefficients"].ReadMat();
        var newCameraNode = storage["new_camera_matrix"];
        var newCameraMatrix = newCameraNode.IsNone ? new Mat() : newCameraNode.ReadMat();

        return new CalibrationParameters(
            new Size(width, height),
            new CalibrationBoardSpec(cols, rows, square),
            alpha,
            rms,
            cameraMatrix,
            distCoeffs,
            newCameraMatrix,
            roi,
            timestamp);
    }
}
