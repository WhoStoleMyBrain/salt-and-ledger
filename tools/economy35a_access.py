"""Replay seed 42 against the measured binaries and pair all recorded access histories."""
import argparse
from collections import Counter
import hashlib
import json
from pathlib import Path
import subprocess
import tempfile
from xml.sax.saxutils import escape


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest().upper()


def replay(directory, binaries, build_parent, manifest):
    expected = manifest["contract"]
    libraries = ["SaltAndLedger.Simulation", "SaltAndLedger.Demo", "Newtonsoft.Json"]
    if [digest(binaries / (lib + ".dll")) for lib in libraries[:2]] != expected["binaries"]:
        raise ValueError("Both assemblies must match the measured manifest.")
    if digest(Path("data/content.json")) != expected["RawContent"]:
        raise ValueError("Content mismatch.")
    build_parent.mkdir(parents=True, exist_ok=True)
    build = Path(tempfile.mkdtemp(prefix="access-", dir=build_parent))
    print("Probe build", build)
    references = "\n".join(
        f'<Reference Include="{lib}"><HintPath>{escape(str((binaries / (lib + ".dll")).resolve()))}</HintPath></Reference>'
        for lib in libraries
    )
    source = Path(__file__).with_name("Economy35aAccessProbe.cs").resolve()
    project = build / "Access.csproj"
    project.write_text(f"""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <OutputType>Exe</OutputType>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include="{escape(str(source))}" />
    {references}
  </ItemGroup>
</Project>
""", encoding="utf-8")
    result = build / "seed42.json"
    subprocess.run(["dotnet", "run", "--project", str(project), "-c", "Release", "--",
                    str(directory.resolve()), str(result.resolve())], check=True)
    return read(result)


def reason(detail):
    value = detail["Blocker"]
    if value is None:
        return "Complete projection"
    if value.startswith("Destination cannot buy a whole "):
        return value.split(" at ")[0]
    return value


def compare(directory, manifest):
    summary = {k: Counter() for k in ("deficit", "fullbill")}
    observations = []
    differences = []
    for seed in [c["Seed"] for c in manifest["Cases"] if c["Policy"] == "deficit"]:
        records, actions, reviews, settled = [], [], [], []
        for arm in summary:
            record = read(directory / f"full-{arm}-{seed}.json")
            assert record["key"] == manifest["key"] and record["Error"] is None
            assert record["PolicyVersion"] == "access-1" and record["Days"] == 720
            records.append(record)
            history = record["Procurement"]
            actions.append(history)
            reviews.append({e["day"]: e["detail"] for e in history if e["action"] == "review"})
            assert len(reviews[-1]) == record["Strategy"]["Reviews"] == 45
            summary[arm].update(reason(x) for x in reviews[-1].values())
            settled.append([e for e in history if e["action"] in ("dispatch", "deliver", "unwind", "stranded")])
        a, b = records
        assert a["Initial"] == b["Initial"] and a["Final"] == b["Final"]
        assert a["Metrics"]["Checks"] == b["Metrics"]["Checks"]
        assert a["Strategy"] == b["Strategy"] and settled[0] == settled[1]
        assert [x for x in actions[0] if x["action"] == "target"] == [x for x in actions[1] if x["action"] == "target"]
        assert reviews[0].keys() == reviews[1].keys()
        changed = []
        for day, left in reviews[0].items():
            right = reviews[1][day]
            if left == right:
                continue
            changed.append(day)
            fields = sorted(k for k in set(left) | set(right) if left.get(k) != right.get(k))
            differences.append({"seed": seed, "day": day, "fields": fields,
                                "deficit": {k: left.get(k) for k in fields},
                                "fullbill": {k: right.get(k) for k in fields}})
        counts = [Counter(e["action"] for e in h) for h in actions]
        last = a["Metrics"]["Checks"][-1]
        player = next(x for x in last["Companies"] if x["Id"] == "player")
        observations.append({"seed": seed, "matchingInitial": a["Initial"], "matchingFinal": a["Final"],
                             "sameCheckpoints": len(a["Metrics"]["Checks"]), "changedReviewDays": changed,
                             "deficitEvents": counts[0], "fullBillEvents": counts[1],
                             "matchingShipEvents": len(settled[0]), "finalBlockers": [r[704]["Blocker"] for r in reviews],
                             "closingCash": player["Cash"], "heldCost": player["HeldInventoryCost"]})
    return {"pairs": observations, "differentReviews": differences, "reviewTotals": summary}


def combine(raw, manifest, paired, result):
    first, second = raw
    for field in ("initial", "final", "checks", "shipTime", "nextStock", "peakAfter90", "views", "changes", "detours"):
        if first[field] != second[field]:
            raise ValueError(f"Different seed 42 physical states in {field}")
    if first["equalHistoryCount"] != second["equalHistoryCount"]:
        raise ValueError("Unexpected action count")
    result.write_text(json.dumps({
        "key": manifest["key"], "binaries": manifest["contract"]["binaries"],
        **paired, "seed42Both": {k: v for k, v in first.items() if k != "arm"}
    }, indent=2) + "\n", encoding="utf-8", newline="\n")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--cases", type=Path, default=Path("work/35a/measured/access"))
    parser.add_argument("--binaries", type=Path, default=Path("work/35a/entry-bin"))
    parser.add_argument("--build", type=Path, default=Path("work/35a/planner"))
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    manifest = read(args.cases / "manifest-0.json")
    paired = compare(args.cases, manifest)
    raw = replay(args.cases, args.binaries, args.build, manifest)
    combine(raw, manifest, paired, args.output)
