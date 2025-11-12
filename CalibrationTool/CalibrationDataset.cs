using OpenCvSharp;

namespace CalibrationTool;

public sealed class CalibrationDataset
{
    public List<Point2f[]> ImagePoints { get; } = new();
    public List<Point3f[]> ObjectPoints { get; } = new();
    public List<string> ImageFiles { get; } = new();
    public Size ImageSize { get; set; }
}
