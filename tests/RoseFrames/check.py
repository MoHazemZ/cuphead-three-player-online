# Python 3.10+, Cuphead.exe GOG 1.3.4 x64, BepInEx 5 on Unity 2017.4.9f1.
"""Check Rose's asset references, sprite bounds and the visible jump cycle."""
import csv
from collections import defaultdict
from math import isfinite, sqrt
from pathlib import Path

from PIL import Image

ART = Path(__file__).resolve().parents[2] / "assets/CupheadOnline3P/RoseFrames"


def require(ok, detail):
    if not ok:
        raise ValueError(detail)


def records(filename, columns):
    with (ART / filename).open(encoding="utf-8", newline="") as stream:
        for line, row in enumerate(csv.reader(stream, delimiter="\t"), 1):
            require(len(row) == columns and all(row), f"{filename} row {line}")
            yield row


def check():
    pages = defaultdict(list)
    frames = set()
    aliases = {}
    for key, page, *fields in records("frames.tsv", 9):
        require(key not in frames, f"Duplicate key {key}")
        frames.add(key)
        require(Path(page).name == page and page.endswith(".png"), page)
        pages[page].append((key, fields))
    for key, target in records("aliases.tsv", 2):
        require(key not in frames and key not in aliases, f"Duplicate alias {key}")
        require(target in frames, f"Missing frame {target} for {key}")
        aliases[key] = target

    # Unity's origin is bottom left. A pivot outside the cell is legal, e.g. for a portal.
    sizes = {}
    for page, rows in pages.items():
        rects = []
        with Image.open(ART / page) as image:
            alpha = image.getchannel("A")
            for key, fields in rows:
                x, y, width, height = map(int, fields[:4])
                px, py, ppu = map(float, fields[4:])
                require(all(map(isfinite, (px, py, ppu))) and ppu > 0, key)
                right, top = x + width, y + height
                require(0 <= x < right <= image.width and 0 <= y < top <= image.height, key)
                for left, bottom, r, t, other in rects:
                    require(right <= left or x >= r or top <= bottom or y >= t,
                            f"Overlapping frames {key} and {other}")
                rects.append((x, y, right, top, key))
                cell = alpha.crop((x, image.height - top, right, image.height - y))
                require(cell.getbbox() is not None, f"Empty frame {key}")
                if key.startswith("cuphead_jump_"):
                    # Ignore soft edges and empty padding when comparing the rolled silhouette.
                    sizes[key] = sqrt(sum(cell.histogram()[101:])) / ppu

    require(len(frames) >= 1273 and len(aliases) >= 1268, "Incomplete Rose library")
    require("mc_reg_intro_cuphead_0046" in frames, "Missing portal source")
    require("cuphead_super_beam_0001#512" in frames, "Missing beam caster")
    for i in range(47, 65):
        key = f"mc_reg_intro_cuphead_{i:04d}"
        require(key not in aliases, f"Alias shadows generated portal frame {key}")
    for prefix in ("", "plane_"):
        for actor in ("cuphead", "mugman"):
            for i in (1, 3, 5, 6):
                key = f"{prefix}{actor}_revive_finale_{i:04d}"
                require(key in frames or key in aliases, f"Missing revive pose {key}")
    results = [k for k in frames if k.startswith("winscreen_ch_")]
    require(len(results) >= 13, "Missing results or blink poses")
    for key in results:
        require(aliases.get(key.replace("_ch_", "_mm_")) == key, key)
    cycle = [sizes[f"cuphead_jump_{i:04d}"] for i in range(1, 9)]
    spread = max(cycle) - min(cycle)
    require(spread <= 5, f"Jump size spread {spread:.2f} exceeds five world units")
    print(f"PASS {len(frames)} frames, {len(aliases)} aliases, {len(pages)} pages, "
          f"jump size spread {spread:.2f}")


if __name__ == "__main__":
    check()
