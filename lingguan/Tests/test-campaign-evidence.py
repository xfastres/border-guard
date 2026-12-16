"""Negative fixtures for the campaign evidence parser, not gameplay captures."""
import runpy
import unittest
from pathlib import Path

test = runpy.run_path(str(Path(__file__).resolve().parents[1] / 'verify-campaign.py'))
parse = test['read_opening']


def fixture():
    return '\n'.join([
        'CAMPAIGN t=0 event=fight seed=6121 battle=1 stage=Watch',
        'CAMPAIGN t=30 event=contact seed=6121 battle=1 stage=Watch',
        'CAMPAIGN t=108 event=offer seed=6121 battle=1 stage=Bargain',
        'BLOOM battle=1 choice=Storm',
        'CAMPAIGN t=180 event=chosen seed=6121 battle=2 stage=Approach',
        'CAMPAIGN t=219 event=fight seed=6121 battle=2 stage=Escort',
        'BLOOM-CONTACT school=1',
        'CAMPAIGN t=900 event=recording-end seed=6121 battle=2 stage=Escort',
        'PILGRIM style=Precise school=1 seed=6121 battle=2 fight=780 walk=48 menus=72',
        *(f'DRAW f={i} t={i} motion=1 stop=0' for i in range(900))
    ])


class CampaignEvidence(unittest.TestCase):
    def test_full_opening(self):
        stamp,draws = parse(fixture(), 'storm')
        self.assertEqual(len(draws), 900)
        self.assertEqual(stamp['opening'], 'Storm')
        self.assertEqual(stamp['ticks'], 900)

    def test_reject_wrong_route_or_timing(self):
        for before,after in [('seed=6121','seed=2'), ('stage=Bargain','stage=Watch'),
                            ('event=chosen','event=skipped'), ('choice=Storm','choice=Lantern'),
                            ('CONTACT school=1','CONTACT school=0'), ('fight=780','fight=779'),
                            ('f=98 t=98','f=98 t=97'), ('f=0 t=0','f=1 t=0'),
                            ('event=recording-end','event=play'), ('DRAW f=899','DROPPED f=899')]:
            with self.subTest(before=before), self.assertRaises(ValueError):
                parse(fixture().replace(before, after, 1), 'storm')

    def test_reject_runtime_errors_even_after_success(self):
        for issue in ['WARNING: 6 ObjectDB instances were leaked at exit',
                      'ERROR: 1 resources still in use', 'SCRIPT ERROR: missed release']:
            with self.subTest(issue=issue), self.assertRaises(ValueError):
                parse(fixture()+'\n'+issue,'storm')

    def test_profile_needs_display_and_complete_samples(self):
        timing = test['read_profile']
        s = 'LOOM WALL renderer=GPU display=X11 viewport=(1600, 900)\n' \
            'LOOM WALL samples=2 p95=16.8 p99=16.8 max=16.8\nLOOM MS 0 16.6,16.8'
        self.assertEqual(timing(s)['intervals_ms'], [16.6,16.8])
        for bad in [s.replace('GPU',''),s.replace('X11','headless'),s.replace('samples=2','samples=3'),
                    s.replace('16.6,','NaN,'),s.replace('MS 0','MS 7')]:
            with self.assertRaises(ValueError):
                timing(bad)


if __name__ == '__main__':
    unittest.main()
