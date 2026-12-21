"""Opt-in Demo regression checks for income overrides, resume identity and failure atomicity."""
import argparse
from hashlib import sha256
import json
from pathlib import Path
import shutil
import subprocess


def hashes(directory):
    return {p.name: sha256(p.read_bytes()).hexdigest() for p in sorted(directory.iterdir()) if p.is_file()}


def alter(path, field, value):
    data = json.loads(path.read_text(encoding="utf-8"))
    item = data
    for part in field[:-1]:
        item = item[part]
    item[field[-1]] = value
    path.write_text(json.dumps(data), encoding="utf-8")


def verify(demo, root, previous=None, smoke=None):
    root.mkdir(exist_ok=False, parents=True)
    records = []

    def launch(folder, options, error=None, binary=demo):
        target = root / folder
        before = hashes(target) if target.exists() else {}
        cmd = ["dotnet", binary.as_posix(), "data/content.json", "--economy-35", *options, "--out", target.as_posix()]
        completed = subprocess.run(cmd, capture_output=True, encoding="utf-8", errors="replace")
        output = completed.stdout + completed.stderr
        if completed.returncode != int(error is not None) or error and error not in output:
            raise ValueError(f"{cmd} returned {completed.returncode}. {output[:300]}")
        row = dict(command=cmd, exit=completed.returncode)
        if error:
            if target.exists() and hashes(target) != before:
                raise ValueError(f"{cmd} changed evidence before rejection")
            row["error"] = next(s for s in output.splitlines() if error in s)
        return row

    args = ["--suite", "baseline", "--profile", "full", "--seed", "42", "--days", "10", "--workers", "1", "--replay"]
    if smoke is None:
        launch("full", args)
        smoke = root / "full"
    case = "full-neutral-42.json"
    manifest = "manifest-0.json"
    args.append("--resume")
    shutil.copytree(smoke, root / "resume")
    original = hashes(root / "resume")
    records.append(launch("resume", args))
    if hashes(root / "resume")[case] != original[case]:
        raise ValueError("A valid resume rewrote a completed row")
    mismatch = "Resume requires the original build, settings and ordered cases"
    rate = json.loads((smoke / case).read_text(encoding="utf-8"))["income"]
    for variant in (["--income", "C4" if rate != 2000 else "C3"], ["--model", "A"],
                    ["--horizon", "9"], ["--research"]):
        records.append(launch("resume", args + variant, mismatch))
    for attr, value in (("--profile", "core"), ("--seed", "7"), ("--days", "9")):
        changed = args.copy()
        changed[args.index(attr) + 1] = value
        records.append(launch("resume", changed, mismatch))
    if previous:
        records.append(launch("resume", args, mismatch, previous))
    records.append(launch("rejected", ["--seed", "42", "--days", "1", "--income", "C5"], "Expected --income C0"))
    records.append(launch("rejected", ["--model", "B", "--income", "C3"], "Only a new Model C run can override income"))
    records.append(launch("rejected", ["--suite", "income", "--income", "C0", "--seed", "42"],
                          "Fixed income comparison requires"))
    for folder, name, key, value, reason in (
            ("stale-policy", case, ["PolicyVersion"], "obsolete-test", "Resume inputs changed"),
            ("stale-contract", manifest, ["contract", "days"], 11, mismatch)):
        shutil.copytree(smoke, root / folder)
        alter(root / folder / name, key, value)
        records.append(launch(folder, args, reason))
    missing = root / "missing-manifest"
    missing.mkdir()
    shutil.copyfile(smoke / case, missing / case)
    records.append(launch(missing.name, args, "Resume requires the original manifest"))
    for folder, name in (("bad-row", case), ("bad-manifest", manifest)):
        shutil.copytree(smoke, root / folder)
        (root / folder / name).write_text('{"unfinished":', encoding="utf-8")
        records.append(launch(folder, args, "Invalid resume JSON in"))

    # Seed 42 needs a rerun but the later record is stale. No worker may start.
    multi = ["--suite", "baseline", "--seeds", "42,7", "--days", "1", "--workers", "2"]
    batch = launch("batch", multi)
    alter(root / "batch" / case, ["Final"], None)
    alter(root / "batch/full-neutral-7.json", ["PolicyVersion"], "obsolete-test")
    batch["unchanged"] = hashes(root / "batch")
    records.append(launch("batch", multi + ["--resume"], "Resume inputs changed"))
    result = dict(resume=records, batch=batch)
    (root / "checks.json").write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
    print(f"Resume passed, clean rejections {len(records)-1}")
    return result


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("demo", type=Path)
    parser.add_argument("root", type=Path, help="Fresh, ignored output directory")
    parser.add_argument("--previous", type=Path, help="Optional earlier Demo DLL to prove binary mismatch rejection")
    options = parser.parse_args()
    verify(options.demo, options.root, options.previous)
