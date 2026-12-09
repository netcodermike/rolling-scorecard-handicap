using System.Text.Json;
using System.Text.Json.Serialization;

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
                               or KeyNotFoundException or ArithmeticException or UnauthorizedAccessException)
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
    int? minimumRounds = input.TryGetProperty("minimumRounds", out JsonElement threshold) ? threshold.GetInt32() : null;
    if (minimumRounds is < 1 || minimumRounds > windowSize)
        throw new ArgumentException("Set minimumRounds between 1 and windowSize.");

    var names = new HashSet<string>(StringComparer.Ordinal);
    var players = new List<PlayerResult>();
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
        int? roundsNeeded = minimumRounds is int minimum ? Math.Max(0, minimum - recent.Length) : null;
        decimal? adjustment = average is decimal known && roundsNeeded is null or 0
            ? Math.Max(0, benchmark - known) * allowance : null;
        players.Add(new PlayerResult(name, recent, selected, average, adjustment, roundsNeeded));
    }
    return new HandicapReport(windowSize, scoresToUse, benchmark, allowance, players, minimumRounds);
}

static IEnumerable<string> Summary(JsonElement report)
{
    yield return $"Benchmark {report.GetProperty("benchmark")}  |  Allowance {report.GetProperty("allowance").GetDecimal() * 100:0.############################}%";
    yield return $"Lowest {report.GetProperty("scoresToUse")} of the last {report.GetProperty("windowSize")} recorded scores";
    if (report.TryGetProperty("minimumRounds", out JsonElement minimum))
        yield return $"At least {minimum} recorded rounds required for an adjustment";
    foreach (JsonElement player in report.GetProperty("players").EnumerateArray())
    {
        string name = RequiredText(player, "name");
        JsonElement average = player.GetProperty("average");
        if (player.TryGetProperty("roundsNeeded", out JsonElement remaining) && remaining.GetInt32() > 0)
        {
            yield return $"{name} | Pending adjustment | additional rounds needed: {remaining}";
            continue;
        }
        if (average.ValueKind == JsonValueKind.Null)
        {
            yield return $"{name} | No scored rounds";
            continue;
        }
        string selected = string.Join(", ", player.GetProperty("selected").EnumerateArray());
        yield return $"{name} | {selected} -> mean {average.GetDecimal():0.##} | adjustment {player.GetProperty("adjustment").GetDecimal():0.##}";
    }
}

record PlayerResult(string Name, int[] Recent, int[] Selected, decimal? Average, decimal? Adjustment,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? RoundsNeeded);

record HandicapReport(int WindowSize, int ScoresToUse, decimal Benchmark, decimal Allowance, List<PlayerResult> Players,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? MinimumRounds);
