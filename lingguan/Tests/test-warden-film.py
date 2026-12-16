"""Source-log fixtures only. These are deliberately not gameplay frames."""
import math
from pathlib import Path
import runpy
import unittest

m=runpy.run_path(str(Path(__file__).parents[1]/'warden-film.py'))
def sample(static=False,turn=False,skip=False,slip=False):
    log=[]
    ticks=list(range(215))
    for i in ticks:
        n=i//14
        t=i%14/14
        x=n*17
        a=x if n%2==0 else x-17+34*t
        b=x-17+34*t if n%2==0 else x
        if slip:a+=i*.15;b+=i*.15
        if static:a=b=x
        le=(a-b)*(-1)
        if skip and i%18==5:continue
        sign=1 if turn and (i//12)%2 else -1
        log.append(f'GAIT t={i} stage=General role=General id=42 clip=run face=Left x=.63 y=.57 feet=.6/.68:.64/.67 world={a}/373:{b}/382 load={1 if n%2==0 else 2} lead={le} pace=2.43 dx={sign*2.43} dz=0 air=0')
    return log,[{'t':str(i)} for i in ticks],{'frames':len(ticks),'width':1280,'height':720}

class WardenWitness(unittest.TestCase):
    def test_named_role_only(self):
        rows,receipt=m['assess'](*sample())
        self.assertEqual(receipt['actor'][0],'General')
        self.assertGreaterEqual(receipt['lead_changes'],4)
        self.assertEqual(receipt['fixed_world_support']['max_support_displacement_px_at_720'],0)
        self.assertGreaterEqual(len(rows),50)
    def test_false_lead(self):
        for k in ('static','turn','skip'):
            with self.subTest(k=k):
                self.assertIsNone(m['assess'](*sample(**{k:True}))[0])
    def test_shifted_support_distinguished(self):
        _,receipt=m['assess'](*sample(slip=True))
        self.assertGreater(receipt['fixed_world_support']['max_support_displacement_px_at_720'],.12)

if __name__=='__main__':
    unittest.main()
