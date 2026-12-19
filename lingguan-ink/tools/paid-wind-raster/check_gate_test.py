import unittest
from check_gate import need_natural_cross, verify_side

anchor={'tick':3301,'actors':[1,2,3],'hp':100}
base={'launch':3362,'order':3361,'tag_start':3362,'travel':132.,'forward':131.,'samples':14,'cross_ticks':[3363],
      'paid_heavy':2,'living_ids':[],'fatal_ids':[9],'control':False,'raster':False,'mute':True,'numbers':False,'path':'exact',
      'foot_gate':True,'anchor':anchor,'branch_match':'1234'}

class RealGateControls(unittest.TestCase):
    def test_trace_only_does_not_claim_pixels(self):
        r=need_natural_cross(base,True)
        self.assertFalse(r['pixel_claim']); self.assertEqual(r['living_count'],0)
    def test_damage_or_inert_motion_does_not_count_as_living(self):
        self.assertFalse(need_natural_cross(base,True)['live_gather'])
        with self.assertRaises(ValueError):need_natural_cross(dict(base,living_ids=[9]),True)
    def test_stationary_or_sideways_ring_is_not_outgoing(self):
        for case in (dict(base,travel=8),dict(base,forward=18),dict(base,samples=1)):
            with self.assertRaises(ValueError):need_natural_cross(case,True)
    def test_unframed_or_fake_overlap_does_not_pass(self):
        for case in (dict(base,cross_ticks=[]),dict(base,foot_gate=False),dict(base,paid_heavy=0),dict(base,mute=False),dict(base,numbers=True)):
            with self.assertRaises(ValueError):need_natural_cross(case,True)
    def test_same_branch_and_independent_real_red_baseline(self):
        gate={'normal':3,'bare':4,'matched':3,'transforms_equal':True,'hero_foot_equal':True}
        self.assertTrue(verify_side(dict(base,raster=True),dict(base,raster=True),gate))
        negatives=[dict(gate,bare=0),dict(gate,matched=2),dict(gate,transforms_equal=False),dict(gate,hero_foot_equal=False)]
        for alt in negatives:
            with self.assertRaises(ValueError):verify_side(dict(base,raster=True),dict(base,raster=True),alt)
        with self.assertRaises(ValueError):verify_side(dict(base,raster=True),dict(base,raster=True,path='diverged'),gate)

if __name__=='__main__':unittest.main()
