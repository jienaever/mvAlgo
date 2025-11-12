using OpenCvSharp;

namespace CalibrationTool;

public static class CheckerboardGenerator
{
    public static void Generate(CalibrationBoardSpec board, int dpi, string outputPath)
    {
        if (dpi <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(dpi));
        }

        double squareInches = board.SquareSizeMillimetres / 25.4;
        int squarePixels = (int)Math.Round(squareInches * dpi);
        if (squarePixels < 10)
        {
            throw new InvalidOperationException("Calculated square size is too small. Reduce DPI or increase square size.");
        }

        int width = board.TotalSquaresCols * squarePixels;
        int height = board.TotalSquaresRows * squarePixels;

        using var image = new Mat(height, width, MatType.CV_8UC1, Scalar.White);

        for (int y = 0; y < board.TotalSquaresRows; y++)
        {
            for (int x = 0; x < board.TotalSquaresCols; x++)
            {
                if ((x + y) % 2 == 0)
                {
                    var roi = new Rect(x * squarePixels, y * squarePixels, squarePixels, squarePixels);
                    image[roi].SetTo(Scalar.Black);
                }
            }
        }

        // Add a 5 mm white margin around the board for printing.
        int marginPixels = (int)Math.Round((5.0 / 25.4) * dpi);
        int marginWidth = width + marginPixels * 2;
        int marginHeight = height + marginPixels * 2;
        using var withMargin = new Mat(marginHeight, marginWidth, MatType.CV_8UC1, Scalar.White);
        image.CopyTo(withMargin[new Rect(marginPixels, marginPixels, width, height)]);

        string metadata = $"{board.InnerCornersCols}x{board.InnerCornersRows} inner corners | {board.SquareSizeMillimetres} mm | {dpi} dpi";
        Cv2.PutText(withMargin, metadata, new Point(marginPixels, marginHeight - marginPixels / 2), HersheyFonts.HersheySimplex, 0.6, Scalar.Black, 1);

        Cv2.ImWrite(outputPath, withMargin);
    }
}
