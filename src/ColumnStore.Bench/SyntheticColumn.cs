namespace ColumnStore.Bench;

public static class SyntheticColumn
{
    public static int[] Make(int rows, int distinct, int runLength, int seed = 1)
    {
        if (rows < 0 || distinct < 1 || runLength < 1)
        {
            throw new ArgumentException("rows must be >= 0, distinct >= 1 and runLength >= 1.");
        }

        var values = new int[rows];
        if (distinct == 1)
        {
            return values;
        }

        var rng = new Random(seed);
        var position = 0;
        var previous = -1;
        while (position < rows)
        {
            var length = runLength == 1 ? 1 : (int)Math.Floor(Math.Log(1 - rng.NextDouble()) / Math.Log(1 - (1.0 / runLength))) + 1;
            int value;
            do
            {
                value = rng.Next(distinct);
            }
            while (value == previous);

            var end = (int)Math.Min(rows, (long)position + length);
            Array.Fill(values, value, position, end - position);
            position = end;
            previous = value;
        }

        return values;
    }

    public static double AverageRunLength(int[] values)
    {
        if (values.Length == 0)
        {
            return 0;
        }

        var runs = 1;
        for (var i = 1; i < values.Length; i++)
        {
            if (values[i] != values[i - 1])
            {
                runs++;
            }
        }

        return (double)values.Length / runs;
    }
}
