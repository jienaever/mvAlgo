namespace CalibrationTool;

public sealed record CalibrationBoardSpec(int InnerCornersCols, int InnerCornersRows, double SquareSizeMillimetres)
{
    public int TotalSquaresCols => InnerCornersCols + 1;
    public int TotalSquaresRows => InnerCornersRows + 1;
}
