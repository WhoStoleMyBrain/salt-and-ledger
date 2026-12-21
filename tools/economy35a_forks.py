"""Audit Task 3.5a's isolated branches and export paired tables. No game state is stored."""
import argparse
from collections import defaultdict
import csv
import gzip
import io
import json
from pathlib import Path
import subprocess
from xml.sax.saxutils import escape

PHASES = ("control", "fix", "plan")
ARMS = ("passive", "once", "repeat", "partial", "release")
TOWNS = ("town_004", "town_005")
DAYS = ((1, 60), (61, 180), (181, 360), (361, 540), (541, 720), (661, 720), (1, 720))
UNIT = 10_000
OUT = Path("docs/experiments/task-3.5a/forks")


def require(ok, *where):
    if not ok:
        raise ValueError(f"fork evidence inconsistent at {where}")


def total(rows, key):
    return sum(row[key] for row in rows)


def compact(obj):
    return json.dumps(obj, separators=(",", ":"), ensure_ascii=False)


def intervals(days):
    periods = []
    for d in days:
        if periods and periods[-1][1] == d - 1:
            periods[-1][1] = d
        else:
            periods.append([d, d])
    return " ".join(str(a) if a == b else f"{a}-{b}" for a, b in periods)


def replay_staff(source, phase, binary):
    """Recreate the D54 matched pre-hiring test on exactly the chosen host binary."""
    project = source / f"{phase}-labor"
    project.mkdir(exist_ok=True, parents=True)
    if not (binary / "SaltAndLedger.Simulation.dll").is_file():
        raise FileNotFoundError(binary)
    folder = escape(str(binary.resolve()))
    (project / "Review.csproj").write_text(f"""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <OutputType>Exe</OutputType>
  </PropertyGroup>
  <ItemGroup>
    <Reference Include="SaltAndLedger.Simulation"><HintPath>{folder}/SaltAndLedger.Simulation.dll</HintPath></Reference>
    <Reference Include="Newtonsoft.Json"><HintPath>{folder}/Newtonsoft.Json.dll</HintPath></Reference>
  </ItemGroup>
</Project>""", encoding="utf-8")
    (project / "Program.cs").write_bytes((OUT / "Review.cs").read_bytes())
    subprocess.run(["dotnet", "build", str(project), "-c", "Release", "--verbosity", "quiet"], check=True)
    result = subprocess.check_output(["dotnet", str(project / "bin/Release/net10.0/Review.dll")])
    path = project / "result.json"
    if path.exists():
        require(json.loads(path.read_bytes()) == json.loads(result), phase, "staff probe drift, use fresh source")
    else:
        path.write_bytes(result)


def load_phase(source, phase):
    base = source / f"{phase}-forks"
    runs = {}
    for case in (*ARMS, "scout-42", "scout-48", "tailor"):
        runs[case] = json.loads((base / f"{case}.json").read_bytes())
    mark = "before" if phase == "control" else phase
    data = (source / f"{mark}-witness.log").read_bytes()
    log = data.decode("utf-16" if data.startswith((b"\xff\xfe", b"\xfe\xff")) else "utf-8-sig")
    trials = [json.loads(line.split("Freight35=")[1]) for line in log.splitlines() if "Freight35=" in line]
    require(len(trials) == 5, phase, "five original witnesses", len(trials))
    runs["witnesses"] = {x["trial"]: x for x in sorted(trials, key=lambda x: x["trial"])}
    runs["staff"] = json.loads((source / f"{phase}-labor/result.json").read_bytes())
    return runs


def reconcile(phase, arm, case, control):
    require(case["arm"] == arm and case["initial"] == control["initial"] and
            case["fork"] == control["fork"], phase, arm, "D0 or D54")
    require(case["ledger"][:108] == control["ledger"][:108], phase, arm, "history D1-54")
    require(len(case["ledger"]) == 1440, phase, arm, "coverage")
    for i, x in enumerate(case["ledger"]):
        day, town = i // 2 + 1, TOWNS[i % 2]
        at = phase, arm, day, town
        require(x["id"] == town and x["day"] == day, *at, "order")
        if day > 1:
            prev = case["ledger"][i-2]
            require(x["open"] == prev["close"] and x["householdOpen"] == prev["householdClose"], *at, "carry")
        market = (x["open"] + x["buys"] + x["capital"] - x["gross"] + x["marketFee"] +
                  x["levy"] - x["relief"] - x["payroll"] + x["retail"])
        households = (x["householdOpen"] + x["payroll"] + x["privatePay"] + x["migration"] +
                      x["householdFee"] - x["levy"] + x["relief"] - x["retail"])
        companies = total(x["firms"], "amount")
        require(not x["marketResidual"] and market == x["close"], *at, "market")
        require(not x["householdResidual"] and households == x["householdClose"], *at, "households")
        require(market + households + companies == x["open"] + x["householdOpen"] + x["migration"],
                *at, "company transfers")
    zero = case["Checks"][0]
    for c in case["Checks"]:
        require(c["Total"] == zero["Total"] + c["MintedCurrency"] and
                c["Regional"] == zero["Regional"] + c["MintedCurrency"] + c["ExternalNetInflow"],
                phase, arm, c["Day"], "regional and all accounts")
        if not c["Day"]:
            continue
        for p in c["Towns"]:
            if p["Id"] in TOWNS:
                day = case["ledger"][2 * c["Day"] - 2 + TOWNS.index(p["Id"])]
                require(day["close"] == p["MarketCash"] and day["householdClose"] == p["HouseholdCash"],
                        phase, arm, c["Day"], p["Id"], "checkpoint")


def windows(tables, tag, case):
    checks = {x["Day"]: x for x in case["Checks"]}
    for start, end in DAYS:
        old, new = checks[start - 1], checks[end]
        for town in (*TOWNS, "region"):
            def towns(point):
                return [p for p in point["Towns"] if town in (p["Id"], "region")]

            row = dict(tag, start=start, end=end, scope=town)
            for key in ("MarketCash", "HouseholdCash", "Population"):
                row[key] = total(towns(new), key)
            for key in ("Food", "FoodFloor", "Everyday", "EverydayFloor", "EmptyFood", "BasicFailures",
                        "Hired", "WorkerDays", "Wage", "Unfunded", "Vacancies", "LuxuryPaid"):
                row[key] = sum(t["Flow"][key] for t in towns(new)) - sum(t["Flow"][key] for t in towns(old))
            if town == "region":
                for key in ("FoodOnlyMiss", "EverydayOnlyMiss", "BothMiss", "NeitherMiss", "GateOpen",
                            "ExtraSpent", "NpcSales", "DockIdle"):
                    row[key] = new["Pulse"][key] - old["Pulse"][key]
                for owner in ("Public", "Private"):
                    row[owner+"IdleWage"] = new["Pulse"][owner]["IdleWage"] - old["Pulse"][owner]["IdleWage"]
            else:
                daily = [x for x in case["ledger"] if x["id"] == town and start <= x["day"] <= end]
                require(total(daily, "food") == row["Food"] and
                        total(daily, "payroll") + total(daily, "privatePay") == row["Wage"],
                        tag, start, end, town, "window reconciliation")
                row.update(bridge(daily))
            tables["windows"].append(row)


def bridge(rows):
    x, y = rows[0], rows[-1]
    result = dict(open=x["open"], householdOpen=x["householdOpen"], close=y["close"],
                  householdClose=y["householdClose"], one=y["one"], six=y["six"],
                  lastReview=y["LastReviewDay"], payrollReserve=y["PayrollReserve"], foodReserve=y["FoodReserve"])
    for key in ("buys", "gross", "capital", "marketFee", "householdFee", "levy", "relief", "payroll",
                "idle", "privatePay", "retail", "paidFood", "migration"):
        result[key] = total(rows, key)
    result["sellerNet"] = result["gross"] - result["marketFee"] - result["householdFee"]
    result["firmCashDelta"] = sum(total(x["firms"], "amount") for x in rows)
    return result


def fish(tables, phase, runs):
    staff = runs["staff"]
    require(staff["fork"] == runs["passive"]["fork"], phase, "payroll fork")
    # Once holds when all six clear. The alternative repeats until a smaller
    # actual sale first becomes possible. Compare the full local history
    # through the pre-command state on each branch's divergence day.
    for arm in ("once", "partial"):
        trial, baseline = runs[arm], runs["repeat"]
        common = min(len(trial["actions"]), len(baseline["actions"]))
        first = next((i for i in range(common) if trial["actions"][i] != baseline["actions"][i]), common)
        if arm == "once":
            require(first == len(trial["actions"]), phase, arm, "first complete delivery")
            day = trial["actions"][-1]["day"] if trial["actions"] else 720
        elif first < common:
            offer, alternative = baseline["actions"][first], trial["actions"][first]
            require(0 < alternative["accepted"] == offer["cap"] < offer["cargo"] and
                    all(offer[k] == alternative[k] for k in ("day", "trip", "cash", "required", "cap", "cargo")),
                    phase, arm, "same partial offer")
            day = offer["day"]
        else:
            require(trial["actions"] == baseline["actions"] and trial["final"] == baseline["final"],
                    phase, arm, "no partial offer")
            day = 720
        require(trial["ledger"][:2*day] == baseline["ledger"][:2*day], phase, arm, day, "common history")
    for arm in ARMS:
        case = runs[arm]
        tag = dict(phase=phase, arm=arm)
        reconcile(phase, arm, case, runs["passive"])
        windows(tables, tag, case)
        dest = case["ledger"][1::2]
        target = {x["day"]: x for x in dest}
        for start, end in ((1, 54), (55, 60), (55, 88), (55, 120), (55, 720)):
            tables["cash"].append(dict(tag, start=start, end=end, kind="fixed", **bridge(dest[start-1:end])))
        if arm in ("passive", "release"):
            for day in range(55, 61):
                rows = [r for r in staff["rows"] if r["Day"] == day and r["release"] == (arm == "release")]
                require(total(rows, "Wage") == target[day]["payroll"], tag, day, "employer totals")
                blocked = [r for r in rows if r["site"] == staff["disabled"]]
                tables["staff"].append(dict(tag, day=day, site=staff["disabled"],
                    sitePay=total(blocked, "Wage"), siteHire=total(blocked, "Hired"), hired=total(rows, "Hired"),
                    funded=total(rows, "Funded"), **bridge([target[day]])))
        attempts = [a for a in case["actions"] if "cargo" in a]
        loads = [a for a in case["actions"] if a.get("reason") == "buy"]
        for a in attempts:
            x = target[a["day"]]
            require((a["cash"], a["margin"], a["remaining"]) ==
                    (x["close"], a["net"] - a["consumed"], a["cargo"] - a["accepted"]) and
                    (a["cap"] >= UNIT) == (x["close"] >= x["one"]), tag, a["day"], "affordability")
        for load in loads:
            events = [a for a in attempts if a["trip"] == load["trip"]]
            first, last = events[0], events[-1]
            require(load["earliest"] == first["day"] and load["qty"] == first["cargo"], tag, "arrival")
            # Full order outcome comes from preview. Accepted may include a subsequent smaller sale.
            for a in events:
                if a is first or a is last or a["cap"] or a["accepted"]:
                    tables["arrivals"].append(dict(tag, **a, one=target[a["day"]]["one"], stock=load["stock"],
                        capacity=load["capacity"], loaded=load["qty"], purchased=load["day"], estimatedNet=load["estimate"]))
            complete = last["remaining"] == 0
            loop = complete and arm != "once"
            margin = total(events, "margin")
            trip = dict(tag, trip=load["trip"], buy=load["day"], arrival=first["day"],
                        failed=next((x["day"] for x in events if x["cap"] < x["cargo"]), None),
                        attempts=len(events), sold=total(events, "accepted"), fees=total(events, "fee"),
                        revenue=total(events, "net"), cost=load["cost"], released=total(events, "consumed"),
                        margin=margin, cashChange=total(events, "net") - load["cost"], unsold=last["remaining"],
                        returnDay=load["day"] + last["cycleDays"] if loop else None,
                        cycleDays=last["cycleDays"] if loop else None,
                        coinsPerCycleDay=round(margin / UNIT / last["cycleDays"], 6) if loop else None)
            tables["cycles"].append(trip)
            if not complete:
                continue
            d, next_arrival = last["day"], last["nextArrival"]
            # The sale is included in the following ledger transition.
            post = target[d]["fish"] + last["accepted"]
            one, six = [intervals(x["day"] for x in dest if x["day"] > d and x["close"] >= x[key])
                        for key in ("one", "six")]
            price = next((p for p in staff["prices"] if p["fish"] == post), {})
            immediate = None
            if len(events) and total(events, "accepted") == last["accepted"] and price:
                # The actual seller's cumulative fee is split by prefix. First visit here has no previous fees.
                if load["trip"] == 1:
                    immediate = last["cash"] - last["required"] + last["fee"] // 2
            tables["cash"].append(dict(tag, start=d+1, end=next_arrival, kind="turnaround",
                immediateCash=immediate, immediateOne=price.get("one"), immediateSix=price.get("six"),
                laterOne=one, laterSix=six, **bridge(dest[d:next_arrival])))
        p = next(c for c in case["Checks"][-1]["Companies"] if c["Id"] == "player")
        opening = next(c for c in case["Checks"][0]["Companies"] if c["Id"] == "player")
        require(p["Cash"] - opening["Cash"] == total(attempts, "net") - total(loads, "cost") and
                p["HeldInventoryCost"] == total(loads, "cost") - total(attempts, "consumed"),
                tag, "player end cash and unsold basis")
        tables["identity"].append(dict(tag, seed=42, opening=case["initial"], fork=case["fork"],
            final=case["final"], firstEmpty=next((x["day"] for x in dest if not x["food"]), None),
            lastFood=max((x["day"] for x in dest if x["food"]), default=None),
            playerCash=p["Cash"], heldCost=p["HeldInventoryCost"], margin=p["OperatingSurplusAfterExpenses"]))


def scouts(tables, phase, runs):
    for seed in (42, 48):
        q = runs[f"scout-{seed}"]
        tag = dict(phase=phase, seed=seed)
        if seed == 42:
            require(all(q[k] == runs["passive"][k] for k in ("initial", "final")), tag, "passive equivalence")
        tables["identity"].append(dict(tag, arm="scout", opening=q["initial"], final=q["final"]))
        sold = set(x["d"] for x in q["sales"] if x["Direction"] == 1)
        gap = next((d for d in range(1, 694) if d-1 in sold and not sold.intersection(range(d, d+28))), None)
        trace = q["trace"]
        require(q["seed"] == seed and any(x["d"] == 660 for x in trace), tag, "trace")
        for ship in sorted({x["Id"] for x in trace}):
            samples = [x for x in trace if x["Id"] == ship]
            idle = [x for x in samples if x["idle"]]
            positive = [x for x in idle if x["top"]]
            empty = [x for x in positive if x["CargoUnits"] == 0]
            firm = dict(tag, owner=samples[0]["OwnerId"], ship=ship)
            tables["idle"].append(dict(firm, firstGap=gap, lastSale=max(sold, default=None), samples=len(samples),
                idle=len(idle), withoutPositive=len(idle)-len(positive), positiveLoaded=len(positive)-len(empty),
                positiveEmpty=len(empty), unassignedEmpty=sum(not x["AutomationEnabled"] for x in empty),
                mixed=sum(bool(x["mixed"]) for x in idle), via=sum(bool(x["via"]) for x in idle)))
            for d in (gap, 660):
                if d is None:
                    continue
                def nearest(test, before):
                    hits = [x for x in samples if test(x) and (x["d"] <= d if before else x["d"] >= d)]
                    return (hits[-1] if before else hits[0]) if hits else None

                selected = {x["d"]: x for x in samples if x["d"] == d}
                for test in (lambda x: x["review"], lambda x: x["dock"]):
                    for before in (True, False):
                        point = nearest(test, before)
                        if point:
                            selected[point["d"]] = point
                for day, x in sorted(selected.items()):
                    best = x["top"] or {}
                    choices = x["candidates"] or []
                    first = next((c for c in choices if c["Selected"]), choices[0] if choices else {})
                    tables["decisions"].append(dict(firm, anchor=d, d=day, dock=x["dock"], idle=x["idle"],
                        cargo=x["CargoUnits"], automated=x["AutomationEnabled"], review=x["review"],
                        reviewed=x["LastReviewDay"], due=x["NextReviewDay"], reservation=x["ReservationId"],
                        until=x["ReservationUntilDay"], candidates=len(choices) if x["candidates"] is not None else None,
                        leading=first.get("Id"), selected=first.get("Selected"), assigned=first.get("ShipId"),
                        reason=first.get("Reason"), investment=x["LastInvestment"],
                        actions=" | ".join(a["Reason"] for a in x["decisions"]),
                        stock=x["stock"], loading=x["loading"], cash=x["cash"], loss=x["loss"],
                        profitable=x["profitable"], best=best.get("Good"), target=best.get("Target"),
                        net=best.get("Net"), cost=best.get("Cost")))
        fork = q["fork"]
        if not fork:
            tables["missed"].append(tag)
            continue
        before, arrive, actual, alternative = (fork[k] for k in ("initial", "arrival", "actual", "alternative"))
        quote = fork["best"]
        start, end = before["Day"], actual["Day"]
        x = next(t for t in trace if t["d"] == start and t["Id"] == fork["hull"])
        require(x["idle"] and not x["CargoUnits"] and x["top"] == quote and
                fork["buy"] == quote["Cost"] and end == alternative["Day"] and start < end,
                tag, "matched alternate")
        interventions = fork["interventions"]
        realized = total(interventions, "NetProceeds") - total(interventions, "basis")
        displaced = [s for s in q["sales"] if s["ShipId"] == x["Id"] and start <= s["d"] < end]
        tables["missed"].append(dict(tag, owner=fork["owner"], ship=x["Id"], d=start,
            lastReview=x["LastReviewDay"], due=x["NextReviewDay"], automated=x["AutomationEnabled"],
            reservation=x["ReservationId"], **quote, forecastArrivalNet=quote["Net"],
            arrival=arrive["Day"], end=end, elapsed=end-start, basis=total(interventions, "basis"),
            sold=total(interventions, "amount"), grossReal=total(interventions, "ExecutedAmount"),
            fee=total(interventions, "ServiceFee"), netReal=total(interventions, "NetProceeds"),
            realized=realized, realizedCoinsPerDay=round(realized / UNIT / (end-start), 6),
            actualCargo=actual["CargoUnits"], altCargo=alternative["CargoUnits"],
            actualCash=actual["Cash"], altCash=alternative["Cash"], cashDelta=alternative["Cash"]-actual["Cash"],
            valueDelta=alternative["Total"]-actual["Total"],
            surplusDelta=alternative["OperatingSurplusAfterExpenses"]-actual["OperatingSurplusAfterExpenses"],
            displaced=compact(displaced)))


def fixtures(tables, phase, runs):
    require(len(runs["tailor"]) == 28, phase, "tailor coverage")
    for stock in (False, True):
        for mode in ("dye_fine_garments", "sew_clothing"):
            rows = [r for r in runs["tailor"] if r["stocked"] == stock and r["mode"] == mode]
            require([r["Day"] for r in rows] == list(range(1, 8)), phase, stock, mode)
            changes = [c for r in rows for c in r["Changes"]]
            goods = {g: sum(c["Delta"] for c in changes if c["GoodId"] == g)
                     for g in ("cloth", "dyes", "clothing", "fine_garments")}
            sums = {k: total(rows, k) for k in ("Wage", "Hired", "ConsumedQuantity", "Payment", "food", "everyday", "spent")}
            tables["tailor"].append(dict(phase=phase, stock=stock, mode=mode, **goods, **sums,
                dayOnePaid=rows[0]["Payment"], extraDays=sum(r["ExtraPool"] > 0 for r in rows)))
    trials = runs["witnesses"]
    require(set(trials) == {"food", "industrial", "industrial_buyer", "industrial_supply", "industrial_buffer"},
            phase, "witness coverage")
    for name, trial in trials.items():
        p, a = trial["passive"], trial["intervention"]
        require(trial["opening"] == runs["passive"]["initial"] and p["Day"] == a["Day"],
                phase, name, "witness pairing")
        summary = dict(phase=phase, trial=name, end=a["Day"], cashDelta=a["cash"]-p["cash"],
                       valueDelta=a["value"]-p["value"], fees=a["fees"], unsold=a["CargoUnits"])
        r = trial["results"]
        if name == "food":
            require(len(r) == 28, phase, "retail window")
            summary.update(paidFood=total([x["actual"] for x in r], "Paid"),
                           baselineFood=total([x["control"] for x in r], "Paid"))
        else:
            missing = {x["Good"]: x["Missing"] for x in r["Lines"]}
            summary.update(site=r["site"], date=r["date"], built=r["built"], paid=r["Payment"] if r["built"] else 0,
                           missingTools=missing["tools"], missingPlanks=missing["planks"])
        tables["freight"].append(summary)


def write_csv(rows):
    out = io.StringIO()
    columns = dict.fromkeys(k for row in rows for k in row)
    writer = csv.DictWriter(out, fieldnames=list(columns), lineterminator="\n")
    writer.writeheader()
    writer.writerows(rows)
    return out.getvalue().encode()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path, help="directory with original runs, omit to reuse packed observations")
    parser.add_argument("--review-bin", type=Path, help="also rerun the staffing probe against this binary directory")
    parser.add_argument("--phases", nargs="+", choices=PHASES, default=PHASES)
    parser.add_argument("--out", type=Path, default=OUT)
    parser.add_argument("--packed", type=Path, default=OUT)
    parser.add_argument("--check", action="store_true", help="compare CSV bytes without writing")
    parser.add_argument("--daily", action="store_true", help="also export full local daily ledgers to CSV")
    opts = parser.parse_args()
    require(len(set(opts.phases)) == len(opts.phases), "duplicate phase")
    if opts.review_bin:
        require(opts.source and len(opts.phases) == 1, "review-bin needs a source and one phase")
        replay_staff(opts.source, opts.phases[0], opts.review_bin)
    tables = defaultdict(list)
    artifacts = {}
    for phase in opts.phases:
        name = f"observations-{phase}.json.gz"
        if opts.source:
            runs = load_phase(opts.source, phase)
            artifacts[name] = gzip.compress(compact(runs).encode(), mtime=0)
        else:
            runs = json.loads(gzip.decompress((opts.packed / name).read_bytes()))
        fish(tables, phase, runs)
        scouts(tables, phase, runs)
        fixtures(tables, phase, runs)
        if opts.daily:
            for arm in ARMS:
                for x in runs[arm]["ledger"]:
                    tables["daily"].append(dict(phase=phase, arm=arm, **dict(x, firms=compact(x["firms"]))))
    for seed in (42, 48):
        require(len({x["opening"] for x in tables["identity"] if x["seed"] == seed}) == 1, seed, "opening")
    artifacts.update({name+".csv": write_csv(rows) for name, rows in tables.items()})
    if not opts.check:
        opts.out.mkdir(exist_ok=True, parents=True)
    for name, data in artifacts.items():
        path = opts.out / name
        if opts.check:
            require(data == path.read_bytes(), name, "evidence drift")
        else:
            path.write_bytes(data)
    print("Phases", *opts.phases, "validated", len(artifacts), "artifacts")


if __name__ == "__main__":
    main()
