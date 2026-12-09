# Rolling Scorecard Handicap

Compute a rolling adjustment for a synthetic casual league from a configurable subset of recent scores.

![Excerpt of the sample command output](docs/demo.webp)

## Run

Install the .NET 8 SDK and run these commands from the repository root.

```sh
dotnet build --nologo -c Release
dotnet bin/Release/net8.0/App.dll sample.json
```

Add `--summary` after the input path for a readable terminal report.

Set optional `minimumRounds` between 1 and `windowSize` to require a minimum history before issuing an adjustment. The report still shows the selected scores and average. It gives a null adjustment and the number of additional rounds needed until the player qualifies. Omit the setting to calculate an adjustment as soon as a score is available.

## Input and calculation

Enter `windowSize` (rounds to consider), `scoresToUse` (rounds included in the mean), a nonnegative `benchmark`, and an `allowance` from zero to one. List `players` with unique names and their nonnegative integer `scores`, oldest first. This calculator treats lower scores as better.

For each player, select the lowest `scoresToUse` of the most recent `windowSize` scores. Short histories use the available rounds. The adjustment is the positive difference between the benchmark and the mean, multiplied by the allowance. Players who have yet to record a score have a null average and adjustment. The JSON output preserves the selected scores and the unrounded values.

The bundled scores and rules are for an invented casual league.


## Verify

After building, run `python check.py` with Python 3.11 or newer.
The checks cover the sample, edge cases, and invalid inputs.
