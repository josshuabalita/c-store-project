using System.Globalization;

namespace ColumnStore.Bench;

public static class ResultsCsv
{
    public static void Write(string path, string header, IEnumerable<object[]> rows)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var writer = new StreamWriter(path, append: false);
        writer.Write(header);
        writer.Write('\n');
        foreach (var row in rows)
        {
            writer.Write(string.Join(',', row.Select(Format)));
            writer.Write('\n');
        }
    }

    private static string Format(object value) => value switch
    {
        double d => d.ToString("0.###", CultureInfo.InvariantCulture),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => Quote(value.ToString() ?? string.Empty),
    };

    private static string Quote(string text) =>
        text.AsSpan().IndexOfAny(',', '"', (char)10) >= 0 ? "\"" + text.Replace("\"", "\"\"") + "\"" : text;
}
