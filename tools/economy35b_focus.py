"""Audit separate D720 questions on the locked model-comparison build."""
import argparse
from collections import Counter
import csv
import gzip
from hashlib import sha256
import json
from pathlib import Path
from statistics import median

if __package__:
    from .economy35b_reduce import ARCHIVE, DAYS, MATCHED, MODELS, OUT, WINDOWS, dump, read, totals, verify_point, write_csv
else:
    from economy35b_reduce import ARCHIVE, DAYS, MATCHED, MODELS, OUT, WINDOWS, dump, read, totals, verify_point, write_csv


def study_path(model):
    return ["partial", "tailor", "pottery", "timber"] + (
        ["d96"] if model == "A" else ["dump", "bakery"] if model == "C" else [])


def collect(source, target):
    target.mkdir(exist_ok=True, parents=True)
    binary = read(source / "C/manifest-0.json")["contract"]["binaries"]
    studies = {}
    for trial in ["campaign", *["focus-" + m for m in MODELS]]:
        lab = source / trial
        m = read(lab / "study.json")
        m["cost"] = read(lab / "cost.json")
        model = "C" if trial == "campaign" else trial[-1]
        if (m["binaries"] != binary or m["cost"]["code"] or m["model"] != model or m["horizon"] != 10 or
                m["content"] != read(source / "C/manifest-0.json")["contract"]["RawContent"]):
            raise ValueError(f"Incompatible {trial} build")
        if trial == "campaign":
            results = read(lab / "campaign.json")
            if (len(results) != 12 or len({r["ComparisonGroup"] for r in results}) != 12
                    or any(r["day"] != 720 or r["error"] or not r["final"] for r in results)):
                raise ValueError("Incomplete campaign launches")
            dump(target / "campaign.json", results)
            m["sha256"] = sha256((target / "campaign.json").read_bytes()).hexdigest()
        else:
            m["hashes"] = {}
            for name in study_path(model):
                path = target / f"{model}-{name}.json.gz"
                raw = (lab / f"{name}.json").read_bytes()
                with path.open("wb") as stream, gzip.GzipFile(filename="", fileobj=stream, mode="wb", mtime=0) as z:
                    z.write(raw)
                m["hashes"][name] = sha256(path.read_bytes()).hexdigest()
        studies[trial] = m
    for kind in [*["pilot-" + m for m in MODELS], "replay42"]:
        lab = source / kind
        replay = kind == "replay42"
        model = "C" if replay else kind[-1]
        m = read(lab / "manifest-0.json")
        r = read(lab / "full-neutral-42.json")
        if (r["Error"] or r["Days"] != (720 if replay else 30) or not m["contract"]["Replay"]
                or m["contract"]["binaries"] != binary or r["model"] != model or m["contract"]["model"] != model):
            raise ValueError("Invalid pilot")
        for p in r["Metrics"]["Checks"]:
            verify_point(model, r["Metrics"]["Checks"][0], p)
        studies[kind] = dict(contract=m["contract"], cost=read(lab / "performance-0.json"), key=m["key"],
                             physical=r["physical"], final=r["Final"], command=m["Command"])
        if kind == "pilot-C":
            relevant = []
            for d in r["Metrics"]["Trace"]:
                trades = [t for t in d["Trades"] if t["ShipId"] == "merchant_004" and t["Trade"]["GoodId"] == "iron_ore"]
                made = [t for t in d["Production"] if t["PortId"] == "town_002" and t["RecipeId"] == "smelt_iron"
                        and t["Changes"]]
                if trades or made:
                    relevant.append(dict(day=d["Day"], trades=trades, production=made))
            dump(target / "ore.json", relevant)
            studies[kind]["ore_sha256"] = sha256((target / "ore.json").read_bytes()).hexdigest()
    dump(target / "studies.json", studies)


def load(root, studies, model, name):
    path = root / f"{model}-{name}.json.gz"
    if sha256(path.read_bytes()).hexdigest() != studies["focus-" + model]["hashes"][name]:
        raise ValueError("Changed study " + name)
    with gzip.open(path, "rt", encoding="utf-8") as f:
        row = json.load(f)
    if name not in ("d96", "tailor"):
        if [v["Day"] for v in row["Checks"]] != DAYS:
            raise ValueError(f"Incomplete {model} {name} case")
        for p in row["Checks"]:
            verify_point(model, row["Checks"][0], p)
    return row


def legacy():
    with (ARCHIVE / "windows.csv").open(encoding="utf-8") as f:
        cohort = [x for x in csv.DictReader(f) if x["stage"] == "confirmation" and x["profile"] == "full"
                  and x["policy"] == "neutral" and int(x["first"]) == 1 and int(x["last"]) == 720]
    if len({x["seed"] for x in cohort}) != 100:
        raise ValueError("Historical denominator")
    numerator = sum(int(x["everyday_ref_Made"]) for x in cohort)
    floor = sum(int(x["Need"]) for x in cohort)
    if round(100 * numerator / floor, 2) != 1.43:
        raise ValueError("Historical output ratio mismatch")
    return dict(observed=numerator, floor=floor, residents=floor//400, output_pct=100*numerator/floor,
                carry=sum(int(x["everyday_residual_in_floor"]) for x in cohort),
                retail=sum(int(x["everyday_ref_Used"]) for x in cohort))


def food(model, arm, r):
    if any(v["marketResidual"] or v["householdResidual"] for v in r["ledger"]):
        raise ValueError("Town ledger mismatch")
    if len(r["ledger"]) != 1440:
        raise ValueError("Incomplete welfare ledger")
    if model == "A" and [v["day"] for v in r["actions"] if v.get("accepted")] != [82, 100]:
        raise ValueError("Changing A timeline")
    for day in (180, 720):
        for port in ("town_004", "town_005"):
            rows = [v for v in r["ledger"] if v["id"] == port and v["day"] <= day]
            s = lambda k: sum(x[k] for x in rows)
            yield dict(model=model, arm=arm, day=day, port=port, food=round(100*s("food") / max(1, s("need")), 5),
                       everyday=round(100*s("everyday") / max(1, s("everydayNeed")), 5),
                       employment=round(s("employment") / (10000*day), 5), fish=s("retailFish"), bread=s("retailBread"),
                       paid=s("retail"), food_paid=s("paidFood"), payroll=s("payroll"), idle=s("idle"), private=s("privatePay"),
                       household=rows[-1]["householdClose"], town=rows[-1]["close"], remaining=rows[-1]["fish"])


def trips(model, arm, r):
    ledger = {x["day"]: x for x in r["ledger"] if x["id"] == "town_005"}
    loads = [e for e in r["actions"] if e["reason"] == "buy"]
    for load in loads:
        events = [v for v in r["actions"] if "accepted" in v and v["trip"] == load["trip"]]
        if not events:
            raise ValueError("No arrival after purchase")
        arrival = events[0]
        sales = [e for e in events if e["accepted"]]
        income = sum(e["net"] for e in sales)
        basis = sum(e["consumed"] for e in sales)
        sold = sum(v["accepted"] for v in sales)
        if sold + events[-1]["remaining"] != load["qty"]:
            raise ValueError("Lost Fish")
        previous = events[0]["day"]
        following = min([v["day"] for v in r["actions"] if v["trip"] == load["trip"]+1 and "accepted" in v] or [720])
        used = sum(ledger[i]["retailFish"] for i in range(previous+1, following+1))
        yield dict(model=model, arm=arm, trip=load["trip"], buy=load["day"], qty=load["qty"], cost=load["cost"],
                   expected=load["estimate"], arrival=arrival["day"], marginal=arrival["marginalBid"],
                   whole_bill=arrival["required"], available=arrival["cash"], competing_bread=arrival["competingBread"],
                   depth=arrival["cap"], limit=arrival["limit"], first_sale=sales[0]["day"] if sales else None,
                   last_sale=sales[-1]["day"] if sales else None, accepted=sold, attempts=len(events),
                   remaining=events[-1]["remaining"], gross=sum(e["Gross"] for e in sales),
                   fees=sum(e["fee"] for e in sales), shortfall=sum(e["Shortfall"] for e in sales), net=income,
                   consumed=basis, margin=income-basis, cash_change=income-load["cost"], retail_through=following,
                   fish_retail=used)


def industry(model, r):
    rows = r["Checks"][-1]
    industries = rows["Pulse"]["Builds"]
    paid = industries.get("freight_camp")
    if bool(paid) != r["built"] or (r["built"] and paid["Payment"] != r["Payment"]):
        raise ValueError("Timber receipt differs")
    amount = lambda good, side: sum(x["amount"] for x in r["actions"] if x.get("good") == good and x["side"] == side)
    steps = r["steps"]
    result = dict(model=model, site=r["site"]["p"], day=r["Day"], bill=r["bill"], payment=r["Payment"],
                  completed=r["built"], industry=paid, checkpoints=r["checkpoints"],
                  traded={g: {s: amount(g, s) for s in ("Buy", "Sell")} for g in ("iron_ore", "iron", "tools", "planks")})
    result["processing"] = [dict(day=d["Day"], **p) for d in steps for p in d["publicWork"] if p["Changes"]]
    return result


def pottery(model, r):
    for site in r["days"][0]["shops"]:
        port = site["PortId"]
        shops = [(d["day"], p) for d in r["days"] for p in d["shops"] if p["PortId"] == port]
        changes = lambda good: sum(x["Delta"] for day, p in shops for x in p["Changes"] if x["GoodId"] == good)
        arrivals = lambda good: sum(x["delta"] for d in r["days"] for x in d["trades"]
                                    if x["PortId"] == port and x["GoodId"] == good and x["delta"] > 0)
        first = next((day for day, p in shops if p["ConsumedQuantity"]), None)
        yield dict(model=model, site=port, first_paid=first, first_shipment=next((d["day"] for d in r["days"]
                   for x in d["trades"] if x["PortId"] == port and x["GoodId"] == "clay" and x["delta"] > 0), None),
                   clay_received=arrivals("clay"), logs_received=arrivals("logs"), clay_used=-changes("clay"),
                   logs_used=-changes("logs"), produced=changes("pottery"), retail=sum(p["ConsumedQuantity"] for _, p in shops),
                   paid=sum(p["Payment"] for _, p in shops), floor=sum(p["need"] for _, p in shops),
                   available_elsewhere=sum(d["wholeClay"] > 0 and p["clay"] == 0 for d, (_, p) in zip(r["days"], shops, strict=True)),
                   limit_days=json.dumps(Counter(p["Limit"] for _, p in shops), sort_keys=True))


def reduce(root, out):
    out.mkdir(exist_ok=True, parents=True)
    studies = read(root / "studies.json")
    for path, digest in (("ore.json", studies["pilot-C"]["ore_sha256"]),
                         ("campaign.json", studies["campaign"]["sha256"])):
        if sha256((root / path).read_bytes()).hexdigest() != digest:
            raise ValueError("Changed " + path)
    d96 = load(root, studies, "A", "d96")
    a, b, c = [x["offer"] for x in d96["comparison"]]
    if (d96["cargo"] != 60000 or d96["MarketCash"] != 87591 or d96["gross"] != 1118038 or a["Accepted"]
            or b["Accepted"] != d96["cargo"] or b["Shortfall"] != d96["gross"]-d96["MarketCash"]
            or c["Accepted"] > c["Demand"]["WholeLimit"]):
        raise ValueError("Invalid identical-stock D96 fixture")
    fish, episodes, timber, potters, tailors = [], [], [], [], []
    for model in MODELS:
        for arm in (["partial", "dump"] if model == "C" else ["partial"]):
            trial = load(root, studies, model, arm)
            fish.extend(food(model, arm, trial))
            episodes.extend(trips(model, arm, trial))
        timber.append(industry(model, load(root, studies, model, "timber")))
        potters.extend(pottery(model, load(root, studies, model, "pottery")))
        for t in load(root, studies, model, "tailor"):
            tailors.append(dict(model=model, **t))
    bakery = load(root, studies, "C", "bakery")
    cash = [totals(t) for t in bakery["Checks"]]
    integrated = dict(home=bakery["home"], picked=sum(e.get("qty", 0) for e in bakery["trips"]),
                      unloaded=sum(e.get("unload", 0) for e in bakery["trips"]),
                      paid_freight=sum(e.get("cost", 0) for e in bakery["trips"]), checkpoints=cash)
    write_csv(out / "fish.csv", episodes)
    write_csv(out / "welfare.csv", fish)
    write_csv(out / "pottery.csv", potters)
    write_csv(out / "tailor.csv", tailors)
    dump(out / "timber.json", timber)
    dump(out / "bakery.json", integrated)
    dump(out / "d96.json", d96)
    dump(out / "denominator.json", legacy())
    print(f"Validated independent delivery and work fixtures including {len(episodes)} journeys")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path)
    parser.add_argument("--archive", type=Path, default=OUT)
    parser.add_argument("--out", type=Path)
    args = parser.parse_args()
    if args.source:
        collect(args.source, args.archive)
    reduce(args.archive, args.out or args.archive)
