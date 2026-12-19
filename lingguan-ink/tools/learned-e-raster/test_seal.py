import io
import json
import unittest

from PIL import Image
from seal import TAKES, checked_receipt, png_hash


def witness(case, *, raster=True):
    school, mode, anchor, tick, e, j, swords, learned = case
    rows = [
        "RAW_PRIVATE_STRUCTURED_DATA do-not-copy",
        "LEARNED_E_END " + json.dumps(dict(
            seed=20261217, school=school, mode="auto-" + mode, learn=learned, anchor=anchor,
            endedAt=tick, openingBare=1, openingBareSwords=1, local_path="do-not-copy")),
        "LEARNED_E_CAMERA " + json.dumps(dict(t=tick, originalPivot=anchor,
            firstNewE=e, firstNewDirectJ=j, swords=swords, raster=raster, hp=120,
            camera=[17, 39], hero=[5, 6])),
    ]
    return "\n".join(rows)


def coded_image(size, flat=False):
    image = Image.new("RGB", size)
    if not flat:
        image.putpixel((0, 0), (41, 77, 111))
    with io.BytesIO() as stream:
        image.save(stream, format="PNG")
        return stream.getvalue()


class SealChecks(unittest.TestCase):
    def test_four_native_log_rows_and_allowlist(self):
        self.assertEqual(4, len(TAKES))
        for case in TAKES:
            with self.subTest(case=case[:2]):
                receipt = checked_receipt(witness(case), case)
                self.assertEqual(case[3], receipt["tick"])
                self.assertEqual(case[-1], receipt["learnedAt"])
                self.assertNotIn("do-not-copy", json.dumps(receipt))
                self.assertNotIn("camera", receipt)
                self.assertNotIn("hero", receipt)

    def test_no_trace_substitution_or_wrong_frame(self):
        row = TAKES[0]
        with self.assertRaisesRegex(ValueError, "frame tuple"):
            checked_receipt(witness(row, raster=False), row)
        with self.assertRaisesRegex(ValueError, "frame tuple"):
            checked_receipt(witness(row).replace('"t": 478', '"t": 479'), row)
        with self.assertRaisesRegex(ValueError, "earned route"):
            checked_receipt(witness(row).replace('"openingBareSwords": 1', '"openingBareSwords": 5'), row)

    def test_duplicate_witness_and_errors_fail(self):
        log = witness(TAKES[0])
        for invalid in (log + "\n" + log, log + "\nSCRIPT ERROR: internal path"):
            with self.assertRaises(ValueError):
                checked_receipt(invalid, TAKES[0])

    def test_decode_original_size_no_blank_or_truncation(self):
        png = coded_image((1280, 720))
        self.assertRegex(png_hash(png), r"^[a-f0-9]{64}$")
        for bad in (coded_image((1279,720)), coded_image((1280,720), flat=True), png[:-70]):
            with self.subTest(size=len(bad)), self.assertRaises(ValueError):
                png_hash(bad)


if __name__ == "__main__":
    unittest.main()
