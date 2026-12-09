"""Verify sample output and malformed inputs with an already built project."""
import json
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory

ROOT = Path(__file__).resolve().parent
COMMAND = ["dotnet", str(ROOT / "bin/Release/net8.0/App.dll")]


def run(path, expected_code=0, summary=False):
    arguments = [*COMMAND, str(path)]
    if summary:
        arguments.append("--summary")
    result = subprocess.run(arguments, cwd=ROOT, text=True, encoding="utf-8", capture_output=True, timeout=20)
    assert result.returncode == expected_code, (result.returncode, result.stdout, result.stderr)
    if summary:
        return result.stdout.strip()
    return json.loads(result.stdout) if expected_code == 0 else result.stderr.strip()


def variant(data, expected_code=0, summary=False):
    with TemporaryDirectory() as directory:
        path = Path(directory) / "input.json"
        path.write_text(json.dumps(data), encoding="utf-8")
        return run(path, expected_code, summary)


sample = json.loads((ROOT / "sample.json").read_text(encoding="utf-8"))
full_sample = run(ROOT / "sample.json")
summary = run(ROOT / "sample.json", summary=True)
assert variant({}, 2), "Expected a clear error for missing input fields"
sample.pop("minimumRounds")
report = variant(sample)

rowan, vale, quinn, sage = report["players"]
assert rowan["recent"] == [54, 60, 58, 63] and rowan["selected"] == [54, 58]
assert (rowan["average"], rowan["adjustment"]) == (56, 12.8)
assert (vale["average"], vale["adjustment"]) == (77, 0)
assert (quinn["selected"], quinn["adjustment"]) == ([68], 3.2)
assert sage["average"] is None and sage["adjustment"] is None
assert "adjustment 12.8" in summary and "Pending adjustment" in summary
assert variant({**sample, "allowance": 0})["players"][0]["adjustment"] == 0
assert variant({**sample, "windowSize": 1, "scoresToUse": 1})["players"][0]["selected"] == [63]
assert "between" in variant({**sample, "scoresToUse": 5}, 2)
assert "nonnegative" in variant({**sample, "players": [{"name": "Fault", "scores": [-1]}]}, 2)
assert "Duplicate" in variant({**sample, "players": sample["players"] * 2}, 2)
assert "Allowance 12.5%" in variant({**sample, "allowance": 0.125}, summary=True)
qualified = full_sample
assert "minimumRounds" not in report and qualified["minimumRounds"] == 2
assert [(row["adjustment"], row["roundsNeeded"]) for row in qualified["players"]] == [
    (12.8, 0), (0, 0), (None, 1), (None, 2),
]
assert qualified["players"][2]["average"] == 68
assert "additional rounds needed: 1" in variant({**sample, "minimumRounds": 2}, summary=True)
assert "minimumRounds" in variant({**sample, "minimumRounds": sample["windowSize"] + 1}, 2)
print("Sample, edge case and invalid input checks passed.")
