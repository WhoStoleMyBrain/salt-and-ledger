"""Check and condense the optional two-seed logistics replay. No game or save changes."""

import argparse
import csv
import gzip
import hashlib
import io
import json
from collections import defaultdict
from pathlib import Path


DEFAULT = Path(__file__).resolve().parents[1] / "docs" / "experiments" / "task-3.5c"
UNIT = 10_000
FORKS = ("ordinary", "redirect", "fleet", "split")
ROSTER = [f"{s}-{arm}" for s in (7, 42) for arm in (*FORKS, "merchant")] + ["42-fish", "42-industrial"]
FILES = ["lanes", "cost", "tailor", *ROSTER]
ARCHIVE = "lane-cases.json.gz"
PLAYERS = ("7-merchant", "42-merchant", "42-industrial")
CARD = "playtest-cases.json.gz"


def require(condition, message):
    if not condition:
        raise ValueError(message)


def table(rows):
    out = io.StringIO()
    writer = csv.DictWriter(out, list(rows[0]), lineterminator="\n")
    writer.writeheader()
    writer.writerows(rows)
    return out.getvalue().encode()


def fleet(case):
    return {h["Id"]: h for c in case["opening"] for h in c["ships"]}


def panel_slice(root, meta, initial):
    # Keep the D90 and D720 seed-42 bridges even when large work files are removed.
    import economy35c_reduce as panel

    rows, hashes = [], {}
    for rate in panel.RATES:
        folder = root / rate
        manifest = panel.prior.read(folder / "manifest-0.json")
        panel.verify_contract(manifest, rate, "income", meta["binaries"])
        path = folder / "full-neutral-42.json"
        case = panel.prior.read(path)
        panel.verify_case(case, manifest, rate, 42)
        if panel.RATES[rate] == meta["income"]:
            require(case["Initial"] == initial, "Opening differs from panel on 42")
        hashes[rate] = hashlib.sha256(path.read_bytes()).hexdigest()
        points = case["Metrics"]["Checks"]
        for end in (points[4], points[-1]):
            s = panel.sample({}, points[0], end)
            row = dict(rate=rate, day=end["Day"], **{k: s[k] for k in (
                "food", "everyday", "both", "savings_change", "cash_gap_basic", "stock_gap_basic", "NpcSales",
                "active_sellers", "npc_margin", "FreightWork", "Serviceable", "tools_made", "tools_used")})
            for g in panel.goods({}, points[0], end):
                if g["good"] in ("iron_ore", "iron", "fish", "bread", "logs", "tools"):
                    row.update({g["good"] + "_" + k: g[k] for k in ("made", "used", "sold", "retail")})
            rows.append(row)
    return rows, hashes


def validate(batch):
    meta = batch["lanes"]
    require(set(batch) == set(FILES), "Missing or unexpected studies")
    require(meta["version"] == 1 and meta["model"] == "C" and meta["income"] in (0, 800, 1200, 1600, 2000)
            and meta["horizon"] == 10 and meta["start"] == 0 and meta["days"] == 90, "Wrong policy or window")
    protocol = json.loads((DEFAULT / "freeze.json").read_bytes())
    require(meta["binaries"] == protocol["binaries"], "Different build from income comparison")
    require([c["Seed"] for c in meta["Cases"]] == [7, 42], "Incorrect fork starts")
    require(len(batch["tailor"]) == 28, "Incomplete Tailor control")
    for chain in meta["Cases"]:
        seed = chain["Seed"]
        ordinary, redirect, fleet_case, split = (batch[f"{seed}-{arm}"] for arm in FORKS)
        require(ordinary["opening"] == redirect["opening"], "Assignment changed assets")
        require(fleet(fleet_case) == fleet(split), "Extra hulls differ")
        require(len(fleet(fleet_case)) == len(fleet(ordinary)) + 1 and
                len(split["opening"]) == len(fleet_case["opening"]) + 1, "Wrong ship or company count")
        donor = next(x for x in ordinary["opening"] if any(h["Id"] == chain["Ship"] for h in x["ships"]))
        child = next(x for x in split["opening"] if x["Id"] == "independent_carrier")
        require(child["Cash"] == donor["Cash"] // 2 and child["ships"][0]["Id"] == "extra_freighter",
                "Independent owner did not receive the stated share")
        for arm in (redirect, fleet_case, split):
            require(ordinary["control"] == arm["control"], "Mismatched natural opening")
            require(sum(c["Cash"] for c in ordinary["opening"]) == sum(c["Cash"] for c in arm["opening"]),
                    "Capital was not conserved")
    validate_cases(batch, ROSTER)


def validate_cases(batch, names):
    for name in names:
        x = batch[name]
        end = 144 if name == "42-fish" else 90
        require(f'{x["Seed"]}-{x["arm"]}' == name and x["end"] == end and
                [d["Day"] for d in x["days"]] == list(range(1, end + 1)), "Incomplete case " + name)
        require(x["checkedSales"] == sum(o["SelectedQuantity"] > 0 for o in x["offers"]), "Missing itinerary sales")
        require(all(o["SelectedQuantity"] <= o["Accepted"] <= o["held"] for o in x["offers"]), "Impossible sale")
        for ship, u in x["utilization"].items():
            require(u["Capacity"] == u["Loaded"] + u["Empty"] + u["Docked"] and
                    0 <= u["Occupied"] <= u["Loaded"], "Slot mismatch " + name)
            trades = [t for t in x["trades"] if t["ShipId"] == ship and t["delta"] > 0]
            require(sum(t["gross"] - t["fee"] - t["basis"] for t in trades) == u["Margin"], "FIFO mismatch " + name)
        if x["arm"] == "ordinary":
            for day in x["days"]:
                for lane in day["lanes"]:
                    require(lane["Accepted"] % UNIT == 0 and lane["Accepted"] <=
                            min(lane["sourceStock"], lane["WholeLimit"]), "Unsupported cargo")


def summarize(batch):
    validate(batch)
    freight, sites, depth = [], [], []
    for name in ROSTER:
        x = batch[name]
        keys = x["utilization"]
        chain = next(c for c in batch["lanes"]["Cases"] if c["Seed"] == x["Seed"])
        actor = chain["Ship"] if x["arm"] in FORKS else "player_ship"
        cargo = sum(g["Value"] for c in x["closing"] for h in c["ships"] if h["Id"] == actor for g in h["cargo"])
        use = {k: sum(v[k] for h, v in keys.items() if h != "player_ship")
               for k in ("Capacity", "Occupied", "Loaded", "Empty", "Docked", "CommittedDock", "SpareAtSea",
                         "LoadedDays", "EmptyDays", "DockDays", "Net", "Basis", "Margin")}
        freight.append(dict(case=name, days=x["end"], checks=x["checkedSales"], **use, actor=actor,
                            receipt=keys[actor]["Net"], fifo=keys[actor]["Basis"], actor_margin=keys[actor]["Margin"],
                            cargo=cargo, release=x["released"], extra_margin=keys.get("extra_freighter", {}).get("Margin"),
                            kit_days=sum(any(p["Available"] for p in (d["kits"] or {}).get("sites", [])) for d in x["days"])))
        grouped = defaultdict(list)
        for day in x["days"]:
            for site in day["shops"]:
                grouped[site["PortId"], site["RecipeId"]].append((day["Day"], site))
        for (port, recipe), steps in sorted(grouped.items()):
            if (x["Seed"] == 7) != (recipe == "throw_pottery"):
                continue
            product = {"smelt_iron": "iron", "forge_tools": "tools", "throw_pottery": "pottery"}[recipe]
            working = [day for day, s in steps if s["changes"].get(product, 0) > 0]
            shopping = [a for day in x["days"] for t in day["towns"] if t["Id"] == port
                        for a in t["paid"] if a["GoodId"] == product]
            sites.append(dict(case=name, port=port, recipe=recipe, first=working[0] if working else None,
                              days=len(working), units=sum(s["changes"].get(product, 0) for _, s in steps),
                              hired=sum(s["Hired"] for _, s in steps), wages=sum(s["Wage"] for _, s in steps),
                              observed_use=sum(a["ConsumedQuantity"] for a in shopping),
                              retail_cash=sum(a["Payment"] for a in shopping),
                              **{"use_" + g: -sum(s["changes"].get(g, 0) for _, s in steps
                                                   if s["changes"].get(g, 0) < 0)
                                 for g in ("clay", "logs", "iron_ore", "iron")},
                              **{"blocked_" + g: sum(s["Limit"] == "Input " + g for _, s in steps)
                                 for g in ("clay", "logs", "iron_ore", "iron")}))
        if x["arm"] != "ordinary":
            continue
        size = fleet(x)[chain["Ship"]]["CargoCapacity"] // UNIT
        for seq in zip(*(day["lanes"] for day in x["days"]), strict=True):
            lane = seq[0]
            # One maximum-gap snapshot, never a sum over rolling forecasts.
            peak = max(seq, key=lambda a: a["WholeLimit"])
            volume = peak["WholeLimit"] // UNIT
            duration = lane["travel"]
            depth.append(dict(seed=x["Seed"], source=lane["from"], target=lane["to"], good=lane["good"],
                              travel=duration, hold=size, whole_days=sum(a["sourceStock"] >= UNIT for a in seq),
                              buyer_days=sum(a["WholeLimit"] > 0 for a in seq),
                              overlap=sum(a["Accepted"] > 0 for a in seq),
                              positive=sum(a["Net"] > a["cost"] for a in seq),
                              free_positive=sum(a["Net"] > a["cost"] and a["free"] > 0 for a in seq),
                              peak_day=seq.index(peak) + 1, peak_crates=volume, loaded_min=duration * volume,
                              round_trip_min=2 * duration * ((volume + size - 1) // size)))
    return {"freight.csv": table(freight), "sites.csv": table(sites), "depth.csv": table(depth)}


def playtest_snapshot(folder, archive, reference):
    # The no-override new-game path after confirmation is separate from the C3 diagnostic.
    path = archive / CARD
    if folder:
        require(not path.exists(), "Use a fresh card destination")
        files = ("lanes", "cost", *PLAYERS)
        raw = {name: (folder / (name + ".json")).read_bytes() for name in files}
        batch = {name: json.loads(blob) for name, blob in raw.items()}
        fingerprints = {name: hashlib.sha256(blob).hexdigest() for name, blob in raw.items()}
        payload = json.dumps(dict(batch=batch, source_sha256=fingerprints), separators=(",", ":"), ensure_ascii=False)
        blob = gzip.compress(payload.encode(), mtime=0)
    else:
        blob = path.read_bytes()
        data = json.loads(gzip.decompress(blob))
        batch, fingerprints = data["batch"], data["source_sha256"]
    settings = batch["lanes"]
    require(settings.get("defaultsOnly") and settings["income"] == 0, "Expected the confirmed fallback")
    for field in ("version", "content", "generation", "Cases", "start", "days", "charter", "model", "horizon"):
        require(settings[field] == reference[field], "Changed setup " + field)
    validate_cases(batch, PLAYERS)
    checks = {}
    for name in PLAYERS:
        x = batch[name]
        require(all(t["LocalIncome"] == 0 for day in x["days"] for t in day["towns"]), "Changed default earnings")
        player = next(c for c in x["closing"] if c["Id"] == "player")
        checks[name] = dict(opening_save=x["control"], closing_save=x["final"], itinerary_sales=x["checkedSales"],
                            cash=player["Cash"], operating=player["OperatingSurplusAfterExpenses"])
    if folder:
        path.write_bytes(blob)
    return dict(**settings, cost=batch["cost"], checks=checks, source_sha256=fingerprints,
                sha256={CARD: hashlib.sha256(blob).hexdigest()})


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path, help="Fresh, completed --suite lanes directory")
    parser.add_argument("--panel", type=Path, help="Verified raw income panel folder, required with --source")
    parser.add_argument("--archive", type=Path, default=DEFAULT)
    parser.add_argument("--out", type=Path, help="Write regenerated summaries to a separate directory")
    parser.add_argument("--compare", type=Path, help="Compare a new explicit or default run to the original archive")
    parser.add_argument("--playtest", type=Path, help="Record a separate final-default three-start replay")
    args = parser.parse_args()
    archive = args.archive / ARCHIVE
    if args.source:
        require(not archive.exists(), "Use a fresh archive folder")
        require(args.panel and not args.compare, "Include --panel with --source, compare separately")
        raw = {k: (args.source / (k + ".json")).read_bytes() for k in FILES}
        batch = {k: json.loads(blob) for k, blob in raw.items()}
        results = summarize(batch)
        rows, hashes = panel_slice(args.panel, batch["lanes"], batch["42-ordinary"]["control"])
        fingerprints = {k: hashlib.sha256(b).hexdigest() for k, b in raw.items()}
        payload = json.dumps(dict(batch=batch, panel42=rows, panel_sha256=hashes, source_sha256=fingerprints),
                             separators=(",", ":"), ensure_ascii=False).encode()
        archive.parent.mkdir(parents=True, exist_ok=True)
        archive.write_bytes(gzip.compress(payload, mtime=0))
    else:
        payload = gzip.decompress(archive.read_bytes())
        batch = json.loads(payload)["batch"]
        results = summarize(batch)
    inputs = json.loads(payload)
    results["lane-panel42.csv"] = table(inputs["panel42"])
    files = {ARCHIVE: archive.read_bytes(), **results}
    meta = {**batch["lanes"], "cost": batch["cost"],
            "panel_sha256": inputs["panel_sha256"], "source_sha256": inputs["source_sha256"],
            "sha256": {k: hashlib.sha256(v).hexdigest() for k, v in files.items()}}
    results["lane-run.json"] = (json.dumps(meta, indent=2) + "\n").encode()
    card = None
    if args.playtest or (args.archive / CARD).exists():
        require(not args.playtest or not (args.source or args.out or args.compare), "Record defaults separately")
        card = playtest_snapshot(args.playtest, args.archive, meta)
        summary = (json.dumps(card, indent=2) + "\n").encode()
        if args.playtest:
            (args.archive / "playtest-check.json").write_bytes(summary)
        results["playtest-check.json"] = summary
        print("Verified 3 ordinary C0 starts.")
    if args.compare:
        require(not args.source, "Compare after archiving")
        rerun = json.loads((args.compare / "lanes.json").read_bytes())
        original = card if rerun.get("defaultsOnly") else meta
        require(original is not None, "Missing default comparison")
        for field in ("version", "income", "content", "generation", "Cases", "start", "days", "charter", "model", "horizon"):
            require(rerun[field] == original[field], "Changed play settings: " + field)
        targets = PLAYERS if rerun.get("defaultsOnly") else [*ROSTER, "tailor"]
        proofs = {}
        for name in targets:
            replay = (args.compare / (name + ".json")).read_bytes()
            digest = hashlib.sha256(replay).hexdigest()
            require(digest == original["source_sha256"][name], "Changed economic trace: " + name)
            proofs[name] = digest
        print(json.dumps(dict(metadata=rerun, original=original["binaries"], matches=proofs), indent=2))
    if args.source or args.out:
        out = args.out or args.archive
        out.mkdir(parents=True, exist_ok=True)
        for name, blob in results.items():
            (out / name).write_bytes(blob)
    else:
        for name, blob in results.items():
            require((args.archive / name).read_bytes() == blob, "Stale file " + name)
    print("Verified 8 forks, 4 player traces, 28 Tailor observations and", sum(batch[n]["checkedSales"] for n in ROSTER),
          "settled itinerary sales.")


if __name__ == "__main__":
    main()
