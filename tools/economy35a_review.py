"""Verify isolated replays and derive cross-cohort diagnostics for the 3.5a report."""
import argparse
import gzip
from hashlib import sha256
import json
from pathlib import Path
import subprocess

from economy35a_reduce import OUT, ROOT, STAGES, WINDOWS, MATCHED, each, read, dump, write_csv, totals


def digest(path):
    return sha256(path.read_bytes()).hexdigest()


def source_identity(source):
    start = read(source / "start.json")
    files = start["files"]
    current = lambda name: digest(ROOT / name) if (ROOT / name).is_file() else None
    status = subprocess.check_output(["git", "status", "--short", "--untracked-files=all"], cwd=ROOT, text=True)
    preserved = ("data/", "docs/experiments/task-3.5/", "docs/TASK-3.5-VERIFICATION.md", "README-PACKAGE.md",
                 "unity/Assets/_Recovery", "unity/ProjectSettings/", "tests/appendix-35.json")
    for name in files:
        if name.startswith(preserved) and current(name) != files[name]:
            raise ValueError(f"Original evidence or configuration changed at {name}")
    paths = ("src/", "samples/", "tools/", "data/", "tests/", "unity/Assets/SaltAndLedger/")
    interesting = lambda name: name.startswith(paths) and name.endswith((".cs", ".py", ".csproj", ".json", ".uss", ".uxml"))
    original = {k: v for k, v in files.items() if interesting(k)}
    final = {k: current(k) for k in original}
    for path in status.splitlines():
        if path.startswith("?? ") and interesting(path[3:]):
            final[path[3:]] = current(path[3:])
    dump(OUT / "sources.json", dict(
        head=start["head"], dirtyDiff=start["diff"], originalSources=start["sources"],
        initialStatusCount=len(start["status"]), untrackedAtStart=sorted(p[3:] for p in start["status"]
                                                                       if p.startswith("?? ") and interesting(p[3:])),
        initial=original, changedOrNew={k:v for k,v in sorted(final.items()) if original.get(k) != v},
        priorEvidence={k:v for k,v in files.items() if k.startswith("docs/experiments/task-3.5/") or
                       k == "docs/TASK-3.5-VERIFICATION.md"}, baselinePatch=digest(OUT / "baseline-deltas.json.gz")))


def observe_replays(source):
    cohorts = read(OUT / "cohorts.json")
    hashes = {(s, case): (row["Initial"], row["Final"]) for s in STAGES+["raw"] if s in cohorts
              for case, row in each(s, cohorts[s])}
    replay = {}
    for folder, stage in [("before/food-42", "raw"), ("baseline-raw/replay", "raw"),
                          ("baseline-control/replay", "control"), ("baseline-fix/replay", "fix"),
                          ("replay-neutral", "plan"), ("measured/replay-access", "access"),
                          ("measured/replay-s", "confirmation"), ("ci-full", None), ("ci-core", None)]:
        manifest = read(source / folder / "manifest-0.json")
        results = []
        for c in manifest["Cases"]:
            case = c["Seed"], c["Profile"], c["Policy"]
            row = read(source / folder / f"{case[1]}-{case[2]}-{case[0]}.json")
            if row["key"] != manifest["key"] or row["Error"] or row["Days"] != manifest["contract"]["days"]:
                raise ValueError(f"Failed replay {folder}, {case}")
            if stage and (row["Initial"], row["Final"]) != hashes[stage, case]:
                raise ValueError(f"Replay differs at {folder}, {case}")
            results.append({k:row.get(k) for k in ("Seed","Profile","Policy","PolicyVersion","Initial","Final")})
        replay[folder] = dict(compared=stage, contract=manifest["contract"], results=results,
                              performance=read(source / folder / "performance-0.json"))
    for folder, seed, stage, day in (("pottery", 6, "plan", 14), ("first-pottery", 7, "confirmation", 9)):
        pot = read(source / folder / f"full-neutral-{seed}.json")
        if (pot["Initial"] != hashes[stage, (seed, "full", "neutral")][0] or pot["Error"] or
                pot["Metrics"]["Checks"][-1]["Pulse"]["Everyday"]["pottery"]["FirstUse"] != day):
            raise ValueError(f"Early Pottery witness changed for seed {seed}")
        retained = []
        for record in pot["Metrics"]["Trace"]:
            retained.append(dict(day=record["Day"],
                production=[t for t in record["Production"] if t["RecipeId"] in ("dig_clay", "throw_pottery")],
                consumption=[t for t in record["Consumption"] if t["GoodId"] == "pottery" and t["ConsumedQuantity"]]))
        dump(OUT / (folder + ".json"), dict(seed=seed, contract=read(source / folder / "manifest-0.json")["contract"],
            initial=pot["Initial"], final=pot["Final"], trace=retained,
            ledger={k:pot["Metrics"]["Checks"][-1]["Goods"][k] for k in ("clay","logs","pottery")}))
    dump(OUT / "replays.json", replay)
    campaign = read(source / "campaign/campaign.json")
    if len({r["ComparisonGroup"] for r in campaign}) != 12 or any(
            r["error"] or r["day"] != 720 or not r["final"] for r in campaign):
        raise ValueError("Incomplete campaign checks")
    dump(OUT / "campaign.json", dict(binaries=cohorts["plan"]["contract"]["binaries"], cases=campaign))


def historical():
    archive = ROOT / "docs/experiments/task-3.5"
    old = archive / "metrics.jsonl.gz"
    if digest(old) != read(archive / "manifest.json")["MetricsSHA256"]:
        raise ValueError("Historical archive changed")
    new = read(OUT / "cohorts.json")["confirmation"]
    rows = []
    with gzip.open(old, "rt", encoding="utf-8") as file:
        for line, (case, current) in zip(file, each("confirmation", new), strict=True):
            original = json.loads(line)
            if (original["Seed"], original["Profile"], original["Policy"]) != case or original["Error"]:
                raise ValueError(f"Historical case mismatch {case}")
            if case[1:] != ("full", "neutral"):
                continue
            def values(r):
                return {c["Day"]:totals(c) for c in r["Metrics"]["Checks"]}
            before, after = values(original), values(current)
            for a,b in WINDOWS:
                row = dict(seed=case[0], first=a+1, last=b, same_opening=current["Initial"] == original["Initial"],
                           same_generation=current["GenerationHash"] == original["GenerationHash"])
                for key, denom in [("food","food_floor"),("everyday","everyday_floor"),("hired","workers"),
                                   ("luxury",None),("no_food",None),("npc_sailing",None)]:
                    def value(table):
                        numerator = table[b][key] - table[a][key]
                        if denom is None:
                            return numerator
                        d = table[b][denom] - table[a][denom]
                        return round(numerator*100 / max(1,d*(1000000 if key == "hired" else 1)),5)
                    row["old_"+key], row["new_"+key] = value(before), value(after)
                    row["delta_"+key] = round(row["new_"+key] - row["old_"+key],5)
                rows.append(row)
    write_csv(OUT / "historical.csv", rows)
    return rows

def group_cases():
    # Keep one equally weighted observation per seed. Aggregate counts additionally
    # describe physical events or town-days, not independent samples.
    cohorts = read(OUT / "cohorts.json")
    grouped = {}
    per_seed = []
    reasons = []
    for stage, contract in cohorts.items():
        if stage == "raw":
            continue
        for (seed, profile, policy), row in each(stage, contract):
            checks = row["Metrics"]["Checks"]
            start, end = checks[0], checks[-1]
            pulse = end["Pulse"]
            companies = [c for c in end["Companies"] if c["Id"] != "player"]
            sites = list(pulse.get("Builds", {}).values())
            player = [s for s in sites if s["Owner"] == "player"]
            npc = [s for s in sites if s["Owner"] != "player"]
            if len(npc) != pulse["NpcNewSites"] or len(player) != pulse["PlayerNewSites"]:
                raise ValueError(f"Unattributed new facility {stage} {seed}")
            tower = totals(end)
            owner_count = len(companies)
            ship_days = sum(c["Flow"]["ShipDays"] for c in companies)
            record = dict(stage=stage, seed=seed, profile=profile, policy=policy, firms=owner_count, towns=tower["towns"],
                          ship_days=ship_days, idle=pulse["DockIdle"], idle_cargo=pulse["IdleCargo"],
                          sales=pulse["NpcSales"], seller_count=sum(c["SalesRevenue"] > 0 for c in companies),
                          npc_closing=sum(c["Cash"] for c in companies),
                          npc_delta=sum(c["Cash"] for c in companies) -
                          sum(c["Cash"] for c in start["Companies"] if c["Id"] != "player"),
                          player_delta=tower["cash"] - totals(start)["cash"],
                          no_everyday=int(tower["everyday"] == 0),
                          no_luxury=int(tower["luxury"] == 0),
                          no_gate=int(pulse["GateOpen"] == 0),
                          no_bonus=int(pulse["ExtraSpent"] == 0),
                          need=pulse["Need"], ceiling=pulse["Ceiling"],
                          insufficient_even_optimistic=int(pulse["Ceiling"] < pulse["Need"]),
                          opening_private=len([c for c in start["Companies"] if c["Facilities"]]),
                          tools=end["Goods"]["tools"]["Public"] + end["Goods"]["tools"]["Private"],
                          tools_consumed=sum(end["Goods"]["tools"][k] for k in ("Input","Boost","Construction")))
            for actor, assets in (("npc", npc), ("player", player)):
                record[actor + "_sites"] = len(assets)
                record[actor + "_builders"] = len({v["Owner"] for v in assets})
                for k, field in (("paid_output", "FirstWork"), ("pool_sale", "FirstPoolSale"),
                                 ("pre_cash", "FirstCashRecovery")):
                    record[f"{actor}_{k}"] = len({v["Owner"] for v in assets if v[field] >= 0})
            for name, count in pulse.get("IdleReasons", {}).items():
                reasons.append(dict(stage=stage, seed=seed, profile=profile, policy=policy, reason=name, ship_days=count))
            per_seed.append(record)
            if stage != "confirmation" and seed not in MATCHED:
                continue
            key = f"{stage}/{profile}/{policy}"
            grouped.setdefault(key, []).append(record)

    write_csv(OUT / "actors.csv", per_seed)
    write_csv(OUT / "idle.csv", reasons)
    numbers = {}
    for key, group in grouped.items():
        summary = {k:sum(r[k] for r in group) for k in group[0] if k not in ("stage","seed","profile","policy")}
        summary.update(seeds=len(group), worlds_with_tools=sum(r["tools"]>0 for r in group),
                       worlds_using_tools=sum(r["tools_consumed"]>0 for r in group),
                       with_entry=sum(r["player_sites"]>0 for r in group),
                       with_npc_entry=sum(r["npc_sites"]>0 for r in group))
        numbers[key] = summary
    dump(OUT / "counts.json", numbers)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path, help="Local 35a experiment root with the individual replay runs")
    args = parser.parse_args()
    if args.source:
        source_identity(args.source)
        observe_replays(args.source)
    group_cases()
    if "confirmation" in read(OUT / "cohorts.json"):
        historical()
