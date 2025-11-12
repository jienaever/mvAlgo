using OpenCvSharp;

namespace CalibrationTool;

public static class CalibrationResultWriter
{
    public static void Write(string path, CalibrationResult result)
    {
        using var storage = new FileStorage(path, FileStorage.Mode.Write | FileStorage.Mode.FormatYaml);
        storage.Write("timestamp", result.Timestamp.ToString("O"));
        storage.Write("image_width", result.ImageSize.Width);
        storage.Write("image_height", result.ImageSize.Height);
        storage.Write("board_cols", result.Board.InnerCornersCols);
        storage.Write("board_rows", result.Board.InnerCornersRows);
        storage.Write("square_size_mm", result.Board.SquareSizeMillimetres);
        storage.Write("alpha", result.Alpha);
        storage.Write("rms_error", result.Rms);
        storage.Write("camera_matrix", result.CameraMatrix);
        storage.Write("distortion_coefficients", result.DistCoeffs);
        storage.Write("new_camera_matrix", result.NewCameraMatrix);
        storage.Write("roi", new[] { result.ValidRoi.X, result.ValidRoi.Y, result.ValidRoi.Width, result.ValidRoi.Height });
        storage.Write("images", result.ImageFiles);
    }
}
