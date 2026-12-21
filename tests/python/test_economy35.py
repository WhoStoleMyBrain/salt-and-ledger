import copy
import unittest

from tools.content import ContentError, load_content, validate_content
from tools.economy35_reference import compare


class DailyTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.content = load_content()

    def test_appendix_and_portfolios(self):
        tables = compare(self.content["daily"])
        self.assertEqual([41, 5, 16], [len(rows) for rows in tables.values()])

    def test_invalid_profiles(self):
        for key, index, field, bad in [
            ("goods", 0, "ordinal", 2), ("goods", 1, "price", 1.0), ("orders", 0, "bid", 748),
            ("recipes", 0, "release", "Later"), ("industries", 0, "kit", "kit_ocean_ship"),
            ("optional", 0, "goodId", "silk"), ("optional", 0, "uplift", "0/4"),
            ("optional", 1, "recipeId", "harvest_grain"), ("orders", 0, "days", 0),
            ("industries", 0, "workers", 2148), ("recipes", 0, "name", " "),
            ("goods", 0, "price", "12"), ("optional", 0, "quantity", "0.03000"), ("curves", 1, "order", 3),
            ("recipes", 0, "inputs", [{"goodId": "flour", "quantity": "1"}]),
        ]:
            with self.subTest(key=key, field=field):
                d = copy.deepcopy(self.content)
                d["daily"][key][index][field] = bad
                with self.assertRaises(ContentError):
                    validate_content(d)
