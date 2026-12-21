"""Fast checks of the offline 3.5a reducer. Full D720 sweeps are opt-in."""
import unittest
from copy import deepcopy

from tools import economy35a_reduce as audit


class Economy35aReduction(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.manifest = audit.read(audit.OUT / "cohorts.json")["plan"]
        cls.case, cls.row = next(audit.each("plan", cls.manifest))

    def test_comparison_roster(self):
        self.assertEqual(len(audit.expected("access")), 30)
        self.assertEqual(len(audit.expected("legacy")), 30)
        self.assertEqual(len(audit.expected("confirmation")), 150)
        self.assertEqual(sum(c[0] == 48 for c in audit.expected("confirmation")), 1)
        self.assertEqual(audit.expected("control")[-1], (48, "full", "neutral"))
        self.assertEqual(audit.MATCHED, [-734282136, -42, 42, 99, 1, 2, 3, 4, 5, 6])

    def test_incomplete_or_wrong_treatment(self):
        for changed in ({"Final": None}, {"Days": 719}, {"key": "other"}, {"PolicyVersion": "research-2"}):
            with self.assertRaises(ValueError):
                audit.verify_case({**self.row, **changed}, "plan", self.case, self.manifest)

    def test_first_corrupt_checkpoint(self):
        for mutate in [lambda v: v.update(Regional=v["Regional"] + 1),
                       lambda v: v["Companies"][0].update(HeldInventoryCost=-1),
                       lambda v: v["Goods"]["fish"].update(Cargo=-1),
                       lambda v: v["Pulse"]["Public"].update(IdleWage=-1)]:
            row = deepcopy(self.row)
            for point in row["Metrics"]["Checks"][2:]:
                mutate(point)
            with self.assertRaisesRegex(ValueError, "D30"):
                audit.verify_case(row, "plan", self.case, self.manifest)

    def test_interrupted_zero_food_spell(self):
        def point(day, longest, current, zero):
            return {"Day": day, "Towns": [{"Id": "p", "Flow": {
                "MaxEmpty": longest, "EmptyStreak": current, "EmptyFood": zero}}]}
        initial = point(0, 0, 0, 0)
        first = point(7, 7, 7, 7)
        self.assertEqual(audit.recovery([initial, first, point(20, 20, 20, 20)]), (0, 0))
        self.assertEqual(audit.recovery([initial, first, point(20, 12, 12, 19)]), (1, 1))
        self.assertEqual(audit.recovery([initial, point(20, 12, 12, 19)]), (0, 1))


if __name__ == "__main__":
    unittest.main()
