using ColumnStore.Core.Queries;

namespace ColumnStore.Bench;

/// <summary>
/// The narrated demo. It walks through the whole project in plain steps: the trips, the files, the four questions asked
/// four ways, the answers, and what sorting does. It also writes the same CSV files as the other commands.
/// </summary>
public static class Demo
{
    private const int Steps = 6;

    private static readonly string[] _labels =
    [
        "Row store (whole trips)",
        "Plain columns",
        "Shrunk, unpacked first (eager)",
        "Shrunk, used directly",
    ];

    public static void Run(TextWriter output, TextReader? pause, TripData data, string description, string work, string outFolder, int runs, int sampleRows)
    {
        Directory.CreateDirectory(work);
        output.WriteLine();
        output.WriteLine("  COLUMN STORE DEMO");
        output.WriteLine("  Question: is it faster to answer from shrunk data than to unpack it first?");

        Step(output, pause, 1, "The trips");
        ShowTrips(output, data, description);
        Wait(output, pause, 1);

        Step(output, pause, 2, "Saving the trips, and how much each column shrinks");
        var sizes = SizeReport.Measure(data, Path.Combine(work, "sizes.bin"));
        ShowSizes(output, sizes);
        Wait(output, pause, 2);

        Step(output, pause, 3, "Asking the same four questions four ways");
        var set = QueryBenchmark.BuildConfigurations(data, Path.Combine(work, "trips"));
        var parameters = QueryParameters.For(data);
        var results = QueryBenchmark.Run(set.Warm, parameters, runs, set.Cold);
        ShowResults(output, results);
        Wait(output, pause, 3);

        Step(output, pause, 4, "Do all four ways give the same answer?");
        ShowAnswers(output, set.Warm[3], parameters);
        Wait(output, pause, 4);

        Step(output, pause, 5, "Does the order of the trips matter?");
        var (orderQueries, orderSizes) = SortOrder.Run(data, sampleRows, Path.Combine(work, "sortorder"), runs);
        ShowSortOrder(output, orderQueries, orderSizes);
        Wait(output, pause, 5);

        Step(output, pause, 6, "What we found");
        ShowSummary(output, results, orderSizes);

        ResultsCsv.Write(Path.Combine(outFolder, "queries.csv"), QueryBenchmark.Header, results.Select(QueryBenchmark.ToRow));
        ResultsCsv.Write(Path.Combine(outFolder, "sizes.csv"), SizeReport.Header, sizes);
        ResultsCsv.Write(Path.Combine(outFolder, "sortorder.csv"), SortOrder.QueryHeader, orderQueries);
        ResultsCsv.Write(Path.Combine(outFolder, "sortorder_sizes.csv"), SortOrder.SizeHeader, orderSizes);
        output.WriteLine();
        output.WriteLine(DemoFormat.Inv($"  The numbers were also saved as CSV files in {outFolder}."));
    }

    private static void Wait(TextWriter output, TextReader? pause, int doneStep)
    {
        if (pause is null)
        {
            return;
        }

        output.WriteLine();
        output.Write(DemoFormat.Inv($"  (press Enter for step {doneStep + 1} of {Steps}) "));
        pause.ReadLine();
    }

    private static void Step(TextWriter output, TextReader? pause, int number, string title)
    {
        output.WriteLine();
        output.WriteLine(DemoFormat.Inv($"=== Step {number} of {Steps}: {title} ==="));
        output.WriteLine();
    }

    private static void ShowTrips(TextWriter output, TripData data, string description)
    {
        output.WriteLine(DemoFormat.Inv($"  {data.RowCount:N0} {description}. The first five:"));
        output.WriteLine();
        output.WriteLine("  vendor  payment  passengers  date        miles   fare     tip");
        var epoch = new DateOnly(1970, 1, 1);
        for (var i = 0; i < Math.Min(5, data.RowCount); i++)
        {
            var date = epoch.AddDays(data.PickupDay[i]).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            output.WriteLine(DemoFormat.Inv(
                $"  {data.Vendor[i],6}  {data.PaymentType[i],7}  {data.PassengerCount[i],10}  {date}  {data.DistanceHundredths[i] / 100.0,5:0.0}  {DemoFormat.Dollars(data.FareCents[i]),7}  {DemoFormat.Dollars(data.TipCents[i]),6}"));
        }

        output.WriteLine();
        output.WriteLine("  The trips are sorted by vendor, then payment type, then day. That matters later.");
    }

    private static void ShowSizes(TextWriter output, IReadOnlyList<object[]> sizes)
    {
        long Size(string scope, string encoding) => (long)sizes.First(r => (string)r[0] == scope && (string)r[1] == encoding)[2];

        output.WriteLine(DemoFormat.Inv($"  Row store: one file with every trip kept together, {DemoFormat.Bytes(Size("all columns", "row store"))}."));
        output.WriteLine("  Column store: one file per column. A column can be saved plain, or shrunk with RLE");
        output.WriteLine("  (\"5 5 5 5 5\" is saved as \"5, five times\").");
        output.WriteLine();
        output.WriteLine("  Column            plain                    shrunk (RLE)             we keep");
        foreach (var column in new[] { "vendor", "payment_type", "pickup_day", "passenger_count", "distance", "fare", "tip" })
        {
            var plain = Size(column, "uncompressed");
            var rle = Size(column, "rle");
            var keep = rle < plain ? "shrunk" : "plain";
            output.WriteLine(DemoFormat.Inv($"  {column,-16}  {DemoFormat.Bytes(plain),-10} {DemoFormat.Bar(plain, Math.Max(plain, rle), 12),-12}  {DemoFormat.Bytes(rle),-10} {DemoFormat.Bar(rle, Math.Max(plain, rle), 12),-12}  {keep}"));
        }

        output.WriteLine();
        output.WriteLine("  Columns with long repeats shrink to almost nothing. Columns with no repeats get bigger, so we leave them plain.");
    }

    private static void ShowResults(TextWriter output, IReadOnlyList<QueryResult> results)
    {
        var questions = new Dictionary<string, string>
        {
            ["Q1"] = "For each payment type, how many trips and how much total fare?",
            ["Q2"] = "How many trips did vendor 1 have in the first 30 days?",
            ["Q3"] = "For payment type 1 trips with more than 2 passengers, the total tip?",
            ["Q4"] = "For each pickup day, how much total distance?",
        };
        output.WriteLine("  The four ways: whole trips (row store), plain columns, shrunk columns unpacked first (eager),");
        output.WriteLine("  and shrunk columns used as they are (direct). Shorter bars are better.");
        foreach (var (query, question) in questions)
        {
            var rows = results.Where(r => r.Query == query).ToArray();
            var maxBytes = rows.Max(r => r.BytesRead);
            var maxMs = rows.Max(r => r.MedianMs);
            output.WriteLine();
            output.WriteLine(DemoFormat.Inv($"  {query}: {question}"));
            output.WriteLine("                                    data read                             time");
            for (var i = 0; i < rows.Length; i++)
            {
                var r = rows[i];
                var cold = double.IsNaN(r.ColdMs) ? string.Empty : DemoFormat.Inv($" (cold {DemoFormat.Millis(r.ColdMs)})");
                output.WriteLine(DemoFormat.Inv(
                    $"    {_labels[i],-32}  {DemoFormat.Bytes(r.BytesRead),-9} {DemoFormat.Bar(r.BytesRead, maxBytes, 18),-18}  {DemoFormat.Millis(r.MedianMs),-8} {DemoFormat.Bar(r.MedianMs, maxMs, 18),-18}{cold}"));
            }

            var (row, eager, direct) = (rows[0], rows[2], rows[3]);
            output.WriteLine(DemoFormat.Inv(
                $"    -> direct read {DemoFormat.Times(row.BytesRead, direct.BytesRead)} less data than the row store, and was {DemoFormat.Times(eager.MedianMs, direct.MedianMs)} faster than unpacking first."));
        }
    }

    private static void ShowAnswers(TextWriter output, IQueryConfiguration direct, QueryParameters p)
    {
        output.WriteLine("  The program checked every question on all four ways, and stopped if any answer differed.");
        output.WriteLine("  All four returned identical answers. Here they are:");
        output.WriteLine();
        foreach (var (payment, (trips, fare)) in direct.Q1().OrderBy(x => x.Key).Take(4))
        {
            output.WriteLine(DemoFormat.Inv($"  Q1  payment type {payment}: {trips:N0} trips, {DemoFormat.Dollars(fare)} in fares"));
        }

        output.WriteLine(DemoFormat.Inv($"  Q2  vendor {p.Vendor}, first 30 days: {direct.Q2(p.Vendor, p.FirstDay, p.LastDay):N0} trips"));
        var (tips, count) = direct.Q3(p.PaymentType, p.MinPassengers);
        output.WriteLine(DemoFormat.Inv($"  Q3  {count:N0} trips, {DemoFormat.Dollars(tips)} in tips"));
        var days = direct.Q4();
        output.WriteLine(DemoFormat.Inv($"  Q4  {days.Count:N0} days, {days.Values.Sum() / 100.0:N0} miles in total"));
    }

    private static void ShowSortOrder(TextWriter output, IReadOnlyList<object[]> queries, IReadOnlyList<object[]> sizes)
    {
        output.WriteLine("  Same trips, same shrinking, saved two ways: sorted, and in random order.");
        output.WriteLine();
        output.WriteLine("  Shrunk size of a column            sorted                      random order");
        foreach (var column in new[] { "vendor", "payment_type", "pickup_day" })
        {
            long Rle(string ordering) => (long)sizes.First(r => (string)r[0] == ordering && (string)r[1] == column && (string)r[2] == "rle")[3];
            var (sorted, shuffled) = (Rle("sorted"), Rle("shuffled"));
            output.WriteLine(DemoFormat.Inv(
                $"  {column,-30}  {DemoFormat.Bytes(sorted),-10} {DemoFormat.Bar(sorted, shuffled, 12),-12}  {DemoFormat.Bytes(shuffled),-10} {DemoFormat.Bar(shuffled, shuffled, 12)}"));
        }

        output.WriteLine();
        output.WriteLine("  Question 2, shrunk and direct:");
        foreach (var ordering in new[] { "sorted", "shuffled" })
        {
            var row = queries.First(r => (string)r[0] == ordering && (string)r[1] == "Columns, compressed, direct" && (string)r[2] == "Q2");
            output.WriteLine(DemoFormat.Inv($"    {(ordering == "sorted" ? "sorted" : "random order"),-13}  read {DemoFormat.Bytes((long)row[3]),-10}  took {DemoFormat.Millis((double)row[4])}"));
        }

        output.WriteLine();
        output.WriteLine("  Shrinking only works when equal values sit next to each other. Sorting puts them there.");
    }

    private static void ShowSummary(TextWriter output, IReadOnlyList<QueryResult> results, IReadOnlyList<object[]> sizes)
    {
        var byteGains = Enumerable.Range(1, 4).Select(i => results.First(r => r.Query == $"Q{i}" && r.Configuration == _configNames[0]).BytesRead
            / (double)Math.Max(1, results.First(r => r.Query == $"Q{i}" && r.Configuration == _configNames[3]).BytesRead)).ToArray();
        var speedGains = Enumerable.Range(1, 4).Select(i => results.First(r => r.Query == $"Q{i}" && r.Configuration == _configNames[2]).MedianMs
            / Math.Max(1e-6, results.First(r => r.Query == $"Q{i}" && r.Configuration == _configNames[3]).MedianMs)).ToArray();
        long Rle(string ordering) => (long)sizes.First(r => (string)r[0] == ordering && (string)r[1] == "vendor" && (string)r[2] == "rle")[3];

        output.WriteLine(DemoFormat.Inv($"  1. Shrunk columns read up to {byteGains.Max():N0}x less data than the row store."));
        output.WriteLine(DemoFormat.Inv($"  2. Using shrunk data directly was {speedGains.Min():0.#}x to {speedGains.Max():0.#}x faster than unpacking it first."));
        output.WriteLine(DemoFormat.Inv($"  3. Sorting matters: the vendor column is {DemoFormat.Times(Rle("shuffled"), Rle("sorted"))} bigger in random order."));
        output.WriteLine("  4. It helps least on columns with no repeats, like fare, tip and passengers.");
        output.WriteLine("  Every answer was identical across all four ways.");
    }

    private static readonly string[] _configNames =
    [
        "Row store",
        "Columns, uncompressed",
        "Columns, compressed, eager",
        "Columns, compressed, direct",
    ];
}
