# Python 3.10+, Cuphead.exe GOG 1.3.4 x64, BepInEx 5 on Unity 2017.4.9f1.
"""Check Mercy's legacy references, sprite bounds, jump cycle and new animation cels."""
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


def mercy_cels():
    # Pixel positions are top-down, as in MercyArt.Cel before the Unity Y flip.
    checks = {
        "mercy-poses": ((1774, 887),
                        [(round(i * 443.5) + 70, 5, 300, 418) for i in range(4)] +
                        [(round(i * 443.5) + 3, 424, 437, 462) for i in range(4)]),
        "mercy-ki": ((1774, 887), [
            (24, 0, 370, 396), (476, 2, 390, 398), (940, 63, 407, 332), (1389, 50, 383, 393),
            (39, 477, 361, 409), (443, 479, 367, 398), (860, 520, 416, 313), (1330, 454, 409, 365)]),
        "mercy-energy": ((1448, 1086),
                         [(i % 4 * 362 + 2, i // 4 * 362 + 2, 358, 358) for i in range(12)]),
        "mercy-expressions": ((1254, 1254), [(i % 2 * 627, i // 2 * 627, 627, 627) for i in range(4)])
    }
    count = 0
    for sheet, (dimensions, cells) in checks.items():
        with Image.open(ART.parent / (sheet + ".png")) as image:
            require(image.size == dimensions, f"Wrong atlas dimensions for {sheet}")
            portrait = sheet == "mercy-expressions"
            require(portrait or "A" in image.getbands(), f"Missing transparency on {sheet}")
            seen = set()
            for i, (x, y, w, h) in enumerate(cells):
                name = f"{sheet} frame {i + 1}"
                require(0 <= x < x+w <= image.width and 0 <= y < y+h <= image.height, name)
                cell = image.crop((x, y, x+w, y+h))
                channel = cell.getchannel("R" if portrait else "A")
                low, high = channel.getextrema()
                require(high - low > 130, f"Empty or opaque cell in {name}")
                raw = cell.tobytes()
                require(raw not in seen, f"Repeated drawing in {name}")
                seen.add(raw)
                if sheet == "mercy-ki":
                    pixels = cell.get_flattened_data() if hasattr(cell, "get_flattened_data") else cell.getdata()
                    require(sum(r > 220 and g < 130 and b > 110 and a > 90
                                for r, g, b, a in pixels) > 160, f"Missing ki blade in {name}")
                count += 1
    require(count == 32, "Expected 32 Mercy cels")
    return count


def check_motion(poses):
    # Position is measured in game units, so sprite trim and scale cannot hide
    # a bad pivot. Include the wrap from the last frame back to the first.
    def limit(group, dx, dy):
        loop = [v for _, v in sorted(poses[group].items())]
        require(len(loop) >= 3, f"Missing cycle {group}")
        for i, (x, y, _) in enumerate(loop):
            prev_x, prev_y, _ = loop[i - 1]
            require(abs(x - prev_x) <= dx and abs(y - prev_y) <= dy,
                    f"{group} frame {i+1} moves by {x-prev_x:.3f}, {y-prev_y:.3f}")

    limit("cuphead_jump", 1, 1)
    limit("cuphead_run", 2.2, 7.5)
    limit("cuphead_run_shoot", 4, 5.25)
    limit("cuphead_run_shoot_diagonal_up", 5, 5)
    # Both strides have five support drawings followed by three with the foot up.
    for run in ("cuphead_run", "cuphead_run_shoot", "cuphead_run_shoot_diagonal_up"):
        require(set(poses[run]) == set(range(1, 17)), f"Incomplete stride in {run}")
        soles = [v[2] for i, v in poses[run].items() if (i - 1) % 8 < 5]
        require(max(soles) - min(soles) <= 4, f"Ground contact shifts in {run}")
    for direction in ("up", "down", "straight"):
        limit("cuphead_plane_idle_" + direction, 1.25, 1.25)
        limit("cuphead_schmup_shrink_idle_" + direction, 1.25, 1.25)
    for direction in ("up", "down", "side", "diag_up", "diag_down"):
        limit("cuphead_world_map_" + direction + "_walk", .025, .041)
    for name, seq in poses.items():
        if name.startswith(("cuphead_aim_", "cuphead_shoot_", "cuphead_duck_shoot", "cuphead_duck_idle")):
            floor = [value[2] for value in seq.values()]
            require(max(floor) - min(floor) <= .3, f"Soles slip on {name}")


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
    poses = defaultdict(dict)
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
                group, _, index = key.rpartition("_")
                if (index.isdecimal() and group.startswith(("cuphead_jump", "cuphead_run",
                        "cuphead_plane_idle_", "cuphead_schmup_shrink_idle_", "cuphead_world_map_",
                        "cuphead_aim_", "cuphead_shoot_", "cuphead_duck_shoot", "cuphead_duck_idle"))):
                    pixels = cell.get_flattened_data() if hasattr(cell, "get_flattened_data") else cell.getdata()
                    n = xsum = ysum = 0
                    for j, a in enumerate(pixels):
                        if a <= 160:
                            continue
                        n += 1
                        xsum += j % width
                        ysum += j // width
                        last = j
                    require(n > 0, f"No solid pixels in {key}")
                    poses[group][int(index)] = ((xsum/n + .5 - px*width)/ppu,
                                                (height - ysum/n - .5 - py*height)/ppu,
                                                (height - last//width - 1 - py*height)/ppu)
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
    check_motion(poses)
    for i in range(1, 9):
        for source, other in (("cuphead_parry", "mugman_parry"),
                              ("cuphead_parry_pink", "mugman_parry_pink"),
                              ("ch_charm_parry_attack", "mm_charm_parry_attack")):
            key = f"{source}_{i:04d}"
            require(key in frames and aliases.get(f"{other}_{i:04d}") == key, f"Missing parry pose {key}")
    cycle = [sizes[f"cuphead_jump_{i:04d}"] for i in range(1, 9)]
    spread = max(cycle) - min(cycle)
    require(spread <= 5, f"Jump size spread {spread:.2f} exceeds five world units")
    print(f"PASS {len(frames)} frames, {len(aliases)} aliases, {len(pages)} pages, "
          f"stance and loop motion, 48 parry bindings, jump size spread {spread:.2f}, {mercy_cels()} source cels")


if __name__ == "__main__":
    check()
