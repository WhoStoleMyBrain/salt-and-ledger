"""Audit 3.5a cohorts in frozen order. Execution times live in the run manifests."""
import argparse
import gzip
import json
from hashlib import sha256
from pathlib import Path

if __package__:
    from .economy35_reduce import ROOT, DAYS, SEEDS, POLICIES, read, dump, totals, stats, write_csv, cases, collect, reduce
else:
    from economy35_reduce import ROOT, DAYS, SEEDS, POLICIES, read, dump, totals, stats, write_csv, cases, collect, reduce

OUT = ROOT / "docs/experiments/task-3.5a"
DAILY = read(ROOT / "data/content.json")["daily"]
PRICES = {g["id"]:g["price"] for g in DAILY["goods"] if g["household"] == "Everyday"}
WORKERS = {i["id"]:i["workers"] for i in DAILY["industries"]}
JOBS = {r["id"]:WORKERS[r["buildingId"]] for r in DAILY["recipes"]}
MATCHED = SEEDS[:10]
WINDOWS = [(0, 60), (60, 180), (180, 360), (360, 540), (540, 720), (660, 720), (0, 720)]
STAGES = ["control", "fix", "plan", "access", "legacy", "confirmation"]
ARMS = ["local", "deficit", "fullbill"]


def expected(stage):
    if stage == "confirmation":
        return list(cases())
    if stage in ("control", "raw", "fix", "plan"):
        return [(s, "full", "neutral") for s in MATCHED + [48]]
    return [(s, "full", name) for s in MATCHED for name in (ARMS if stage == "access" else POLICIES[1:])]


def verify_case(row, stage, case, m):
    if row["Error"] or row["Days"] != 720 or not row["Final"] or row["key"] != m["key"]:
        raise ValueError(f"{stage} {case} incomplete or mixed build: {row['Error']}")
    if (row["Seed"], row["Profile"], row["Policy"]) != case:
        raise ValueError(f"{stage} wrong seed or treatment at {case}")
    version = ("access-1" if stage == "access" else
               "research-2" if stage == "confirmation" and case[2] in POLICIES[1:] else "original-1")
    if row.get("PolicyVersion", "original-1") != version:
        raise ValueError(f"{stage} policy version mismatch at {case}")
    series = row["Metrics"]["Checks"]
    if [v["Day"] for v in series] != DAYS:
        raise ValueError(f"Missing observation at {case}")
    for v in series:
        if stage != "raw":
            pulse = v["Pulse"]
            if not (pulse["GateOpen"] >= pulse["ExtraAllocated"] >= pulse["ExtraSpent"] >= 0):
                raise ValueError(f"Budget counted before the gate at {case}, D{v['Day']}")
            if pulse["Need"] != 400 * sum(t["Flow"]["PopulationDays"] for t in v["Towns"]):
                raise ValueError(f"Everyday requirement at {case}, D{v['Day']}")
            for employer in (pulse["Public"], pulse["Private"]):
                if (employer["Requested"] != employer["PaidTicks"] + employer["Vacant"] + employer["Unfunded"] or
                        employer["Wage"] != employer["WorkedWage"] + employer["IdleWage"] or
                        employer["IdleWage"] != sum(employer[k] for k in ("InputIdle", "SpaceIdle", "OtherIdle"))):
                    raise ValueError(f"Misallocated wages {case}, D{v['Day']}")
            if totals(v)["wages"] != pulse["Public"]["Wage"] + pulse["Private"]["Wage"]:
                raise ValueError(f"Household/employer wage mismatch {case}, D{v['Day']}")
            for good, chain in pulse["Everyday"].items():
                item = v["Goods"][good]
                if (chain["Made"] != item["Private"] + item["Public"] or
                        chain["Used"] != item["Household"] or chain["Paid"] != item["HouseholdPaid"]):
                    raise ValueError(f"Everyday chain mismatch {case}, {good}, D{v['Day']}")
        if v["Total"] != series[0]["Total"] + v["MintedCurrency"] or (
            v["Regional"] != v["Total"] - v["Escrow"] - v["ExternalCash"]):
            raise ValueError(f"Account mismatch {case}, D{v['Day']}")
        for f in v["Companies"]:
            if f["InventoryPurchases"] != f["CostOfGoodsSold"] + f["HeldInventoryCost"]:
                raise ValueError(f"Basis mismatch {case}, D{v['Day']}, {f['Id']}")
        for g, a in v["Goods"].items():
            if a["Opening"] + a["Private"] + a["Public"] != sum(a[q] for q in (
                    "Market", "Cargo", "Pool", "Input", "Boost", "Household", "Municipal", "Construction")):
                raise ValueError(f"Stock mismatch {case}, D{v['Day']}, {g}")


def freeze(source, stages):
    archive = read(ROOT / "docs/experiments/task-3.5/manifest.json")["contract"]
    manifest = {}
    folders = {name:source / ("measured" if name == "access" else "") / name for name in ["raw", *stages]}
    for name, folder in folders.items():
        timing = read(folder / "performance-0.json")
        if timing["completed"] != len(expected(name)) or timing["failures"] != 0:
            raise ValueError(f"{name} sweep incomplete, cannot publish")
    for stage, folder in folders.items():
        m = read(folder / "manifest-0.json")
        m["Performance"] = read(folder / "performance-0.json")
        manifest[stage] = m
        if [(c["Seed"], c["Profile"], c["Policy"]) for c in m["Cases"]] != expected(stage):
            raise ValueError(f"{stage} unexpected roster")
        for field in ("charter", "difficulty", "pricing", "days", "Core", "Full", "Catalog", "RawContent", "Checkpoints"):
            if m["contract"][field] != archive[field]:
                raise ValueError(f"{stage} {field} changed")
        if stage == "confirmation":
            collect(folder, OUT)
            continue
        file = OUT / (stage + ".jsonl.gz")
        with file.open("wb") as stream, gzip.GzipFile(filename="", fileobj=stream, mode="wb", mtime=0) as z:
            for case in expected(stage):
                seed, profile, policy = case
                row = read(folder / f"{profile}-{policy}-{seed}.json")
                verify_case(row, stage, case, m)
                row["GenerationHash"] = sha256(row.pop("Signature").encode()).hexdigest()
                row.pop("Quality")
                row["Metrics"] = {"Checks": row["Metrics"]["Checks"]} if stage != "raw" else {}
                z.write((json.dumps(row, separators=(",", ":")) + "\n").encode())
    for name in ("access", "legacy", "confirmation"):
        if name in manifest and manifest[name]["contract"]["binaries"][0] != manifest["plan"]["contract"]["binaries"][0]:
            raise ValueError(f"{name} binary mismatch")
    for left, right in [("plan", "legacy"), ("access", "confirmation")]:
        if right in manifest and manifest[left]["contract"]["binaries"] != manifest[right]["contract"]["binaries"]:
            raise ValueError(f"{left} and {right} require identical hosts")
    if manifest["raw"]["contract"]["binaries"][0] != manifest["control"]["contract"]["binaries"][0]:
        raise ValueError("The instrumented control changed simulation")
    for stage, m in manifest.items():
        name = "metrics" if stage == "confirmation" else stage
        m["digest"] = sha256((OUT / (name + ".jsonl.gz")).read_bytes()).hexdigest()
    dump(OUT / "cohorts.json", manifest)


def each(stage, m):
    name = "metrics" if stage == "confirmation" else stage
    path = OUT / (name + ".jsonl.gz")
    if sha256(path.read_bytes()).hexdigest() != m["digest"]:
        raise ValueError(f"Changed archive {name}")
    with gzip.open(path, "rt", encoding="utf-8") as file:
        for line, case in zip(file, expected(stage), strict=True):
            row = json.loads(line)
            if stage != "raw":
                verify_case(row, stage, case, m)
            yield case, row


def window(labels, a, b):
    start, end = totals(a), totals(b)
    def delta(k):
        return end[k] - start[k]
    def pct(k, denominator):
        return round(100 * delta(k) / max(1, delta(denominator)), 5)
    result = dict(**labels, first=a["Day"] + 1, last=b["Day"], food=pct("food", "food_floor"),
                  everyday=pct("everyday", "everyday_floor"),
                  employment=round(100 * delta("hired") / max(1, delta("workers") * 1000000), 5),
                  market=end["market"], savings=end["savings"], cash=end["cash"], value=end["value"],
                  operating=delta("profit"), npc_margin=delta("npc_margin"),
                  tools_made=b["Goods"]["tools"]["Public"] + b["Goods"]["tools"]["Private"] -
                  a["Goods"]["tools"]["Public"] - a["Goods"]["tools"]["Private"],
                  tools_used=sum(b["Goods"]["tools"][k] - a["Goods"]["tools"][k] for k in ("Input", "Boost", "Construction")),
                  active_sellers=sum(y["Id"] != "player" and y["SalesRevenue"] > x["SalesRevenue"]
                                     for x, y in zip(a["Companies"], b["Companies"], strict=True)),
                  firms=end["firms"]-1, towns=end["towns"], ever_seven=end["seven_no_food"],
                  ongoing_zero=sum(t["Flow"]["EmptyStreak"] >= 7 for t in b["Towns"]),
                  welfare_recovered=sum(t["Flow"]["FirstRecovery"] > 0 for t in b["Towns"]))
    for k in ("wages","luxury","comfort","no_food","welfare_failures","sales","npc_sailing","npc_docked",
              "npc_empty","private","public","stock_gap","cash_gap","fees","levy","relief"):
        result[k] = delta(k)
    for k, v in b["Pulse"].items():
        if isinstance(v, int):
            result[k] = v - a["Pulse"][k]
    for owner in ("Public", "Private"):
        for key, v in b["Pulse"][owner].items():
            result[owner + key] = v - a["Pulse"][owner][key]
    result["productive_pct"] = round(100 * sum(JOBS[g] * (r["BaseTicks"] - a["Recipes"][g]["BaseTicks"])
                                for g, r in b["Recipes"].items()) / max(1, delta("hired")), 5)
    result["prior_zero_now_under_7"] = result["ever_seven"] - result["ongoing_zero"]
    result["food_requirement"] = 4 * result["Need"]
    result["food_residual_in_floor"] = delta("food_floor") - result["food_requirement"]
    result["everyday_residual_in_floor"] = delta("everyday_floor") - result["Need"]
    for field in ("Made", "Used"):
        result["everyday_ref_" + field] = sum((chain[field] - a["Pulse"]["Everyday"][g][field]) * PRICES[g]
                                               for g, chain in b["Pulse"]["Everyday"].items())
    for field in ("Market", "Cargo", "Pool"):
        result["everyday_ref_" + field] = sum(b["Goods"][g][field] * PRICES[g] for g in b["Pulse"]["Everyday"])
    count = result["towns"] * (result["last"] - result["first"] + 1)
    if sum(result[k] for k in ("FoodOnlyMiss","EverydayOnlyMiss","BothMiss","NeitherMiss")) != count:
        raise ValueError("Nonexclusive welfare flags")
    result["gate_pct"] = round(100 * result["GateOpen"] / count, 5)
    result["idle_pay_pct"] = round(100 * (result["PublicIdleWage"] + result["PrivateIdleWage"]) / max(1,result["wages"]),5)
    return result


def recovery(series):
    """Bounds on towns with >=1 positive purchase after seven zero-purchase days."""
    lower = upper = 0
    for town in zip(*(q["Towns"] for q in series), strict=True):
        if len({v["Id"] for v in town}) != 1:
            raise ValueError("Town order changed")
        flow = [t["Flow"] for t in town]
        seen = any(t["MaxEmpty"] >= 7 and t["MaxEmpty"] > t["EmptyStreak"] for t in flow)
        for i in range(1, len(flow)):
            if (flow[i-1]["MaxEmpty"] >= 7 and
                    flow[i]["EmptyFood"] - flow[i-1]["EmptyFood"] < series[i]["Day"] - series[i-1]["Day"]):
                seen = True
        lower += seen
        end = flow[-1]
        upper += end["MaxEmpty"] >= 7 and end["EmptyFood"] - end["EmptyStreak"] >= 7
    if lower > upper:
        raise ValueError("Impossible zero-food history")
    return lower, upper


def report():
    cohorts = read(OUT / "cohorts.json")
    rows, chains, launches, investments = [], [], [], []
    ordered = {}
    starts = {}
    base = {case: (r["Initial"], r["Final"]) for case,r in each("raw",cohorts["raw"])}
    result = {}
    controls = {}
    for stage in STAGES:
        if stage not in cohorts:
            continue
        forecasts = []
        for case, r in each(stage,cohorts[stage]):
            seed, profile, policy = case
            key = (seed, profile)
            labels = dict(stage=stage, seed=seed, profile=profile, policy=policy)
            equal_start = starts.setdefault(key, r["Initial"]) == r["Initial"]
            if not equal_start:
                raise ValueError(f"Different initial hash {labels}")
            if stage == "plan":
                controls[seed] = r["Final"]
            if stage == "confirmation" and profile == "full" and policy == "neutral" and seed in controls:
                if r["Final"] != controls[seed]:
                    raise ValueError(f"Changed neutral case {seed} across final research host revision")
            if stage == "control" and base[case] != (r["Initial"], r["Final"]):
                raise ValueError(f"Observer changed outcome in {case}")
            series = {c["Day"]: c for c in r["Metrics"]["Checks"]}
            for first,last in WINDOWS:
                item = window(labels, series[first], series[last])
                item["positive_again_min"], item["positive_again_max"] = recovery(
                    [q for d, q in series.items() if d <= last])
                rows.append(item)
                ordered[stage, seed, profile, policy, first, last] = item
            cp = series[720]
            pulse = cp["Pulse"]
            for good, chain in pulse["Everyday"].items():
                chains.append(dict(**labels, good=good, **chain,
                                   OutputInMarket=cp["Goods"][good]["Market"], InTransit=cp["Goods"][good]["Cargo"],
                                   InPool=cp["Goods"][good]["Pool"]))
            for site in pulse.get("Builds",{}).values():
                investments.append(dict(**labels, **site))
            history = r.get("Procurement",[])
            counts = {name:sum(v["action"] == name for v in history) for name in
                      ("target","review","dispatch","deliver","stranded","built","paid_work","company_receipt")}
            blocker = next((v for v in history if v["action"] in ("stranded","cash","buyer","stale","declined") or
                            v["action"]=="review" and v["detail"]["Blocker"]),None)
            first_trip = next((v for v in history if v["action"] == "dispatch"), None)
            funded = [v for v in history if v["action"] == "review" and v["detail"]["Blocker"] is None
                      and v["detail"]["RequiredCash"] + v["detail"]["reserve"] <= v["detail"]["Cash"]
                      and v["day"] + v["detail"]["Days"] <= 720]
            launches.append(dict(**labels, first_funded=funded[0]["day"] if funded else None,
                                 first_shipment=first_trip["day"] if first_trip else None,
                                 partial_searches=sum(v["action"] == "exploratory" for v in history),
                                 outlay=totals(cp)["player_investment"], realized=totals(cp)["profit"],
                                 held_basis=totals(cp)["player_basis"], sale_receipts=totals(cp)["player_revenue"],
                                 first_work=next((v["day"] for v in history if v["action"] == "paid_work"),None),
                                 post_entry_receipt=next((v["day"] for v in history if v["action"] == "company_receipt"),None),
                                 initial=r["Initial"], final=r["Final"], variant=r.get("PolicyVersion","original-1"),
                                 **counts, **r["Strategy"], cash=item["cash"], value=item["value"],
                                 first_block=blocker["day"] if blocker else None, reason=(blocker["detail"].get("Blocker")
                                 if blocker and blocker["action"]=="review" else blocker["action"] if blocker else None)))
            if history:
                forecasts.append(dict(**labels, history=history))
        if stage == "access":
            for seed in MATCHED:
                targets = [v["history"][0]["detail"] for v in forecasts if v["seed"] == seed]
                if len(targets) != 3 or targets[0] != targets[1] or targets[1] != targets[2]:
                    raise ValueError(f"Different or absent timber targets {seed}")
        if forecasts:
            dump(OUT / f"{stage}-procurement.json", forecasts)
    for seed in MATCHED:
        access = [v for v in launches if v["stage"] == "access" and v["seed"] == seed]
        if access and any(v["Reviews"] != (45 if v["FirstBuild"] is None else v["FirstBuild"]//16+1) for v in access):
            raise ValueError(f"Missed access review for seed {seed}")
    write_csv(OUT / "windows.csv",rows)
    write_csv(OUT / "chains.csv",chains)
    write_csv(OUT / "entry.csv",launches)
    if investments:
        write_csv(OUT / "investments.csv", investments)
    else:
        (OUT / "investments.csv").write_text(
            "stage,seed,profile,policy,Owner,Id,Building,Port,Built,PreCash,Payment,FirstWork,"
            "FirstPoolSale,FirstCashRecovery,Wages,Output\n", encoding="utf-8", newline="\n")
    for stage in STAGES:
        if stage not in cohorts:
            continue
        for profile, policy in dict.fromkeys((x["profile"],x["policy"]) for x in rows if x["stage"]==stage):
            members = [x for x in rows if (x["stage"],x["profile"],x["policy"])==(stage,profile,policy)
                       and (stage == "confirmation" or x["seed"] in MATCHED)]
            for a,b in WINDOWS:
                window_rows = [x for x in members if x["first"] == a+1 and x["last"]==b]
                result[f"{stage}/{profile}/{policy}/{a}-{b}"] = {k:stats([x[k] for x in window_rows])
                        for k in ("food","everyday","employment","gate_pct","market","idle_pay_pct","productive_pct","NpcSales",
                                  "active_sellers","DockIdle","cash","value","tools_made","luxury","NpcNewSites")}
    dump(OUT / "distributions.json", result)
    pairs = [("control","neutral","fix","neutral"), ("fix","neutral","plan","neutral"),
             ("control","neutral","plan","neutral"), ("access","local","access","deficit"),
             ("access","deficit","access","fullbill")]
    pairs += [("legacy",p,"confirmation",p) for p in POLICIES[1:]]
    pairs += [("confirmation","merchant","confirmation",p) for p in POLICIES[1:]]
    paired = []
    for left, old, right, new in pairs:
        if left not in cohorts or right not in cohorts:
            continue
        for first,last in WINDOWS:
            for field in ("food","everyday","employment","market","gate_pct","NpcSales","active_sellers","idle_pay_pct",
                          "cash","value","tools_made","PlayerNewSites","NpcNewSites","luxury"):
                changes = {seed:round(ordered[right,seed,"full",new,first,last][field] -
                                      ordered[left,seed,"full",old,first,last][field],5) for seed in MATCHED}
                paired.append(dict(before=f"{left}/{old}",after=f"{right}/{new}",first=first+1,last=last,field=field,
                                   positive=sum(v>0 for v in changes.values()),zero=sum(v==0 for v in changes.values()),
                                   **stats(changes.values()),**{str(k):v for k,v in changes.items()}))
    if paired:
        write_csv(OUT / "pairs.csv",paired)
    print(f"Validated {len(launches)} cases and {len(rows)} windows")
    if "confirmation" in cohorts:
        reduce(OUT)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path, help="Omit to rebuild from the retained compressed evidence.")
    parser.add_argument("--through", choices=STAGES, default="confirmation")
    args = parser.parse_args()
    if args.source:
        freeze(args.source, STAGES[:STAGES.index(args.through)+1])
    report()
