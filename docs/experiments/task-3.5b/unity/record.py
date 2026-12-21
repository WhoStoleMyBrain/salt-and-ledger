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
    if not tests or len(tests) != int(root.get("total")) or any(t.get("result") != "Passed" for t in tests):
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


def record(args):
    work, build, out = args.work, args.work / args.project, args.out
    out.mkdir(parents=True, exist_ok=True)
    suites = [editor_summary(work / name) for name in args.tests]
    host = "SaltAndLedger.ArchipelagoLab"
    folder = build / "Builds/ArchipelagoLab/Windows"
    managed = folder / (host + "_Data") / "Managed"
    sim = "SaltAndLedger.Simulation.dll"
    inputs = {
        str(path.relative_to(build)).replace("\\", "/"): digest(path)
        for path in sorted((build / "Assets").rglob("*"))
        if path.suffix in (".uxml", ".uss", ".cs", ".json", ".dll")
        and "_Recovery" not in path.parts and "Tests" not in path.parts
    }
    # The local parallel runs include per-suite manifests. A clean run from
    # run.ps1 uses the same project's files, with no test observer during tests.
    for suite in suites:
        manifest = work / (suite["run"] + ".sha256")
        if manifest.exists():
            files = {}
            for line in manifest.read_text(encoding="utf-8").splitlines():
                path, sha = line.rsplit(" ", 1)
                files[path.replace("\\", "/")] = sha
            if any(files.get(name) != sha for name, sha in inputs.items() if not name.endswith("/Unity35bProbe.cs")):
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
    inputs["ProjectSettings/ProjectVersion.txt"] = digest(build / "ProjectSettings/ProjectVersion.txt")
    inputs["Packages/packages-lock.json"] = digest(build / "Packages/packages-lock.json")
    binaries = {p.name: digest(p) for p in (folder / (host + ".exe"), managed / sim, managed / "SaltAndLedger.UnityHost.dll")}
    if binaries[sim] != inputs["Assets/Generated/Simulation/" + sim]:
        raise ValueError("DLL changed in Windows player")
    save(out / "build.json", {
        "logSha256": digest(work / args.buildlog), "binaries": binaries, "inputs": inputs,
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
                or len(pictures) != 11 or len(case["checks"]) != 47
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
    parser.add_argument("--project", default="project")
    parser.add_argument("--prefix", default="")
    record(parser.parse_args())
