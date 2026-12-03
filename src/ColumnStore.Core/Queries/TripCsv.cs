using System.Globalization;

namespace ColumnStore.Core.Queries;

/// <summary>Reads and writes the CSV made by python/prep_taxi.py, and single-column CSVs from python/make_synthetic.py.</summary>
public static class TripCsv
{
    private const string TripHeader = "vendor,payment_type,passenger_count,pickup_day,distance_hundredths,fare_cents,tip_cents";
    private const string ColumnHeader = "value";

    public static void Write(string path, TripData data)
    {
        using var writer = new StreamWriter(path, append: false);
        writer.Write(TripHeader);
        writer.Write('\n');
        for (var i = 0; i < data.RowCount; i++)
        {
            writer.Write(string.Join(
                ',',
                data.Vendor[i],
                data.PaymentType[i],
                data.PassengerCount[i],
                data.PickupDay[i],
                data.DistanceHundredths[i],
                data.FareCents[i],
                data.TipCents[i]));
            writer.Write('\n');
        }
    }

    /// <summary>Rows must be sorted by vendor, payment type and day, and no number may be negative.</summary>
    public static TripData Read(string path)
    {
        var columns = Enumerable.Range(0, 7).Select(_ => new List<int>()).ToArray();
        var fields = new int[7];
        var lineNumber = 0;
        foreach (var line in File.ReadLines(path))
        {
            lineNumber++;
            if (lineNumber == 1)
            {
                if (line.Trim() != TripHeader)
                {
                    throw new InvalidDataException($"Line 1: expected header '{TripHeader}'.");
                }

                continue;
            }

            if (line.Length == 0)
            {
                continue;
            }

            ParseFields(line, fields, lineNumber);
            var rows = columns[0].Count;
            if (rows > 0 && IsBefore(fields, columns, rows - 1))
            {
                throw new InvalidDataException($"Line {lineNumber}: rows must be sorted by vendor, payment_type, pickup_day.");
            }

            for (var c = 0; c < 7; c++)
            {
                columns[c].Add(fields[c]);
            }
        }

        if (lineNumber == 0)
        {
            throw new InvalidDataException("File is empty.");
        }

        return new TripData(
            columns[0].ToArray(),
            columns[1].ToArray(),
            columns[2].ToArray(),
            columns[3].ToArray(),
            columns[4].ToArray(),
            columns[5].ToArray(),
            columns[6].ToArray());
    }

    public static int[] ReadColumn(string path)
    {
        var values = new List<int>();
        var lineNumber = 0;
        foreach (var line in File.ReadLines(path))
        {
            lineNumber++;
            if (lineNumber == 1)
            {
                if (line.Trim() != ColumnHeader)
                {
                    throw new InvalidDataException($"Line 1: expected header '{ColumnHeader}'.");
                }

                continue;
            }

            if (line.Length > 0)
            {
                values.Add(ParseInt(line, lineNumber));
            }
        }

        if (lineNumber == 0)
        {
            throw new InvalidDataException("File is empty.");
        }

        return values.ToArray();
    }

    private static void ParseFields(string line, int[] fields, int lineNumber)
    {
        var span = line.AsSpan();
        for (var c = 0; c < fields.Length; c++)
        {
            var comma = span.IndexOf(',');
            var isLast = c == fields.Length - 1;
            if ((comma < 0) != isLast)
            {
                throw new InvalidDataException($"Line {lineNumber}: expected 7 values.");
            }

            var text = isLast ? span : span[..comma];
            fields[c] = ParseInt(text, lineNumber);
            if (fields[c] < 0)
            {
                throw new InvalidDataException($"Line {lineNumber}: negative value.");
            }

            span = isLast ? default : span[(comma + 1)..];
        }
    }

    private static int ParseInt(ReadOnlySpan<char> text, int lineNumber)
    {
        if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
        {
            throw new InvalidDataException($"Line {lineNumber}: '{text}' is not a whole number.");
        }

        return value;
    }

    private static bool IsBefore(int[] fields, List<int>[] columns, int last)
    {
        for (var key = 0; key < 3; key++)
        {
            var sortColumn = key == 2 ? 3 : key;
            var previous = columns[sortColumn][last];
            if (fields[sortColumn] != previous)
            {
                return fields[sortColumn] < previous;
            }
        }

        return false;
    }
}
