"""Collect the declared panel and regenerate deterministic reports from the archived rows."""
import argparse
import gzip
from hashlib import sha256
import json
from pathlib import Path
from statistics import median

if __package__:
    from .economy35a_reduce import (ROOT, DAYS, SEEDS, POLICIES, read, dump, totals, stats, write_csv,
                                   cases, window, WINDOWS, MATCHED, PRICES)
else:
    from economy35a_reduce import (ROOT, DAYS, SEEDS, POLICIES, read, dump, totals, stats, write_csv,
                                  cases, window, WINDOWS, MATCHED, PRICES)


OUT = ROOT / "docs/experiments/task-3.5b"
ARCHIVE = ROOT / "docs/experiments/task-3.5a"
MODELS = "ABC"
FLOW = ["Shortfalls", "MarketPayouts", "PublicWages", "FirmPurchases", "Retail",
        "OvershootCount", "OvershootUnits", "OvershootCost"]
# Fixed labour line in the paid hull bill, forwarded to households by the yard.
SHIP_LABOUR = 400000
MEASURES = ["food", "everyday", "employment", "gate_pct", "productive_pct", "idle_pay_pct",
            "NpcSales", "ship_sellers", "profitable", "repeat", "last_sale", "active_sellers", "unsold",
            "cash", "value", "tools_made", "PlayerNewSites", "NpcNewSites", "luxury", "net", "npc_margin",
            "npc_cash", "npc_value", "savings", "population", "Accepted", "Refused", "glut_pct",
            "effective_bid", "effective_ask", "top_share", "hhi", "inventory", "private_sites", "new_hulls"] + FLOW


def expected(model):
    if model == "C":
        return list(cases())
    if model not in ("A", "B"):
        raise ValueError(f"Unknown model {model}")
    return [(s, "full", p) for s in MATCHED for p in ("neutral", "merchant")]


def verify_contract(model, manifest, common):
    contract = manifest["contract"]
    if contract["model"] != model or contract["horizon"] != 10 or contract["schema"] != (12 if model == "A" else 13):
        raise ValueError("Wrong model, horizon or schema")
    roster = [(x["Seed"], x["Profile"], x["Policy"]) for x in manifest["Cases"]]
    if roster != expected(model):
        raise ValueError(f"Wrong model {model} case roster")
    old = read(ARCHIVE / "manifest.json")["contract"]
    for field in ("research", "days", "charter", "difficulty", "pricing", "Core", "Full", "Catalog",
                  "RawContent", "Checkpoints", "Trace", "Replay"):
        if old[field] != contract[field]:
            raise ValueError(f"Changed {field} in model {model}")
    if common != contract["binaries"]:
        raise ValueError("Mixed binaries in primary panel")


def verify_point(model, start, cp):
    where = f"D{cp['Day']}"
    data = totals(cp)
    pay = cp["Pulse"]
    trade = cp["Trade"]
    flow = {k: sum(t["Flows"][k] for t in cp["Towns"]) for k in FLOW}
    change = flow["Shortfalls"] + flow["MarketPayouts"] + flow["PublicWages"] - flow["FirmPurchases"] - flow["Retail"]
    if cp["Total"] != start["Total"] + cp["MintedCurrency"] + change:
        raise ValueError(f"Money mismatch {where}")
    if cp["Regional"] + cp["ExternalCash"] + cp["Escrow"] != cp["Total"]:
        raise ValueError(f"Authority mismatch {where}")
    if cp["Regional"] != data["market"] + data["savings"] + data["treasury"] + data["companies"]:
        raise ValueError(f"Regional money counted incorrectly {where}")
    if any(v < 0 for v in flow.values()) or (model != "C" and any(flow[k] for k in FLOW[1:])) or (
            model != "B" and flow["Shortfalls"]):
        raise ValueError(f"Unexpected flow {where}")
    if model == "C":
        if (flow["MarketPayouts"] != trade["TradedGross"] or flow["PublicWages"] != pay["Public"]["Wage"] or
                flow["Retail"] != sum(g["HouseholdPaid"] for g in cp["Goods"].values()) or
                flow["FirmPurchases"] < sum(g["BuyCash"] for g in cp["Goods"].values())):
            raise ValueError(f"Incorrect source or sink {where}")
        for t in cp["Towns"]:
            f = t["Flows"]
            if not (f["OvershootCount"] <= f["OvershootUnits"] <= f["OvershootCount"] * 9999 and
                    f["OvershootUnits"] <= f["OvershootCost"] <= f["MarketPayouts"]):
                raise ValueError(f"Invalid overshoot in {t['Id']} at {where}")
    if trade["TradedGross"] - trade["TradedNet"] != data["fees"]:
        raise ValueError(f"Fee mismatch {where}")
    if trade["Accepted"] != data["sales"] or sum(trade["Orders"].values()) != trade["Accepted"] + trade["Refused"]:
        raise ValueError(f"Sale volume mismatch {where}")
    for metric, field in (("NpcSales", "Sales"), ("NpcGross", "Gross")):
        if pay[metric] != sum(v[field] for k, v in trade["Sellers"].items() if k != "player"):
            raise ValueError(f"Ship settlement mismatch {where} for {metric}")
    if not (pay["GateOpen"] >= pay["ExtraAllocated"] >= pay["ExtraSpent"] >= 0):
        raise ValueError(f"Household discretionary gate {where}")
    if pay["Need"] != 400 * sum(t["Flow"]["PopulationDays"] for t in cp["Towns"]):
        raise ValueError(f"Nominal floor {where}")
    for employer in (pay["Public"], pay["Private"]):
        if (employer["Requested"] != employer["PaidTicks"] + employer["Vacant"] + employer["Unfunded"] or
                employer["Wage"] != employer["WorkedWage"] + employer["IdleWage"] or
                employer["IdleWage"] != sum(employer[k] for k in ("InputIdle", "SpaceIdle", "OtherIdle"))):
            raise ValueError(f"Misallocated wages {where}")
    yard = SHIP_LABOUR * sum(s["ShipOrders"] for s in trade["Sellers"].values())
    if data["wages"] != pay["Public"]["Wage"] + pay["Private"]["Wage"] + yard:
        raise ValueError(f"Unmatched wages {where}")
    for f in cp["Companies"]:
        if f["InventoryPurchases"] != sum(f[k] for k in ("CostOfGoodsSold", "HeldInventoryCost", "ProjectMaterialCost", "MintMaterialCost")):
            raise ValueError(f"FIFO mismatch {where} at {f['Id']}")
        if f["Total"] != sum(f[k] for k in ("Cash", "Goods", "Facilities", "Ships", "PendingCapital")):
            raise ValueError(f"Company Value mismatch {where} at {f['Id']}")
    for good, g in cp["Goods"].items():
        if g["Opening"] + g["Private"] + g["Public"] != sum(g[k] for k in (
                "Market", "Cargo", "Pool", "Input", "Boost", "Household", "Municipal", "Construction")):
            raise ValueError(f"Goods mismatch {where} in {good}")
        chain = pay["Everyday"].get(good)
        if chain and (chain["Made"] != g["Private"] + g["Public"] or chain["Used"] != g["Household"]
                      or chain["Paid"] != g["HouseholdPaid"]):
            raise ValueError(f"Everyday chain mismatch {where} in {good}")


def verify_case(row, model, case, m):
    if (row["Seed"], row["Profile"], row["Policy"]) != case or row["model"] != model:
        raise ValueError(f"Treatment mismatch {model} {case}")
    version = "research-2" if case[2] in POLICIES[1:] else "original-1"
    if row["PolicyVersion"] != version or row["Days"] != 720 or row["Error"] or not row["Final"] or row["key"] != m["key"]:
        raise ValueError(f"Wrong policy, missing row or invalid case {model} {case}")
    series = row["Metrics"]["Checks"]
    if [v["Day"] for v in series] != DAYS:
        raise ValueError(f"Missing observation {model} {case}")
    for cp in series:
        verify_point(model, series[0], cp)


def collect(source, target):
    roster = {}
    common = read(source / "C/manifest-0.json")["contract"]["binaries"]
    for model in MODELS:
        folder = source / model
        m = read(folder / "manifest-0.json")
        verify_contract(model, m, common)
        m["cost"] = read(folder / "performance-0.json")
        if m["cost"]["failures"] != 0 or m["cost"]["completed"] != len(expected(model)):
            raise ValueError("Incomplete panel")
        path = target / f"{model}.jsonl.gz"
        with path.open("wb") as stream, gzip.GzipFile(filename="", fileobj=stream, mode="wb", mtime=0, compresslevel=5) as z:
            for case in expected(model):
                seed, profile, policy = case
                raw = folder / f"{profile}-{policy}-{seed}.json"
                row = read(raw)
                verify_case(row, model, case, m)
                row["GenerationHash"] = sha256(row.pop("Signature").encode()).hexdigest()
                row["SourceRecordHash"] = sha256(raw.read_bytes()).hexdigest()
                row.pop("Quality")
                row["Metrics"] = {"Checks": row["Metrics"]["Checks"]}
                z.write((json.dumps(row, separators=(",", ":"), ensure_ascii=False) + "\n").encode())
        m["sha256"] = sha256(path.read_bytes()).hexdigest()
        roster[model] = m
    dump(target / "panel.json", roster)


def archived(root, model, manifest):
    path = root / f"{model}.jsonl.gz"
    if manifest["sha256"] != sha256(path.read_bytes()).hexdigest():
        raise ValueError(f"Wrong archive {model}")
    with gzip.open(path, "rt", encoding="utf-8") as file:
        for line, case in zip(file, expected(model), strict=True):
            row = json.loads(line)
            verify_case(row, model, case, manifest)
            yield case, row


def measures(labels, a, b):
    result = window(labels, a, b)
    t0, t1 = a["Trade"], b["Trade"]
    for k, v in t1.items():
        if isinstance(v, int):
            result[k] = v - t0[k]
    for k in FLOW:
        result[k] = sum(t["Flows"][k] for t in b["Towns"]) - sum(t["Flows"][k] for t in a["Towns"])
    result["net"] = b["Total"] - a["Total"]
    result["mint"] = b["MintedCurrency"] - a["MintedCurrency"]
    result["residual"] = result["net"] - result["Shortfalls"] - result["MarketPayouts"] - result["PublicWages"] - (
        result["mint"] - result["Retail"] - result["FirmPurchases"])
    result["population"] = sum(t["Population"] for t in b["Towns"])
    result["recovered_food"] = t1["PoorRecovered"]
    result["everyday_delivered"] = sum(PRICES[k] * (v["SoldFromShip"] - a["Pulse"]["Everyday"][k]["SoldFromShip"])
                                        for k, v in b["Pulse"]["Everyday"].items())
    result["glut_pct"] = round(100 * result["AboveDoubleTarget"] / result["PriceSamples"], 6)
    d = lambda k: sum(g[k] - a["Goods"][i][k] for i, g in b["Goods"].items())
    result["effective_bid"] = round(d("SellCash") / max(1, d("Sold")), 6)
    result["effective_ask"] = round(d("BuyCash") / max(1, d("Bought")), 6)
    result["inventory"] = sum(g["Market"] + g["Pool"] + g["Cargo"] for g in b["Goods"].values())
    sellers = [(t0["Sellers"][k], v) for k, v in t1["Sellers"].items() if k != "player"]
    result["ship_sellers"] = sum(y["Sales"] > x["Sales"] for x, y in sellers)
    result["last_sale"] = max(y["LastSale"] for x, y in sellers)
    result["visited"] = len(set().union(*(y["Visits"] for x, y in sellers)))
    result["markets"] = len(set().union(*(y["Markets"] for x, y in sellers)))
    result["diversity"] = len(set().union(*(y["Products"] for x, y in sellers)))
    for field, column in (("Cycles", "cycles"), ("Profitable", "profitable"), ("CycleMargin", "cycle_margin"),
                          ("Repeats", "repeat"), ("ShipOrders", "orders"), ("OperatingDays", "operating_days"),
                          ("Quantity", "npc_quantity"), ("Fees", "npc_fees"), ("Basis", "npc_basis")):
        result[column] = sum(y[field] - x[field] for x, y in sellers)
    result["ship_margin"] = result["NpcGross"] - result["npc_fees"] - result["npc_basis"]
    result["shipyard_wages"] = SHIP_LABOUR * sum(
        v["ShipOrders"] - t0["Sellers"][k]["ShipOrders"] for k, v in t1["Sellers"].items())
    starts = {f["Id"]: f for f in a["Companies"]}
    firms = [f for f in b["Companies"] if f["Id"] != "player"]
    result["private_sites"] = sum(f["Sites"] for f in firms)
    result["new_hulls"] = sum(f["Fleet"] - starts[f["Id"]]["Fleet"] for f in firms)
    result["unsold"] = sum(f["Cargo"] for f in firms)
    result["npc_cash"] = sum(f["Cash"] for f in firms)
    result["npc_value"] = sum(f["Total"] for f in firms)
    result["top_share"] = round(100 * max(f["Total"] for f in firms) / result["npc_value"], 6)
    result["hhi"] = round(10000 * sum((f["Total"] / result["npc_value"]) ** 2 for f in firms), 6)
    result["zero_cash"] = sum(f["Cash"] == 0 for f in firms)
    result["cash_exhaustion"] = sum(f["Flow"]["NoCash"] > starts[f["Id"]]["Flow"]["NoCash"] for f in firms)
    result["largest_gain"] = max(f["Cash"] - starts[f["Id"]]["Cash"] for f in firms)
    p0, p1 = t0["Sellers"]["player"], t1["Sellers"]["player"]
    result["player_sales"] = p1["Sales"] - p0["Sales"]
    result["player_cycles"] = p1["Cycles"] - p0["Cycles"]
    result["player_profitable"] = p1["Profitable"] - p0["Profitable"]
    result["player_unsold"] = next(f["Cargo"] for f in b["Companies"] if f["Id"] == "player")
    return result


def compare_control(row, case, controls):
    seed, _, policy = case
    control = next(x for x in controls if x["seed"] == seed and x["policy"] == policy)
    for k, rk in (("opening", "Initial"), ("closing", "Final"), ("canonical_opening", "physical"),
                  ("canonical_closing", "close")):
        if control[k] != row[rk]:
            raise ValueError(f"{case} A diverged from 3.5a at {k}")


def late_operations(labels, earlier, final):
    """Keep settled ship earnings, returns completed in this period and the full business distinct."""
    for x, y in zip(earlier["Companies"], final["Companies"], strict=True):
        owner = y["Id"]
        if owner != x["Id"]:
            raise ValueError(f"Actor order mismatch {labels}")
        a = earlier["Trade"]["Sellers"][owner]
        b = final["Trade"]["Sellers"][owner]
        d = {k: b[k] - a[k] for k in ("Sales", "Quantity", "Gross", "Fees", "Basis", "Cycles",
                                        "Profitable", "CycleMargin", "Repeats")}
        yield dict(**labels, owner=owner, **d, net=d["Gross"] - d["Fees"],
                   ship_margin=d["Gross"] - d["Fees"] - d["Basis"],
                   all_sales_gross=y["SalesRevenue"] - x["SalesRevenue"],
                   wages=y["WagesPaid"] - x["WagesPaid"],
                   surplus=y["OperatingSurplusAfterExpenses"] - x["OperatingSurplusAfterExpenses"],
                   cash_change=y["Cash"] - x["Cash"], value_change=y["Total"] - x["Total"],
                   held_cargo=y["Cargo"], last_sale=b["LastSale"])


def report(root, out):
    out.mkdir(exist_ok=True, parents=True)
    manifests = read(root / "panel.json")
    controls = read(root / "control.json")["records"]
    index, starts, aggregates = {}, {}, {}
    windows, actors, entries, chains, accounts, investments, identities, orders, late_rows = [], [], [], [], [], [], [], [], []
    for model in MODELS:
        m = manifests[model]
        verify_contract(model, m, manifests["C"]["contract"]["binaries"])
        for case, row in archived(root, model, m):
            seed, profile, policy = case
            if model == "A":
                compare_control(row, case, controls)
            key = (seed, profile)
            start_hash = (row["physical"], row["GenerationHash"])
            if starts.setdefault(key, start_hash) != start_hash:
                raise ValueError(f"Unmatched geography, physical state or RNG {model} {case}")
            labels = dict(model=model, seed=seed, profile=profile, policy=policy)
            identities.append(dict(**labels, physical=row["physical"], generation=row["GenerationHash"],
                                   initial=row["Initial"], final=row["Final"], comparable_final=row["close"]))
            points = {p["Day"]: p for p in row["Metrics"]["Checks"]}
            for first, last in WINDOWS:
                a, b = points[first], points[last]
                item = measures(labels, a, b)
                windows.append(item)
                index[model, seed, profile, policy, first, last] = item
                for x, y in zip(a["Towns"], b["Towns"], strict=True):
                    if x["Id"] != y["Id"]:
                        raise ValueError(f"Unpaired accounts {labels} at D{last}")
                    accounts.append(dict(**labels, port=x["Id"], first=first+1, last=last,
                                         **{k: y["Flows"][k] - x["Flows"][k] for k in FLOW},
                                         cash=y["MarketCash"], savings=y["HouseholdCash"],
                                         population=y["Population"], wealth=y["Wealth"],
                                         wages=y["Flow"]["Wage"] - x["Flow"]["Wage"],
                                         levy=y["TotalLevy"] - x["TotalLevy"], relief=y["TotalRelief"] - x["TotalRelief"],
                                         longest_empty=y["Flow"]["MaxEmpty"], current_empty=y["Flow"]["EmptyStreak"],
                                         recovery=y["Flow"]["FirstRecovery"]))
                for reason, quantity in b["Trade"]["Orders"].items():
                    delta = quantity - a["Trade"]["Orders"].get(reason, 0)
                    if delta:
                        orders.append(dict(**labels, first=first+1, last=last, reason=reason, quantity=delta))
            final = points[720]
            late_rows.extend(late_operations(labels, points[660], final))
            pulse = final["Pulse"]
            for good, chain in pulse["Everyday"].items():
                item = final["Goods"][good]
                chains.append(dict(**labels, good=good, **chain, market=item["Market"], pool=item["Pool"],
                                   cargo=item["Cargo"], mandatory=item["Input"], optional=item["Boost"]))
            for site in pulse["Builds"].values():
                investments.append(dict(**labels, **site))
            for x, y in zip(points[0]["Companies"], final["Companies"], strict=True):
                seller = final["Trade"]["Sellers"][y["Id"]]
                late = points[660]["Trade"]["Sellers"][y["Id"]]
                actors.append(dict(**labels, owner=y["Id"], cash_start=x["Cash"], cash=y["Cash"], value_start=x["Total"],
                                   value=y["Total"], receipts=y["SalesRevenue"], purchases=y["InventoryPurchases"],
                                   investment=y["ConstructionExpenditure"], expense=y["WagesPaid"], fees=y["FeesPaid"],
                                   cost=y["CostOfGoodsSold"], basis=y["HeldInventoryCost"], margin=y["OperatingSurplusAfterExpenses"],
                                   zero_days=y["Flow"]["NoCash"], empty_ship_days=y["Flow"]["EmptySailing"],
                                   cargo=y["Cargo"], sites=y["Sites"], added_sites=y["Sites"]-x["Sites"],
                                   ships=y["Fleet"], new_ships=y["Fleet"]-x["Fleet"],
                                   late_sales=seller["Sales"]-late["Sales"], late_profitable=seller["Profitable"]-late["Profitable"],
                                   **{k: "|".join(sorted(v)) if isinstance(v, list) else v for k, v in seller.items()}))
            history = row["Procurement"]
            reviews = [h["detail"] for h in history if h["action"] == "review"]
            actions = ("target", "review", "buyer", "dispatch", "deliver", "stranded", "built", "paid_work")
            entries.append(dict(
                **labels, **row["Strategy"],
                **{kind: sum(h["action"] == kind for h in history) for kind in actions},
                missing_tools=sum(any(v["Good"] == "tools" and v["Missing"] > 0 for v in m["missing"])
                                  for m in reviews),
                ship_busy=sum(m.get("Blocker") == "Vessel already committed" for m in reviews),
                **{k: totals(final)[k] for k in ("cash", "value", "profit", "player_fees", "player_basis",
                                                "player_revenue", "player_investment")}))
    for name, rows in (("windows", windows), ("actors", actors), ("entry", entries), ("chains", chains),
                       ("accounts", accounts), ("orders", orders), ("identities", identities), ("late", late_rows)):
        write_csv(out / f"{name}.csv", rows)
    dump(out / "investments.json", investments)
    for model in MODELS:
        cohorts = [("matched", MATCHED, "full", p) for p in (["neutral", *POLICIES] if model == "C" else ["neutral", "merchant"])]
        if model == "C":
            cohorts += [("all", SEEDS, "full", "neutral"), ("matched", MATCHED, "core", "neutral")]
        for group, seeds, profile, policy in cohorts:
            for a, b in WINDOWS:
                rows = [index[model, s, profile, policy, a, b] for s in seeds]
                aggregates[f"{model}/{group}/{profile}/{policy}/{a+1}-{b}"] = {
                    k: stats(r[k] for r in rows) for k in MEASURES}
    dump(out / "distributions.json", aggregates)
    comparisons = [(a, p, b, p) for a, b in ("AB", "AC", "BC") for p in ("neutral", "merchant")]
    comparisons.extend(("C", "merchant", "C", p) for p in POLICIES[1:])
    paired = []
    for a, x, b, y in comparisons:
        for first, last in WINDOWS:
            for field in MEASURES:
                change = {str(seed): round(index[b, seed, "full", y, first, last][field] -
                                           index[a, seed, "full", x, first, last][field], 6) for seed in MATCHED}
                paired.append(dict(before=f"{a}/{x}", after=f"{b}/{y}", first=first+1, last=last, field=field,
                                   positive=sum(v > 0 for v in change.values()), zero=sum(v == 0 for v in change.values()),
                                   negative=sum(v < 0 for v in change.values()), **stats(change.values()), **change))
    write_csv(out / "pairs.csv", paired)
    if len(windows) != 190 * 7 or len(starts) != 110 or len(identities) != 190:
        raise ValueError("Incomplete fixed panel")
    print("Validated 190 D720 cases, 136800 days, 1330 windows, 20 byte-identical controls and 110 distinct starts")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path, help="Local raw folder with A, B and C directories")
    parser.add_argument("--archive", type=Path, default=OUT)
    parser.add_argument("--out", type=Path, help="Separate path to check regeneration")
    args = parser.parse_args()
    if args.source:
        collect(args.source, args.archive)
    report(args.archive, args.out or args.archive)
