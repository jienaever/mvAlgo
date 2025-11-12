using System.Globalization;

namespace CalibrationTool;

internal sealed class OptionParser
{
    private readonly Dictionary<string, string> _values = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _flags = new(StringComparer.OrdinalIgnoreCase);

    private OptionParser() { }

    public static OptionParser Parse(string[] args)
    {
        var parser = new OptionParser();
        for (int i = 0; i < args.Length; i++)
        {
            string token = args[i];
            if (!token.StartsWith("--", StringComparison.Ordinal))
            {
                throw new ArgumentException($"Unexpected token '{token}'. Options must start with --");
            }

            string key = token[2..];
            if (i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
            {
                parser._values[key] = args[++i];
            }
            else
            {
                parser._flags.Add(key);
            }
        }

        return parser;
    }

    public string GetString(string key, string? defaultValue = null)
    {
        if (_values.TryGetValue(key, out string? value))
        {
            return value;
        }

        if (defaultValue is not null)
        {
            return defaultValue;
        }

        throw new ArgumentException($"Missing required option --{key}");
    }

    public string? TryGetString(string key)
    {
        return _values.TryGetValue(key, out string? value) ? value : null;
    }

    public int GetInt(string key, int defaultValue)
    {
        if (_values.TryGetValue(key, out string? value) && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int result))
        {
            return result;
        }

        return defaultValue;
    }

    public double GetDouble(string key, double defaultValue)
    {
        if (_values.TryGetValue(key, out string? value) && double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double result))
        {
            return result;
        }

        return defaultValue;
    }

    public double? TryGetDouble(string key)
    {
        if (_values.TryGetValue(key, out string? value) && double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double result))
        {
            return result;
        }

        return null;
    }

    public bool HasFlag(string key) => _flags.Contains(key);
}
