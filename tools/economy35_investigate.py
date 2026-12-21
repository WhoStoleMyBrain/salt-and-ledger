"""Supplementary Task 3.5 tables from retained observations. No economic decisions."""
import argparse
import csv
from fractions import Fraction as F
import gzip
import json
from pathlib import Path
from statistics import median

from economy35_reduce import OUT, ROOT, SEEDS, POLICIES, dump, read, stats, totals, write_csv


def rows(name):
    with (OUT / (name + ".csv")).open(encoding="utf-8-sig") as file:
        return list(csv.DictReader(file))


def amount(collection, field):
    return sum(int(r[field]) for r in collection)


def quotes(catalogue):
    recipes = {r["id"]: r for r in catalogue["recipes"]}
    prices = {g["id"]: g["price"] for g in catalogue["goods"]}
    staff = {i["id"]: i["workers"] for i in catalogue["industries"]}
    def gain(recipe_id, key, quote, freight=0):
        recipe = recipes[recipe_id]
        income = sum(F(q["quantity"]) * prices[q["goodId"]] for q in recipe["outputs"])
        spending = sum(F(q["quantity"]) * ((quote if q["goodId"] == key else prices[q["goodId"]]) + freight)
                       for q in recipe["inputs"])
        return income - spending - staff[recipe["buildingId"]] * F(catalogue["labour"]["base_wage"])

    comparisons = []
    for left, right, key, low, high in [
            ("make_olive_soap", "make_fish_soap", "olive_oil", "45.51", "45.52"),
            ("make_olive_soap", "make_fish_soap", "fish", "29.65", "29.66"),
            ("weave_hemp", "weave_wool", "wool", "24", "24.40"),
            ("dye_fine_garments", "sew_silk_garments", "incoming_freight", "3.61", "3.63")]:
        def edge(q):
            def evaluate(name):
                return gain(name, key, q, q if key == "incoming_freight" else 0)
            return evaluate(left)-evaluate(right)
        tie = -edge(0) / (edge(1)-edge(0))
        assert F(low) < tie < F(high) and edge(F(low))*edge(F(high)) < 0 and edge(tie) == 0
        comparisons.append(dict(first=left, second=right, local_override=key, low=low,
            first_advantage_low=edge(F(low)), tie=tie, high=high, first_advantage_high=edge(F(high))))
    write_csv(OUT / "quote-shocks.csv", comparisons)


def details():
    results = read(OUT / "findings.json")
    worlds = rows("worlds")
    baseline = [r for r in worlds if r["profile"] == "full" and r["policy"] == "neutral"]
    catalogue = read(ROOT / "data/content.json")["daily"]
    quotes(catalogue)
    goods = rows("goods")
    recipes = rows("recipes")
    markets, sites = [], []
    for good in catalogue["goods"]:
        group = [r for r in goods if r["good"] == good["id"]]
        made = amount(group, "Public") + amount(group, "Private")
        used = sum(amount(group, k) for k in ("Input", "Boost", "Household", "Municipal", "Construction"))
        bought, sold = amount(group, "Bought"), amount(group, "Sold")
        close = sum(amount(group, k) for k in ("Market", "Pool", "Cargo"))
        assert close == amount(group, "Opening") + made - used
        markets.append(dict(good=good["id"], reference=good["price"], n=len(group),
                            produced=made, absorbed=used, opening=amount(group, "Opening"), closing=close,
                            change=made-used, bought=bought, sold=sold,
                            buy_vwap=round(amount(group, "BuyCash") / bought, 5) if bought else "",
                            sell_vwap=round(amount(group, "SellCash") / sold, 5) if sold else "",
                            worlds_produced=sum(int(r["Public"]) + int(r["Private"]) > 0 for r in group),
                            worlds_households=sum(int(r["Household"]) > 0 for r in group),
                            worlds_no_use_or_sale=sum(int(r["Public"]) + int(r["Private"]) > 0 and
                                all(not int(r[k]) for k in ("Input", "Boost", "Household", "Municipal", "Construction", "Sold")) for r in group)))
    for recipe in catalogue["recipes"]:
        group = [r for r in recipes if r["recipe"] == recipe["id"]]
        site_days = amount(group, "SiteDays")
        base = amount(group, "BaseTicks")
        workers = next(int(i["workers"]) for i in catalogue["industries"] if i["id"] == recipe["buildingId"])
        hired = amount(group, "Hired")
        sites.append(dict(recipe=recipe["id"], industry=recipe["buildingId"], n=len(group),
                          worlds_active=sum(int(r["SiteDays"]) > 0 for r in group),
                          worlds_produced=sum(int(r["OutputDays"]) > 0 for r in group),
                          base_pct=round(base / (10000 * site_days), 4) if site_days else "",
                          staffed_pct=round(100 * base * workers / hired, 4) if hired else "",
                          **{k: amount(group, k) for k in group[0] if k not in ("seed", "recipe")}))
    write_csv(OUT / "markets.csv", markets)
    write_csv(OUT / "production.csv", sites)

    by_day = rows("checkpoints")
    comparisons = []
    for d in [90, 180, 360, 720]:
        for policy in POLICIES:
            group = [x for x in by_day if x["day"] == str(d) and x["policy"] == policy]
            comparisons.append(dict(day=d, policy=policy, n=len(group), **{
                k: median(int(x[k]) for x in group)/10000 for k in ("cash", "value", "profit", "player_fees", "player_basis")}))
    write_csv(OUT / "strategies.csv", comparisons)
    coverage = []
    for seed in SEEDS[:10]:
        for profile in ["full", "core"]:
            group = [x for x in by_day if x["seed"] == str(seed) and x["profile"] == profile and x["policy"] == "neutral"]
            first, final = group[0], group[-1]
            summary = dict(seed=seed, profile=profile, towns=first["towns"], population=first["population"])
            for left, right in [(0, 60), (360, 365), (660, 720), (0, 720)]:
                a, b = [next(x for x in group if x["day"] == str(d)) for d in [left, right]]
                for key, denom, scale in (("food", "food_floor", 1), ("everyday", "everyday_floor", 1), ("hired", "workers", 1000000)):
                    quantity = int(b[key]) - int(a[key])
                    demand = int(b[denom]) - int(a[denom])
                    summary[f"{key}_{left}_{right}"] = round(100 * quantity / (scale*demand), 5) if demand else ""
            coverage.append(summary)
    write_csv(OUT / "matched.csv", coverage)
    production = amount(baseline, "public") + amount(baseline, "private")
    flags = dict(sites_without_production=[r["recipe"] for r in sites if not r["worlds_produced"]],
                 never_selected=[r["recipe"] for r in sites if not r["worlds_active"]],
                 private_output_pct=100*amount(baseline, "private")/production,
                 world_positive_luxury=sum(int(x["luxury"]) > 0 for x in baseline),
                 world_positive_everyday=sum(int(x["everyday"]) > 0 for x in baseline),
                 concentrated_npc_cash=sum(2*int(w["top_company"]) > int(w["companies"]) for w in baseline),
                 worlds_with_town_cash_failure=sum(int(w["cash_gap"]) > 0 for w in baseline),
                 worlds_with_paid_construction=len({w["seed"] for w in rows("companies") if int(w["ConstructionExpenditure"]) > 0}),
                 total_town_days=amount(baseline, "towns")*720,
                 never_profitable_npc=sum(int(w["FirstMargin"]) < 0 and w["Id"] != "player" for w in rows("companies")),
                 **{k:amount(baseline,k) for k in ("wages","levy","relief","fees","household_fees","no_food","welfare_failures",
                            "stock_gap","cash_gap","comfort","luxury","luxury_budget","npc_margin","private","public")})
    print(json.dumps(flags))
    dump(OUT / "flags.json", flags)
    assert results["days"] == sum(int(w["day"]) for w in worlds)


def activity():
    """Recover comparable intervals from cumulative checkpoints, without replaying transactions."""
    products = read(ROOT / "data/content.json")["daily"]
    by_good = {g["id"]: [r["id"] for r in products["recipes"]
                          if any(line["goodId"] == g["id"] for line in r["outputs"])]
               for g in products["goods"]}
    signals = []
    panels = []
    aggregate = []
    for row in retained():
        if row["Profile"] != "full" or row["Policy"] != "neutral" or row["Error"] or row["Days"] != 720:
            continue
        quality = row["Quality"]
        seed = row["Seed"]
        checkpoints = {c["Day"]: c for c in row["Metrics"]["Checks"]}
        opening, closing = checkpoints[0], checkpoints[720]
        population = sum(t["Population"] for t in opening["Towns"])
        people = closing["Towns"]
        npc = [c for c in closing["Companies"] if c["Id"] != "player"]
        zero = {c["Id"]: c for c in opening["Companies"]}
        panels.append(dict(seed=seed, towns=len(people), attempts=quality["EconomicCandidates"],
                           connected=quality["Connected"], supply=quality["AllEnabledInputsObtainable"],
                           forbidden=quality["LocalDependencyViolations"] + quality["InstitutionDependencyViolations"],
                           public_sites=sum(i["PublicTowns"] for i in quality["Industries"]),
                           public_types=sum(i["PublicTowns"] > 0 for i in quality["Industries"]),
                           population=population, net_growth=sum(t["Population"] for t in people)-population,
                           town_outflow=sum(t["Flow"]["Outflow"] for t in people),
                           town_increase=sum(t["Flow"]["Growth"] for t in people),
                           final_zero_wealth=sum(t["Wealth"] == 0 for t in people),
                           active_firms=len(npc), cashless_days=sum(c["Flow"]["NoCash"] for c in npc),
                           reservation_days=sum(c["Flow"]["Reservations"] for c in npc),
                           portfolio_days=sum(c["Flow"]["PortfolioDays"] for c in npc),
                           loss_making=sum(c["OperatingSurplusAfterExpenses"] < 0 for c in npc),
                           cash_difference=sum(c["Cash"] - zero[c["Id"]]["Cash"] for c in npc),
                           marked_difference=sum(c["Total"] - zero[c["Id"]]["Total"] for c in npc),
                           net_result=sum(c["OperatingSurplusAfterExpenses"] for c in npc),
                           held_basis=sum(c["HeldInventoryCost"] for c in npc),
                           last_sixty_no_sales=sum(c["SalesRevenue"] == next(p["SalesRevenue"] for p in
                               checkpoints[660]["Companies"] if p["Id"] == c["Id"]) for c in npc)))
        for good, stream in closing["Goods"].items():
            sources = by_good[good]
            def stock(day):
                g = checkpoints[day]["Goods"][good]
                return g["Pool"] + g["Market"] + g["Cargo"]
            def used(day):
                g = checkpoints[day]["Goods"][good]
                return sum(g[k] for k in ("Input", "Boost", "Household", "Municipal", "Construction"))
            def idle(day):
                r = checkpoints[day]["Recipes"]
                return sum(r[k]["SiteDays"] - r[k]["OutputDays"] for k in sources)
            net = stock(720) - stock(0)
            last_use = used(720) - used(660)
            dormant = idle(720) - idle(660)
            accumulated = net > 0 and min(stock(d) for d in (540, 660)) > stock(0) and dormant > 0
            unused = stream["Public"] + stream["Private"] > 0 and stream["Sold"] == used(720) == 0
            signals.append(dict(seed=seed, good=good, net=net, unused=int(unused), persistent=int(accumulated),
                                idle_last60=dormant, use_last60=last_use, end=stock(720),
                                days_cover=round(60*stock(720)/last_use, 4) if last_use else "",
                                stockout_pct=round(100*stream["EmptyPortDays"]/(720*len(people)), 4),
                                mean_bid=round(stream["BidSum"]/stream["BidCount"], 4) if stream["BidCount"] else "",
                                mean_daily_spread=round(stream["BidSpread"]/720, 4)))
    for good in by_good:
        group = [s for s in signals if s["good"] == good]
        data = dict(good=good, n=len(group), unused=sum(s["unused"] for s in group),
                    persistent=sum(s["persistent"] for s in group))
        for key in ("net", "stockout_pct", "mean_bid", "mean_daily_spread", "days_cover"):
            data.update({key+"_"+k: v for k, v in stats([s[key] for s in group if s[key] != ""]).items()})
        aggregate.append(data)
    if panels:
        write_csv(OUT / "activity.csv", panels)
        write_csv(OUT / "commodity-signals.csv", signals)
        write_csv(OUT / "distributions.csv", aggregate)


def retained():
    with gzip.open(OUT / "metrics.jsonl.gz", "rt", encoding="utf-8") as file:
        for record in file:
            yield json.loads(record)


def comparisons(root):
    controls = []
    checks = []
    for path in sorted((root / "panel2").glob("*.json")):
        if path.name.startswith(("manifest", "performance")):
            continue
        row = read(path)
        key = dict(seed=row["Seed"], profile=row["Profile"], policy=row["Policy"])
        old = root / "all" / path.name
        if old.exists():
            before = read(old)
            if before["Days"] != row["Days"] or before["Error"]:
                raise ValueError(f"Incomplete predecessor {old}")
            tests = [totals(item["Metrics"]["Checks"][-1]) for item in (before, row)]
            controls.append(dict(**key, old_key=before["key"], new_key=row["key"], old_final=before["Final"], new_final=row["Final"],
                **{f"{stage}_{k}": t[k] for stage, t in zip(("before","after"),tests)
                   for k in ("hired","wages","food","everyday","public","private","profit")}))
        for result in sorted(root.glob("confirmed-?/" + path.name)):
            other = read(result)
            assert not other["Error"]
            for field in ("Initial","Final","Quality","Metrics","Strategy"):
                if row[field] != other[field]:
                    raise ValueError(f"{field} diverged at {path.name}")
            checks.append(dict(**key, days=other["Days"], initial=other["Initial"], final=other["Final"],
                          replay_contract=other["key"], matching_observations=True, matching_saves=True))
    write_csv(OUT / "before-after.csv", controls)
    write_csv(OUT / "replay.csv", checks)
    print(f"{len(controls)} diagnostic comparisons, {len(checks)} exact replays")


def food_trace(path):
    row = read(path)
    if (row["Seed"], row["Profile"], row["Policy"], row["Days"]) != (42, "full", "neutral", 720):
        raise ValueError("Expected the Full neutral seed 42 D720 replay.")
    baseline = next(r for r in retained() if r["Seed"] == 42 and r["Profile"] == "full" and r["Policy"] == "neutral")
    if row["Final"] != baseline["Final"]:
        raise ValueError("This trace is from a different run.")
    food = {g["id"]: g["price"] for g in read(ROOT / "data/content.json")["daily"]["goods"] if g["household"] == "Food"}
    trace = row["Metrics"]["Trace"]
    if [d["Day"] for d in trace] != list(range(54, 68)):
        raise ValueError("Expected the bounded trace starting on D54.")
    records = []
    for day in trace:
        for port in ("town_004", "town_005"):
            lines = [line for line in day["Consumption"] if line["PortId"] == port and line["GoodId"] in food]
            made = sum(max(0, c["Delta"]) * food[c["GoodId"]]
                       for site in day["Production"] if site["PortId"] == port
                       for c in site["Changes"] if c["GoodId"] in food)
            records.append(dict(seed=42, day=day["Day"], town=port,
                                bought=" ".join(f"{line['GoodId']}={line['ConsumedQuantity']}" for line in lines if line["ConsumedQuantity"]),
                                payment=sum(line["Payment"] for line in lines),
                                satisfaction=sum(food[line["GoodId"]] * line["ConsumedQuantity"] for line in lines),
                                stock_blocked=any(line["UnmetStock"] for line in lines),
                                cash_blocked=any(line["UnmetAffordability"] for line in lines),
                                public_food_output_at_reference=made))
    write_csv(OUT / "food-trace.csv", records)


def observations(path, tag):
    data = path.read_bytes()
    log = data.decode("utf-16" if data.startswith((b"\xff\xfe", b"\xfe\xff")) else "utf-8-sig")
    return [json.loads(line.split(tag, 1)[1]) for line in log.splitlines() if tag in line]


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--compare-runs", type=Path, help="Local pre-fix, panel2 and confirmed-? runner directories")
    parser.add_argument("--shock-log", type=Path, help="Detailed VSTest console log for the daily retail shock fixture")
    parser.add_argument("--delivery-log", type=Path, help="Detailed VSTest console log for Economy35DeliveryTests")
    parser.add_argument("--food-trace", type=Path, help="Neutral seed 42 replay file generated with --trace 54")
    parser.add_argument("--freight-log", type=Path, help="Detailed VSTest console log for Economy35FreightTests")
    args = parser.parse_args()
    if args.shock_log:
        write_csv(OUT / "household-shocks.csv", observations(args.shock_log, "Shock35=")[0])
    if args.delivery_log:
        for key, name, fields, count in (("Delivery", "deliveries", ("Id",), 16),
                                         ("Competition", "sellers", ("good", "competing"), 4),
                                         ("Delay", "delays", ("good", "delay"), 4)):
            records = observations(args.delivery_log, key + "35=")
            if len(records) != count or len({tuple(r[k] for k in fields) for r in records}) != count:
                raise ValueError(f"Expected {count} distinct {name} rows")
            write_csv(OUT / (name + ".csv"), sorted(records, key=lambda r: tuple(r[k] for k in fields)))
    if args.food_trace:
        food_trace(args.food_trace)
    if args.freight_log:
        cases = sorted(observations(args.freight_log, "Freight35="), key=lambda r: r["trial"])
        if [r["trial"] for r in cases] != ["food", "industrial", "industrial_buffer", "industrial_buyer", "industrial_supply"]:
            raise ValueError("Incomplete freight experiment")
        original = next(row["Initial"] for row in retained()
                        if row["Seed"] == 42 and row["Profile"] == "full" and row["Policy"] == "neutral")
        if any(case["opening"] != original for case in cases):
            raise ValueError("Mismatched freight control")
        dump(OUT / "freight.json", cases)
    details()
    activity()
    if args.compare_runs:
        comparisons(args.compare_runs)
