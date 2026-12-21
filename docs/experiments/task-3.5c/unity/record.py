"""Summarize local Editor XML, Windows player checks and hashes without user slots."""
import argparse
from collections import Counter
import csv
import hashlib
import json
from pathlib import Path
import xml.etree.ElementTree as ET


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def editor_summary(xml):
    root = ET.parse(xml).getroot()
    tests = list(root.iter("test-case"))
    if (root.get("result") != "Passed" or not tests or len(tests) != int(root.get("total"))
            or len(tests) != int(root.get("testcasecount")) or any(t.get("result") != "Passed" for t in tests)):
        raise ValueError(f"{xml.name} is incomplete or contains a non-passing test")
    return {
        "run": xml.stem,
        "duration": float(root.get("duration").replace(",", ".")),
        "counts": dict(Counter(case.get("result") for case in tests)),
        "failed": [case.get("fullname") for case in tests if case.get("result") != "Passed"],
        "xmlSha256": digest(xml),
        "start": root.get("start-time"),
        "end": root.get("end-time"),
        "seconds": {case.get("fullname"): float(case.get("duration").replace(",", ".")) for case in tests},
    }


def save(path, data):
    path.write_text(json.dumps(data, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


def application_inputs(project):
    return {
        str(path.relative_to(project)).replace("\\", "/"): digest(path)
        for path in sorted((project / "Assets").rglob("*"))
        if path.suffix in (".uxml", ".uss", ".cs", ".json", ".dll", ".asmdef", ".unity")
        and "_Recovery" not in path.parts and "Tests" not in path.parts
    }


def player_binaries(project, observer):
    host = "SaltAndLedger.ArchipelagoLab"
    folder = project / "Builds/ArchipelagoLab/Windows"
    managed = folder / (host + "_Data") / "Managed"
    application = managed / "SaltAndLedger.UnityHost.dll"
    if (b"Unity35cProbe" in application.read_bytes()) != observer:
        raise ValueError(f"{project.name} has the wrong test observer status")
    return {p.name: digest(p) for p in (folder / (host + ".exe"), managed / "SaltAndLedger.Simulation.dll", application)}


def record(args):
    work, build, out = args.work, args.work / args.project, args.out
    out.mkdir(parents=True, exist_ok=True)
    suites = [editor_summary(work / name) for name in args.tests]
    if len(suites) != 2 or {"edit", "play"} != {suite["run"][:4].lower() for suite in suites}:
        raise ValueError("Both Editor suites are required")
    sim = "SaltAndLedger.Simulation.dll"
    inputs = application_inputs(build)
    clean = work / "clean"
    if application_inputs(clean) != {k: v for k, v in inputs.items() if not k.endswith("/Unity35cProbe.cs")}:
        raise ValueError("The clean build and observer use different application inputs")
    # The local parallel runs include per-suite manifests. A clean run from
    # run.ps1 uses the same project's files, with no test observer during tests.
    for suite in suites:
        manifest = work / (suite["run"] + ".sha256")
        if manifest.exists():
            files = {}
            for line in manifest.read_text(encoding="utf-8").splitlines():
                path, sha = line.rsplit(" ", 1)
                files[path.replace("\\", "/")] = sha
            if any(files.get(name) != sha for name, sha in inputs.items() if not name.endswith("/Unity35cProbe.cs")):
                raise ValueError(f"{manifest.name} and the player use different application inputs")
        else:
            files = {
                str(path.relative_to(build)).replace("\\", "/"): digest(path)
                for path in (build / "Assets/SaltAndLedger/Tests").rglob("*.cs")
            }
        mode = "PlayMode" if "play" in suite["run"].lower() else "EditMode"
        suite["testSources"] = {
            k: v for k, v in sorted(files.items()) if "/Tests/" + mode + "/" in k and k.endswith(".cs")
        }
        if not suite["testSources"]:
            raise ValueError(f"Missing test sources for {mode}")
    save(out / "tests.json", suites)
    for name in ("ProjectSettings/ProjectVersion.txt", "Packages/packages-lock.json", "Packages/manifest.json"):
        if digest(clean / name) != digest(build / name):
            raise ValueError("Project versions or package manifests differ")
        inputs[name] = digest(build / name)
    binaries = player_binaries(build, True)
    playable = player_binaries(clean, False)
    trial = work / "trial"
    trial_binaries = player_binaries(trial, False)
    if {binaries[sim], playable[sim], trial_binaries[sim]} != {inputs["Assets/Generated/Simulation/" + sim]}:
        raise ValueError("DLL changed in Windows player")
    app_info = Path("Builds/ArchipelagoLab/Windows/SaltAndLedger.ArchipelagoLab_Data/app.info")
    trial_name = (trial / app_info).read_text(encoding="utf-8-sig").splitlines()
    standard_name = (clean / app_info).read_text(encoding="utf-8-sig").splitlines()
    if trial_name != ["SaltAndLedgerPlaytests", "SaltAndLedger-35c-C3"] or trial_name == standard_name:
        raise ValueError("Check isolated C3 player identity")
    ordinary = application_inputs(clean)
    trial_inputs = application_inputs(trial)
    overrides = {k: v for k, v in trial_inputs.items() if ordinary.get(k) != v}
    if set(ordinary) - set(trial_inputs) or {Path(k).name for k in overrides} != {
        "ArchipelagoLabSession.cs", "ArchipelagoRunExperience.cs", "ArchipelagoRunSetup.cs",
        "ArchipelagoCommission.cs", "BuildC3.cs",
    }:
        raise ValueError("Unexpected C3 differences")
    trial_test = editor_summary(work / args.trialtest)
    if trial_test["counts"] != {"Passed": 1} or "C3TrialTests" not in next(iter(trial_test["seconds"])):
        raise ValueError("C3 trial smoke did not run")
    trial_test["sourceSha256"] = digest(trial / "Assets/SaltAndLedger/Tests/PlayMode/C3TrialTests.cs")
    save(out / "build.json", {
        "logSha256": digest(work / args.buildlog), "binaries": binaries, "inputs": inputs,
        "cleanLogSha256": digest(work / args.cleanlog), "playableBinaries": playable,
        "companyAndProduct": standard_name,
        "trial": {"binaries": trial_binaries, "logSha256": digest(work / args.triallog),
                  "companyAndProduct": trial_name, "overrides": overrides, "test": trial_test},
    })
    entries = []
    common = None
    assets = {}
    for resolution in ("1366x768", "1920x1080"):
        run = work / (args.prefix + resolution)
        cases = json.loads((run / "checks.json").read_text(encoding="utf-8-sig"))
        scales = {"Compact": 14, "Default": 17, "Large": 21, "ExtraLarge": 25}
        if len(cases) != len(scales) or {row["scale"] for row in cases} != scales.keys():
            raise ValueError(f"{resolution} does not cover all four scales once")
        for case in cases:
            label = resolution + "-" + case["scale"]
            pictures = sorted(run.glob(label + "-*.png"))
            if (
                case["label"] != label or f'{case["width"]}x{case["height"]}' != resolution
                or case["measurements"]["playFont"] != scales[case["scale"]]
                or case["failure"] or case["errors"] or case["concerns"]
                or len(pictures) != 14 or len(case["checks"]) != 63
                or case["measurements"]["goodsSelected"] != 39 or case["measurements"]["cargo"] != 20000
                or case["measurements"]["dailyRate"] != 0
                or case["measurements"]["trialIncome"]["credit"] != 64000
            ):
                raise ValueError(f"Check player evidence for {label}")
            entries.append({
                "label": case["label"], "assertions": len(case["checks"]),
                "errors": len(case["errors"]), "failure": case["failure"], "concerns": len(case["concerns"]),
                "captures": len(pictures), "playFont": case["measurements"].get("playFont"),
                "goods": case["measurements"].get("goodsSelected"), "scrollY": case["measurements"].get("scrollY"),
            })
            for path in pictures + [run / "checks.json", run / "player.log"]:
                assets[resolution + "/" + path.name] = digest(path)
            observed = case["checks"], {
                k: v for k, v in case["measurements"].items() if k not in ("panelWidth", "panelHeight", "playFont", "scrollY")
            }
            if common is None:
                common = observed
            elif common != observed:
                raise ValueError("Checks or observations differ across players")
    if len(entries) != 8 or common is None:
        raise ValueError("Expected eight layouts")
    save(out / "checks.json", {"checks": common[0], "measurements": common[1], "artifacts": assets})
    with (out / "matrix.csv").open("w", encoding="utf-8", newline="") as output:
        writer = csv.DictWriter(output, fieldnames=entries[0], lineterminator="\n")
        writer.writeheader()
        writer.writerows(entries)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("work", type=Path)
    parser.add_argument("out", type=Path)
    parser.add_argument("--tests", nargs="+", default=["EditMode.xml", "PlayMode.xml"])
    parser.add_argument("--buildlog", default="build.log")
    parser.add_argument("--cleanlog", default="clean.log")
    parser.add_argument("--triallog", default="trial.log")
    parser.add_argument("--trialtest", default="trial-test.xml")
    parser.add_argument("--project", default="project")
    parser.add_argument("--prefix", default="")
    record(parser.parse_args())
