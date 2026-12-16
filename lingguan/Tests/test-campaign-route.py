"""Content lint. Runtime coverage is Game.CheckCampaign; this is not a playtest."""
import itertools
import math
import re
import unittest
from pathlib import Path


def encounters():
    text = (Path(__file__).resolve().parents[1] / "Code" / "CampaignRoute.cs").read_text(encoding="utf-8")
    rows = re.findall(r'new\("([^"]+)",\s*(-?[\d.]+)f,\s*(-?[\d.]+)f,\s*"([SWMG]+)",\s*"([SWMG]+)",\s*Wing\.(\w+),\s*"([^"]+)"\)', text)
    return [(name, (float(x), float(z)), a, b, wing, tip) for name, x, z, a, b, wing, tip in rows]


class RouteContracts(unittest.TestCase):
    def test_layers(self):
        rows = encounters()
        self.assertEqual(len(rows), 30)
        self.assertEqual(len({r[0] for r in rows}), 30)
        self.assertEqual(len({r[5] for r in rows}), 30)
        for i, (name, (x, z), a, b, wing, tip) in enumerate(rows, 1):
            self.assertTrue(2 <= len(name) <= 5 and len(tip) <= 15, name)
            self.assertTrue(abs(x) < 15 and abs(z) < 3, name)
            self.assertEqual(len(a), len(b), name)
            for pack in (a, b):
                self.assertLessEqual(pack.count("M"), 1, name)
                if i % 10 == 0:
                    self.assertEqual(pack, "GS" if i == 20 else "G")
                else:
                    self.assertNotIn("G", pack)
                    self.assertTrue(3 <= len(pack) <= (7 if i >= 21 else 6), name)
        self.assertEqual([len(r[2]) for r in rows[:2]], [3, 4])
        self.assertEqual(sum(len(r[2]) == 7 for r in rows), 2)

    def test_walk_and_turns(self):
        rows = encounters()
        for chapter, side in enumerate((1, -1, 1)):
            part = rows[chapter*10:chapter*10+10]
            points = [r[1] for r in part]
            self.assertTrue(points[0][0]*side < -10 and points[-1][0]*side > 10)
            self.assertGreaterEqual(len(set(r[4] for r in part[:-1])), 4)
            for bank in (-1,1):
                choices=points.copy()
                if chapter==1:
                    for i in (5,9):
                        self.assertEqual(points[i][1],0)
                        choices[i]=(points[i][0],bank*3.05)
                for p, q in itertools.pairwise(choices + [(side*17.8, -.5)]):
                    self.assertTrue(3 <= math.dist(p, q) <= 8.5, (p, q))
            if chapter:
                self.assertLessEqual(math.dist((-side*17.8, -.5), points[0]), 7)
            # Along both banks, not ten gates or ten spawns in a straight corridor.
            self.assertGreater(sum(p[1]*q[1]<0 for p,q in itertools.pairwise(points)), 4)

    def test_contracts_and_purses(self):
        rows = encounters()
        path = Path(__file__).resolve().parents[1] / "Code" / "CampaignPacts.cs"
        orders = re.findall(r'new\(Pact\.(\w+)([^)]*)\)', path.read_text(encoding="utf-8"))
        self.assertEqual(len(orders), len(rows))
        for n, ((order, subs), (_, _, a, b, _, _)) in enumerate(zip(orders, rows), 1):
            formations = re.findall(r'"([SWM]+)"', subs)
            if order == "Hunt":
                self.assertTrue("M" in a and "M" in b)
            if order == "Silence":
                self.assertGreaterEqual(len(formations), 2)
            if n % 10 == 0:
                self.assertEqual((order, formations), ("Tide" if n == 20 else "Refill", []))
                continue
            for formation in formations:
                self.assertLessEqual(formation.count("M"), 1)
                self.assertTrue(3 <= len(formation) <= 5)
            count = len(a) + sum(map(len, formations))
            purse = 4 * len(a)
            payouts = [purse * i // count - purse * (i-1) // count for i in range(1, count+1)]
            if n==16:
                self.assertEqual(order, "Sluice")
                self.assertEqual((count-len(formations[-1]), count), (11,16))
                self.assertEqual((sum(payouts[:-len(formations[-1])]),sum(payouts)+12), (11,28))
            self.assertGreaterEqual(min(payouts), 1)
            self.assertEqual(sum(payouts), purse)

    def test_no_recycled_neighbor_fights(self):
        rows = encounters()
        for a, b in itertools.pairwise(rows):
            if "G" not in a[2] and "G" not in b[2]:
                self.assertNotEqual(a[4], b[4])
                self.assertFalse(set(a[2:4]) & set(b[2:4]))


if __name__ == "__main__":
    unittest.main()
