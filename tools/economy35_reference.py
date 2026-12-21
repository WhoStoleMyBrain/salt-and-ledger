"""Independent arithmetic and table checks. Never write the appendix from content."""
import csv
from collections import defaultdict
from decimal import Decimal as D
from fractions import Fraction as F
import json
from math import ceil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "docs" / "experiments" / "task-3.5"


def compare(d):
    frozen = json.loads((ROOT / "tests" / "appendix-35.json").read_text(encoding="utf-8"))
    by_id = {k: row for group in ("goods", "industries", "kits", "recipes", "orders")
             for row in d[group] for k in (row["id"],)}
    prices = {g["id"]: g["price"] for g in d["goods"]}

    def pairs(table, group):
        return zip(frozen[table], d[group], strict=True)

    def format_lines(lines):
        return " + ".join(f"{line['quantity']} {by_id[line['goodId']]['name']}" for line in lines) or "\u2014"

    def value(lines):
        return sum(F(q["quantity"]) * prices[q["goodId"]] for q in lines)

    def same(a, b):
        if a != b:
            raise ValueError(f"Appendix mismatch. Expected {a}, observed {b}")

    def kit_name(key):
        return key[4:].replace("_", " ").capitalize()

    for expected, g in pairs("A1", "goods"):
        same(expected, [str(g[k]) for k in ("ordinal", "name", "release", "household", "price", "role")])
    for expected, k in pairs("A2", "kits"):
        materials = {line["goodId"]: line["quantity"] for line in k["materials"]}
        columns = "planks bricks tools iron cloth rope resin logs".split()
        same(expected, [kit_name(k["id"]), *[str(materials.get(c, 0)) for c in columns],
                        str(k["cash"] or "\u2014"), str(value(k["materials"]) + k["cash"])])
        same("Later" if expected[0] == "Ocean ship" else "Core", k["release"])
    capital = {}
    for expected, b in pairs("A3", "industries"):
        capital[b["id"]] = b["cash"] + value(by_id[b["kit"]]["materials"])
        same(expected, [b["name"], b["release"], str(b["workers"]), str(b["cash"]), kit_name(b["kit"]),
                        str(capital[b["id"]]), b["site"]])
    for expected, c in pairs("A8", "curves"):
        same(expected, [str(c[k]) for k in ("category", "essential", "base", "threshold", "slope", "cap", "order")])
    same({r[0].lower().replace(" ", "_"): r[1] for r in frozen["A9"]}, d["labour"])
    wage = F(d["labour"]["base_wage"])
    bands = {group: list(map(int, row)) for group, *row in frozen["A6"]}
    results = {}
    slots = defaultdict(int)
    for expected, r in pairs("A4", "recipes"):
        b = by_id[r["buildingId"]]
        investment = capital[b["id"]]
        pay = b["workers"] * wage
        a, *secondary = r["outputs"]
        vi, vo = value(r["inputs"]), value(r["outputs"])
        gain = vo - vi - pay
        volume_in = sum(F(q["quantity"]) for q in r["inputs"])
        volume_out = sum(F(q["quantity"]) for q in r["outputs"])
        same(expected[:5], [r["name"], b["name"], r["release"], format_lines(r["inputs"]), format_lines(r["outputs"])])
        same(F(expected[5]), gain)
        same(expected[7], r["group"])
        lo, hi = map(int, expected[6].split("\u2013"))
        group_low, group_high, first, last = bands[r["group"]]
        slots[r["release"]] += int(expected[8]) * b["workers"]
        results[r["id"]] = dict(recipe=r["id"], workers=b["workers"], pay=pay, investment=investment,
            gain=gain, band=expected[6], within_band=lo <= gain <= hi, per_worker=gain/b["workers"],
            per_thousand=1000*gain/investment, per_primary=gain/F(a["quantity"]), revenue_per_crate=vo/volume_out,
            primary_price=prices[a["goodId"]], volume_in=volume_in, volume_out=volume_out, slots_saved=volume_in-volume_out,
            break_even_price=(vi+pay-value(secondary))/F(a["quantity"]), break_even_use=pay/(vo-vi),
            payback=investment/gain, band_days=f"{first}-{last}", within_days=first <= investment/gain <= last,
            optional="", optional_net="", tie_price="", auto="")
    same((77, 476, 531), (sum(int(r[-1]) for r in frozen["A4"]), slots["Core"], sum(slots.values())))
    for expected, o in pairs("A5", "optional"):
        r = by_id[o["recipeId"]]
        same(expected[:7], [r["name"], by_id[o["goodId"]]["name"], o["quantity"], o["effect"],
                            o["uplift"], o["release"], o["policy"]])
        gross = F(o["uplift"]) * (value(r["outputs"][:1]) if o["effect"] == "Yield"
                                  else value(r["outputs"]) - value(r["inputs"]))
        net = gross - F(o["quantity"]) * prices[o["goodId"]]
        same(F(expected[-1]), net)
        results[r["id"]].update(optional=o["goodId"], optional_net=net, tie_price=gross/F(o["quantity"]), auto=net > 0)
    orders = []
    for expected, order in pairs("A7", "orders"):
        ref = value(order["materials"])
        bid = ceil(ref * F("1.15"))
        same(expected, [order["name"], order["release"], str(order["days"]), expected[3],
                        str(ref), str(bid), format_lines(order["materials"])])
        same(order["bid"], bid)
        orders.append(dict(id=order["id"], crates=sum(q["quantity"] for q in order["materials"]),
                           reference=ref, bid=bid, fixture_remaining=int(expected[3])-bid,
                           within_opening_authority=bid <= 1200, days=order["days"]))
    same(63, sum(len(o["materials"]) for o in d["orders"]))
    same((19, 126), (orders[0]["crates"], orders[0]["fixture_remaining"]))

    def business(portfolio, local, days):
        flows = defaultdict(F)
        jobs = outlay = 0
        for key in portfolio:
            jobs += results[key]["workers"]
            outlay += results[key]["investment"]
            for side, sign in (("outputs", 1), ("inputs", -1)):
                for q in by_id[key][side]:
                    flows[q["goodId"]] += sign * F(q["quantity"])
        sales = sum(max(0, q) for q in flows.values())
        imports = sales - sum(flows.values())
        food = {g: q for g, q in flows.items() if q > 0 and by_id[g]["household"] == "Food"}
        local_value = local * sum(prices[g]*q for g, q in food.items()) / sum(food.values()) if food else 0
        gain = sum(prices[g]*q for g, q in flows.items()) - jobs*wage
        ships = ceil(max(sales-local, imports)*days/8)
        hull = by_id["kit_small_ship"]
        total = outlay + ships*(hull["cash"] + value(hull["materials"]))
        return dict(strategy="B" if len(portfolio) == 4 else "A", days=days, local=local, local_value=local_value,
                    jobs=jobs, pay=jobs*wage, investment=outlay, imports=imports, exports=sales-local, gain=gain,
                    ships=ships, capital=total, per_thousand=gain*1000/total)

    a = "harvest_grain mill_flour bake_bread catch_fish harvest_logs saw_planks make_furniture".split()
    b = ["harvest_logs"] * 4
    cases = [business(a, F("1.05"), 6), business(b, 0, 6), business(a, F(".95"), 6),
             business(a, F("1.05"), 3), business(b, 0, 3)]
    for row, expected in zip(cases[:2], [(48, 4250, ".42", "1.25", "77.9", 1, 4961), (36, 1380, 0, "4.92", "55.8", 4, 4224)]):
        same(list(map(F, expected)), [row[k] for k in ("jobs", "investment", "imports", "exports", "gain", "ships", "capital")])
    same([1, 4, 2, 1, 2], [r["ships"] for r in cases])
    same(18866, round((cases[0]["per_thousand"]/cases[1]["per_thousand"]-1)*100000))
    same(1713969, round((cases[0]["gain"] * cases[1]["capital"]/cases[0]["capital"]+cases[1]["pay"])/cases[1]["exports"]*100000))
    return {"reference": list(results.values()), "business": cases, "orders": orders}


def write_csv(path, rows):
    def display(n):
        if isinstance(n, F):
            return round(D(n.numerator)/n.denominator, 8).normalize() if n.denominator != 1 else n.numerator
        return n

    with path.open("w", newline="", encoding="utf-8") as f:
        writer = csv.DictWriter(f, fieldnames=list(rows[0]), lineterminator="\n")
        writer.writeheader()
        writer.writerows({k: display(v) for k, v in row.items()} for row in rows)


if __name__ == "__main__":
    outputs = compare(json.loads((ROOT / "data/content.json").read_text(encoding="utf-8"))["daily"])
    OUT.mkdir(parents=True, exist_ok=True)
    for name, entries in outputs.items():
        write_csv(OUT / (name + ".csv"), entries)
        print(name, len(entries))
