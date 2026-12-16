"""Targeted lexical gate fixtures."""
import sys
from pathlib import Path
import unittest
sys.path.insert(0,str(Path(__file__).parents[1]))
from csharp_preflight import orphaned
b=chr(92)
class NewlineGate(unittest.TestCase):
    def test_orphaned_code(self):
        src='class C { void X() {}'+b+'n void Y() {} }'
        self.assertEqual(orphaned(src),[(1,22,b+'n')])
        self.assertEqual(len(orphaned('x;'+b+'r'+b+'ny;')),2)
    def test_ordinary_strings_char_and_ui(self):
        self.assertFalse(orphaned('string ui = "abc'+b+'nOK"; var c='+chr(39)+b+'n'+chr(39)+';'))
        self.assertFalse(orphaned('var ui = $"abc'+b+'n{M("a'+b+'rB"):0.0}";'))
    def test_verbatim_and_no_false_positive(self):
        self.assertFalse(orphaned('var ui = @"C:'+b+'new"" '+b+'r"; // '+b+'n\n'+
            '/* '+b+'n */ /* // '+b+'r */ var t = """path'+b+'name""";'))
    def test_interpolation_code(self):
        self.assertEqual(len(orphaned('var bad = $"{{ literal }} {M('+b+'n0)}";')),1)
        self.assertFalse(orphaned('var ui = $@"{M(@"a'+b+'n")}: '+b+'r";'))
        self.assertEqual(len(orphaned('var bad = $$"""path'+b+'n{{M('+b+'r1)}}""";')),1)
        self.assertEqual(len(orphaned('var prep = $"{(a ? M('+b+'n1) : 0):0}";')),1)
if __name__ == '__main__':
    unittest.main()
