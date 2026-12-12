"""Check the two browser fonts, or regenerate them from the upstream variable font."""
import argparse
from pathlib import Path

from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.varLib.instancer import instantiateVariableFont

HERE = Path(__file__).resolve().parent
FAMILY = "Axis Gallery Sans"


def gallery_text():
    for root in (HERE, HERE.parent / "Gallery", HERE.parents[1] / "src"):
        for path in root.rglob("*"):
            if path.suffix in {".cs", ".axaml"} and not {"obj", "bin"}.intersection(path.parts):
                yield from path.read_text(encoding="utf-8")


def build(source, chars, weight, style, target):
    font = TTFont(source, recalcTimestamp=False)
    options = subset.Options()
    options.name_IDs = ["*"]
    subsetter = subset.Subsetter(options=options)
    subsetter.populate(unicodes=chars)
    subsetter.subset(font)
    instantiateVariableFont(font, {"wght": weight}, inplace=True)
    ps_name = f"AxisGallerySans-{style}"
    names = {1: FAMILY, 2: style, 3: ps_name, 4: FAMILY + " " + style, 6: ps_name, 16: FAMILY, 17: style}
    for record in font["name"].names:
        if record.nameID in names:
            record.string = names[record.nameID].encode(record.getEncoding())
    font.save(target)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--build", type=Path, help="local path to NotoSansSC[wght].ttf")
    args = parser.parse_args()
    required = {ord(char) for char in gallery_text() if char.isprintable() or char == "\u3000"}
    chars = required | set(range(32, 256)) | set(range(0x2000, 0x2070)) | set(range(0x2190, 0x2200))
    failed = False
    for weight, style in [(400, "Regular"), (600, "SemiBold")]:
        target = HERE / "Fonts" / f"AxisGallerySans-{style}.ttf"
        if args.build:
            build(args.build, chars, weight, style, target)
        with TTFont(target) as font:
            missing = required.difference(font.getBestCmap())
            if missing:
                failed = True
                print(f"{style} missing: " + "".join(map(chr, sorted(missing))))
            else:
                print(f"{style} covers all {len(required)} source characters")
    if failed:
        raise SystemExit("Regenerate both browser fonts. See samples/Gallery.Browser/README.md.")


if __name__ == "__main__":
    main()
