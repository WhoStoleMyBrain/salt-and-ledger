"""Materialize earlier 3.5a cohorts into a new isolated build folder, without changing the checkout."""
import argparse
import difflib
import gzip
import json
from hashlib import sha256
from pathlib import Path
import shutil


ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "docs/experiments/task-3.5a"
SIM = "src/SaltAndLedger.Simulation"
HOST = "samples/SaltAndLedger.Demo"
ARCHIVE = OUT / "baseline-deltas.json.gz"


def sources(folder):
    return {f.name: f.read_text(encoding="utf-8-sig").splitlines(keepends=True)
            for f in sorted(folder.glob("*.cs"))}


def digest(lines):
    return sha256("".join(lines).encode()).hexdigest()


def prepare(source):
    current = sources(ROOT / SIM)
    current_host = sources(ROOT / HOST)
    original = sources(source / "original" / SIM)
    original_host = sources(source / "original" / HOST)
    for folder in (SIM, HOST):
        for f in (source / "original" / folder).glob("*.cs"):
            expected = json.loads((source / "start.json").read_text())["files"][folder + "/" + f.name]
            if sha256(f.read_bytes()).hexdigest() != expected:
                raise ValueError(f"Unverified original file {f}")
    # Reconstitute the neutral observers on the original and correctness builds.
    # This can differ in diagnostics from the exact binaries, never in the simulation.
    observed = dict(original_host)
    for name in ("Economy35Metrics.cs", "Economy35aPulse.cs", "Economy35aFish.cs",
                 "Economy35aScout.cs", "Economy35aTailor.cs"):
        observed[name] = current_host[name]
    insert = [line for line in current_host["Economy35.cs"] if 'suite == "investigate"' in line or 'suite == "tailor"' in line]
    old = original_host["Economy35.cs"]
    i = next(i for i, line in enumerate(old) if 'suite == "shocks"' in line)
    observed["Economy35.cs"] = old[:i] + insert + old[i:]

    def diff(base, previous):
        patches = {}
        for file, lines in previous.items():
            now = base[file]
            if now == lines:
                patches[file] = [digest(now)]
                continue
            edits = []
            for op, i, j, k, end in difflib.SequenceMatcher(a=now, b=lines, autojunk=False).get_opcodes():
                if op != "equal":
                    edits.append([i, j, lines[k:end]])
            patches[file] = [digest(now), digest(lines), edits]
        return patches

    revisions = dict(control=diff(current, original), fix=diff(current, sources(source / "correctness")),
                     host=diff(current_host, original_host), observers=diff(current_host, observed))
    with ARCHIVE.open("wb") as file, gzip.GzipFile(filename="", fileobj=file, mode="wb", mtime=0) as archive:
        archive.write(json.dumps(revisions, separators=(",", ":")).encode())


def materialize(target, stage):
    with gzip.open(ARCHIVE, "rt", encoding="utf-8") as file:
        revisions = json.load(file)
    target.mkdir(parents=True, exist_ok=False)
    for data in ROOT.joinpath("data").rglob("*.json"):
        destination = target / data.relative_to(ROOT)
        destination.parent.mkdir(exist_ok=True, parents=True)
        shutil.copyfile(data, destination)
    for folder, version in [(SIM, "fix" if stage == "fix" else "control"), (HOST, "host" if stage == "raw" else "observers")]:
        directory = target / folder
        directory.mkdir(parents=True)
        for file in ROOT.joinpath(folder).iterdir():
            if file.suffix == ".csproj" or file.name == "packages.lock.json":
                shutil.copyfile(file, directory / file.name)
        current = sources(ROOT / folder)
        for name, patch in revisions[version].items():
            if Path(name).name != name or not name.endswith(".cs") or digest(current[name]) != patch[0]:
                raise ValueError(f"Expected the task 3.5a sources at {folder}/{name}")
            lines = current[name]
            if len(patch) > 1:
                for start, end, old in reversed(patch[2]):
                    lines[start:end] = old
                if digest(lines) != patch[1]:
                    raise ValueError(f"Baseline delta failed at {name}")
            (directory / name).write_text("".join(lines), encoding="utf-8", newline="\n")
    print(f"dotnet restore {target / HOST} --locked-mode")
    print(f"dotnet build {target / HOST} -c Release --no-restore")
    print(f"dotnet {target / HOST}/bin/Release/net10.0/SaltAndLedger.Demo.dll data/content.json --economy-35")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", type=Path, help="Local frozen source root, only for recording the initial delta")
    parser.add_argument("--stage", choices=("raw", "control", "fix"))
    parser.add_argument("--target", type=Path, help="New folder under work/")
    opts = parser.parse_args()
    if opts.capture:
        prepare(opts.capture)
    if opts.stage and opts.target:
        materialize(opts.target, opts.stage)
    elif not opts.capture:
        parser.error("Supply --target and --stage")
