using System.Text.Json;

try
{
    if (args.Length is < 1 or > 2 || args.Length == 2 && args[1] != "--summary")
        throw new ArgumentException("Usage: dotnet App.dll input.json [--summary]");
    string path = Path.GetFullPath(args[0]);
    using var data = JsonDocument.Parse(File.ReadAllText(path));
    var options = new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    object report = Analyze(data.RootElement);
    if (args.Length == 2)
    {
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        foreach (string line in Summary(JsonSerializer.SerializeToElement(report, options)))
            Console.WriteLine(line);
    }
    else
    {
        Console.WriteLine(JsonSerializer.Serialize(report, options));
    }
    return 0;
}
catch (Exception error) when (error is IOException or JsonException or FormatException
                               or ArgumentException or InvalidOperationException
                               or KeyNotFoundException or ArithmeticException)
{
    Console.Error.WriteLine(error.Message);
    return 2;
}

static string RequiredText(JsonElement item, string property)
{
    string? value = item.GetProperty(property).GetString();
    if (string.IsNullOrWhiteSpace(value))
        throw new ArgumentException($"{property} needs a value.");
    return value;
}

static object Analyze(JsonElement input)
{
    int windowSize = input.GetProperty("windowSize").GetInt32();
    int scoresToUse = input.GetProperty("scoresToUse").GetInt32();
    decimal benchmark = input.GetProperty("benchmark").GetDecimal();
    decimal allowance = input.GetProperty("allowance").GetDecimal();
    if (windowSize < 1 || scoresToUse < 1 || scoresToUse > windowSize)
        throw new ArgumentException("Set scoresToUse between 1 and windowSize.");
    if (benchmark < 0 || allowance is < 0 or > 1)
        throw new ArgumentException("Set a nonnegative benchmark and allowance between 0 and 1.");

    var names = new HashSet<string>(StringComparer.Ordinal);
    var players = new List<object>();
    foreach (JsonElement item in input.GetProperty("players").EnumerateArray())
    {
        string name = RequiredText(item, "name");
        if (!names.Add(name))
            throw new ArgumentException($"Duplicate player: {name}.");
        int[] scores = item.GetProperty("scores").EnumerateArray().Select(score => score.GetInt32()).ToArray();
        if (scores.Any(score => score < 0))
            throw new ArgumentException($"Scores must be nonnegative for {name}.");

        int[] recent = scores.TakeLast(windowSize).ToArray();
        int[] selected = recent.Order().Take(scoresToUse).ToArray();
        decimal? average = selected.Length > 0 ? selected.Average(score => (decimal)score) : null;
        decimal? adjustment = average is decimal known ? Math.Max(0, benchmark - known) * allowance : null;
        players.Add(new { Name = name, Recent = recent, Selected = selected, Average = average, Adjustment = adjustment });
    }
    return new { WindowSize = windowSize, ScoresToUse = scoresToUse, Benchmark = benchmark, Allowance = allowance, Players = players };
}

static IEnumerable<string> Summary(JsonElement report)
{
    yield return $"Benchmark {report.GetProperty("benchmark")}  |  Allowance {report.GetProperty("allowance").GetDecimal():P0}";
    yield return $"Lowest {report.GetProperty("scoresToUse")} of the last {report.GetProperty("windowSize")} recorded scores";
    foreach (JsonElement player in report.GetProperty("players").EnumerateArray())
    {
        string name = RequiredText(player, "name");
        JsonElement average = player.GetProperty("average");
        if (average.ValueKind == JsonValueKind.Null)
        {
            yield return $"{name} | No scored rounds";
            continue;
        }
        string selected = string.Join(", ", player.GetProperty("selected").EnumerateArray());
        yield return $"{name} | {selected} -> mean {average.GetDecimal():0.##} | adjustment {player.GetProperty("adjustment").GetDecimal():0.##}";
    }
}
