"""Reduce the frozen panel in declared order. Rebuild summaries from retained metrics with --rebuild."""
import argparse
import gzip
from hashlib import sha256
import json
from pathlib import Path
from statistics import median

if __package__:
    from .economy35_reference import ROOT, OUT, write_csv
else:
    from economy35_reference import ROOT, OUT, write_csv


SEEDS = [-734282136, -42, 42, 99] + [n for n in range(1, 98) if n != 42]
POLICIES = ["merchant", "specialist", "integrated", "value"]
DAYS = [0, 7, 30, 60, 90, 140, 180, 360, 365, 500, 540, 660, 720]


def read(path):
    return json.loads(path.read_text(encoding="utf-8"))


def dump(path, obj):
    path.write_text(json.dumps(obj, indent=2, ensure_ascii=False, allow_nan=False) + "\n", encoding="utf-8", newline="\n")


def digest(path):
    return sha256(path.read_bytes()).hexdigest()


def stats(values):
    seq = sorted(values)
    if not seq:
        return {"n": 0}

    def percentile(f):
        pos = (len(seq)-1)*f
        left = int(pos)
        return round(seq[left] + (seq[min(len(seq)-1, left+1)]-seq[left])*(pos-left), 6)

    return dict(n=len(seq), min=seq[0], p10=percentile(.1), median=median(seq), p90=percentile(.9), max=seq[-1])


def cases():
    for seed in SEEDS:
        yield (seed, "full", "neutral")
        if seed in SEEDS[:10]:
            yield (seed, "core", "neutral")
            for policy in POLICIES:
                yield (seed, "full", policy)


def collect(source, target):
    m = read(source / "manifest-0.json")
    if [(c["Seed"], c["Profile"], c["Policy"]) for c in m["Cases"]] != list(cases()):
        raise ValueError("This reducer requires the full ordered 150-case manifest")
    if len(set(SEEDS)) != 100 or m["contract"]["days"] != 720 or m["contract"]["RawContent"].lower() != digest(ROOT / "data/content.json"):
        raise ValueError("Panel, horizon or content mismatch")
    if "SDK" not in m:
        # Only the original laboratory manifest predates direct SDK capture.
        m["SDK"] = ("10.0.402" if m["key"] == "B63247EBB449E9AAE72E34CA2496CB7884AC328EC72A3BA483A5A8A2964DE75B"
                    else "unknown")
    m["Units"] = "10000 per coin, crate or reference satisfaction. Hired and BaseTicks use 1e6 per worker-day or site-day. Wealth uses 1000 per level."
    m["Pilot"] = {}
    for pilot in ("pilot-full", "pilot-core", "secondpilot"):
        file = source.parent / pilot / "performance-0.json"
        if file.exists():
            m["Pilot"][pilot] = read(file)
    frozen = source.parent / "source-v2.json"
    if frozen.exists():
        m["FileHashes"] = read(frozen)
    timing = source / "performance-0.json"
    if timing.exists():
        m["Performance"] = read(timing)
    with (target / "metrics.jsonl.gz").open("wb") as file, gzip.GzipFile(filename="", fileobj=file, mode="wb", mtime=0, compresslevel=5) as z:
        for seed, profile, policy in cases():
            case = source / f"{profile}-{policy}-{seed}.json"
            if not case.exists():
                continue
            row = read(case)
            if (row["Seed"], row["Profile"], row["Policy"]) != (seed, profile, policy) or row["key"] != m["key"]:
                raise ValueError(f"Different build, case or contract in {case}")
            row["GenerationHash"] = sha256((row.pop("Signature") or "").encode()).hexdigest()
            row["SourceRecordHash"] = digest(case)
            if row["Error"]:
                row["Error"] = row["Error"].splitlines()[0]
            if row["Metrics"]:
                metrics = row["Metrics"]
                for key in ["Goods", "Recipes", "Trace", "Towns", "Firms"]:
                    metrics.pop(key)
            z.write((json.dumps(row, separators=(",", ":"), ensure_ascii=False) + "\n").encode())
    m["MetricsSHA256"] = digest(target / "metrics.jsonl.gz")
    dump(target / "manifest.json", m)


def totals(cp):
    towns = cp["Towns"]
    firms = cp["Companies"]
    player = next(c for c in firms if c["Id"] == "player")
    t = lambda key: sum(x["Flow"][key] for x in towns)
    g = lambda key: sum(x[key] for x in cp["Goods"].values())
    c = lambda key: sum(x["Flow"][key] for x in firms if x["Id"] != "player")
    return dict(day=cp["Day"], population=sum(x["Population"] for x in towns),
                market=sum(x["MarketCash"] for x in towns), savings=sum(x["HouseholdCash"] for x in towns),
                companies=sum(x["Cash"] for x in firms), top_company=max(x["Cash"] for x in firms),
                treasury=cp["TreasuryCash"], authority=cp["ExternalCash"], escrow=cp["Escrow"],
                issuance=cp["MintedCurrency"], net_inflow=cp["ExternalNetInflow"],
                regional=cp["Regional"], total=cp["Total"], towns=len(towns), firms=len(firms),
                wages=t("Wage"), food=t("Food"), food_floor=t("FoodFloor"), everyday=t("Everyday"),
                everyday_floor=t("EverydayFloor"), luxury=t("LuxuryPaid"), luxury_budget=t("LuxuryBudget"),
                comfort=t("ComfortPaid"), workers=t("WorkerDays"), hired=t("Hired"), vacancies=t("Vacancies"),
                unfunded=t("Unfunded"), stock_gap=t("StockGap"), cash_gap=t("CashGap"), zero_jobs=t("ZeroJobs"),
                no_food=t("EmptyFood"), welfare_failures=t("BasicFailures"), job_failures=t("JobFailures"),
                seven_days=sum(x["Flow"]["Longest"] >= 7 for x in towns),
                still_failing=sum(x["Flow"]["Consecutive"] >= 7 for x in towns),
                seven_no_food=sum(x["Flow"]["MaxEmpty"] >= 7 for x in towns),
                seven_no_work=sum(x["Flow"]["MaxNoJobs"] >= 7 for x in towns),
                seven_funded_gap=sum(x["Flow"]["MaxFundedGap"] >= 7 for x in towns),
                no_recovery=sum(x["Flow"]["FirstFailure"] > 0 and not x["Flow"]["FirstRecovery"] for x in towns),
                longest=max(x["Flow"]["Longest"] for x in towns), widespread=cp["Widespread"],
                fees=sum(x["FeesPaid"] for x in firms), household_fees=sum(x["Fees"] for x in towns),
                levy=sum(x["TotalLevy"] for x in towns), relief=sum(x["TotalRelief"] for x in towns),
                public=g("Public"), private=g("Private"), purchases=g("Bought"), sales=g("Sold"),
                npc_sailing=c("Sailing"), npc_empty=c("EmptySailing"), npc_docked=c("Docked"), npc_wait=c("Blocked"),
                npc_changes=c("Changes"), npc_occupied=c("Carried"), npc_capacity=c("Capacity"),
                npc_factories=sum(x["Flow"]["FirstSite"] >= 0 for x in firms if x["Id"] != "player"),
                npc_expanded=sum(x["Flow"]["SecondShip"] >= 0 for x in firms if x["Id"] != "player"),
                npc_margin=sum(x["OperatingSurplusAfterExpenses"] for x in firms if x["Id"] != "player"),
                cash=player["Cash"], value=player["Total"], profit=player["OperatingSurplusAfterExpenses"],
                player_fees=player["FeesPaid"], player_basis=player["HeldInventoryCost"], player_revenue=player["SalesRevenue"],
                player_investment=player["ConstructionExpenditure"])


def reduce(target):
    manifest = read(target / "manifest.json")
    file = target / "metrics.jsonl.gz"
    if manifest["MetricsSHA256"] != digest(file):
        raise ValueError("Retained observations changed")
    summary = {"requested": 150, "missing": [], "failed": [], "windows": {}, "paired": [], "late": None}
    worlds, goods, recipes, times, towns, companies = [], [], [], [], [], []
    indexed = {}
    seen = set()
    with gzip.open(file, "rt", encoding="utf-8") as data:
        for line in data:
            row = json.loads(line)
            key = row["Seed"], row["Profile"], row["Policy"]
            if key in seen or key not in set(cases()) or row["key"] != manifest["key"]:
                raise ValueError("Duplicate or incompatible result")
            seen.add(key)
            if row["Error"] or row["Days"] != 720:
                summary["failed"].append(dict(case=key, days=row["Days"], error=row["Error"]))
                continue
            labels = dict(seed=key[0], profile=key[1], policy=key[2])
            if row["Late"] is not None:
                summary["late"] = row["Late"]
            m = row["Metrics"]
            checks = m["Checks"]
            if [x["Day"] for x in checks] != DAYS:
                raise ValueError(f"Missing observation in {key}")
            opening = checks[0]
            for cp in checks:
                t = totals(cp)
                if (t["total"] != opening["Total"] + t["issuance"] or
                    t["regional"] != opening["Regional"] + t["issuance"] + t["net_inflow"]):
                    raise ValueError(f"Cash residual {key}")
                for good, b in cp["Goods"].items():
                    if b["Opening"] + b["Public"] + b["Private"] != sum(b[k] for k in
                            ("Input", "Boost", "Market", "Cargo", "Pool", "Household", "Municipal", "Construction")):
                        raise ValueError(f"Goods residual {key}, {good}")
                indexed[key + (cp["Day"],)] = t
                times.append({**labels, **t})
            if key[1] == "full" and key[2] == "neutral":
                for collection, name, table in [(cp["Goods"], "good", goods), (cp["Recipes"], "recipe", recipes)]:
                    for k, v in collection.items():
                        table.append(dict(seed=key[0], **{name: k}, **v))
                for collection, table in [(cp["Towns"], towns), (cp["Companies"], companies)]:
                    for entry in collection:
                        table.append(dict(seed=key[0], **{k: v for k, v in entry.items() if k != "Flow"}, **entry["Flow"]))
            worlds.append(dict(**labels, initial=row["Initial"], final=row["Final"], geography=row["GenerationHash"],
                               **t, **row["Strategy"], first_widespread=m["FirstWidespread"], longest_widespread=m["LongestWidespread"]))
    summary["missing"] = [c for c in cases() if c not in seen]
    summary["attempted_records"] = len(seen)
    summary["complete"] = len(worlds)
    summary["days"] = 720 * len(worlds) + sum(x["days"] for x in summary["failed"])
    summary["cases"] = {}
    for profile, policy in [("full", "neutral"), ("core", "neutral")] + [("full", p) for p in POLICIES]:
        subset = [w for w in worlds if w["profile"] == profile and w["policy"] == policy]
        summary["cases"][profile + "-" + policy] = dict(n=len(subset), built=sum(w["Entries"] > 0 for w in subset),
            recovered=sum(w["Recovery"] is not None for w in subset),
            no_buyer=sum(w["NoBuyer"] > 0 for w in subset),
            never_profitable=sum(w["FirstProfit"] is None for w in subset),
            **{name: stats([w[name] for w in subset]) for name in ("cash", "value", "profit", "widespread", "private", "seven_days", "Idle", "MissingMaterials", "TargetLoads")})
    primary = [w for w in worlds if w["profile"] == "full" and w["policy"] == "neutral"]
    summary["baseline"] = {name: stats([w[name] for w in primary]) for name in totals_keys(primary)}
    summary["flags"] = {name: sum(w[name] for w in primary) for name in
        ("towns", "seven_days", "seven_no_food", "seven_no_work", "seven_funded_gap", "no_recovery", "still_failing",
         "npc_factories", "npc_expanded", "npc_sailing", "npc_empty", "npc_docked", "npc_wait", "firms")}
    summary["widespread_worlds"] = sum(w["widespread"] > 0 for w in primary)
    for start, end in [(0, 7), (0, 60), (60, 180), (180, 360), (360, 365), (360, 540), (540, 720), (660, 720), (0, 720)]:
        rates = []
        for w in primary:
            a, b = [indexed[w["seed"], "full", "neutral", d] for d in (start, end)]
            delta = lambda k: b[k] - a[k]
            ratio = lambda k, n: round(100 * delta(k) / max(1, delta(n)), 4)
            rates.append(dict(food_pct=ratio("food", "food_floor"), everyday_pct=ratio("everyday", "everyday_floor"),
                employment_pct=round(ratio("hired", "workers") / 1e6, 4), no_food=delta("no_food"),
                wages=delta("wages"), luxury=delta("luxury"), comfort=delta("comfort"), sales=delta("sales"),
                private=delta("private"), public=delta("public"), cash_gap=delta("cash_gap"), stock_gap=delta("stock_gap"),
                market_change=delta("market"), savings_change=delta("savings"), npc_margin=delta("npc_margin")))
        if rates:
            summary["windows"][f"{start}-{end}"] = {k: stats([r[k] for r in rates]) for k in rates[0]}
    for d in (90, 180, 360, 720):
        for i, first in enumerate(POLICIES):
            for other in (POLICIES[i+1:] + ["neutral"]):
                for metric in ("cash", "value"):
                    diffs = {}
                    for seed in SEEDS[:10]:
                        matched = [w for w in worlds if w["seed"] == seed and w["profile"] == "full"]
                        if len({w["initial"] for w in matched}) > 1:
                            raise ValueError(f"Unequal starting states at {seed}")
                        if all((seed, "full", p, d) in indexed for p in [first, other]):
                            diffs[seed] = indexed[seed, "full", first, d][metric] - indexed[seed, "full", other, d][metric]
                    summary["paired"].append(dict(day=d, first=first, other=other, metric=metric,
                        wins=sum(x > 0 for x in diffs.values()), ties=sum(x == 0 for x in diffs.values()),
                        differences=diffs, **stats(list(diffs.values()))))
    for name, rows in (("worlds", worlds), ("goods", goods), ("recipes", recipes), ("checkpoints", times),
                       ("towns", towns), ("companies", companies)):
        if rows:
            write_csv(target / f"{name}.csv", rows)
    dump(target / "findings.json", summary)
    print(summary["complete"], "complete,", len(summary["failed"]), "failed,", len(summary["missing"]), "missing")


def totals_keys(primary):
    return [k for k, v in primary[0].items() if isinstance(v, int) and all(w[k] is not None for w in primary)] if primary else []


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path, default=ROOT / "work/35/panel2")
    parser.add_argument("--out", type=Path, default=OUT)
    parser.add_argument("--rebuild", action="store_true")
    args = parser.parse_args()
    args.out.mkdir(parents=True, exist_ok=True)
    if not args.rebuild:
        collect(args.source, args.out)
    reduce(args.out)
