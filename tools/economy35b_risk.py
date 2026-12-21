"""Check repeated settlement without material use from the panel's physical ledgers."""
import argparse
from copy import deepcopy
from pathlib import Path

if __package__:
    from .economy35b_reduce import MODELS, OUT, archived, dump, read, verify_point, write_csv
else:
    from economy35b_reduce import MODELS, OUT, archived, dump, read, verify_point, write_csv


def risk(labels, a, b):
    """Bound gross repeated volume. No lot attribution or inference of realised margin."""
    stock = ("Market", "Pool", "Cargo")
    for good, end in b["Goods"].items():
        start = a["Goods"][good]
        delta = lambda k: end[k] - start[k]
        available = sum(start[k] for k in stock) + delta("Public") + delta("Private")
        used = sum(delta(k) for k in ("Input", "Boost", "Household", "Municipal", "Construction"))
        closing = sum(end[k] for k in stock)
        if available != used + closing:
            raise ValueError(f"Unmatched commodity {labels} at D{b['Day']} for {good}")
        if delta("Sold") or delta("Bought"):
            yield dict(**labels, first=a["Day"] + 1, last=b["Day"], good=good, available=available, used=used,
                       held=closing, bought=delta("Bought"), sold=delta("Sold"), purchases=delta("BuyCash"),
                       gross=delta("SellCash"), min_resold=max(0, delta("Sold") - available))


def corruption_checks(row):
    """Deliberately damage one number in a detached copy of the paid hull witness."""
    points = row["Metrics"]["Checks"]
    cp = next(v for v in points if v["Day"] == 500)
    verify_point("C", points[0], cp)
    checks = {}
    for name, path in (
        ("shipyard labour omitted", ["Trade", "Sellers", "merchant_company_002", "ShipOrders"]),
        ("dropped market payment", ["Towns", 0, "Flows", "MarketPayouts"]),
        ("dropped inventory", ["Goods", "tools", "Market"]),
        ("false inventory cost", ["Companies", 0, "HeldInventoryCost"]),
        ("unreported fee", ["Trade", "TradedNet"]),
        ("missing NPC payment", ["Trade", "Sellers", "merchant_company_002", "Gross"]),
    ):
        damaged = deepcopy(cp)
        target = damaged
        for key in path[:-1]:
            target = target[key]
        before = target[path[-1]]
        if before <= 0:
            raise ValueError(f"Missing positive witness for {name}")
        target[path[-1]] -= 1
        try:
            verify_point("C", points[0], damaged)
        except ValueError as exc:
            checks[name] = dict(path=path, before=before, after=before - 1, expected_rejection=str(exc))
        else:
            raise ValueError(f"{name} escaped detection")
    return dict(model="C", profile="full", policy="merchant", seed=3, day=500, source=row["Final"], checks=checks)


def report(root, out):
    manifests = read(root / "panel.json")
    rows = []
    for model in MODELS:
        for (seed, profile, policy), case in archived(root, model, manifests[model]):
            labels = dict(model=model, seed=seed, profile=profile, policy=policy)
            if (model, seed, profile, policy) == ("C", 3, "full", "merchant"):
                check = corruption_checks(case)
            points = {p["Day"]: p for p in case["Metrics"]["Checks"]}
            for first in (0, 660):
                rows.extend(risk(labels, points[first], points[720]))
    out.mkdir(exist_ok=True, parents=True)
    write_csv(out / "traffic.csv", rows)
    dump(out / "damaged.json", check)
    print(f"Checked {len(rows)} traded commodity intervals")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--archive", type=Path, default=OUT)
    parser.add_argument("--out", type=Path)
    options = parser.parse_args()
    report(options.archive, options.out or options.archive)
