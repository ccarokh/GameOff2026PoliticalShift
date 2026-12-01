"""
The fallback font of the HUD fonts (#3649): the few signs the game writes that Barlow Condensed
does not have - the arrows of the key hints, the eraser key, the star and the tick - taken from
Adwaita Sans (SIL Open Font License 1.1, see Assets/Game/Art/Fonts/PoliticalShiftSymbols-OFL.txt),
set to extra bold (weight 800, as Barlow Condensed ExtraBold), cut down to those signs and renamed, as the licence asks of a
changed font. Unity falls back to it from the Barlow fonts (fallbackFontReferences), in the
browser too, where there are no system fonts to fall back on.

    python3 Tools/fallback_font.py [AdwaitaSans-Regular.ttf] [output folder, default Assets/Game/Art/Fonts]

Needs fontTools (pip install fonttools).
"""
import os
import sys

from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.varLib import instancer

SOURCE = "/usr/share/fonts/Adwaita/AdwaitaSans-Regular.ttf"
FAMILY = "Political Shift Symbols"
FILE = "PoliticalShiftSymbols-Bold.ttf"

# Space, the arrows, the eraser key, the star, the tick (and the cross, for later use).
SIGNS = [0x20, 0x2190, 0x2191, 0x2192, 0x2193, 0x232B, 0x2605, 0x2713, 0x2717]


def main():
    source = sys.argv[1] if len(sys.argv) > 1 else SOURCE
    out = sys.argv[2] if len(sys.argv) > 2 else os.path.join("Assets", "Game", "Art", "Fonts")
    font = TTFont(source)
    if "fvar" in font:
        font = instancer.instantiateVariableFont(font, {"wght": 800, "opsz": 14})

    present = [c for c in SIGNS if c in font.getBestCmap()]
    options = subset.Options()
    options.layout_features = []
    options.name_IDs = [0, 1, 2, 3, 4, 5, 6, 13, 14]
    options.notdef_outline = True
    subsetter = subset.Subsetter(options)
    subsetter.populate(unicodes=present)
    subsetter.subset(font)

    names = font["name"]
    for record in list(names.names):
        if record.nameID in (1, 4, 16, 21):
            names.setName(FAMILY if record.nameID in (1, 16, 21) else FAMILY + " Bold", record.nameID, record.platformID, record.platEncID, record.langID)
        elif record.nameID in (2, 17, 22):
            names.setName("Bold", record.nameID, record.platformID, record.platEncID, record.langID)
        elif record.nameID == 6:
            names.setName("PoliticalShiftSymbols-Bold", record.nameID, record.platformID, record.platEncID, record.langID)
        elif record.nameID == 3:
            names.setName("PoliticalShiftSymbols-Bold; subset of Adwaita Sans", record.nameID, record.platformID, record.platEncID, record.langID)
    font["OS/2"].usWeightClass = 800

    path = os.path.join(out, FILE)
    font.save(path)
    print(f"{path}: {len(present)} signs, {os.path.getsize(path)} bytes, missing {[hex(c) for c in SIGNS if c not in present]}")


if __name__ == "__main__":
    main()
