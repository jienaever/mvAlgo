using OpenCvSharp;
using System.Globalization;

namespace CalibrationTool;

public sealed class CalibrationApp
{
    private readonly TextWriter _stdout;
    private readonly TextWriter _stderr;

    public CalibrationApp(TextWriter? stdout = null, TextWriter? stderr = null)
    {
        _stdout = stdout ?? Console.Out;
        _stderr = stderr ?? Console.Error;
    }

    public int Run(string[] args)
    {
        if (args.Length == 0)
        {
            PrintUsage();
            return 1;
        }

        try
        {
            return args[0].ToLowerInvariant() switch
            {
                "generate-board" => GenerateBoard(args.Skip(1).ToArray()),
                "calibrate" => Calibrate(args.Skip(1).ToArray()),
                "undistort" => Undistort(args.Skip(1).ToArray()),
                "help" => PrintUsage(),
                _ => UnknownCommand(args[0])
            };
        }
        catch (Exception ex)
        {
            _stderr.WriteLine($"Error: {ex.Message}");
            _stderr.WriteLine(ex.StackTrace);
            return -1;
        }
    }

    private int UnknownCommand(string command)
    {
        _stderr.WriteLine($"Unknown command: {command}");
        PrintUsage();
        return 1;
    }

    private int PrintUsage()
    {
        _stdout.WriteLine("Basler/OpenCV calibration helper");
        _stdout.WriteLine();
        _stdout.WriteLine("Usage:");
        _stdout.WriteLine("  CalibrationTool generate-board [options]");
        _stdout.WriteLine("  CalibrationTool calibrate [options]");
        _stdout.WriteLine("  CalibrationTool undistort [options]");
        _stdout.WriteLine();
        _stdout.WriteLine("generate-board options:");
        _stdout.WriteLine("  --cols <int>           Number of inner corners horizontally (default: 10)");
        _stdout.WriteLine("  --rows <int>           Number of inner corners vertically (default: 7)");
        _stdout.WriteLine("  --square-mm <double>   Checker square size in millimetres (default: 20)");
        _stdout.WriteLine("  --dpi <int>            Output DPI for printing (default: 600)");
        _stdout.WriteLine("  --output <file>        Output PNG/PDF path (default: board.png)");
        _stdout.WriteLine();
        _stdout.WriteLine("calibrate options:");
        _stdout.WriteLine("  --cols <int>           Inner corners horizontally (default: 10)");
        _stdout.WriteLine("  --rows <int>           Inner corners vertically (default: 7)");
        _stdout.WriteLine("  --square-mm <double>   Checker square size in millimetres (default: 20)");
        _stdout.WriteLine("  --output <file>        Calibration YAML output path (default: calibration.yaml)");
        _stdout.WriteLine("  --alpha <double>       Alpha for getOptimalNewCameraMatrix (default: 0.0)");
        _stdout.WriteLine("  --target <int>         Desired number of successful frames (default: 20)");
        _stdout.WriteLine("  --save-raw <dir>       Optional folder to store captured images");
        _stdout.WriteLine("  --images <dir>         If set, load existing images instead of live capture");
#if HAS_PYLON
        _stdout.WriteLine("  --serial <string>      Optional Basler camera serial number");
#else
        _stdout.WriteLine("  --images <dir>         (Basler live capture disabled in this build)");
#endif
        _stdout.WriteLine();
        _stdout.WriteLine("undistort options:");
        _stdout.WriteLine("  --input <path>         Input image file or directory");
        _stdout.WriteLine("  --output <path>        Output file or directory");
        _stdout.WriteLine("  --params <file>        Calibration YAML file (default: calibration.yaml)");
        _stdout.WriteLine("  --alpha <double>       Optional override alpha for new camera matrix");
        _stdout.WriteLine("  --crop                 Apply ROI cropping to the output images");
        return 0;
    }

    private int GenerateBoard(string[] args)
    {
        var options = OptionParser.Parse(args);
        int cols = options.GetInt("cols", 10);
        int rows = options.GetInt("rows", 7);
        double squareMm = options.GetDouble("square-mm", 20.0);
        int dpi = options.GetInt("dpi", 600);
        string output = options.GetString("output", "board.png");

        var board = new CalibrationBoardSpec(cols, rows, squareMm);
        CheckerboardGenerator.Generate(board, dpi, output);
        _stdout.WriteLine($"Generated checkerboard ({cols}x{rows} inner corners, {squareMm} mm squares) at {output}.");
        return 0;
    }

    private int Calibrate(string[] args)
    {
        var options = OptionParser.Parse(args);
        int cols = options.GetInt("cols", 10);
        int rows = options.GetInt("rows", 7);
        double squareMm = options.GetDouble("square-mm", 20.0);
        double alpha = Math.Clamp(options.GetDouble("alpha", 0.0), 0.0, 1.0);
        int target = options.GetInt("target", 20);
        string output = options.GetString("output", "calibration.yaml");
        string? rawDir = options.TryGetString("save-raw");
        string? imageDir = options.TryGetString("images");
        string? serial = options.TryGetString("serial");

        if (cols < 2 || rows < 2)
        {
            throw new ArgumentException("Chessboard requires at least 2x2 inner corners.");
        }

        var board = new CalibrationBoardSpec(cols, rows, squareMm);
        var runner = new CalibrationRunner(board, alpha, _stdout, _stderr);

        CalibrationDataset dataset;
        if (!string.IsNullOrWhiteSpace(imageDir))
        {
            dataset = runner.LoadFromDirectory(imageDir);
        }
        else
        {
#if HAS_PYLON
            dataset = runner.CaptureFromBasler(serial, target, rawDir);
#else
            throw new InvalidOperationException("This build was compiled without Basler Pylon support. Provide --images <dir> instead.");
#endif
        }

        if (dataset.ImagePoints.Count == 0)
        {
            throw new InvalidOperationException("No valid calibration images were collected.");
        }

        var result = runner.Calibrate(dataset);
        CalibrationResultWriter.Write(output, result);
        _stdout.WriteLine($"Calibration complete. RMS error: {result.Rms:F4} px. Saved to {output}.");
        return 0;
    }

    private int Undistort(string[] args)
    {
        var options = OptionParser.Parse(args);
        string input = options.GetString("input");
        string output = options.GetString("output");
        string paramFile = options.GetString("params", "calibration.yaml");
        double? alphaOverride = options.TryGetDouble("alpha");
        bool crop = options.HasFlag("crop");

        var parameters = CalibrationParameters.Load(paramFile);
        if (alphaOverride.HasValue)
        {
            parameters = parameters with { Alpha = alphaOverride.Value, NewCameraMatrix = new Mat() };
        }

        using var undistorter = new Undistorter(parameters, crop, _stdout);
        undistorter.Process(input, output);
        return 0;
    }
}
