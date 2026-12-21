"""Descriptive cross-checks, retained as a designer-readable cohort bridge."""
import argparse
import csv
from pathlib import Path
from statistics import median

if __package__:
    from .economy35b_reduce import MATCHED, MODELS, OUT, POLICIES, SEEDS, WINDOWS, dump, read
else:
    from economy35b_reduce import MATCHED, MODELS, OUT, POLICIES, SEEDS, WINDOWS, dump, read


def rows(root, name):
    with (root / f"{name}.csv").open(encoding="utf-8") as f:
        return list(csv.DictReader(f))


def describe(root):
    windows = rows(root, "windows")
    firms = rows(root, "actors")
    investments = read(root / "investments.json")
    result = {}
    groups = [(model, "matched", "full", policy, MATCHED) for model in MODELS for policy in ("neutral", "merchant")]
    groups += [("C", "all", "full", "neutral", SEEDS), ("C", "matched", "core", "neutral", MATCHED)]
    groups += [("C", "matched", "full", p, MATCHED) for p in POLICIES[1:]]
    for model, tag, profile, policy, seeds in groups:
        def match(row):
            return (row["model"], row["profile"], row["policy"]) == (model, profile, policy) and int(row["seed"]) in seeds
        cohort = [r for r in windows if match(r)]
        owners = [r for r in firms if match(r) and r["owner"] != "player"]
        initiatives = [r for r in investments if match(r)]
        group = result[f"{model}/{tag}/{profile}/{policy}"] = {}
        for first, last in WINDOWS:
            w = [r for r in cohort if int(r["first"]) == first+1 and int(r["last"]) == last]
            if len(w) != len(seeds):
                raise ValueError("Incomplete roster")
            s = lambda k: sum(int(r[k]) for r in w)
            positive = lambda k: sum(float(r[k]) > 0 for r in w)
            item = group[f"{first+1}-{last}"] = dict(
                n=len(w),
                medians={k:round(median(float(r[k]) for r in w), 6) for k in (
                    "food", "everyday", "employment", "idle_pay_pct", "productive_pct", "savings", "net", "cash", "value",
                    "npc_cash", "npc_value", "hhi", "top_share", "effective_bid", "effective_ask", "glut_pct",
                    "population", "unsold", "markets", "diversity", "visited")},
                totals={k:s(k) for k in (
                    "towns", "firms", "cycles", "profitable", "repeat", "cycle_margin", "ship_sellers", "ship_margin",
                    "NpcSales", "NpcGross", "active_sellers", "new_hulls", "orders", "operating_days", "DockIdle",
                    "IdleCargo", "npc_quantity", "Accepted", "Refused", "Rejected", "player_sales", "player_cycles",
                    "player_profitable", "player_unsold", "private_sites", "NpcNewSites", "PlayerNewSites",
                    "tools_made", "tools_used", "wages", "PublicWage", "PublicIdleWage", "PrivateWage",
                    "PrivateIdleWage", "net", "mint", "Shortfalls", "MarketPayouts", "PublicWages", "FirmPurchases",
                    "Retail", "OvershootUnits", "OvershootCount", "OvershootCost", "FirstCostFloor", "BidCeiling",
                    "UnfillableCeiling", "Inversions", "AboveDoubleTarget", "PriceSamples", "stock_gap", "cash_gap",
                    "no_food", "ever_seven", "ongoing_zero", "recovered_food",
                    "welfare_recovered", "GateOpen", "ExtraSpent", "luxury", "LuxuryUnits", "Need", "EverydayTarget",
                    "everyday_ref_Made", "everyday_ref_Used", "everyday_delivered", "everyday_ref_Pool", "everyday_ref_Cargo",
                    "everyday_ref_Market", "cash_exhaustion", "zero_cash", "sales", "fees", "relief", "levy")},
                worlds={k:positive(k) for k in (
                    "NpcSales", "ship_margin", "profitable", "player_sales", "player_profitable", "GateOpen", "ExtraSpent",
                    "luxury", "everyday_ref_Used", "tools_made", "tools_used", "PlayerNewSites", "NpcNewSites",
                    "new_hulls", "OvershootCount", "net", "cash_exhaustion")})
            if item["totals"]["ship_sellers"] > len(owners):
                raise ValueError("Excess seller count")
        for field in ("gain", "final", "last_sale"):
            def value(r):
                if field == "gain":
                    return int(r["cash"])-int(r["cash_start"])
                return int(r["cash"] if field=="final" else r["LastSale"])
            winner = max(owners, key=value)
            group[field] = dict(seed=winner["seed"], owner=winner["owner"], amount=value(winner))
        group["actors"] = dict(firms=len(owners), cash_loss=sum(int(r["cash"]) < int(r["cash_start"]) for r in owners),
                               final_zero=sum(int(r["cash"]) == 0 for r in owners),
                               late_sellers=sum(int(r["late_sales"]) > 0 for r in owners),
                               late_profitable=sum(int(r["late_profitable"]) > 0 for r in owners))
        group["investment"] = {k:sum(r[k] >= 0 for r in initiatives) for k in (
            "Built", "FirstWork", "FirstPoolSale", "FirstCashRecovery")}
    return result


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out", type=Path, default=OUT)
    options = parser.parse_args()
    dump(options.out / "cohorts.json", describe(options.out))
