"""Shared release checks and physical-unit descriptions for the daily catalogue."""
from decimal import Decimal
import re


def validate_daily(d, error):
    def require(ok, label):
        if not ok:
            raise error(f"Invalid daily economy {label}")

    def check_types(obj):
        require(not isinstance(obj, float), "integer JSON token")
        if isinstance(obj, (dict, list)):
            for child in obj.values() if isinstance(obj, dict) else obj:
                check_types(child)

    def number(n, zero=False):
        require(isinstance(n, str) and re.fullmatch(r"[0-9]+(?:\.[0-9]{1,4})?", n)
                and 0 <= Decimal(n) <= 10000 and (zero or Decimal(n) > 0), str(n))
        return Decimal(n)

    check_types(d)
    require(d["version"] == 4 and 20 <= d["wealthDays"] <= 30, "version/window")
    curves = sorted(d["curves"], key=lambda c: c["order"])
    require([(r["category"], r["order"]) for r in curves] ==
            list(zip(["Food", "Everyday", "Comfort", "Luxury"], range(1, 5))), "categories")
    for row in curves:
        for key in ("essential", "base", "cap", "threshold", "slope"):
            number(row[key], True)
        require(Decimal(row["cap"]) >= max(Decimal(row[k]) for k in ("essential", "base")), row["category"])
    labour = {k: number(v) for k, v in d["labour"].items()}
    require(labour["migration_review"] % 1 == 0 and labour["migration_review"] <= d["wealthDays"]
            and labour["workforce_share"] <= 1 and labour["minimum_wage_factor"] <= 1
            and labour["maximum_wage_factor"] >= 1 and labour["hiring_premium"] <= 1
            and all(v <= 1 for k, v in labour.items() if k.endswith(("_floor", "_cap")) or k == "maximum_growth"),
            "labour")
    require(all(i["workers"] <= 2147 for i in d["industries"]), "work ticks")
    for full in (False, True):
        def rows(key):
            return [r for r in d[key] if full or r["release"] == "Core"]

        ids = {"royal_mint"}
        for row in sum((rows(key) for key in ("goods", "kits", "orders", "recipes", "industries")), []):
            require(row["id"] not in ids and re.fullmatch("[a-z][a-z0-9_]*", row["id"]), row["id"])
            ids.add(row["id"])
        goods = {g["id"]: g["price"] for g in rows("goods")}
        require(len(goods) == len({g["ordinal"] for g in rows("goods")}), "ordinal")
        kits = {k["id"] for k in rows("kits")}
        industries = {r["id"] for r in rows("industries")}
        modes = {r["id"]: r for r in rows("recipes")}
        boosters = rows("optional")
        require((len(goods), len(industries), len(modes), len(boosters), len(kits), len(rows("orders"))) ==
                ((39, 37, 41, 12, 10, 16) if full else (32, 30, 32, 11, 9, 12)), "profile counts")
        require(industries == {r["buildingId"] for r in modes.values()} and
                all(i["kit"] in kits for i in rows("industries")), "industry mode or kit")

        def lines_ok(lines):
            return len(lines) == len({q["goodId"] for q in lines}) and all(q["goodId"] in goods for q in lines)

        for bill in rows("kits") + rows("orders"):
            require(lines_ok(bill["materials"]), bill["id"])
            if "bid" in bill:
                total = sum(goods[m["goodId"]] * m["quantity"] for m in bill["materials"])
                require(bill["bid"] == (115 * total + 99) // 100, bill["id"])
        for r in modes.values():
            lines = r["inputs"] + r["outputs"]
            require(r["outputs"] and lines_ok(lines), r["id"])
            for line in lines:
                number(line["quantity"])
        require(len({o["recipeId"] for o in boosters}) == len(boosters), "duplicate booster")
        for o in boosters:
            r = modes.get(o["recipeId"])
            number(o["quantity"])
            require(re.fullmatch(r"[1-9]\d*/[1-9]\d*", o["uplift"]), "uplift")
            a, b = map(int, o["uplift"].split("/"))
            require(r and lines_ok(r["inputs"] + r["outputs"] + [o]) and 0 < a <= b <= 10000
                    and o["effect"] in ("Yield", "Throughput") and o["policy"] == "Auto", o["recipeId"])
        available = set()
        for _ in modes:
            for r in modes.values():
                if all(q["goodId"] in available for q in r["inputs"]):
                    available.update(q["goodId"] for q in r["outputs"])
        require(available == set(goods), f"unreachable goods {sorted(set(goods) - available)}")


def reference_content(content):
    d = content["daily"]
    names = {g["id"]: g["name"] for g in d["goods"]}
    kits = {k["id"]: k for k in d["kits"]}
    options = {o["recipeId"]: o for o in d["optional"]}
    recipes = []
    buildings = []
    goods = []
    for r in d["recipes"]:
        description = f"{r['group']}. Rates are per fully staffed day."
        if r["id"] in options:
            o = options[r["id"]]
            description += (f" Optional {names[o['goodId']]} uses up to {o['quantity']} crates for "
                            f"{o['uplift']} extra {o['effect'].lower()} ({o['release']}).")
        recipes.append(dict(r, kind="transformation" if r["inputs"] else "extraction", description=description))
    for i in d["industries"]:
        materials = " + ".join(f"{line['quantity']} {names[line['goodId']]}" for line in kits[i["kit"]]["materials"])
        buildings.append(dict(i, description=f"{i['site']}. Employs {i['workers']} workers. "
                              f"Construction takes {materials} and {i['cash']} coins."))
    buildings.append(next(b for b in content["expandingEconomy"]["buildings"] if b["id"] == "royal_mint"))
    for g in d["goods"]:
        group = "No household demand" if g["household"] == "None" else g["household"]
        uses = [r["name"] + " (optional)" for r in recipes if options.get(r["id"], {}).get("goodId") == g["id"]]
        uses.extend(b.get("name", b["id"].replace("kit_", "").replace("_", " ").title() + " kit")
                    for b in d["kits"] + d["orders"] if any(m["goodId"] == g["id"] for m in b["materials"]))
        if g["id"] == "silver":
            uses.append("Royal Mint")
        detail = " Also used for " + ", ".join(uses) + "." if uses else ""
        goods.append(dict(g, description=f"{g['role']}. {group}. Reference price {g['price']} coins per crate.{detail}"))
    return dict(schemaVersion=content["schemaVersion"], goods=goods, buildings=buildings, recipes=recipes)
