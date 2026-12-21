"""Audit the fixed Model C income panels and regenerate the selection from compact observations."""
import argparse
from collections import Counter
from fractions import Fraction
import gzip
from hashlib import sha256
import json
from pathlib import Path
from statistics import median

if __package__:
    from . import economy35b_reduce as prior
    from .economy35a_reduce import JOBS
else:
    import economy35b_reduce as prior
    from economy35a_reduce import JOBS

OUT = prior.ROOT / "docs/experiments/task-3.5c"
RATES = dict(C0=0, C1=800, C2=1200, C3=1600, C4=2000)
CONFIRM = list(range(101, 111))
LATE = 661
CONTENT = prior.read(prior.ROOT / "data/content.json")["daily"]["goods"]
GOODS = {g["id"]: (g.get("household", "None"), g["price"]) for g in CONTENT}
FLOORS = dict(food=("Food", "FoodFloor"), everyday=("Everyday", "EverydayFloor"), both=("Both", "Days"))


def digest(obj):
    return sha256(json.dumps(obj, separators=(",", ":"), sort_keys=True).encode()).hexdigest()


def roster(suite):
    if suite == "income":
        return prior.MATCHED
    if suite == "confirm":
        return CONFIRM
    raise ValueError(f"Unknown income suite {suite}")


def verify_contract(manifest, arm, suite, binaries):
    c = manifest["contract"]
    base = prior.read(prior.OUT / "panel.json")["C"]["contract"]
    for k in ("days", "horizon", "schema", "model", "research", "charter", "difficulty", "pricing", "Core", "Full",
              "Catalog", "RawContent", "Checkpoints", "Shards", "Replay", "Trace"):
        if c[k] != base[k]:
            raise ValueError(f"{suite}/{arm} changed {k}")
    if c["Version"] != 4 or c["suite"] != suite or c["binaries"] != binaries:
        raise ValueError(f"{suite}/{arm} mixed build or comparison")
    if c["income"] != RATES[arm] or c["IncomeVersion"] != int(arm != "C0"):
        raise ValueError(f"{suite}/{arm} wrong rate or revision")
    if manifest["Cases"] != [dict(Seed=s, Profile="full", Policy="neutral") for s in roster(suite)]:
        raise ValueError(f"{suite}/{arm} wrong ordered roster")


def verify_point(start, cp, rate):
    observations = cp["Income"]["Towns"]
    source = 0
    for town, old in zip(cp["Towns"], start["Towns"], strict=True):
        name = town["Id"]
        t = observations[name]
        paid = town["Flow"]["PopulationDays"] * rate
        if name != old["Id"] or paid != t["Income"] or paid != town["Flows"].get("LocalIncome", 0):
            raise ValueError(f"Wrong resident-day credit {name} D{cp['Day']}")
        source += paid
        balance = old["HouseholdCash"] + paid + town["Flow"]["Wage"] + t["Other"] + t["Migration"]
        if balance - town["Flows"]["Retail"] != town["HouseholdCash"]:
            raise ValueError(f"Household money mismatch {name} D{cp['Day']}")
        if (not 0 <= t["Both"] <= t["Days"] or not 0 <= t["Affordable"] <= t["Available"] <= t["Days"]
                or not 0 <= t["EarnedEnough"] <= t["Available"] or sum(t["Tiers"]) != t["Days"]
                or sum(t["OldTiers"]) != t["Days"] or not 0 <= t["Food"] <= t["FoodFloor"]
                or not 0 <= t["Everyday"] <= t["EverydayFloor"]):
            raise ValueError(f"Invalid purchase or wealth observation {name} D{cp['Day']}")
        if rate == 0 and (t["Wealth"] != t["WagesOnly"] or t["ChangedTier"]):
            raise ValueError(f"Wrong C0 wealth {name} D{cp['Day']}")
    if sum(t["Migration"] for t in observations.values()) != 0:
        raise ValueError(f"Unmatched migration D{cp['Day']}")
    # Reuse the earlier checks unchanged, adding the independently recomputed source to expected all-account money.
    prior.verify_point("C", dict(start, Total=start["Total"] + source), cp)


def verify_case(row, manifest, arm, seed):
    if (row["Seed"], row["Profile"], row["Policy"], row["PolicyVersion"]) != (seed, "full", "neutral", "original-1"):
        raise ValueError(f"Bad treatment for {seed}")
    if (row["key"] != manifest["key"] or row["model"] != "C" or row["income"] != RATES[arm] or row["Error"] or
            row["Days"] != 720 or not row["Final"]):
        raise ValueError(f"{arm} {seed} incomplete case or incompatible build")
    series = row["Metrics"]["Checks"]
    if [v["Day"] for v in series] != prior.DAYS:
        raise ValueError(f"{arm} {seed} missing observation")
    for item in series:
        verify_point(series[0], item, RATES[arm])


def compare_old(fresh, archived):
    for k in ("Initial", "Final", "physical", "close"):
        if fresh[k] != archived[k]:
            raise ValueError(f"3.5b diverged on {k} for {fresh['Seed']}")
    if sha256(fresh["Signature"].encode()).hexdigest() != archived["GenerationHash"]:
        raise ValueError("Generator changed")
    old = archived["Metrics"]["Checks"]
    current = [{k: v for k, v in cp.items() if k != "Income"} for cp in fresh["Metrics"]["Checks"]]
    if current != old:
        raise ValueError(f"3.5b decisions or observations changed for {fresh['Seed']}")
    return dict(seed=fresh["Seed"], initial=fresh["Initial"], final=fresh["Final"], generation=archived["GenerationHash"],
                physical=fresh["physical"], closing=fresh["close"], checks=digest(old))


def parity(source, out):
    manifest = prior.read(source / "income/C0/manifest-0.json")
    binaries = manifest["contract"]["binaries"]
    verify_contract(manifest, "C0", "income", binaries)
    seven = prior.read(source / "parity7/manifest-0.json")
    if seven["contract"]["binaries"] != binaries:
        raise ValueError("Mixed parity builds")
    matches = []
    m = prior.read(prior.OUT / "panel.json")["C"]
    for (seed, profile, policy), old in prior.archived(prior.OUT, "C", m):
        if seed not in prior.MATCHED + [7] or profile != "full" or policy != "neutral":
            continue
        folder = "parity7" if seed == 7 else "income/C0"
        new = prior.read(source / folder / f"full-neutral-{seed}.json")
        verify_case(new, seven if seed == 7 else manifest, "C0", seed)
        matches.append(compare_old(new, old))
        if len(matches) == 11:
            break
    if len(matches) != 11:
        raise ValueError("Missing controls")
    prior.dump(out / "parity.json", dict(controls=matches, old=m["contract"], binaries=binaries, witness=seven["Command"],
                                        cost=prior.read(source / "parity7/performance-0.json")))
    print("C0 matches 11 archived starts through D720, including 7 and 42")


def ratio(numerator, denominator):
    return None if denominator == 0 else 100 * numerator / denominator


def sample(labels, start, end):
    item = prior.measures(labels, start, end)
    a, b = start["Income"], end["Income"]
    towns = b["Towns"]
    for field in next(iter(towns.values())):
        if field in ("LongestRun", "EmptyRun"):
            continue
        if field in ("Tiers", "OldTiers"):
            for i in range(6):
                item[field + str(i)] = sum(t[field][i] - a["Towns"][k][field][i] for k, t in towns.items())
        else:
            item[field] = sum(t[field] - a["Towns"][k][field] for k, t in towns.items())
    item["residual"] -= item["Income"]
    item["savings_change"] = item["savings"] - prior.totals(start)["savings"]
    item["household_residual"] = (item["savings_change"] - item["Income"] - item["Other"] -
                                  item["Migration"] - item["wages"] + item["Retail"])
    if item["residual"] or item["household_residual"]:
        raise ValueError(f"Unmatched money in {labels}")
    for field, (n, d) in FLOORS.items():
        item[field] = ratio(item[n], item[d])
    for key in ("LoadedDays", "EmptyDays", "SailingCapacity", "FreightWork", "Serviceable", "Stopped"):
        item[key] = b[key] - a[key]
    item["first_use_repeats"] = sum(f["RepeatNoUse"] - a["Goods"][k]["RepeatNoUse"] for k, f in b["Goods"].items())
    item["stopped_firms"] = item["firms"] - item["ship_sellers"]
    item["no_purchase_week"] = sum(t["LongestRun"] >= 7 for t in towns.values())
    item["ongoing_week"] = sum(t["EmptyRun"] >= 7 for t in towns.values())
    item["longest"] = max(t["LongestRun"] for t in towns.values())
    item["no_work"] = sum(b["Closed"].values()) - sum(a["Closed"].values())
    item["input_limit"] = sum(v - a["Closed"].get(k, 0) for k, v in b["Closed"].items() if k.startswith("Input "))
    item["without_outlet"] = b["Closed"].get("No current demand", 0) - a["Closed"].get("No current demand", 0)
    item["basic_reference"] = 5 * item["Need"]
    item["income_pct"] = ratio(item["Income"] + item["wages"], item["basic_reference"])
    item["actual_pct"] = ratio(item["Affordable"], item["Available"])
    item["earned_pct"] = ratio(item["EarnedEnough"], item["Available"])
    item["available_pct"] = ratio(item["Available"], item["Days"])
    item["job_distress_pct"] = ratio(item["SuppliedLowJobs"], item["Days"])
    item["wealth_avg"] = ratio(item["Wealth"], 100000 * item["Days"])
    item["wages_only_avg"] = ratio(item["WagesOnly"], 100000 * item["Days"])
    item["stock_gap_basic"] = item["FoodStock"] + item["EverydayStock"]
    item["cash_gap_basic"] = item["FoodCash"] + item["EverydayCash"]
    item["hired"] = item["PublicPaidTicks"] + item["PrivatePaidTicks"]
    item["vacancies"] = item["PublicVacant"] + item["PrivateVacant"]
    item["wage_rate"] = ratio(item["PublicWage"] + item["PrivateWage"], item["hired"])
    item["productive"] = sum(JOBS[g] * (r["BaseTicks"] - start["Recipes"][g]["BaseTicks"])
                             for g, r in end["Recipes"].items())
    item["basic_price"] = ratio(item["BasicCost"], item["Food"] + item["Everyday"])
    item["daily_earnings"] = ratio(item["wages"] + item["Income"], item["Need"] * 2500)
    item["sale_fee_share"] = ratio(item["npc_fees"], item["NpcGross"])
    item["slot_use"] = ratio(item["FreightWork"], item["Serviceable"])
    item["sailing_use"] = ratio(item["FreightWork"], item["SailingCapacity"])
    item["extreme_cash"] = max(f["Cash"] for f in end["Companies"] if f["Id"] != "player")
    return item


def goods(labels, start, end):
    for name, g in end["Goods"].items():
        a = start["Goods"][name]
        before, after = start["Income"]["Goods"][name], end["Income"]["Goods"][name]
        category, price = GOODS[name]
        diff = {k: g[k] - a[k] for k in ("Public", "Private", "Input", "Boost", "Household", "Municipal",
                                           "Construction", "Bought", "Sold", "BuyCash", "SellCash", "HouseholdPaid")}
        shipment = {k: v - before[k] for k, v in after.items()}
        opening = sum(a[k] for k in ("Market", "Cargo", "Pool"))
        made = diff["Public"] + diff["Private"]
        uses = sum(diff[k] for k in ("Input", "Boost", "Household", "Municipal", "Construction"))
        closing = sum(g[k] for k in ("Market", "Cargo", "Pool"))
        if opening + made - uses != closing:
            raise ValueError(f"Invalid stock window {name}")
        yield dict(**labels, first=start["Day"] + 1, last=end["Day"], good=name, category=category, price=price,
                   opening=opening, made=made, used=uses, retail=diff["Household"], market=g["Market"], pool=g["Pool"],
                   cargo=g["Cargo"], bought=diff["Bought"], sold=diff["Sold"], gross=diff["SellCash"],
                   purchases=diff["BuyCash"], paid=diff["HouseholdPaid"], loaded=shipment["Loaded"],
                   delivered=shipment["Sold"], repeats=shipment["RepeatNoUse"], repeat_qty=shipment["RepeatUnits"],
                   repeat_gross=shipment["RepeatGross"], min_resold=max(0, diff["Sold"] - opening - made))


def summarize(row, arm):
    labels = dict(arm=arm, seed=row["Seed"])
    points = {p["Day"]: p for p in row["Metrics"]["Checks"]}
    close = points[720]
    first = close["Income"]["FirstLimit"]
    detail = dict(**labels, initial=row["Initial"], final=row["Final"], physical=row["physical"], closing=row["close"],
                  generation=sha256(row["Signature"].encode()).hexdigest(), observations=digest(row["Metrics"]["Checks"]))
    investments = [dict(**labels, **b, FirstShipSale=close["Income"]["FirstShipSale"].get(b["Id"], -1))
                   for b in close["Pulse"]["Builds"].values()]
    bottlenecks = [dict(**labels, recipe=name, **v, blocked_days=close["Income"]["NoWork"][name])
                   for name, v in first.items()]
    windows, categories, warnings, orders = [], [], [], []
    for day, last in prior.WINDOWS:
        start, end = points[day], points[last]
        item = sample(labels, start, end)
        windows.append(item)
        for reason, all_units in end["Trade"]["Orders"].items():
            quantity = all_units - start["Trade"]["Orders"].get(reason, 0)
            if quantity:
                orders.append(dict(**labels, first=day+1, last=last, reason=reason, quantity=quantity))
        buckets = {}
        for record in goods(labels, start, end):
            group = record["category"]
            counter = buckets.setdefault(group, Counter())
            for field in ("opening", "made", "used", "retail", "market", "pool", "cargo", "loaded", "delivered"):
                counter[field] += record[field] * record["price"]
                counter[field + "_qty"] += record[field]
            for field in ("paid", "gross", "purchases", "repeats", "repeat_qty", "repeat_gross"):
                counter[field] += record[field]
            if day in (0, 660) and last == 720 and (record["min_resold"] or record["repeats"] or
                                                    (record["sold"] and not record["used"])):
                warnings.append(record)
        for group, values in sorted(buckets.items()):
            categories.append(dict(**labels, first=day+1, last=last, category=group, **values))
    return dict(identity=detail, investments=investments, bottlenecks=bottlenecks, windows=windows,
                categories=categories, traffic=warnings, orders=orders, late=list(prior.late_operations(labels, points[660], close)))


def collect(source, target, suite, arms):
    frozen = prior.read(OUT / "freeze.json")
    if (frozen["settings"] != RATES or frozen["selection"] != prior.MATCHED or frozen["confirmation"] != CONFIRM or
            frozen["decision"] != sha256((OUT / "PANEL.md").read_bytes()).hexdigest()):
        raise ValueError("The study declaration changed")
    rows, manifests = [], {}
    for arm in arms:
        folder = source / suite / arm
        m = prior.read(folder / "manifest-0.json")
        verify_contract(m, arm, suite, frozen["binaries"])
        files = m.pop("SourceFiles")
        m["source_changes"] = {k: v for k, v in files.items() if frozen["source"].get(k) != v}
        for name in ("data/content.json", "data/world-generation.default.json"):
            if files[name] != frozen["source"][name]:
                raise ValueError("Different simulation data")
        m["performance"] = prior.read(folder / "performance-0.json")
        if m["performance"]["failures"] or m["performance"]["completed"] != len(roster(suite)):
            raise ValueError(f"{suite}/{arm} incomplete")
        manifests[arm] = m
        for seed in roster(suite):
            path = folder / f"full-neutral-{seed}.json"
            data = prior.read(path)
            verify_case(data, m, arm, seed)
            row = summarize(data, arm)
            row["identity"]["source"] = sha256(path.read_bytes()).hexdigest()
            rows.append(row)
    path = target / f"{suite}.json.gz"
    with path.open("wb") as stream, gzip.GzipFile(filename="", fileobj=stream, mode="wb", mtime=0) as zipped:
        zipped.write(json.dumps(rows, separators=(",", ":"), allow_nan=False).encode())
    prior.dump(target / f"{suite}-manifest.json", dict(arms=manifests, sha256=sha256(path.read_bytes()).hexdigest()))


def archived(root, suite, arms):
    frozen = prior.read(OUT / "freeze.json")
    m = prior.read(root / f"{suite}-manifest.json")
    path = root / f"{suite}.json.gz"
    if list(m["arms"]) != arms or m["sha256"] != sha256(path.read_bytes()).hexdigest():
        raise ValueError(f"Wrong archive for {suite}")
    with gzip.open(path, "rt", encoding="utf-8") as file:
        rows = json.load(file)
    starts = {}
    expected = []
    for arm in arms:
        verify_contract(m["arms"][arm], arm, suite, frozen["binaries"])
        expected.extend((arm, s) for s in roster(suite))
    for (arm, seed), row in zip(expected, rows, strict=True):
        ident = row["identity"]
        if (ident["arm"], ident["seed"]) != (arm, seed):
            raise ValueError("Case order changed")
        match = (ident["physical"], ident["generation"])
        if starts.setdefault(seed, match) != match:
            raise ValueError(f"Opening state or generation differs on {arm} seed {seed}")
        for (start, end), item in zip(prior.WINDOWS, row["windows"], strict=True):
            if (item["arm"], item["seed"], item["first"], item["last"]) != (arm, seed, start+1, end):
                raise ValueError("Mismatched observation")
            if item["residual"] or item["household_residual"] or item["Need"] * RATES[arm] != item["Income"] * 400:
                raise ValueError("Invalid cash reconciliation")
    return rows


def percent(row, field):
    n, d = FLOORS[field]
    return Fraction(100 * row[n], row[d]) if row[d] else None


def paired(rows, field):
    pairs = {}
    for a, b in rows:
        initial, after = percent(a, field), percent(b, field)
        if initial is not None and after is not None:
            pairs[b["seed"]] = after - initial
    return pairs


def check(rows):
    food, both = (list(paired(rows, k).values()) for k in ("food", "both"))
    gains = sum(x > 0 for x in food)
    sellers = sum(b["NpcSales"] > 0 for _, b in rows)
    eligible = (len(rows) == 10 and gains >= 6 and median(food) >= 10 and
                bool(both) and median(both) >= 0 and sellers >= 7)
    return dict(pairs=len(rows), gains=gains, food_defined=len(food), food_delta=float(median(food)) if food else None,
                both_defined=len(both), both_delta=float(median(both)) if both else None, selling_worlds=sellers,
                quantitative_pass=eligible)


def choose(results, veto=()):
    passing = [k for k in RATES if k != "C0" and k in results and results[k]["quantitative_pass"] and k not in veto]
    return "C3" if "C3" in passing else next(iter(passing), "C0")


def report(root, out, suite, arms):
    rows = archived(root, suite, arms)
    tables = {name: [r for case in rows for r in case[name]] for name in rows[0] if name != "identity"}
    windows = tables["windows"]
    index = {(w["arm"], w["seed"], w["first"], w["last"]): w for w in windows}
    summary, screen, pairs = [], {}, []
    for arm in arms:
        for start, last in prior.WINDOWS:
            labels = dict(arm=arm, first=start+1, last=last)
            group = [index[arm, s, start+1, last] for s in roster(suite)]
            controls = [index["C0", s, start+1, last] for s in roster(suite)]
            matched = list(zip(controls, group, strict=True))
            for field in ("food", "everyday", "both", "income_pct", "actual_pct", "earned_pct", "available_pct",
                          "employment", "wealth_avg", "wages_only_avg", "savings", "savings_change", "NpcSales",
                          "ship_sellers", "profitable", "ship_margin", "npc_cash", "npc_value", "no_work"):
                values = [r[field] for r in group if r[field] is not None]
                summary.append(dict(**labels, field=field, undefined=len(group)-len(values),
                                    **distribution(values)))
            if arm == "C0":
                continue
            if start + 1 == LATE:
                screen[arm] = check(matched)
            for field in FLOORS:
                differences = paired(matched, field)
                deltas = list(differences.values())
                pairs.append(dict(**labels, field=field, undefined=len(group)-len(deltas), positive=sum(x > 0 for x in deltas),
                                  zero=sum(x == 0 for x in deltas), negative=sum(x < 0 for x in deltas),
                                  **distribution(list(map(float, deltas))),
                                  **{str(s): float(differences[s]) if s in differences else None for s in roster(suite)}))
    for name in ("windows", "categories", "traffic", "orders", "late", "bottlenecks"):
        if tables[name]:
            prior.write_csv(out / f"{suite}-{name}.csv", tables[name])
    prior.dump(out / f"{suite}-investments.json", tables["investments"])
    prior.write_csv(out / f"{suite}-identity.csv", [r["identity"] for r in rows])
    prior.write_csv(out / f"{suite}-summary.csv", summary)
    prior.write_csv(out / f"{suite}-pairs.csv", pairs)
    result = dict(quantitative_screen=screen, provisional=choose(screen),
                  caveat="Subject to separate exploit, accounting and progression review.")
    prior.dump(out / f"{suite}-screen.json", result)
    print(suite, result)


def distribution(values):
    if values:
        return prior.stats(values)
    return dict(n=0, min=None, p10=None, median=None, p90=None, max=None)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--suite", required=True, choices=["income", "confirm"])
    parser.add_argument("--source", type=Path, help="Import a complete run from the ignored panel directory.")
    parser.add_argument("--archive", type=Path, default=OUT)
    parser.add_argument("--out", type=Path, default=OUT)
    args = parser.parse_args()
    args.out.mkdir(exist_ok=True, parents=True)
    arms = list(RATES)
    if args.suite == "confirm":
        candidate = prior.read(args.archive / "income-screen.json")["provisional"]
        if candidate == "C0":
            parser.error("No eligible nonzero candidate")
        arms = ["C0", candidate]
    if args.source:
        collect(args.source, args.archive, args.suite, arms)
    report(args.archive, args.out, args.suite, arms)


if __name__ == "__main__":
    main()
