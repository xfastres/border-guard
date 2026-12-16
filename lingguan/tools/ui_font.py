"""Check bundled HUD glyphs; optionally rebuild from the OFL source face.

Check:   python3 tools/ui_font.py
Rebuild: python3 tools/ui_font.py --noto /path/to/NotoSerifCJK-Bold.ttc
Developer dependency: fonttools. The game uses the bundled font, not host fonts.
"""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import string

from fontTools import subset
from fontTools.ttLib import TTFont

PROJECT = Path(__file__).resolve().parents[1]
TARGET = PROJECT / "art/Frost/FrostSong.otf"
SOURCE_SHA = "1505ee3b9c0890fae6302ee0e9c6fd74d690f4a55a6ace1d9944f3f6352d622d"
EXTS = {".cs", ".gd", ".tscn", ".tres", ".json", ".csv", ".po", ".translation"}
FOLDERS = ("Code", "Scenes", "Data", "Locale", "Localization")

def needed():
    chars = set(string.ascii_letters + string.digits + string.punctuation + " ·、。！？，：；「」ⅠⅡⅢ×→←◇◆°")
    for path in sorted(PROJECT.glob("*.tscn")) + sorted(f for d in FOLDERS for f in (PROJECT / d).rglob("*")):
        if path.suffix not in EXTS or not path.is_file():
            continue
        chars.update(c for c in path.read_text(encoding="utf-8-sig")
                     if ord(c) >= 128 and not c.isspace())
    return set(map(ord, chars))

def expect(chars, font):
    missing = chars - font.getBestCmap().keys()
    if missing:
        raise SystemExit("Missing HUD glyphs: " + " ".join(f"U+{u:04X} {chr(u)}" for u in sorted(missing)))

def main():
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("--noto", type=Path)
    opt = parser.parse_args()
    chars = needed()
    with TTFont(TARGET) as current:
        prior = set(current.getBestCmap())
        if opt.noto is None:
            expect(chars, current)
            print(f"HUD GLYPHS PASS: {len(chars)} required, {len(prior)} bundled")
            return

    if sha256(opt.noto.read_bytes()).hexdigest() != SOURCE_SHA:
        raise SystemExit("Unexpected source font. Use the exact OFL source recorded in art/Frost/OFL.txt.")
    with TTFont(opt.noto, fontNumber=2, recalcTimestamp=False) as font:
        required = chars | prior
        expect(required, font)
        options = subset.Options()
        options.name_IDs = ["*"]
        options.name_languages = ["*"]
        options.layout_scripts = ["latn", "hani", "DFLT"]
        maker = subset.Subsetter(options=options)
        maker.populate(unicodes=required)
        maker.subset(font)
        # The subset is named for this project; leave copyright and license records intact.
        names = {1:"Frost Song", 2:"Bold", 3:"Lingguan Frost Song Bold",
                 4:"Frost Song Bold", 6:"FrostSong-Bold", 16:"Frost Song", 17:"Bold"}
        for entry in font["name"].names:
            if entry.nameID in names:
                entry.string = names[entry.nameID]
        if "CFF " in font:
            cff = font["CFF "].cff
            cff.fontNames = ["FrostSong-Bold"]
            cff[0].FullName = "Frost Song Bold"
            cff[0].FamilyName = "Frost Song"
        stage = TARGET.with_suffix(".tmp")
        font.save(stage)
    with TTFont(stage) as result:
        expect(required, result)
    stage.replace(TARGET)
    print(f"HUD GLYPHS REBUILT: {len(required)}; preserved all {len(prior)} previously bundled codepoints")

if __name__ == "__main__":
    main()
