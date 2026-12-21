"""Fast checks of candidate selection, panel membership and corrupt observations."""
from copy import deepcopy
from fractions import Fraction
import unittest

from tools import economy35c_reduce as panel


def pairs():
    result = []
    for i in range(10):
        old = dict(Food=20, FoodFloor=100, Both=0, Days=600, NpcSales=1, seed=i)
        result.append((old, dict(old, Food=30 if i < 6 else 19, NpcSales=int(i < 7))))
    return result


class IncomeStudy(unittest.TestCase):
    def test_fixed_rosters_and_treatments(self):
        study = panel.roster("income")
        confirmation = panel.roster("confirm")
        self.assertEqual(study, [-734282136, -42, 42, 99, 1, 2, 3, 4, 5, 6])
        self.assertEqual(confirmation, list(range(101, 111)))
        self.assertFalse(set(study) & set(confirmation))
        self.assertEqual(list(panel.RATES.values()), [0, 800, 1200, 1600, 2000])
        self.assertEqual((len(study)*len(panel.RATES) + len(confirmation)*2)*720, 50400)

    def test_reject_stale_resume_or_wrong_contract(self):
        contract = panel.prior.read(panel.prior.OUT / "panel.json")["C"]["contract"]
        contract.update(Version=4, suite="income", income=1600, IncomeVersion=1)
        m = dict(contract=contract, Cases=[dict(Seed=s, Profile="full", Policy="neutral")
                                           for s in panel.roster("income")])
        panel.verify_contract(m, "C3", "income", contract["binaries"])
        for attr, value in (("model", "B"), ("days", 719), ("horizon", 9), ("schema", 12), ("research", False),
                            ("income", 2000), ("IncomeVersion", 0), ("Version", 3), ("suite", "confirm")):
            changed = deepcopy(m)
            changed["contract"][attr] = value
            with self.assertRaises(ValueError):
                panel.verify_contract(changed, "C3", "income", contract["binaries"])
        with self.assertRaises(ValueError):
            panel.verify_contract(m, "C3", "income", ["other"])
        m["Cases"].reverse()
        with self.assertRaises(ValueError):
            panel.verify_contract(m, "C3", "income", contract["binaries"])

    def test_all_four_screens_apply_before_rounding(self):
        screen = panel.check(pairs())
        self.assertEqual((screen["gains"], screen["food_delta"], screen["both_delta"], screen["selling_worlds"]),
                         (6, 10, 0, 7))
        self.assertTrue(screen["quantitative_pass"])
        self.assertFalse(panel.check(pairs()[:9])["quantitative_pass"])
        for attr, new in (("Food", 20), ("NpcSales", 0)):
            rows = pairs()
            rows[0][1][attr] = new
            self.assertFalse(panel.check(rows)["quantitative_pass"])
        rows = pairs()
        for old, new in rows:
            old.update(Both=1, Days=10**10)
        self.assertFalse(panel.check(rows)["quantitative_pass"])
        rows = pairs()
        for old, new in rows:
            new.update(Food=3 * 10**9 - 1, FoodFloor=10**10)
        self.assertFalse(panel.check(rows)["quantitative_pass"])

    def test_exclude_undefined_and_pair_with_own_control(self):
        rows = pairs()
        rows[0][0]["Days"] = 0
        rows[1][1].update(Both=1, Days=3)
        differences = panel.paired(rows, "both")
        self.assertNotIn(0, differences)
        self.assertEqual(differences[1], Fraction(100, 3))
        self.assertEqual(panel.check(rows)["both_defined"], 9)
        for old, new in rows:
            new["Days"] = 0
        self.assertFalse(panel.check(rows)["quantitative_pass"])

    def test_favourite_then_lowest_eligible_and_no_substitution(self):
        result = {k: panel.check(pairs()) for k in ("C4", "C3", "C2", "C1")}
        self.assertEqual(panel.choose(result), "C3")
        self.assertEqual(panel.choose(result, veto=["C3"]), "C1")
        result["C3"]["quantitative_pass"] = False
        self.assertEqual(panel.choose(result, veto=["C1"]), "C2")
        self.assertEqual(panel.choose({"C3": result["C3"]}), "C0")
