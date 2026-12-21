"""Fast checks of panel identity, pairing and corruption detection. Full execution is opt-in."""
from copy import deepcopy
import unittest

from tools import economy35b_reduce as panel


class ComparisonChecks(unittest.TestCase):
    def test_fixed_cases(self):
        a, b, c = (panel.expected(name) for name in "ABC")
        self.assertEqual(a, b)
        self.assertEqual((len(a), len(c)), (20, 150))
        self.assertEqual((len(a) + len(b) + len(c)) * 720, 136800)
        self.assertTrue(set(a) <= set(c))
        self.assertEqual(len(set(c)), 150)
        self.assertEqual(len({case[0] for case in c}), 100)
        self.assertEqual([x[0] for x in a[::2]], [-734282136, -42, 42, 99, 1, 2, 3, 4, 5, 6])

    def test_bad_treatment_or_missing_seed(self):
        contract = panel.read(panel.ARCHIVE / "manifest.json")["contract"]
        contract.update(model="A", horizon=10, schema=12)
        m = dict(contract=contract, Cases=[dict(Seed=s, Profile=p, Policy=t) for s, p, t in panel.expected("A")])
        panel.verify_contract("A", m, contract["binaries"])
        for attr, value in (("model", "B"), ("days", 719), ("horizon", 9), ("schema", 13), ("research", False)):
            changed = deepcopy(m)
            changed["contract"][attr] = value
            with self.assertRaises(ValueError):
                panel.verify_contract("A", changed, contract["binaries"])
        with self.assertRaises(ValueError):
            panel.verify_contract("A", m, ["incompatible"])
        m["Cases"].pop()
        with self.assertRaises(ValueError):
            panel.verify_contract("A", m, contract["binaries"])

    def test_wrong_state_is_not_a_valid_control(self):
        controls = panel.read(panel.OUT / "control.json")["records"]
        ref = controls[0]
        case = (ref["seed"], "full", ref["policy"])
        row = dict(Initial=ref["opening"], Final=ref["closing"], physical=ref["canonical_opening"],
                   close=ref["canonical_closing"])
        panel.compare_control(row, case, controls)
        for key in row:
            with self.assertRaisesRegex(ValueError, "diverged"):
                panel.compare_control(dict(row, **{key: "corrupt"}), case, controls)
