using System.Globalization;

namespace ColumnStore.Bench;

/// <summary>Small helpers that turn numbers into text a class can read at a glance.</summary>
public static class DemoFormat
{
    /// <summary>A bar of block characters. Any value above zero gets at least one block.</summary>
    public static string Bar(double value, double max, int width = 30)
    {
        if (value <= 0 || max <= 0)
        {
            return string.Empty;
        }

        var blocks = (int)Math.Round(value / max * width);
        return new string('█', Math.Clamp(blocks, 1, width));
    }

    public static string Bytes(long bytes) => bytes switch
    {
        < 1024 => Inv($"{bytes:N0} bytes"),
        < 1024 * 1024 => Inv($"{bytes / 1024.0:0.#} KB"),
        < 1024L * 1024 * 1024 => Inv($"{bytes / 1024.0 / 1024:0.#} MB"),
        _ => Inv($"{bytes / 1024.0 / 1024 / 1024:0.##} GB"),
    };

    public static string Millis(double ms) => ms >= 1000 ? Inv($"{ms / 1000:0.##} s") : Inv($"{ms:0.##} ms");

    /// <summary>How many times bigger <paramref name="big"/> is than <paramref name="small"/>, like "12x".</summary>
    public static string Times(double big, double small) =>
        small <= 0 ? "many times" : big / small >= 100 ? Inv($"{big / small:N0}x") : Inv($"{big / small:0.#}x");

    public static string Dollars(long cents) => Inv($"${cents / 100.0:N2}");

    public static string Inv(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
