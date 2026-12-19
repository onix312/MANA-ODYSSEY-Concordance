#!/usr/bin/env python3
"""
Generates MANA ODYSSEY: Concordance content:
  - 10 SpellDef XMLs (~86 unique spells across all 7 tiers)
  - 10 authored MagicTreeDef XMLs (climbing links, notables, keystones, 3 paths each)
  - English & Russian Keyed XMLs
  - Russian DefInjected XMLs (Spells, Buildings, Items, Recipes, Hediffs, Thoughts, Traits, Genes, Research)
  - Anti-aliased procedural RGBA PNG artwork (10 medallions, 86 spell icons, crystals, items, buildings, weapons, apparel)
"""

import math
import os
import struct
import xml.sax.saxutils as sx
import zlib
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent


# ---------------------------------------------------------------------------
# Pure-Python anti-aliased RGBA PNG generator
# ---------------------------------------------------------------------------

def write_png(path: Path, width: int, height: int, rgba_bytes: bytes):
    path.parent.mkdir(parents=True, exist_ok=True)
    raw = bytearray()
    stride = width * 4
    for y in range(height):
        raw.append(0)  # filter type None
        raw.extend(rgba_bytes[y * stride:(y + 1) * stride])

    def chunk(tag: bytes, data: bytes) -> bytes:
        crc = zlib.crc32(tag + data) & 0xFFFFFFFF
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", crc)

    png = b"\x89PNG\r\n\x1a\n"
    png += chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0))
    png += chunk(b"IDAT", zlib.compress(bytes(raw), 6))
    png += chunk(b"IEND", b"")
    path.write_bytes(png)


def hex_rgb(h: str):
    h = h.lstrip("#")
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16))


def clamp01(v: float) -> float:
    return 0.0 if v < 0.0 else (1.0 if v > 1.0 else v)


def mix_rgb(a, b, t):
    return (
        a[0] + (b[0] - a[0]) * t,
        a[1] + (b[1] - a[1]) * t,
        a[2] + (b[2] - a[2]) * t,
    )


def dist_seg(px, py, ax, ay, bx, by):
    vx, vy = bx - ax, by - ay
    wx, wy = px - ax, py - ay
    vv = vx * vx + vy * vy
    if vv < 1e-6:
        return math.hypot(px - ax, py - ay)
    t = clamp01((wx * vx + wy * vy) / vv)
    return math.hypot(px - (ax + vx * t), py - (ay + vy * t))


def make_canvas(w, h):
    return [0.0] * (w * h * 4)


def blend_px(buf, w, h, x, y, r, g, b, a):
    if a <= 0.001 or x < 0 or y < 0 or x >= w or y >= h:
        return
    i = (y * w + x) * 4
    sr, sg, sb, sa = r / 255.0, g / 255.0, b / 255.0, clamp01(a)
    da = buf[i + 3]
    out_a = sa + da * (1.0 - sa)
    if out_a <= 1e-5:
        return
    buf[i] = (sr * sa + buf[i] * da * (1.0 - sa)) / out_a
    buf[i + 1] = (sg * sa + buf[i + 1] * da * (1.0 - sa)) / out_a
    buf[i + 2] = (sb * sa + buf[i + 2] * da * (1.0 - sa)) / out_a
    buf[i + 3] = out_a


def canvas_bytes(buf):
    out = bytearray(len(buf))
    for i, v in enumerate(buf):
        out[i] = max(0, min(255, int(round(clamp01(v) * 255.0))))
    return bytes(out)


def draw_line(buf, w, h, ax, ay, bx, by, thick, col, alpha=1.0):
    pad = int(thick + 3)
    x0 = max(0, int(min(ax, bx)) - pad)
    x1 = min(w - 1, int(max(ax, bx)) + pad)
    y0 = max(0, int(min(ay, by)) - pad)
    y1 = min(h - 1, int(max(ay, by)) + pad)
    half = thick * 0.5
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            d = dist_seg(x + 0.5, y + 0.5, ax, ay, bx, by)
            if d < half + 1.5:
                cov = clamp01(half + 0.8 - d) * alpha
                blend_px(buf, w, h, x, y, col[0], col[1], col[2], cov)


def draw_ring(buf, w, h, cx, cy, rad, thick, col, alpha=1.0):
    pad = int(rad + thick + 3)
    x0, x1 = max(0, int(cx - pad)), min(w - 1, int(cx + pad))
    y0, y1 = max(0, int(cy - pad)), min(h - 1, int(cy + pad))
    half = thick * 0.5
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            d = abs(math.hypot(x + 0.5 - cx, y + 0.5 - cy) - rad)
            if d < half + 1.5:
                cov = clamp01(half + 0.8 - d) * alpha
                blend_px(buf, w, h, x, y, col[0], col[1], col[2], cov)


def draw_disc(buf, w, h, cx, cy, rad, col, alpha=1.0, glow=False):
    pad = int(rad + 3)
    x0, x1 = max(0, int(cx - pad)), min(w - 1, int(cx + pad))
    y0, y1 = max(0, int(cy - pad)), min(h - 1, int(cy + pad))
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            d = math.hypot(x + 0.5 - cx, y + 0.5 - cy)
            if d < rad + 1.5:
                if glow:
                    cov = clamp01(1.0 - d / rad) ** 1.8 * alpha
                else:
                    cov = clamp01(rad + 0.7 - d) * alpha
                blend_px(buf, w, h, x, y, col[0], col[1], col[2], cov)


def draw_rect(buf, w, h, rx, ry, rw, rh, col, alpha=1.0, corner=0.0):
    x0, x1 = max(0, int(rx) - 2), min(w - 1, int(rx + rw) + 2)
    y0, y1 = max(0, int(ry) - 2), min(h - 1, int(ry + rh) + 2)
    cx, cy = rx + rw * 0.5, ry + rh * 0.5
    hx, hy = rw * 0.5 - corner, rh * 0.5 - corner
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            dx = max(abs(x + 0.5 - cx) - hx, 0.0)
            dy = max(abs(y + 0.5 - cy) - hy, 0.0)
            d = math.hypot(dx, dy) - corner
            if d < 1.2:
                blend_px(buf, w, h, x, y, col[0], col[1], col[2], clamp01(0.8 - d) * alpha)


def draw_sigil(buf, w, h, cx, cy, size, school, main_col, bright_col, gold_col):
    """Draw a distinct recognizable geometric sigil for each of the 10 schools."""
    r = size * 0.36
    th = max(2.2, size * 0.032)
    if school == "Restraint":
        # Interlocking jade rings / shackles + calm crossbar
        draw_ring(buf, w, h, cx - r * 0.36, cy, r * 0.44, th * 1.15, bright_col)
        draw_ring(buf, w, h, cx + r * 0.36, cy, r * 0.44, th * 1.15, gold_col)
        draw_line(buf, w, h, cx, cy - r * 0.85, cx, cy + r * 0.85, th * 0.85, bright_col, 0.9)
        draw_disc(buf, w, h, cx, cy, r * 0.14, gold_col)
    elif school == "Bastion":
        # Hexagonal fortress shield
        pts = [
            (cx, cy - r * 0.95), (cx + r * 0.78, cy - r * 0.42),
            (cx + r * 0.62, cy + r * 0.45), (cx, cy + r * 0.98),
            (cx - r * 0.62, cy + r * 0.45), (cx - r * 0.78, cy - r * 0.42)
        ]
        for i in range(len(pts)):
            draw_line(buf, w, h, pts[i][0], pts[i][1], pts[(i + 1) % len(pts)][0], pts[(i + 1) % len(pts)][1], th * 1.1, gold_col)
        draw_line(buf, w, h, cx, cy - r * 0.75, cx, cy + r * 0.75, th * 0.9, bright_col)
        draw_line(buf, w, h, cx - r * 0.52, cy - r * 0.05, cx + r * 0.52, cy - r * 0.05, th * 0.9, bright_col)
    elif school == "Alchemy":
        # Alembic flask + rising bubbles
        draw_line(buf, w, h, cx - r * 0.22, cy - r * 0.75, cx + r * 0.22, cy - r * 0.75, th, gold_col)
        draw_line(buf, w, h, cx - r * 0.16, cy - r * 0.75, cx - r * 0.16, cy - r * 0.22, th, bright_col)
        draw_line(buf, w, h, cx + r * 0.16, cy - r * 0.75, cx + r * 0.16, cy - r * 0.22, th, bright_col)
        draw_line(buf, w, h, cx - r * 0.16, cy - r * 0.22, cx - r * 0.75, cy + r * 0.68, th * 1.1, bright_col)
        draw_line(buf, w, h, cx + r * 0.16, cy - r * 0.22, cx + r * 0.75, cy + r * 0.68, th * 1.1, bright_col)
        draw_line(buf, w, h, cx - r * 0.75, cy + r * 0.68, cx + r * 0.75, cy + r * 0.68, th * 1.1, gold_col)
        draw_disc(buf, w, h, cx, cy + r * 0.35, r * 0.24, main_col, 0.9)
        draw_disc(buf, w, h, cx - r * 0.25, cy - r * 0.98, r * 0.12, bright_col)
    elif school == "Gravity":
        # Singularity core + tilted orbital rings
        draw_disc(buf, w, h, cx, cy, r * 0.28, (20, 14, 42))
        draw_ring(buf, w, h, cx, cy, r * 0.32, th, gold_col)
        for ang in [0.0, 2.094, 4.188]:
            px = cx + math.cos(ang) * r * 0.76
            py = cy + math.sin(ang) * r * 0.76
            draw_disc(buf, w, h, px, py, r * 0.11, bright_col)
            draw_line(buf, w, h, cx + math.cos(ang) * r * 0.34, cy + math.sin(ang) * r * 0.34, px, py, th * 0.7, main_col, 0.85)
        draw_ring(buf, w, h, cx, cy, r * 0.76, th * 0.8, bright_col, 0.8)
    elif school == "Mirage":
        # Twin overlapping diamond prism eyes
        for off, col in [(-r * 0.28, main_col), (r * 0.28, bright_col)]:
            pts = [(cx + off, cy - r * 0.68), (cx + off + r * 0.45, cy), (cx + off, cy + r * 0.68), (cx + off - r * 0.45, cy)]
            for i in range(4):
                draw_line(buf, w, h, pts[i][0], pts[i][1], pts[(i + 1) % 4][0], pts[(i + 1) % 4][1], th, col)
        draw_disc(buf, w, h, cx, cy, r * 0.16, gold_col)
    elif school == "Runes":
        # Triangle + inscribed vertical spear rune
        pts = [(cx, cy - r * 0.92), (cx + r * 0.84, cy + r * 0.68), (cx - r * 0.84, cy + r * 0.68)]
        for i in range(3):
            draw_line(buf, w, h, pts[i][0], pts[i][1], pts[(i + 1) % 3][0], pts[(i + 1) % 3][1], th * 1.1, gold_col)
        draw_line(buf, w, h, cx, cy - r * 0.70, cx, cy + r * 0.72, th, bright_col)
        draw_line(buf, w, h, cx - r * 0.38, cy - r * 0.10, cx + r * 0.38, cy + r * 0.28, th * 0.85, bright_col)
        draw_line(buf, w, h, cx + r * 0.38, cy - r * 0.10, cx - r * 0.38, cy + r * 0.28, th * 0.85, bright_col)
    elif school == "Tether":
        # Braided double helix / infinity thread
        prev1 = prev2 = None
        for i in range(25):
            t = -1.0 + 2.0 * i / 24.0
            x = cx + t * r * 0.86
            y1 = cy + math.sin(t * math.pi) * r * 0.48
            y2 = cy - math.sin(t * math.pi) * r * 0.48
            if prev1:
                draw_line(buf, w, h, prev1[0], prev1[1], x, y1, th, bright_col)
                draw_line(buf, w, h, prev2[0], prev2[1], x, y2, th, gold_col)
            prev1, prev2 = (x, y1), (x, y2)
        draw_disc(buf, w, h, cx - r * 0.86, cy, r * 0.12, gold_col)
        draw_disc(buf, w, h, cx + r * 0.86, cy, r * 0.12, gold_col)
    elif school == "Dream":
        # Crescent moon + 3 small stars
        draw_disc(buf, w, h, cx - r * 0.08, cy, r * 0.72, bright_col)
        draw_disc(buf, w, h, cx + r * 0.24, cy - r * 0.16, r * 0.62, (24, 18, 52))
        for sx_o, sy_o, sr in [(0.52, -0.52, 0.13), (0.68, 0.02, 0.10), (0.38, 0.36, 0.09)]:
            draw_disc(buf, w, h, cx + r * sx_o, cy + r * sy_o, r * sr, gold_col)
    elif school == "Oath":
        # Sunlit diamond halo + balance bar
        pts = [(cx, cy - r * 0.92), (cx + r * 0.68, cy), (cx, cy + r * 0.92), (cx - r * 0.68, cy)]
        for i in range(4):
            draw_line(buf, w, h, pts[i][0], pts[i][1], pts[(i + 1) % 4][0], pts[(i + 1) % 4][1], th * 1.1, gold_col)
        draw_ring(buf, w, h, cx, cy, r * 0.38, th * 0.9, bright_col)
        draw_line(buf, w, h, cx - r * 0.76, cy, cx + r * 0.76, cy, th * 0.75, gold_col)
        draw_disc(buf, w, h, cx, cy, r * 0.16, gold_col)
    elif school == "Rift":
        # Jagged vertical reality tear + crimson shards
        draw_line(buf, w, h, cx - r * 0.12, cy - r * 0.92, cx + r * 0.22, cy - r * 0.22, th * 1.15, bright_col)
        draw_line(buf, w, h, cx + r * 0.22, cy - r * 0.22, cx - r * 0.24, cy + r * 0.28, th * 1.25, gold_col)
        draw_line(buf, w, h, cx - r * 0.24, cy + r * 0.28, cx + r * 0.12, cy + r * 0.92, th * 1.15, bright_col)
        draw_ring(buf, w, h, cx, cy, r * 0.66, th * 0.7, main_col, 0.85)
        draw_line(buf, w, h, cx - r * 0.75, cy - r * 0.2, cx - r * 0.42, cy - r * 0.05, th * 0.8, gold_col)
        draw_line(buf, w, h, cx + r * 0.75, cy + r * 0.2, cx + r * 0.42, cy + r * 0.05, th * 0.8, gold_col)


def generate_medallion(school: str, hex_col: str):
    size = 192
    buf = make_canvas(size, size)
    cx = cy = size * 0.5
    base = hex_rgb(hex_col)
    bright = mix_rgb(base, (255, 255, 255), 0.45)
    dark = mix_rgb(base, (12, 16, 36), 0.78)
    gold = (242, 220, 164)

    draw_disc(buf, size, size, cx, cy, size * 0.46, base, 0.35, glow=True)
    draw_disc(buf, size, size, cx, cy, size * 0.39, dark, 0.96)
    draw_ring(buf, size, size, cx, cy, size * 0.39, 5.5, gold, 0.95)
    draw_ring(buf, size, size, cx, cy, size * 0.33, 2.5, bright, 0.80)
    # 8 subtle compass ticks
    for k in range(8):
        ang = k * math.pi / 4.0
        draw_line(buf, size, size,
                  cx + math.cos(ang) * size * 0.33, cy + math.sin(ang) * size * 0.33,
                  cx + math.cos(ang) * size * 0.385, cy + math.sin(ang) * size * 0.385,
                  2.2, gold, 0.75)
    draw_sigil(buf, size, size, cx, cy, size * 0.92, school, base, bright, gold)
    raw = canvas_bytes(buf)
    write_png(ROOT / "UI" / "Concordance" / "Medallions" / f"{school}.png", size, size, raw)
    write_png(ROOT / "Textures" / "UI" / "Concordance" / "Medallions" / f"{school}.png", size, size, raw)


def generate_spell_icon(def_name: str, school: str, hex_col: str, tier_idx: int, seed_idx: int):
    size = 128
    buf = make_canvas(size, size)
    cx = cy = size * 0.5
    base = hex_rgb(hex_col)
    bright = mix_rgb(base, (255, 255, 255), 0.50)
    dark = mix_rgb(base, (10, 14, 30), 0.80)
    gold = (242, 222, 168)

    # Dark rounded tile + radial glow + school sigil + tier pips
    draw_rect(buf, size, size, 4, 4, size - 8, size - 8, dark, 0.98, corner=14)
    draw_disc(buf, size, size, cx, cy, size * 0.44, base, 0.55, glow=True)
    # Rotating subtle geometric frame by spell index
    rot = (seed_idx * 0.65)
    rad = size * (0.31 + 0.02 * (tier_idx % 3))
    sides = 4 + (tier_idx % 4)
    pts = [(cx + math.cos(rot + 2 * math.pi * i / sides) * rad,
            cy + math.sin(rot + 2 * math.pi * i / sides) * rad) for i in range(sides)]
    for i in range(sides):
        draw_line(buf, size, size, pts[i][0], pts[i][1], pts[(i + 1) % sides][0], pts[(i + 1) % sides][1], 2.0, bright, 0.42)
    draw_sigil(buf, size, size, cx, cy - 3, size * 0.72, school, base, bright, gold)
    # Tier border highlight & bottom star pips
    draw_ring(buf, size, size, cx, cy, size * 0.42, 2.5, gold if tier_idx >= 4 else bright, 0.45)
    pips = min(tier_idx + 1, 7)
    start_x = cx - (pips - 1) * 6.5
    for p in range(pips):
        draw_disc(buf, size, size, start_x + p * 13.0, size - 15.0, 3.3, gold if tier_idx >= 3 else bright)
    write_png(ROOT / "UI" / "Concordance" / "SpellIcons" / f"{def_name}.png", size, size, canvas_bytes(buf))


def generate_crystal_icon(school: str, hex_col: str):
    size = 64
    buf = make_canvas(size, size)
    base = hex_rgb(hex_col)
    bright = mix_rgb(base, (255, 255, 255), 0.55)
    deep = mix_rgb(base, (12, 16, 28), 0.45)
    cx, cy = 32, 32
    draw_disc(buf, size, size, cx, cy, 24, base, 0.38, glow=True)
    pts = [(32, 8), (47, 24), (40, 54), (24, 54), (17, 24)]
    for i in range(len(pts)):
        draw_line(buf, size, size, pts[i][0], pts[i][1], pts[(i + 1) % len(pts)][0], pts[(i + 1) % len(pts)][1], 2.6, bright)
    # Filled interior approximation via polygon scanline
    for y in range(9, 55):
        for x in range(17, 48):
            inside = False
            j = len(pts) - 1
            for i in range(len(pts)):
                xi, yi = pts[i]
                xj, yj = pts[j]
                if ((yi > y) != (yj > y)) and (x < (xj - xi) * (y - yi) / (yj - yi + 1e-6) + xi):
                    inside = not inside
                j = i
            if inside:
                c = bright if x < 31 and y < 34 else (base if x < 38 else deep)
                blend_px(buf, size, size, x, y, c[0], c[1], c[2], 0.92)
    draw_line(buf, size, size, 32, 8, 29, 54, 1.8, (255, 255, 255), 0.65)
    write_png(ROOT / "Textures" / "Things" / "Item" / "Crystals" / f"MO_ManaCrystal_{school}.png", size, size, canvas_bytes(buf))


def generate_item_icon(rel_path: str, hex_col: str, shape: str):
    size = 64
    buf = make_canvas(size, size)
    base = hex_rgb(hex_col)
    bright = mix_rgb(base, (255, 255, 255), 0.50)
    gold = (238, 210, 148)
    cx = cy = 32
    draw_disc(buf, size, size, cx, cy, 26, base, 0.30, glow=True)
    if shape == "potion":
        draw_rect(buf, size, size, 27, 10, 10, 12, gold, 0.95, 2)
        draw_disc(buf, size, size, cx, 39, 17, base, 0.95)
        draw_ring(buf, size, size, cx, 39, 17, 2.6, bright, 0.95)
        draw_disc(buf, size, size, 26, 33, 4.5, (255, 255, 255), 0.65)
    elif shape == "scroll":
        draw_rect(buf, size, size, 17, 14, 30, 36, (238, 224, 188), 0.95, 3)
        draw_rect(buf, size, size, 14, 11, 36, 6, gold, 0.95, 3)
        draw_rect(buf, size, size, 14, 47, 36, 6, gold, 0.95, 3)
        for ry in [24, 31, 38]:
            draw_line(buf, size, size, 22, ry, 42, ry, 2.2, base, 0.9)
        draw_disc(buf, size, size, 32, 32, 5.5, base, 0.9)
    elif shape == "injector":
        draw_line(buf, size, size, 14, 50, 26, 38, 2.2, (220, 228, 235))
        draw_line(buf, size, size, 24, 40, 44, 20, 9.0, base, 0.92)
        draw_line(buf, size, size, 24, 40, 44, 20, 10.5, bright, 0.55)
        draw_line(buf, size, size, 43, 21, 50, 14, 4.0, (190, 195, 205))
        draw_line(buf, size, size, 47, 11, 53, 17, 3.0, gold)
    elif shape == "orb":
        draw_disc(buf, size, size, cx, cy, 19, base, 0.94)
        draw_ring(buf, size, size, cx, cy, 19, 3.0, gold)
        draw_ring(buf, size, size, cx, cy, 13, 1.8, bright, 0.85)
        draw_disc(buf, size, size, 25, 25, 5, (255, 255, 255), 0.72)
    elif shape == "cuffs":
        draw_ring(buf, size, size, 22, 32, 11, 4.0, bright)
        draw_ring(buf, size, size, 42, 32, 11, 4.0, gold)
        draw_line(buf, size, size, 31, 32, 33, 32, 4.5, base)
    elif shape == "staff":
        draw_line(buf, size, size, 12, 54, 48, 16, 4.5, (125, 96, 68))
        draw_ring(buf, size, size, 48, 16, 9.5, 3.0, gold)
        draw_disc(buf, size, size, 48, 16, 6.0, bright, 0.95)
    elif shape == "robe":
        draw_rect(buf, size, size, 20, 14, 24, 38, base, 0.95, 5)
        draw_line(buf, size, size, 12, 24, 20, 16, 7.0, base, 0.95)
        draw_line(buf, size, size, 52, 24, 44, 16, 7.0, base, 0.95)
        draw_line(buf, size, size, 32, 15, 32, 52, 2.8, gold)
        draw_ring(buf, size, size, 32, 24, 5.0, 2.0, bright)
    elif shape == "hood":
        draw_disc(buf, size, size, cx, 30, 18, base, 0.96)
        draw_disc(buf, size, size, cx, 34, 11, (18, 16, 26), 0.96)
        draw_ring(buf, size, size, cx, 30, 18, 2.4, bright, 0.85)
    elif shape == "circlet":
        draw_ring(buf, size, size, cx, 36, 17, 4.0, gold)
        draw_disc(buf, size, size, cx, 19, 6.0, bright)
        draw_disc(buf, size, size, cx, 19, 9.5, base, 0.45, glow=True)
    elif shape == "glasses":
        draw_ring(buf, size, size, 20, 32, 9.5, 3.0, gold)
        draw_ring(buf, size, size, 44, 32, 9.5, 3.0, gold)
        draw_disc(buf, size, size, 20, 32, 7.5, base, 0.60)
        draw_disc(buf, size, size, 44, 32, 7.5, base, 0.60)
        draw_line(buf, size, size, 29, 32, 35, 32, 2.5, gold)
    else:  # relic / shard / focus
        pts = [(32, 10), (50, 32), (32, 54), (14, 32)]
        for i in range(4):
            draw_line(buf, size, size, pts[i][0], pts[i][1], pts[(i + 1) % 4][0], pts[(i + 1) % 4][1], 3.0, gold)
        draw_disc(buf, size, size, cx, cy, 10, bright, 0.95)
    write_png(ROOT / "Textures" / rel_path, size, size, canvas_bytes(buf))


def generate_building_icon(def_name: str, hex_col: str, kind: str):
    size = 128
    buf = make_canvas(size, size)
    base = hex_rgb(hex_col)
    bright = mix_rgb(base, (255, 255, 255), 0.45)
    wood = (118, 86, 56)
    stone = (94, 98, 112)
    gold = (232, 206, 146)
    cx = cy = 64

    if kind == "rune":
        draw_disc(buf, size, size, cx, cy, 52, base, 0.35, glow=True)
        draw_ring(buf, size, size, cx, cy, 44, 4.0, gold, 0.92)
        draw_ring(buf, size, size, cx, cy, 32, 2.8, bright, 0.90)
        for k in range(6):
            a = k * math.pi / 3
            draw_line(buf, size, size, cx + math.cos(a) * 16, cy + math.sin(a) * 16,
                      cx + math.cos(a) * 44, cy + math.sin(a) * 44, 2.8, bright)
    elif kind == "bench":
        draw_rect(buf, size, size, 12, 34, 104, 60, wood, 0.96, 8)
        draw_rect(buf, size, size, 16, 38, 96, 52, stone, 0.65, 6)
        draw_ring(buf, size, size, cx, cy, 19, 3.2, gold)
        draw_disc(buf, size, size, cx, cy, 12, bright, 0.85)
        draw_rect(buf, size, size, 24, 48, 16, 28, (238, 224, 188), 0.92, 2)
    elif kind == "bookshelf":
        draw_rect(buf, size, size, 14, 18, 100, 92, wood, 0.96, 6)
        for row_y in [34, 62, 90]:
            draw_rect(buf, size, size, 22, row_y - 10, 84, 18, (36, 28, 42), 0.95)
            for bx in range(26, 98, 11):
                c = bright if (bx + row_y) % 3 == 0 else (gold if (bx + row_y) % 2 == 0 else base)
                draw_rect(buf, size, size, bx, row_y - 9, 8, 16, c, 0.9)
    elif kind == "bed":
        draw_rect(buf, size, size, 22, 12, 84, 104, wood, 0.96, 10)
        draw_rect(buf, size, size, 28, 20, 72, 88, (226, 228, 242), 0.95, 6)
        draw_rect(buf, size, size, 28, 48, 72, 58, base, 0.92, 6)
        draw_ring(buf, size, size, cx, 74, 16, 2.8, gold)
    elif kind == "altar":
        draw_disc(buf, size, size, cx, cy, 52, base, 0.38, glow=True)
        draw_rect(buf, size, size, 18, 18, 92, 92, (48, 36, 44), 0.96, 14)
        draw_ring(buf, size, size, cx, cy, 34, 4.5, base)
        draw_ring(buf, size, size, cx, cy, 20, 3.0, gold)
        draw_disc(buf, size, size, cx, cy, 11, bright)
    else:  # obelisk / brazier / lamp / pod / battery
        draw_disc(buf, size, size, cx, cy, 48, base, 0.42, glow=True)
        draw_rect(buf, size, size, 38, 18, 52, 92, stone, 0.96, 16)
        draw_ring(buf, size, size, cx, cy, 24, 4.0, gold)
        draw_disc(buf, size, size, cx, cy, 16, bright, 0.92)
    write_png(ROOT / "Textures" / "Things" / "Building" / f"{def_name}.png", size, size, canvas_bytes(buf))


# ---------------------------------------------------------------------------
# 10 Schools Data (all 86 unique spells, verified MO VFX, RU + EN names)
# ---------------------------------------------------------------------------

TIERS = ["Novice", "Adept", "Expert", "Saint", "King", "Emperor", "God"]
TIER_COSTS = {"Novice": 12, "Adept": 22, "Expert": 34, "Saint": 50, "King": 75, "Emperor": 115, "God": 190}
TIER_CDS = {"Novice": 2.0, "Adept": 4.0, "Expert": 7.0, "Saint": 11.0, "King": 18.0, "Emperor": 28.0, "God": 65.0}

SCHOOLS = [
    {
        "key": "Restraint", "kind": "Primary", "color": "#5EC2B7", "weight": 9.0,
        "en_name": "Restraint", "ru_name": "Оковы",
        "en_role": "non-lethal control & capture", "ru_role": "нелетальный контроль и захват",
        "en_line": "Jade rings of mercy: sedates, disarms, pacifies, and evacuates captives without spilling blood.",
        "ru_line": "Нефритовые кольца милосердия: усыпляют, разоружают, усмиряют и эвакуируют пленных без единой раны.",
        "cast_prefix": "MO_Water_Cast_", "hit_fx": "MO_Mana_Bind", "bolt_fx": "MO_Water_WaterBolt",
        "paths": ["Subdue", "Wardens", "Amnesty"],
        "spells": [
            ("TranquilDart", "tranquil dart", "Усыпляющий дротик", "Subdue", "Novice", "Pawn", "Thing", "Enemies", 24,
             "A painless sedative dart that slows and numbs a single hostile target.",
             "Безболезненный усыпляющий дротик, замедляющий и усыпляющий одну цель.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_NonLethalSedate"><on>bolt</on><severity>0.42</severity><stunSeconds>1.2</stunSeconds></li>',
             [("MaxMana", 8)]),
            ("ShackleSnare", "shackle snare", "Хватающие оковы", "Wardens", "Novice", "Pawn", "Thing", "Enemies", 22,
             "Clamps luminous rings onto an enemy, marking them for capture and restricting movement.",
             "Сжимает светящиеся кольца вокруг врага, помечая его для захвата и сковывая движения.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_CaptureMark"><shackleSeconds>35</shackleSeconds></li>',
             [("Stun", 12)]),
            ("DropArms", "peaceful disarm", "Мирное разоружение", "Wardens", "Adept", "Pawn", "Thing", "Enemies", 22,
             "Snatches a hostile target's weapon safely from their hands.",
             "Безопасно выбивает оружие из рук врага.",
             '<li Class="ManaOdyssey.SpellEffect_Disarm"><pull>true</pull></li><li Class="ManaOdysseyConcordance.SpellEffect_NonLethalSedate"><severity>0.22</severity><stunSeconds>1.8</stunSeconds></li>',
             [("Range", 10)]),
            ("SlumberMist", "slumber mist", "Дымка покоя", "Subdue", "Adept", "Cell", "Point", "Anyone", 24,
             "Releases a gentle teal mist that sedates enemies in the area without harm.",
             "Выпускает нежную нефритовую дымку, безболезненно усыпляющую врагов в зоне.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_NonLethalSedate"><radius>4.5</radius><severity>0.55</severity><stunSeconds>1.5</stunSeconds></li>',
             [("Area", 12)]),
            ("CalmMind", "soothe fury", "Усмирение ярости", "Amnesty", "Expert", "Cell", "Point", "Anyone", 22,
             "Ends berserk rages, mental breaks, and social fights while soothing allies.",
             "Мгновенно прекращает срывы, драки и ярость, успокаивая союзников.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_MassPacify"><radius>6.5</radius><hostileSedate>0.35</hostileSedate></li>',
             [("Duration", 15)]),
            ("PacifyGlyph", "pacification glyph", "Печать усмирения", "Wardens", "Expert", "Cell", "Point", "Anyone", 20,
             "Inscribes a non-lethal floor glyph that sedates and marks trespassing enemies.",
             "Наносит на пол нелетальную печать, усыпляющую и помечающую нарушителей.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_InscribeRune"><runeDef>MOC_Rune_Pacify</runeDef><durationSeconds>360</durationSeconds></li>',
             [("Cooldown", -10)]),
            ("CaptiveRecall", "evacuate captive", "Эвакуация пленного", "Amnesty", "Saint", "Cell", "Point", "Anyone", 26,
             "Teleports downed or shackled enemies straight onto prison beds, and downed allies to medical beds.",
             "Телепортирует обездвиженных врагов прямо в тюремные койки, а раненых союзников — в лазарет.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_EvacuateCaptive"><radius>5.5</radius><maxCount>4</maxCount><prisonForHostiles>true</prisonForHostiles></li>',
             [("Range", 12)]),
            ("NetOfMercy", "net of mercy", "Сеть милосердия", "Subdue", "King", "Cell", "Point", "Anyone", 28,
             "Drops a wide non-lethal net that disarms, shackles, sedates, and marks enemies for capture.",
             "Накрывает отряд нелетальной сетью: разоружает, сковывает, усыпляет и помечает для захвата.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_NonLethalSedate"><radius>7.5</radius><severity>0.82</severity><stunSeconds>2.5</stunSeconds><disarm>true</disarm><markCapture>true</markCapture></li>',
             [("Area", 15)]),
            ("TruceDome", "sanctuary of truce", "Купол перемирия", "Amnesty", "Emperor", "Cell", "Point", "Anyone", 26,
             "Raises a wide protective mana dome while pacifying all minds within its ring.",
             "Возводит широкий защитный купол, усмиряя всех внутри кольца.",
             '<li Class="ManaOdyssey.SpellEffect_Dome"><thing>MO_ManaDome</thing><radius>8</radius><duration>35</duration></li><li Class="ManaOdysseyConcordance.SpellEffect_MassPacify"><radius>9</radius><hostileSedate>0.70</hostileSedate></li>',
             [("Duration", 20)]),
            ("SovereignAmnesty", "sovereign amnesty", "Державная амнистия", "Amnesty", "God", "Self", "Self", "Anyone", 0,
             "Blankets the surrounding battlefield in serene amnesty, painlessly downing hostiles for safe capture and calming every ally.",
             "Окутывает поле боя великой амнистией: безболезненно усыпляет врагов для захвата и исцеляет разум союзников.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_MassPacify"><at>Caster</at><radius>18</radius><hostileSedate>0.95</hostileSedate></li><li Class="ManaOdysseyConcordance.SpellEffect_CaptureMark"><at>Caster</at><radius>18</radius><shackleSeconds>90</shackleSeconds></li>',
             [("Area", 20)]),
        ]
    },
    {
        "key": "Bastion", "kind": "Primary", "color": "#D9B25F", "weight": 8.5,
        "en_name": "Bastion", "ru_name": "Бастион",
        "en_role": "fortifications, cover & armor", "ru_role": "укрепления, укрытия и броня",
        "en_line": "Brass-bright bulwarks: raises cover mid-fight, mends turrets and walls, and anchors the line.",
        "ru_line": "Латунные твердыни: возводит укрытия в бою, чинит турели и стены, держит строй.",
        "cast_prefix": "MO_Earth_Cast_", "hit_fx": "MO_Earth_StoneWall", "bolt_fx": "MO_Earth_StoneBullet_Hit",
        "paths": ["Bulwark", "Mason", "Aegis"],
        "spells": [
            ("Barricade", "field barricade", "Полевая баррикада", "Bulwark", "Novice", "Cell", "Line", "Anyone", 22,
             "Raises a temporary conjured wall line across choke points.",
             "Возводит временную каменную стену для перекрытия проходов.",
             '<li Class="ManaOdyssey.SpellEffect_Wall"><shape>Line</shape><thing>MO_Earth_ConjuredWall</thing><duration>45</duration></li>',
             [("Duration", 10)]),
            ("SwornArmor", "bulwark plating", "Панцирь твердыни", "Aegis", "Novice", "Pawn", "Thing", "Allies", 18,
             "Coats an ally in translucent golden armor plates.",
             "Покрывает союзника полупрозрачными золотистыми бронепластинами.",
             '<li Class="ManaOdyssey.SpellEffect_Hediff"><hediff>MOC_SwornShield</hediff><duration>45</duration><byLevel>true</byLevel></li>',
             [("Ward", 10)]),
            ("FieldRepair", "arcane mending", "Полевая починка", "Mason", "Adept", "Cell", "Point", "Anyone", 20,
             "Swiftly repairs damaged walls, turrets, mechs, and nearby gear.",
             "Быстро чинит повреждённые стены, турели, мехов и снаряжение.",
             '<li Class="ManaOdyssey.SpellEffect_Repair"><radius>4.5</radius><amount>180</amount><buildings>true</buildings><mechs>true</mechs><items>true</items></li>',
             [("Area", 10)]),
            ("ShockBrace", "shockwave brace", "Отталкивающий удар", "Bulwark", "Adept", "Cell", "Point", "Anyone", 18,
             "Pushes melee breachers back from defenders and staggers them.",
             "Отбрасывает штурмовиков от позиций обороны и оглушает их.",
             '<li Class="ManaOdyssey.SpellEffect_Knockback"><flyer>MO_SpellShove</flyer><toward>Out</toward><radius>5</radius><distance>5</distance><wallStun>1.5</wallStun></li>',
             [("Knockback", 15)]),
            ("FortifyPlate", "fortify masonry", "Укрепление кладки", "Mason", "Expert", "Cell", "Point", "Anyone", 22,
             "Reinforces nearby structures with temporary shielding points.",
             "Усиливает ближайшие постройки защитным полем прочности.",
             '<li Class="ManaOdyssey.SpellEffect_Fortify"><radius>4.5</radius><points>350</points><duration>900</duration></li>',
             [("Ward", 15)]),
            ("ShelterRoom", "instant shelter", "Мгновенное укрытие", "Mason", "Saint", "Cell", "Point", "Anyone", 20,
             "Raises a roofed stone bunker around the target spot.",
             "Возводит каменное укрытие с крышей вокруг указанной точки.",
             '<li Class="ManaOdyssey.SpellEffect_Wall"><shape>Room</shape><radius>2</radius><thing>MO_Earth_ShelterWall</thing><roof>true</roof><duration>1200</duration></li>',
             [("Duration", 15)]),
            ("PhalanxAegis", "phalanx aegis", "Эгида фаланги", "Aegis", "King", "Self", "Self", "Anyone", 0,
             "Wraps every nearby colonist in armored sworn shields.",
             "Окутывает всех ближайших союзников мощными щитами твердыни.",
             '<li Class="ManaOdyssey.SpellEffect_Hediff"><at>Caster</at><hediff>MOC_SwornShield</hediff><duration>70</duration><byLevel>true</byLevel><radius>10</radius></li>',
             [("MaxMana", 15)]),
            ("IronDome", "sanctuary dome", "Купол бастиона", "Bulwark", "Emperor", "Cell", "Point", "Anyone", 24,
             "Projects an intercepting mana dome while mending everything inside.",
             "Создаёт непроницаемый купол и восстанавливает постройки внутри.",
             '<li Class="ManaOdyssey.SpellEffect_Dome"><thing>MO_ManaDome</thing><radius>8.5</radius><duration>45</duration></li><li Class="ManaOdyssey.SpellEffect_Repair"><radius>8.5</radius><amount>400</amount><buildings>true</buildings><mechs>true</mechs></li>',
             [("Area", 15)]),
            ("CitadelImperium", "citadel imperium", "Цитадель империя", "Aegis", "God", "Self", "Self", "Anyone", 0,
             "Transforms the colony line into an unbreakable bastion with full armor shields, repairs, and unity buffs.",
             "Превращает позиции колонии в неприступную цитадель со щитами, починкой и боевым подъёмом.",
             '<li Class="ManaOdyssey.SpellEffect_Hediff"><at>Caster</at><hediff>MOC_SwornShield</hediff><duration>90</duration><radius>18</radius></li><li Class="ManaOdyssey.SpellEffect_Fortify"><at>Caster</at><radius>16</radius><points>600</points><duration>1500</duration></li><li Class="ManaOdyssey.SpellEffect_Repair"><at>Caster</at><radius>16</radius><amount>600</amount><buildings>true</buildings><mechs>true</mechs></li>',
             [("Ward", 25)]),
        ]
    },
    {
        "key": "Alchemy", "kind": "Secondary", "color": "#74D14C", "weight": 3.0,
        "en_name": "Alchemy", "ru_name": "Алхимия",
        "en_role": "flasks, healing mists & transmutation", "ru_role": "склянки, зелья и трансмутация",
        "en_line": "Emerald crucibles: purges toxins, accelerates crops, brews battle salves, and turns stone to silver.",
        "ru_line": "Изумрудные тигли: очищают яды, ускоряют урожай, исцеляют отряд и превращают камень в серебро.",
        "cast_prefix": "MO_Wood_Cast_", "hit_fx": "MO_Wood_HealingSap", "bolt_fx": "MO_Wood_SeedPod_Burst",
        "paths": ["Reagent", "Salve", "Transmute"],
        "spells": [
            ("PurgeGas", "cleansing breeze", "Очищающий пары", "Salve", "Novice", "Cell", "Point", "Anyone", 20,
             "Disperses toxic smoke, rot stink, and chemical gases instantly.",
             "Мгновенно рассеивает токсичный газ, дым и гнилостный туман.",
             '<li Class="ManaOdyssey.SpellEffect_ClearGas"><radius>7</radius></li>',
             [("Area", 10)]),
            ("AcidVial", "corrosive flask", "Едкая склянка", "Reagent", "Novice", "Cell", "Point", "Anyone", 22,
             "Hurls a bubbling green flask that weakens armor and staggers foes.",
             "Бросает кипящую склянку, разъедающую броню и оглушающую врагов.",
             '<li Class="ManaOdyssey.SpellEffect_Burst"><radius>2.8</radius><damage>14</damage><armorPenetration>0.55</armorPenetration><damageDef>Burn</damageDef><stun>1</stun></li>',
             [("Damage", 10)]),
            ("SalveCloud", "mending salve mist", "Целительный аэрозоль", "Salve", "Adept", "Cell", "Point", "Anyone", 20,
             "Sprays herbal essence that tends wounds and reduces blood loss.",
             "Распыляет травяную эссенцию, перевязывая раны и останавливая кровотечение.",
             '<li Class="ManaOdyssey.SpellEffect_Heal"><radius>4.5</radius><amount>18</amount><tend>true</tend><tendQuality>0.85</tendQuality><bloodLoss>0.25</bloodLoss></li>',
             [("Healing", 15)]),
            ("CropCatalyst", "growth catalyst", "Катализатор роста", "Transmute", "Adept", "Cell", "Point", "Anyone", 20,
             "Accelerates crop maturity across an entire field.",
             "Резко ускоряет созревание посевов на целом поле.",
             '<li Class="ManaOdyssey.SpellEffect_Grow"><radius>7</radius><days>2.5</days></li>',
             [("Area", 12)]),
            ("PreserveSpoils", "amber preservative", "Янтарная консервация", "Transmute", "Expert", "Cell", "Point", "Anyone", 18,
             "Coats perishable food and organs against rotting.",
             "Покрывает пищу и запасы невидимым слоем, останавливающим порчу.",
             '<li Class="ManaOdyssey.SpellEffect_Preserve"><radius>6</radius><duration>3600</duration></li>',
             [("Duration", 15)]),
            ("StoneToSilver", "transmute silver", "Трансмутация в серебро", "Transmute", "Saint", "Cell", "Point", "Anyone", 18,
             "Converts nearby stone chunks into gleaming silver ore!",
             "Превращает каменные глыбы поблизости в чистое серебро!",
             '<li Class="ManaOdysseyConcordance.SpellEffect_TransmuteSilver"><radius>5</radius><countPerChunk>30</countPerChunk></li>',
             [("Cost", -12)]),
            ("PanaceaVapors", "panacea mist", "Туман панацеи", "Salve", "King", "Self", "Self", "Anyone", 0,
             "Bathes nearby colonists in restorative vapors, healing heavy wounds and refreshing mood.",
             "Окутывает союзников целебным паром, залечивающим тяжёлые раны и поднимающим дух.",
             '<li Class="ManaOdyssey.SpellEffect_Heal"><at>Caster</at><radius>10</radius><amount>45</amount><tend>true</tend><tendQuality>1.0</tendQuality><bloodLoss>0.6</bloodLoss></li><li Class="ManaOdysseyConcordance.SpellEffect_LucidRefresh"><at>Caster</at><radius>10</radius><restGain>0.25</restGain><joyGain>0.25</joyGain></li>',
             [("Healing", 20)]),
            ("PhilosopherBounty", "philosopher's catalyst", "Катализатор философа", "Transmute", "God", "Cell", "Point", "Anyone", 22,
             "Peak alchemy: transmutes chunks to silver, fully heals nearby allies, and clears every gas on site.",
             "Вершина алхимии: обращает камни в серебро, исцеляет союзников и очищает воздух.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_TransmuteSilver"><radius>12</radius><countPerChunk>55</countPerChunk></li><li Class="ManaOdyssey.SpellEffect_Heal"><at>Caster</at><radius>16</radius><amount>80</amount><tend>true</tend><tendQuality>1.2</tendQuality><bloodLoss>0.9</bloodLoss></li><li Class="ManaOdyssey.SpellEffect_ClearGas"><at>Caster</at><radius>18</radius></li>',
             [("Area", 20)]),
        ]
    },
    {
        "key": "Gravity", "kind": "Secondary", "color": "#7B68EE", "weight": 2.8,
        "en_name": "Gravity", "ru_name": "Гравитация",
        "en_role": "vortexes, pinning & levitation", "ru_role": "воронки, прижим и левитация",
        "en_line": "Indigo wells: pulls scattered squads together, pins snipers, and levitates threats helplessly.",
        "ru_line": "Индиго-колодцы: стягивают разрозненные отряды в одну точку, прижимают стрелков и поднимают врагов в воздух.",
        "cast_prefix": "MO_Star_Cast_", "hit_fx": "MO_Dark_BlackVortex", "bolt_fx": "MO_Star_Stardust_Hit",
        "paths": ["Well", "Float", "Horizon"],
        "spells": [
            ("HeavyStep", "heavy step", "Тяжёлая поступь", "Well", "Novice", "Pawn", "Thing", "Enemies", 24,
             "Increases a foe's weight threefold, ruining accuracy and speed.",
             "Утроенный вес прижимает врага к земле, ломая скорость и точность.",
             '<li Class="ManaOdyssey.SpellEffect_Hediff"><hediff>MOC_HeavyField</hediff><duration>25</duration><byLevel>true</byLevel></li>',
             [("Duration", 10)]),
            ("ZeroGLift", "zero-G lift", "Невесомость", "Float", "Adept", "Pawn", "Thing", "Enemies", 24,
             "Suspends a target helplessly off the ground.",
             "Подвешивает цель в воздухе, лишая опоры и точности.",
             '<li Class="ManaOdyssey.SpellEffect_Hediff"><hediff>MOC_ZeroG</hediff><duration>18</duration><byLevel>true</byLevel></li><li Class="ManaOdysseyConcordance.SpellEffect_GravityPull"><radius>1.5</radius><strength>-1.5</strength><stunSeconds>1.5</stunSeconds></li>',
             [("Range", 10)]),
            ("PullVortex", "gravity vortex", "Гравитационная воронка", "Well", "Adept", "Cell", "Point", "Anyone", 26,
             "Yanks scattered hostiles into one tight clump and staggers them.",
             "Стягивает разбросанных врагов в плотную кучу и сбивает их с толку.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_GravityPull"><radius>7.5</radius><strength>5.5</strength><stunSeconds>1.6</stunSeconds></li>',
             [("Area", 12)]),
            ("RepulseWave", "repulse wave", "Волна отталкивания", "Float", "Expert", "Self", "Self", "Anyone", 0,
             "Flings all surrounding hostiles away with crushing force.",
             "Отшвыривает всех окружающих врагов мощным импульсом.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_GravityPull"><at>Caster</at><radius>8</radius><strength>-7.0</strength><stunSeconds>2.0</stunSeconds></li>',
             [("Knockback", 15)]),
            ("CrushWell", "crushing well", "Давящий колодец", "Well", "Saint", "Cell", "Point", "Anyone", 26,
             "Pulls foes inward and slams them under brutal pressure.",
             "Втягивает врагов внутрь и обрушивает на них колоссальное давление.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_GravityPull"><radius>9</radius><strength>7</strength><stunSeconds>2.2</stunSeconds><applyZeroG>true</applyZeroG></li><li Class="ManaOdyssey.SpellEffect_Burst"><radius>4.5</radius><damage>28</damage><damageDef>Blunt</damageDef><armorPenetration>0.4</armorPenetration><stun>2</stun></li>',
             [("Damage", 15)]),
            ("FloatEscape", "featherfall step", "Прыжок невесомости", "Float", "King", "Cell", "Point", "Anyone", 22,
             "Leaps lightly to any clear spot while leaving foes levitating behind.",
             "Лёгкий прыжок в безопасное место с левитацией оставшихся врагов.",
             '<li Class="ManaOdyssey.SpellEffect_Leap"><flyer>MO_SpellShove</flyer></li><li Class="ManaOdysseyConcordance.SpellEffect_GravityPull"><at>Caster</at><radius>6</radius><strength>-4</strength><applyZeroG>true</applyZeroG></li>',
             [("Range", 15)]),
            ("EventHorizon", "event horizon", "Горизонт событий", "Horizon", "Emperor", "Cell", "Point", "Anyone", 30,
             "Opens a devastating gravity singularity pulling enemies across half the field into zero-G suspension.",
             "Открывает сингулярность, затягивающую врагов с половины поля в беспомощную невесомость.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_GravityPull"><radius>13</radius><strength>10</strength><stunSeconds>3.5</stunSeconds><applyZeroG>true</applyZeroG></li><li Class="ManaOdyssey.SpellEffect_Burst"><radius>6.5</radius><damage>48</damage><damageDef>Blunt</damageDef><armorPenetration>0.6</armorPenetration><stun>3</stun></li>',
             [("Area", 18)]),
            ("StellarCollapse", "orbital collapse", "Орбитальный коллапс", "Horizon", "God", "Cell", "Point", "Anyone", 34,
             "Bends gravity completely across a massive zone, flattening foes and disabling resistance.",
             "Искажает гравитацию над огромной зоной, прибивая врагов к земле и ломая сопротивление.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_GravityPull"><radius>18</radius><strength>13</strength><stunSeconds>4.5</stunSeconds><applyZeroG>true</applyZeroG></li><li Class="ManaOdysseyConcordance.SpellEffect_NonLethalSedate"><radius>14</radius><severity>0.75</severity><stunSeconds>3.0</stunSeconds></li>',
             [("Area", 22)]),
        ]
    },
    {
        "key": "Mirage", "kind": "Secondary", "color": "#E392D8", "weight": 2.8,
        "en_name": "Mirage", "ru_name": "Мираж",
        "en_role": "decoys, swaps & invisibility", "ru_role": "двойники, обмен и скрытность",
        "en_line": "Opalescent veils: blinds assailants, conjures distracting decoys, swaps positions, and hides squads.",
        "ru_line": "Опаловые покровы: ослепляют врагов, создают двойников, меняют местами и скрывают весь отряд.",
        "cast_prefix": "MO_Cloud_Cast_", "hit_fx": "MO_Cloud_FogBank", "bolt_fx": "MO_Cloud_CloudShot_Hit",
        "paths": ["Veil", "Phantom", "Trick"],
        "spells": [
            ("DazzleFlash", "prismatic dazzle", "Призматическая вспышка", "Veil", "Novice", "Cell", "Point", "Anyone", 24,
             "Blinds nearby hostiles with shimmering afterimages.",
             "Ослепляет врагов мерцающими бликами и сбивает прицел.",
             '<li Class="ManaOdyssey.SpellEffect_Hediff"><hediff>MOC_Dazzled</hediff><duration>12</duration><radius>0</radius></li><li Class="ManaOdyssey.SpellEffect_Smoke"><radius>3.5</radius></li>',
             [("Duration", 10)]),
            ("MirrorShroud", "mirage shroud", "Покров миража", "Veil", "Adept", "Pawn", "Thing", "Allies", 18,
             "Turns an ally translucent and invisible to enemy targeting.",
             "Окутывает союзника невидимой оптической завесой.",
             '<li Class="ManaOdyssey.SpellEffect_Hediff"><hediff>MOC_MirageShroud</hediff><duration>28</duration><byLevel>true</byLevel></li>',
             [("Duration", 12)]),
            ("PhantomDecoy", "phantom decoy", "Фантомный двойник", "Phantom", "Adept", "Cell", "Point", "Anyone", 22,
             "Spawns a shimmering mirage double that bursts into a dazzling stun flash.",
             "Создаёт светящегося двойника, взрывающегося ослепительной вспышкой.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_SpawnDecoy"><durationSeconds>15</durationSeconds></li>',
             [("Duration", 12)]),
            ("TrickSwap", "mirage swap", "Обмен отражений", "Trick", "Expert", "Pawn", "Thing", "Anyone", 24,
             "Instantly swaps places with any pawn in range, dazzling hostile targets.",
             "Мгновенно меняет мага местами с целью, ослепляя врага.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_SwapPositions"><dizzyTarget>true</dizzyTarget></li>',
             [("Range", 12)]),
            ("FogRetreat", "veil of smoke", "Дымовой отход", "Veil", "Saint", "Self", "Self", "Anyone", 0,
             "Covers allies in smoke and grants brief invisibility to escape danger.",
             "Накрывает отряд дымом и дарит невидимость для безопасного отхода.",
             '<li Class="ManaOdyssey.SpellEffect_Smoke"><at>Caster</at><radius>6</radius></li><li Class="ManaOdyssey.SpellEffect_Hediff"><at>Caster</at><hediff>MOC_MirageShroud</hediff><duration>22</duration><radius>8</radius></li>',
             [("Area", 15)]),
            ("HallucinationMist", "hallucination mist", "Туман галлюцинаций", "Phantom", "King", "Cell", "Point", "Anyone", 26,
             "Spawns decoys and disorients every enemy inside the mist.",
             "Создаёт фантомов и полностью дезориентирует врагов в облаке.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_SpawnDecoy"><durationSeconds>20</durationSeconds></li><li Class="ManaOdysseyConcordance.SpellEffect_NonLethalSedate"><radius>7</radius><severity>0.55</severity><stunSeconds>2.5</stunSeconds></li>',
             [("Duration", 15)]),
            ("ShatteredVeil", "shattered veil", "Разбитый покров", "Trick", "Emperor", "Cell", "Point", "Anyone", 28,
             "Detonates dazzling mirrors across enemies while cloaking allies.",
             "Взрывает зеркальные осколки среди врагов и скрывает союзников.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_SpawnDecoy"><durationSeconds>12</durationSeconds></li><li Class="ManaOdysseyConcordance.SpellEffect_MassPacify"><radius>9</radius><hostileSedate>0.65</hostileSedate></li>',
             [("Area", 15)]),
            ("GrandMasquerade", "grand masquerade", "Великий маскарад", "Phantom", "God", "Self", "Self", "Anyone", 0,
             "Cloaks the whole colony squad in mirage shrouds while spawning blinding decoys!",
             "Делает весь отряд невидимым и усыпает поле боя ослепляющими фантомами.",
             '<li Class="ManaOdyssey.SpellEffect_Hediff"><at>Caster</at><hediff>MOC_MirageShroud</hediff><duration>45</duration><radius>22</radius></li><li Class="ManaOdysseyConcordance.SpellEffect_SpawnDecoy"><durationSeconds>25</durationSeconds></li>',
             [("Duration", 25)]),
        ]
    },
    {
        "key": "Runes", "kind": "Secondary", "color": "#F2B84B", "weight": 3.0,
        "en_name": "Runes", "ru_name": "Руны",
        "en_role": "traps, buffs & chain detonation", "ru_role": "руны-ловушки, зачарование и подрыв",
        "en_line": "Amber glyphs: traps corridors, empowers weapons, drains casters, and detonates entire arrays at once.",
        "ru_line": "Янтарные глифы: минируют коридоры, усиливают оружие, осушают магов и подрываются цепной реакцией.",
        "cast_prefix": "MO_Light_Cast_", "hit_fx": "MO_Mana_Seal", "bolt_fx": "MO_Light_RadiantLance_Hit",
        "paths": ["Trap", "Smith", "Array"],
        "spells": [
            ("StunGlyph", "inscribe stun glyph", "Руна оглушения", "Trap", "Novice", "Cell", "Point", "Anyone", 22,
             "Carves a proximity glyph that stuns approaching enemies.",
             "Наносит на пол руну, оглушающую подошедших врагов.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_InscribeRune"><runeDef>MOC_Rune_Stun</runeDef><durationSeconds>360</durationSeconds></li>',
             [("Cooldown", -8)]),
            ("EmpowerBlade", "empower weapon", "Зачарование оружия", "Smith", "Novice", "Pawn", "Thing", "Allies", 18,
             "Inscribes amber runes onto an ally's weapon, boosting accuracy, AP, and repairing wear.",
             "Зачаровывает оружие союзника, усиливая точность, пробитие и слегка чиня его.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_WeaponEmpower"><durationSeconds>75</durationSeconds><repairAmount>30</repairAmount></li>',
             [("Duration", 12)]),
            ("DrainGlyph", "inscribe drain glyph", "Руна истощения", "Trap", "Adept", "Cell", "Point", "Anyone", 22,
             "Carves a glyph that drains hostile mana and silences enemy casters.",
             "Наносит руну, осушающую ману и накладывающую немоту на вражеских магов.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_InscribeRune"><runeDef>MOC_Rune_Drain</runeDef><durationSeconds>360</durationSeconds></li>',
             [("Cooldown", -10)]),
            ("SealRecall", "scribe's recall", "Якорь писца", "Array", "Expert", "Cell", "Point", "Anyone", 22,
             "Places an arcane recall anchor for swift repositioning.",
             "Устанавливает рунический якорь возврата для быстрого манёвра.",
             '<li Class="ManaOdyssey.SpellEffect_Recall"><thing>MO_ManaAnchor</thing><duration>600</duration></li>',
             [("Duration", 15)]),
            ("DetonateAll", "detonate sigils", "Детонация печатей", "Trap", "Expert", "Self", "Self", "Anyone", 0,
             "Triggers every active Concordance glyph across the battlefield at once!",
             "Мгновенно активирует все активные руны-ловушки на поле боя!",
             '<li Class="ManaOdysseyConcordance.SpellEffect_DetonateRunes"><at>Caster</at><mapWideRadius>45</mapWideRadius></li>',
             [("Area", 15)]),
            ("ForgeAura", "runic armory", "Руническая оружейня", "Smith", "Saint", "Self", "Self", "Anyone", 0,
             "Empowers and repairs the gear of every nearby colonist simultaneously.",
             "Одновременно зачаровывает и чинит оружие всего ближайшего отряда.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_WeaponEmpower"><at>Caster</at><radius>9</radius><durationSeconds>90</durationSeconds><repairAmount>50</repairAmount></li>',
             [("Duration", 18)]),
            ("RuneSealWall", "seal chamber", "Запирающая печать", "Array", "King", "Cell", "Point", "Anyone", 20,
             "Seals a passage with an enduring warded barrier.",
             "Запечатывает проход долговечным руническим барьером.",
             '<li Class="ManaOdyssey.SpellEffect_Seal"><thing>MO_ManaSeal</thing><duration>90</duration></li>',
             [("Duration", 20)]),
            ("GrandArray", "grand grimoire array", "Великий круг гримуара", "Array", "God", "Self", "Self", "Anyone", 0,
             "Inscribes an army-wide enhancement array while detonating traps and repairing gear!",
             "Начертает великий круг: зачаровывает и чинит отряд, одновременно подрывая все ловушки!",
             '<li Class="ManaOdysseyConcordance.SpellEffect_WeaponEmpower"><at>Caster</at><radius>20</radius><durationSeconds>120</durationSeconds><repairAmount>90</repairAmount></li><li Class="ManaOdysseyConcordance.SpellEffect_DetonateRunes"><at>Caster</at><mapWideRadius>65</mapWideRadius></li><li Class="ManaOdyssey.SpellEffect_Hediff"><at>Caster</at><hediff>MOC_SwornShield</hediff><duration>60</duration><radius>18</radius></li>',
             [("Area", 20)]),
        ]
    },
    {
        "key": "Tether", "kind": "Secondary", "color": "#4DB8FF", "weight": 2.8,
        "en_name": "Tether", "ru_name": "Нити",
        "en_role": "lifelinks, mana transfer & rescue", "ru_role": "связи жизни, передача маны и спасение",
        "en_line": "Cyan threads: shares damage safely, pumps mana to allies, rescues downed friends, and drains foes.",
        "ru_line": "Голубые нити: перераспределяют урон, передают ману союзникам, спасают раненых и осушают врагов.",
        "cast_prefix": "MO_Mana_Cast_", "hit_fx": "MO_Lightning_ChainLightning_Jump", "bolt_fx": "MO_Mana_Bolt",
        "paths": ["Link", "Conduit", "Loom"],
        "spells": [
            ("ManaGift", "mana conduit", "Передача маны", "Conduit", "Novice", "Pawn", "Thing", "Allies", 20,
             "Channels mana straight into an allied mage's reserve.",
             "Передаёт запас маны напрямую союзному магу.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_ManaTransfer"><amount>65</amount></li>',
             [("MaxMana", 12)]),
            ("Lifelink", "lifelink thread", "Нить жизни", "Link", "Novice", "Pawn", "Thing", "Allies", 22,
             "Binds an ally to the caster, absorbing 45% of incoming damage with mana.",
             "Связывает союзника с магом, переводя 45% входящего урона в ману.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_Lifelink"><durationSeconds>50</durationSeconds><shareFraction>0.45</shareFraction></li>',
             [("Duration", 10)]),
            ("SiphonThread", "mana siphon", "Осушение нити", "Conduit", "Adept", "Pawn", "Thing", "Enemies", 24,
             "Drains mana out of a hostile mage and weakens their focus.",
             "Вытягивает ману из вражеского мага и ослабляет его концентрацию.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_ManaTransfer"><amount>75</amount><siphonFromEnemy>true</siphonFromEnemy></li>',
             [("Range", 10)]),
            ("RescueReel", "rescue reel", "Спасательная нить", "Loom", "Expert", "Cell", "Point", "Anyone", 26,
             "Snatches downed allies and loose supplies instantly to the caster's feet.",
             "Мгновенно подтягивает раненых союзников и ценные припасы прямо к магу.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_PocketGather"><radius>10</radius><gatherItems>true</gatherItems><gatherDownedAllies>true</gatherDownedAllies></li>',
             [("Range", 12)]),
            ("HarmonicChain", "harmonic shock", "Гармонический импульс", "Link", "Saint", "Pawn", "Thing", "Enemies", 24,
             "Jumps a non-lethal stunning pulse across tightly linked foes.",
             "Перепрыгивающий нелетальный импульс оглушает целую группу врагов.",
             '<li Class="ManaOdyssey.SpellEffect_Chain"><damage>12</damage><damageDef>Stun</damageDef><jumps>5</jumps><range>6</range><stun>2.4</stun></li>',
             [("Count", 1)]),
            ("SquadConduit", "squad conduit", "Канал отряда", "Conduit", "King", "Self", "Self", "Anyone", 0,
             "Broadcasts mana regeneration across all nearby allied mages.",
             "Перераспределяет ману сразу всем ближайшим союзным магам.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_ManaTransfer"><at>Caster</at><radius>12</radius><amount>90</amount></li>',
             [("Regen", 15)]),
            ("AegisWeb", "web of concord", "Паутина согласия", "Loom", "Emperor", "Self", "Self", "Anyone", 0,
             "Links every nearby colonist under shared lifelink protection.",
             "Связывает весь ближайший отряд общей защитной сетью жизни.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_Lifelink"><at>Caster</at><radius>12</radius><durationSeconds>70</durationSeconds><shareFraction>0.55</shareFraction></li>',
             [("Duration", 20)]),
            ("Worldloom", "worldloom", "Мировой ткацкий станок", "Loom", "God", "Self", "Self", "Anyone", 0,
             "Binds the whole colony: restores mana, links all damage, and lifts unity across everyone nearby.",
             "Объединяет колонию нитями: заливает ману, распределяет урон и вдохновляет каждого.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_Lifelink"><at>Caster</at><radius>22</radius><durationSeconds>95</durationSeconds><shareFraction>0.60</shareFraction></li><li Class="ManaOdysseyConcordance.SpellEffect_ManaTransfer"><at>Caster</at><radius>22</radius><amount>140</amount></li><li Class="ManaOdyssey.SpellEffect_Hediff"><at>Caster</at><hediff>MOC_BannerUnity</hediff><duration>75</duration><radius>22</radius></li>',
             [("Area", 20)]),
        ]
    },
    {
        "key": "Dream", "kind": "Primordial", "color": "#9B72FF", "weight": 0.28,
        "en_name": "Dream", "ru_name": "Сон",
        "en_role": "slumber, rest & lucid mind", "ru_role": "сон, отдых и ясность разума",
        "en_line": "Primordial twilight: replaces fatigue with sunlit bliss and folds entire raids into painless sleep.",
        "ru_line": "Изначальные сумерки: смывают усталость, дарят ясное блаженство и погружают целые отряды в безболезненный сон.",
        "cast_prefix": "MO_Dark_Cast_", "hit_fx": "MO_Wood_SlumberBloom", "bolt_fx": "MO_Dark_DarkEmber_Hit",
        "paths": ["Slumber", "Lucid", "Reverie"],
        "spells": [
            ("Lullaby", "soft lullaby", "Тихая колыбельная", "Slumber", "Novice", "Pawn", "Thing", "Enemies", 24,
             "Coaxes a single foe into gentle painless drowsiness.",
             "Мягко усыпляет одного врага без боли и ран.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_NonLethalSedate"><severity>0.55</severity><stunSeconds>1.5</stunSeconds></li>',
             [("Duration", 10)]),
            ("LucidSpark", "lucid refresh", "Ясное пробуждение", "Lucid", "Adept", "Pawn", "Thing", "Allies", 20,
             "Restores Rest and Recreation immediately while lifting spirits.",
             "Мгновенно восстанавливает бодрость, досуг и настроение союзника.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_LucidRefresh"><restGain>0.55</restGain><joyGain>0.45</joyGain></li>',
             [("MaxMana", 12)]),
            ("EraseWorry", "soothe memories", "Стирание тревог", "Lucid", "Expert", "Pawn", "Thing", "Allies", 18,
             "Calms mental breaks and clears lingering dread.",
             "Прерывает нервный срыв и дарует безмятежность.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_MassPacify"><radius>4.5</radius><sedateHostiles>false</sedateHostiles></li>',
             [("Regen", 12)]),
            ("NightmarePulse", "nightmare veil", "Кошмарная завеса", "Slumber", "Saint", "Cell", "Point", "Anyone", 26,
             "Overwhelms hostiles with disorienting phantoms and sudden slumber.",
             "Обрушивает на врагов кошмары, усыпляя и оглушая их.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_NonLethalSedate"><radius>6.5</radius><severity>0.72</severity><stunSeconds>2.5</stunSeconds></li><li Class="ManaOdyssey.SpellEffect_Hediff"><hediff>MOC_Dazzled</hediff><duration>12</duration><radius>0</radius></li>',
             [("Area", 15)]),
            ("SlumberTide", "slumber tide", "Прилив сна", "Reverie", "King", "Cell", "Point", "Anyone", 26,
             "Tends wounded allies softly while lulling enemies to sleep.",
             "Залечивает раны союзников и одновременно погружает врагов в сон.",
             '<li Class="ManaOdyssey.SpellEffect_Heal"><at>Caster</at><radius>9</radius><amount>32</amount><tend>true</tend><tendQuality>0.95</tendQuality></li><li Class="ManaOdysseyConcordance.SpellEffect_NonLethalSedate"><radius>8.5</radius><severity>0.80</severity><stunSeconds>2.0</stunSeconds></li>',
             [("Healing", 15)]),
            ("DreamBanquet", "dream banquet", "Пир грёз", "Lucid", "Emperor", "Self", "Self", "Anyone", 0,
             "Refreshes Rest, Joy, and Mood for the entire nearby colony!",
             "Восстанавливает сон, досуг и радость сразу всему отряду поблизости!",
             '<li Class="ManaOdysseyConcordance.SpellEffect_LucidRefresh"><at>Caster</at><radius>18</radius><restGain>0.85</restGain><joyGain>0.80</joyGain></li>',
             [("Area", 20)]),
            ("EternalReverie", "eternal reverie", "Вечные грёзы", "Reverie", "God", "Self", "Self", "Anyone", 0,
             "Envelopes the entire sector in tranquil dreamscape: enemies sleep painlessly, colonists awaken rested and healed.",
             "Погружает весь сектор в мир грёз: враги засыпают без ран, а колонисты исцеляются и отдыхают.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_NonLethalSedate"><at>Caster</at><radius>24</radius><severity>0.96</severity><stunSeconds>3.5</stunSeconds><markCapture>true</markCapture></li><li Class="ManaOdysseyConcordance.SpellEffect_LucidRefresh"><at>Caster</at><radius>24</radius><restGain>1.0</restGain><joyGain>1.0</joyGain></li><li Class="ManaOdyssey.SpellEffect_Heal"><at>Caster</at><radius>24</radius><amount>50</amount><tend>true</tend><tendQuality>1.1</tendQuality></li>',
             [("Area", 25)]),
        ]
    },
    {
        "key": "Oath", "kind": "Primordial", "color": "#F5F0C4", "weight": 0.26,
        "en_name": "Oath", "ru_name": "Обет",
        "en_role": "mercy law, leadership & legal awakening", "ru_role": "обет милосердия, лидерство и законное пробуждение",
        "en_line": "Ivory-gold law: turns blows non-lethal, silences rulebreakers, and legally awakens worthy apprentices.",
        "ru_line": "Золотые законы: делают удары нелетальными, заставляют молчать нарушителей и законно пробуждают учеников.",
        "cast_prefix": "MO_Light_Cast_", "hit_fx": "MO_Light_BindingLight", "bolt_fx": "MO_Light_RadiantLance_Hit",
        "paths": ["Mercy", "Crown", "Induction"],
        "spells": [
            ("VowOfMercy", "vow of mercy", "Обет милосердия", "Mercy", "Novice", "Self", "Self", "Anyone", 0,
             "Converts the caster's damaging strikes into non-lethal anesthetic stuns.",
             "Превращает атаки мага в нелетальные оглушающие удары без убийств.",
             '<li Class="ManaOdyssey.SpellEffect_Hediff"><at>Caster</at><hediff>MOC_VowOfMercy</hediff><duration>60</duration><byLevel>true</byLevel></li>',
             [("Duration", 15)]),
            ("BannerUnity", "banner of unity", "Знамя единства", "Crown", "Adept", "Self", "Self", "Anyone", 0,
             "Rallies nearby colonists with faster speed, aim, and nerve.",
             "Вдохновляет ближайших союзников: скорость, меткость и стойкость духа.",
             '<li Class="ManaOdyssey.SpellEffect_Hediff"><at>Caster</at><hediff>MOC_BannerUnity</hediff><duration>55</duration><radius>10</radius></li>',
             [("Area", 12)]),
            ("TruceSilence", "seal of silence", "Печать молчания", "Mercy", "Expert", "Pawn", "Thing", "Enemies", 26,
             "Silences a hostile mage or agitator, crippling psychic sensitivity.",
             "Лишает врага голоса и резко снижает его чувствительность к мане.",
             '<li Class="ManaOdyssey.SpellEffect_Hediff"><hediff>MOC_TruceSilence</hediff><duration>28</duration><byLevel>true</byLevel></li>',
             [("Range", 12)]),
            ("CounterNull", "lawbreaker's purge", "Очищение нарушений", "Crown", "Saint", "Cell", "Point", "Anyone", 24,
             "Strips active curses and hostile magical buffs in a golden flash.",
             "Снимает проклятия и вражеские магические усиления золотой вспышкой.",
             '<li Class="ManaOdyssey.SpellEffect_Nullify"><radius>7</radius><curses>true</curses><buffs>true</buffs><flights>true</flights></li>',
             [("Area", 12)]),
            ("ApprenticeAwaken", "mentor's induction", "Посвящение ученика", "Induction", "King", "Pawn", "Thing", "Allies", 10,
             "LEGALLY awakens a non-mage colonist into a licensed mage with +2 bonus spell points and reduced Council heat!",
             "ЛЕГАЛЬНО пробуждает не-мага в лицензированного мага с +2 очками заклинаний и снижением розыска Совета!",
             '<li Class="ManaOdysseyConcordance.SpellEffect_ApprenticeAwaken"><bonusPoints>2</bonusPoints><heatReduction>0.30</heatReduction></li>',
             [("Cost", -15)]),
            ("TrialByLaw", "trial by law", "Суд закона", "Crown", "Emperor", "Cell", "Point", "Anyone", 26,
             "Strips weapons, binds, and silences hostiles breaking the peace.",
             "Разоружает, сковывает и лишает магии всех нарушителей порядка в зоне.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_NonLethalSedate"><radius>10</radius><severity>0.68</severity><disarm>true</disarm><markCapture>true</markCapture></li><li Class="ManaOdyssey.SpellEffect_Nullify"><radius>10</radius><buffs>true</buffs><flights>true</flights></li>',
             [("Area", 18)]),
            ("ConcordantMandate", "concordant mandate", "Мандат Конкорданса", "Induction", "God", "Self", "Self", "Anyone", 0,
             "Supreme decree: enforces non-lethal amnesty on foes, shields all colonists, and may legally awaken dormant potential.",
             "Высший указ: усыпляет врагов, щитует всех союзников и способен законно пробудить спящий дар.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_ConcordanceMandate"><at>Caster</at><radius>20</radius></li>',
             [("Area", 25)]),
        ]
    },
    {
        "key": "Rift", "kind": "Primordial", "color": "#D93870", "weight": 0.22,
        "en_name": "Rift", "ru_name": "Разлом",
        "en_role": "space tears, siphons & banishment", "ru_role": "разрывы пространства, вытягивание и изгнание",
        "en_line": "Crimson seams in reality: pocket-gathers loot, phases threats out of combat, and tears armor aside.",
        "ru_line": "Багровые трещины реальности: собирают добычу и раненых, изгоняют врагов из фазы и рвут любую броню.",
        "cast_prefix": "MO_Time_Cast_", "hit_fx": "MO_Mana_Gate", "bolt_fx": "MO_Time_SecondHand_Hit",
        "paths": ["Seam", "Void", "Gate"],
        "spells": [
            ("TearStep", "tear step", "Шаг разлома", "Gate", "Novice", "Cell", "Point", "Anyone", 22,
             "Rips open a short seam to blink swiftly to safety.",
             "Мгновенный скачок сквозь узкий разлом пространства.",
             '<li Class="ManaOdyssey.SpellEffect_Leap"><flyer>MO_SpellShove</flyer></li>',
             [("Cooldown", -10)]),
            ("PocketVault", "pocket gather", "Карманный сбор", "Gate", "Adept", "Cell", "Point", "Anyone", 26,
             "Teleports loose loot items and downed allies directly to the caster!",
             "Телепортирует добычу и раненых союзников прямо к ногам мага!",
             '<li Class="ManaOdysseyConcordance.SpellEffect_PocketGather"><radius>9</radius><gatherItems>true</gatherItems><gatherDownedAllies>true</gatherDownedAllies></li>',
             [("Range", 12)]),
            ("SpatialRend", "spatial rend", "Разрыв пространства", "Seam", "Expert", "Pawn", "Thing", "Enemies", 24,
             "An armor-ignoring spatial shear that slashes right through shields.",
             "Пространственный разрез, игнорирующий броню и щиты.",
             '<li Class="ManaOdyssey.SpellEffect_Strike"><on>bolt</on><damage>28</damage><damageDef>Cut</damageDef><armorPenetration>0.95</armorPenetration><stun>1.2</stun></li>',
             [("Damage", 15)]),
            ("BreachSiphon", "breach siphon", "Разломное истощение", "Void", "Saint", "Pawn", "Thing", "Enemies", 26,
             "Rips raw mana straight from a hostile target back into the caster.",
             "Вырывает ману прямо из вражеского мага и заливает её в себя.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_ManaTransfer"><amount>120</amount><siphonFromEnemy>true</siphonFromEnemy></li>',
             [("MaxMana", 15)]),
            ("PhaseBanish", "phase banishment", "Фазовое изгнание", "Void", "King", "Pawn", "Thing", "Enemies", 28,
             "Shifts a dangerous threat half out of reality, neutralizing them briefly.",
             "Выбивает опасного врага из реальности, полностью парализуя его.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_BanishPhase"><durationSeconds>22</durationSeconds></li>',
             [("Duration", 15)]),
            ("WormholeGate", "wormhole gate", "Врата червоточины", "Gate", "Emperor", "Cell", "Point", "Anyone", 26,
             "Tears open a navigable arcane portal across the colony.",
             "Открывает двусторонние пространственные врата для быстрой переброски отряда.",
             '<li Class="ManaOdyssey.SpellEffect_Gate"><thing>MO_ManaGate</thing><duration>45</duration></li>',
             [("Duration", 20)]),
            ("SeamCataclysm", "cataclysm of the seam", "Катаклизм шва", "Seam", "God", "Cell", "Point", "Anyone", 34,
             "Rips open the fabric of space: banishes an entire enemy squad, nullifies projectiles, and warps stragglers.",
             "Разрывает ткань реальности: изгоняет отряд врагов из фазы, гасит снаряды и дезориентирует уцелевших.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_BanishPhase"><radius>14</radius><durationSeconds>26</durationSeconds></li><li Class="ManaOdyssey.SpellEffect_Nullify"><radius>16</radius><flights>true</flights><buffs>true</buffs></li><li Class="ManaOdyssey.SpellEffect_Burst"><radius>8</radius><damage>42</damage><damageDef>Cut</damageDef><armorPenetration>0.9</armorPenetration><stun>2.5</stun></li>',
             [("Area", 22)]),
        ]
    },
]


def esc(s: str) -> str:
    return sx.escape(str(s), {'"': "&quot;"})


def build_spell_xml(school):
    key = school["key"]
    lines = ['<?xml version="1.0" encoding="utf-8"?>', '<Defs>']
    ru_entries = []
    for idx, sp in enumerate(school["spells"]):
        (sname, en_label, ru_label, path, tier, target, aim, who, rng, en_desc, ru_desc, eff_xml, _pass) = sp
        def_name = f"MOC_Spell_{key}_{sname}"
        cast_fx = f"{school['cast_prefix']}{tier}"
        is_bolt = ("<on>bolt</on>" in eff_xml)
        steps = [f'      <li><fx>{cast_fx}</fx><id>cast</id></li>']
        flights_xml = ""
        if is_bolt:
            steps.append(f'      <li><fx>{school["bolt_fx"]}</fx><id>bolt</id><after>cast</after><to>Target</to><flight>0.35</flight></li>')
            steps.append(f'      <li><fx>{school["hit_fx"]}</fx><after>bolt</after><at>Target</at></li>')
            flights_xml = '\n      <flights><li><step>bolt</step><speed>28</speed></li></flights>'
        else:
            anchor = "Caster" if target == "Self" else "Target"
            steps.append(f'      <li><fx>{school["hit_fx"]}</fx><after>cast</after><at>{anchor}</at></li>')

        who_xml = f"\n      <who>{who}</who>" if aim == "Thing" else ""
        range_xml = f"\n    <range>{rng}</range>" if target != "Self" else ""

        lines.append(f"""
  <ManaOdyssey.SpellDef>
    <defName>{def_name}</defName>
    <label>{esc(en_label)}</label>
    <description>{esc(en_desc)}</description>
    <affinity>{key}</affinity>
    <path>{path}</path>
    <tier>{tier}</tier>
    <target>{target}</target>{range_xml}
    <steps>
{chr(10).join(steps)}
    </steps>
    <cast>
      <aim>{aim}</aim>{who_xml}
      <mana>{TIER_COSTS[tier]}</mana>
      <cooldown>{TIER_CDS[tier]}</cooldown>{flights_xml}
      <effects>
        {eff_xml}
      </effects>
    </cast>
  </ManaOdyssey.SpellDef>""")

        ru_entries.append(f"  <{def_name}.label>{esc(ru_label)}</{def_name}.label>")
        ru_entries.append(f"  <{def_name}.description>{esc(ru_desc)}</{def_name}.description>")
        generate_spell_icon(def_name, key, school["color"], TIERS.index(tier), idx)

    lines.append("</Defs>\n")
    out = ROOT / "Defs" / "Spells" / f"Spells_{key}.xml"
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text("\n".join(lines), encoding="utf-8")
    return ru_entries


def build_tree_xml(school):
    key = school["key"]
    paths = school["paths"]
    # Arrange 3 horizontal lanes: -320, 0, +320; strictly climbing Y (tierHeight = 560)
    tier_y = {
        "Novice": -240,
        "Adept": -840,
        "Expert": -1420,
        "Saint": -1980,
        "King": -2540,
        "Emperor": -3100,
        "God": -3620,
    }
    lane_x = {paths[0]: -320, paths[1]: 0, paths[2]: 320}

    nodes = []
    links = []
    last_in_lane = {p: "core" for p in paths}
    tier_slot_used = {}

    for i, sp in enumerate(school["spells"]):
        sname, en_label, _ru_label, path, tier, *_rest, pass_pair = sp
        nid = sname.lower()
        def_name = f"MOC_Spell_{key}_{sname}"
        x = lane_x.get(path, 0)
        y = tier_y[tier]
        # Avoid stacking two spells on identical (path, tier)
        k = (x, y)
        if k in tier_slot_used:
            x += 170 if tier_slot_used[k] % 2 == 1 else -170
        tier_slot_used[k] = tier_slot_used.get(k, 0) + 1
        if tier == "God":
            x = 0

        # Insert small passive before higher-tier spells to keep tree rich & readable
        prev = last_in_lane[path]
        if prev != "core":
            pid = f"p_{nid}"
            p_stat, p_val = pass_pair[0]
            px = x
            py = y + 230
            if py > -100:
                py = -100
            psize = "Notable" if tier in ("Saint", "King") else "Small"
            plabel = f"<label>{esc(path.lower() + ' focus')}</label>" if psize == "Notable" else ""
            nodes.append(
                f'      <li><id>{pid}</id><passive>{psize}</passive>{plabel}<path>{path}</path><pos>{px},{py}</pos>'
                f'<effects><li><stat>{p_stat}</stat><value>{p_val}</value></li></effects></li>'
            )
            links.append(f'      <li>{prev} {pid}</li>')
            links.append(f'      <li>{pid} {nid}</li>')
        else:
            links.append(f'      <li>core {nid}</li>')

        nodes.append(f'      <li><id>{nid}</id><spell>{def_name}</spell><pos>{x},{y}</pos></li>')
        last_in_lane[path] = nid

    # Add a central Keystone node near Emperor connected to the top God spell
    god_sp = [sp for sp in school["spells"] if sp[4] == "God"]
    if god_sp:
        god_id = god_sp[0][0].lower()
        kid = "ks_mastery"
        nodes.append(
            f'      <li><id>{kid}</id><passive>Keystone</passive><label>{esc(key.lower() + " concordance")}</label>'
            f'<path>{paths[1]}</path><pos>0,-3320</pos>'
            f'<effects><li><stat>Potency</stat><value>18</value></li><li><stat>Cost</stat><value>-10</value></li></effects></li>'
        )
        for p in paths:
            if last_in_lane[p] not in ("core", god_id):
                links.append(f'      <li>{last_in_lane[p]} {kid}</li>')
        links.append(f'      <li>{kid} {god_id}</li>')

    nav_xml = "\n".join(f"      <li>{p}</li>" for p in paths)
    xml = f"""<?xml version="1.0" encoding="utf-8"?>
<Defs>
  <ManaOdyssey.MagicTreeDef>
    <defName>MO_Tree_{key}</defName>
    <affinity>{key}</affinity>
    <tierHeight>560</tierHeight>
    <core>0,336</core>
    <nav>
{nav_xml}
    </nav>
    <nodes>
{chr(10).join(nodes)}
    </nodes>
    <links>
{chr(10).join(links)}
    </links>
  </ManaOdyssey.MagicTreeDef>
</Defs>
"""
    out = ROOT / "Defs" / "MagicTrees" / f"MagicTree_{key}.xml"
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(xml, encoding="utf-8")


def write_keyed():
    en = [
        '<?xml version="1.0" encoding="utf-8"?>',
        '<LanguageData>',
        '  <MOC_Settings_Category>MANA ODYSSEY: Concordance</MOC_Settings_Category>',
        '  <MOC_Settings_GrimoireScroll>Enable Grimoire column scrolling</MOC_Settings_GrimoireScroll>',
        '  <MOC_Settings_GrimoireScroll_Desc>Allows smooth mouse-wheel scrolling across the three affinity columns when more than 7 schools exist.</MOC_Settings_GrimoireScroll_Desc>',
        '  <MOC_Settings_ContrabandHood>Contraband hood reduces Council heat</MOC_Settings_ContrabandHood>',
        '  <MOC_Settings_ContrabandHood_Desc>Wearing the Contraband Veil-Hood mitigates Magic Council notoriety gain from illicit acts.</MOC_Settings_ContrabandHood_Desc>',
        '  <MOC_Settings_LegalDiscount>Full spell-point bonus on legal awakening</MOC_Settings_LegalDiscount>',
        '  <MOC_Settings_LegalDiscount_Desc>Grants full bonus spell points when awakening colonists via lawful Concordance rites.</MOC_Settings_LegalDiscount_Desc>',
        '  <MOC_Settings_StarMult>Illegal notoriety multiplier: {0}x</MOC_Settings_StarMult>',
        '  <MOC_Settings_SedatePower>Non-lethal sedation potency: {0}x</MOC_Settings_SedatePower>',
        '  <MOC_Settings_HoodFactor>Contraband hood star multiplier: {0}</MOC_Settings_HoodFactor>',
        '  <MOC_Settings_AbyssalDebtDays>Shadow contract payment interval: {0} days</MOC_Settings_AbyssalDebtDays>',
        '  <MOC_Msg_LegalAwakened>{PAWN} has legally awakened as a mage ({AFF}) with +{PTS} spell points.</MOC_Msg_LegalAwakened>',
        '  <MOC_Msg_IllegalAwakened>{PAWN} forcibly awakened ({AFF}) outside Council law!</MOC_Msg_IllegalAwakened>',
        '  <MOC_Msg_CoreLegalized>{PAWN}\'s mana core is now registered and legal with the Magic Council.</MOC_Msg_CoreLegalized>',
        '  <MOC_Msg_CaptureOrb>Capture orb released! Pacified {N} hostile target(s).</MOC_Msg_CaptureOrb>',
        '  <MOC_Msg_Restrained>{PAWN} has been non-lethally shackled and marked for capture.</MOC_Msg_Restrained>',
        '  <MOC_Msg_Evacuated>Teleported {N} downed/restrained pawn(s) to safety or prison beds.</MOC_Msg_Evacuated>',
        '  <MOC_Msg_DebtPaid>{PAWN} paid the Shadow Contract tribute in mana.</MOC_Msg_DebtPaid>',
        '  <MOC_Msg_DebtUnpaid>{PAWN} failed to pay the Shadow Contract tribute! Abyssal dread strikes.</MOC_Msg_DebtUnpaid>',
        '  <MOC_Msg_NoMageNearby>No colonist mage is standing within 10 cells.</MOC_Msg_NoMageNearby>',
        '  <MOC_Msg_CradleEmpty>Have a non-mage colonist lie in the Awakening Cradle first.</MOC_Msg_CradleEmpty>',
        '  <MOC_Msg_NeedCrystals>Requires {N} mana crystals in colony stockpiles.</MOC_Msg_NeedCrystals>',
        '  <MOC_Msg_CradleStarted>Lawful awakening ritual started for {PAWN}.</MOC_Msg_CradleStarted>',
        '  <MOC_Msg_NoCaptiveMage>Place a downed or captive mage within 6 cells of the Core Extractor.</MOC_Msg_NoCaptiveMage>',
        '  <MOC_Msg_CoreExtracted>Extracted {AFF} core shard from {VICTIM}! The Magic Council has taken notice.</MOC_Msg_CoreExtracted>',
        '  <MOC_Err_NoCore>This pawn cannot hold a mana core.</MOC_Err_NoCore>',
        '  <MOC_Err_NotMage>Only a mage can use this item.</MOC_Err_NotMage>',
        '  <MOC_Err_AlreadyLicensed>This mage\'s core is already legally registered.</MOC_Err_AlreadyLicensed>',
        '  <MOC_Err_AlreadyLicensedMage>Already an awakened mage.</MOC_Err_AlreadyLicensedMage>',
        '  <MOC_Council_LegalAwaken>Lawful awakening registered for {PAWN}</MOC_Council_LegalAwaken>',
        '  <MOC_Council_IllegalAwaken>Illegal awakening of {PAWN}</MOC_Council_IllegalAwaken>',
        '  <MOC_Council_Legalized>Core regularized for {PAWN}</MOC_Council_Legalized>',
        '  <MOC_Council_CoreExtracted>{PAWN} extracted a living core from {VICTIM}</MOC_Council_CoreExtracted>',
        '  <MOC_Council_VoidTether>{PAWN} ruptured a void tether ampoule</MOC_Council_VoidTether>',
        '  <MOC_Inspect_ShardEmpty>Empty core vessel</MOC_Inspect_ShardEmpty>',
        '  <MOC_Inspect_ShardAffinity>Stored affinity: {AFF} (from {VICTIM})</MOC_Inspect_ShardAffinity>',
        '  <MOC_Inspect_ManaBattery>Stored mana: {0} / {1}</MOC_Inspect_ManaBattery>',
        '  <MOC_Inspect_CradleIdle>Awakening cradle idle. Place a non-mage inside to begin.</MOC_Inspect_CradleIdle>',
        '  <MOC_Inspect_CradleActive>Awakening {PAWN}: {PCT}</MOC_Inspect_CradleActive>',
        '  <MOC_Gizmo_BatteryAbsorb>Absorb mana</MOC_Gizmo_BatteryAbsorb>',
        '  <MOC_Gizmo_BatteryAbsorb_Desc>Draw up to {0} mana into the nearest colonist mage.</MOC_Gizmo_BatteryAbsorb_Desc>',
        '  <MOC_Gizmo_BatteryStore>Store mana</MOC_Gizmo_BatteryStore>',
        '  <MOC_Gizmo_BatteryStore_Desc>Deposit up to {0} mana from the nearest colonist mage.</MOC_Gizmo_BatteryStore_Desc>',
        '  <MOC_Gizmo_CradleStart>Begin awakening</MOC_Gizmo_CradleStart>',
        '  <MOC_Gizmo_CradleStart_Desc>Consumes {0} mana crystals to safely and legally awaken the resting non-mage.</MOC_Gizmo_CradleStart_Desc>',
        '  <MOC_Gizmo_CradleCancel>Cancel ritual</MOC_Gizmo_CradleCancel>',
        '  <MOC_Gizmo_ExtractCore>Extract core (Illegal)</MOC_Gizmo_ExtractCore>',
        '  <MOC_Gizmo_ExtractCore_Desc>Rips the mana core from a nearby captive mage into a Stolen Core Shard (+{0} Council stars).</MOC_Gizmo_ExtractCore_Desc>',
    ]
    ru = [
        '<?xml version="1.0" encoding="utf-8"?>',
        '<LanguageData>',
        '  <MOC_Settings_Category>MANA ODYSSEY: Concordance</MOC_Settings_Category>',
        '  <MOC_Settings_GrimoireScroll>Прокрутка столбцов в Гримуаре</MOC_Settings_GrimoireScroll>',
        '  <MOC_Settings_GrimoireScroll_Desc>Плавная прокрутка колёсиком мыши по столбцам стихий, когда их больше семи.</MOC_Settings_GrimoireScroll_Desc>',
        '  <MOC_Settings_ContrabandHood>Капюшон контрабандиста снижает розыск</MOC_Settings_ContrabandHood>',
        '  <MOC_Settings_ContrabandHood_Desc>Ношение капюшона контрабандиста ослабляет прирост звёзд Совета Магов за нелегальные действия.</MOC_Settings_ContrabandHood_Desc>',
        '  <MOC_Settings_LegalDiscount>Полный бонус очков при легальном пробуждении</MOC_Settings_LegalDiscount>',
        '  <MOC_Settings_LegalDiscount_Desc>Выдаёт полные бонусные очки заклинаний при законном пробуждении через обряды Конкорданса.</MOC_Settings_LegalDiscount_Desc>',
        '  <MOC_Settings_StarMult>Множитель розыска за нелегальные обряды: {0}x</MOC_Settings_StarMult>',
        '  <MOC_Settings_SedatePower>Сила нелетального усыпления: {0}x</MOC_Settings_SedatePower>',
        '  <MOC_Settings_HoodFactor>Множитель звёзд в капюшоне контрабандиста: {0}</MOC_Settings_HoodFactor>',
        '  <MOC_Settings_AbyssalDebtDays>Интервал дани Контракта с Бездной: {0} дн.</MOC_Settings_AbyssalDebtDays>',
        '  <MOC_Msg_LegalAwakened>{PAWN} законно пробуждён(а) как маг ({AFF}) и получает +{PTS} очк. чар.</MOC_Msg_LegalAwakened>',
        '  <MOC_Msg_IllegalAwakened>{PAWN} насильственно пробуждён(а) ({AFF}) в обход Совета Магов!</MOC_Msg_IllegalAwakened>',
        '  <MOC_Msg_CoreLegalized>Ядро маны {PAWN} теперь официально зарегистрировано в Совете Магов.</MOC_Msg_CoreLegalized>',
        '  <MOC_Msg_CaptureOrb>Сфера захвата сработала! Усмирено врагов: {N}.</MOC_Msg_CaptureOrb>',
        '  <MOC_Msg_Restrained>{PAWN} нелетально скован(а) и помечен(а) для захвата.</MOC_Msg_Restrained>',
        '  <MOC_Msg_Evacuated>Телепортировано целей в безопасные/тюремные койки: {N}.</MOC_Msg_Evacuated>',
        '  <MOC_Msg_DebtPaid>{PAWN} выплатил(а) дань Контракту с Бездной своей маной.</MOC_Msg_DebtPaid>',
        '  <MOC_Msg_DebtUnpaid>{PAWN} не смог(ла) оплатить Контракт с Бездной! Нахлынул ужас бездны.</MOC_Msg_DebtUnpaid>',
        '  <MOC_Msg_NoMageNearby>Поблизости (в радиусе 10 клеток) нет мага-колониста.</MOC_Msg_NoMageNearby>',
        '  <MOC_Msg_CradleEmpty>Сначала уложите не-мага в Колыбель пробуждения.</MOC_Msg_CradleEmpty>',
        '  <MOC_Msg_NeedCrystals>В колонии требуется кристаллов маны: {N}.</MOC_Msg_NeedCrystals>',
        '  <MOC_Msg_CradleStarted>Начат легальный обряд пробуждения для {PAWN}.</MOC_Msg_CradleStarted>',
        '  <MOC_Msg_NoCaptiveMage>Поместите пленного или лежащего мага в радиусе 6 клеток от Экстрактора.</MOC_Msg_NoCaptiveMage>',
        '  <MOC_Msg_CoreExtracted>Из {VICTIM} извлечён осколок ядра ({AFF})! Совет Магов обратил внимание.</MOC_Msg_CoreExtracted>',
        '  <MOC_Err_NoCore>Эта пешка не может нести ядро маны.</MOC_Err_NoCore>',
        '  <MOC_Err_NotMage>Этот предмет доступен только магам.</MOC_Err_NotMage>',
        '  <MOC_Err_AlreadyLicensed>Ядро этого мага уже легально зарегистрировано.</MOC_Err_AlreadyLicensed>',
        '  <MOC_Err_AlreadyLicensedMage>Уже является пробуждённым магом.</MOC_Err_AlreadyLicensedMage>',
        '  <MOC_Council_LegalAwaken>Законное пробуждение: {PAWN}</MOC_Council_LegalAwaken>',
        '  <MOC_Council_IllegalAwaken>Нелегальное пробуждение: {PAWN}</MOC_Council_IllegalAwaken>',
        '  <MOC_Council_Legalized>Легализация ядра: {PAWN}</MOC_Council_Legalized>',
        '  <MOC_Council_CoreExtracted>{PAWN} вырвал(а) живое ядро у {VICTIM}</MOC_Council_CoreExtracted>',
        '  <MOC_Council_VoidTether>{PAWN} вскрыл(а) ампулу пустотной связи</MOC_Council_VoidTether>',
        '  <MOC_Inspect_ShardEmpty>Пустой сосуд ядра</MOC_Inspect_ShardEmpty>',
        '  <MOC_Inspect_ShardAffinity>Стихия в осколке: {AFF} (жертва: {VICTIM})</MOC_Inspect_ShardAffinity>',
        '  <MOC_Inspect_ManaBattery>Запас маны: {0} / {1}</MOC_Inspect_ManaBattery>',
        '  <MOC_Inspect_CradleIdle>Колыбель свободна. Уложите не-мага для начала обряда.</MOC_Inspect_CradleIdle>',
        '  <MOC_Inspect_CradleActive>Пробуждение {PAWN}: {PCT}</MOC_Inspect_CradleActive>',
        '  <MOC_Gizmo_BatteryAbsorb>Впитать ману</MOC_Gizmo_BatteryAbsorb>',
        '  <MOC_Gizmo_BatteryAbsorb_Desc>Передать до {0} маны ближайшему магу-колонисту.</MOC_Gizmo_BatteryAbsorb_Desc>',
        '  <MOC_Gizmo_BatteryStore>Сохранить ману</MOC_Gizmo_BatteryStore>',
        '  <MOC_Gizmo_BatteryStore_Desc>Вложить до {0} маны от ближайшего мага-колониста.</MOC_Gizmo_BatteryStore_Desc>',
        '  <MOC_Gizmo_CradleStart>Начать пробуждение</MOC_Gizmo_CradleStart>',
        '  <MOC_Gizmo_CradleStart_Desc>Тратит {0} крист. маны для безопасного легального пробуждения спящего не-мага.</MOC_Gizmo_CradleStart_Desc>',
        '  <MOC_Gizmo_CradleCancel>Отменить обряд</MOC_Gizmo_CradleCancel>',
        '  <MOC_Gizmo_ExtractCore>Извлечь ядро (Нелегально)</MOC_Gizmo_ExtractCore>',
        '  <MOC_Gizmo_ExtractCore_Desc>Вырывает ядро маны у ближайшего пленного мага в Осколок (+{0} зв. Совета).</MOC_Gizmo_ExtractCore_Desc>',
    ]
    for sc in SCHOOLS:
        k = sc["key"]
        en.append(f'  <MO_Affinity_{k}>{esc(sc["en_name"])}</MO_Affinity_{k}>')
        en.append(f'  <MO_Grimoire_Role_{k}>{esc(sc["en_role"])}</MO_Grimoire_Role_{k}>')
        en.append(f'  <MO_Grimoire_Line_{k}>{esc(sc["en_line"])}</MO_Grimoire_Line_{k}>')
        ru.append(f'  <MO_Affinity_{k}>{esc(sc["ru_name"])}</MO_Affinity_{k}>')
        ru.append(f'  <MO_Grimoire_Role_{k}>{esc(sc["ru_role"])}</MO_Grimoire_Role_{k}>')
        ru.append(f'  <MO_Grimoire_Line_{k}>{esc(sc["ru_line"])}</MO_Grimoire_Line_{k}>')

    en.append('</LanguageData>\n')
    ru.append('</LanguageData>\n')
    (ROOT / "Languages" / "English" / "Keyed").mkdir(parents=True, exist_ok=True)
    (ROOT / "Languages" / "Russian" / "Keyed").mkdir(parents=True, exist_ok=True)
    (ROOT / "Languages" / "English" / "Keyed" / "Concordance_EN.xml").write_text("\n".join(en), encoding="utf-8")
    (ROOT / "Languages" / "Russian" / "Keyed" / "Concordance_RU.xml").write_text("\n".join(ru), encoding="utf-8")


def write_ru_def_injected(spell_ru_entries):
    base = ROOT / "Languages" / "Russian" / "DefInjected"

    def save(folder, fname, entries):
        d = base / folder
        d.mkdir(parents=True, exist_ok=True)
        txt = '<?xml version="1.0" encoding="utf-8"?>\n<LanguageData>\n' + "\n".join(entries) + "\n</LanguageData>\n"
        (d / fname).write_text(txt, encoding="utf-8")

    save("ManaOdyssey.SpellDef", "Concordance_Spells_RU.xml", spell_ru_entries)

    save("ResearchTabDef", "Concordance_ResearchTab_RU.xml", [
        '  <MOC_Concordance.label>Конкорданс</MOC_Concordance.label>',
    ])

    save("ResearchProjectDef", "Concordance_Research_RU.xml", [
        '  <MOC_ConcordanceCharter.label>устав Конкорданса</MOC_ConcordanceCharter.label>',
        '  <MOC_ConcordanceCharter.description>Основывает базовые положения Конкорданса. Открывает кафедру, арканную книжную полку и пергамент чар.</MOC_ConcordanceCharter.description>',
        '  <MOC_CircleArchitecture.label>архитектура кругов</MOC_CircleArchitecture.label>',
        '  <MOC_CircleArchitecture.description>Объединяет рунические круги в постоянные станции. Открывает верстак печатей и накопитель маны.</MOC_CircleArchitecture.description>',
        '  <MOC_AcademicAwakening.label>академическое пробуждение</MOC_AcademicAwakening.label>',
        '  <MOC_AcademicAwakening.description>Безопасные законные способы пробуждать ядра маны без розыска Совета. Открывает Колыбель пробуждения, эликсир и фокус гармонии.</MOC_AcademicAwakening.description>',
        '  <MOC_CouncilPatents.label>патенты Совета</MOC_CouncilPatents.label>',
        '  <MOC_CouncilPatents.description>Официальные грамоты Совета Магов. Позволяет создавать лицензии для легального пробуждения и отмывания ядер.</MOC_CouncilPatents.description>',
        '  <MOC_NonLethalCircuits.label>нелетальные контуры</MOC_NonLethalCircuits.label>',
        '  <MOC_NonLethalCircuits.description>Плетения усыпляющей маны для безопасного захвата. Открывает кандалы, посох надзирателя и плащ стража.</MOC_NonLethalCircuits.description>',
        '  <MOC_StasisFields.label>поля стазиса</MOC_StasisFields.label>',
        '  <MOC_StasisFields.description>Устойчивые якоря сдерживания для тюрем и боя. Открывает обелиск стазиса, сферу захвата и свиток сна.</MOC_StasisFields.description>',
        '  <MOC_ContainmentVaults.label>камеры содержания</MOC_StasisFields.label>'.replace("MOC_StasisFields", "MOC_ContainmentVaults"),
        '  <MOC_ContainmentVaults.description>Магический анабиоз для безопасного содержания пленников. Открывает стазис-капсулу и якорь памяти.</MOC_ContainmentVaults.description>',
        '  <MOC_ArcaneInterior.label>магический интерьер</MOC_ArcaneInterior.label>',
        '  <MOC_ArcaneInterior.description>Уютная мебель с кристаллами маны. Открывает эфирный светильник и чашу безмятежности.</MOC_ArcaneInterior.description>',
        '  <MOC_DreamweavingFurniture.label>мебель грёз</MOC_DreamweavingFurniture.label>',
        '  <MOC_DreamweavingFurniture.description>Комфортные спальные места и оптика с нитями снов. Открывает кровать грёз, линзы рун и обруч резонанса.</MOC_DreamweavingFurniture.description>',
        '  <MOC_ConcordanceRelics.label>реликвии Конкорданса</MOC_ConcordanceRelics.label>',
        '  <MOC_ConcordanceRelics.description>Мастерские жезлы академий: палочка архивариуса, гравитационное копьё и плеть миража.</MOC_ConcordanceRelics.description>',
        '  <MOC_BlackManuscripts.label>чёрные манускрипты</MOC_BlackManuscripts.label>',
        '  <MOC_BlackManuscripts.description>Нелегальные трактаты в обход Совета Магов. Открывает чёрный инъектор и капюшон контрабандиста.</MOC_BlackManuscripts.description>',
        '  <MOC_CoreSurgery.label>хирургия ядра</MOC_CoreSurgery.label>',
        '  <MOC_CoreSurgery.description>Запретные обряды вырывания ядер, мутации и тёмные контракты. Открывает экстрактор, мутаген, контракт с Бездной и серп жнеца.</MOC_CoreSurgery.description>',
    ])

    thing_ru = [
        # Buildings
        '  <MOC_AcademicLectern.label>кафедра Конкорданса</MOC_AcademicLectern.label>',
        '  <MOC_AcademicLectern.description>Стол учёного для создания пергаментов, эликсиров пробуждения и лицензий Совета Магов.</MOC_AcademicLectern.description>',
        '  <MOC_SealWorkbench.label>верстак печатей</MOC_SealWorkbench.label>',
        '  <MOC_SealWorkbench.description>Резной стол для изготовления кандалов, сфер захвата, посохов и подпольных инъекторов.</MOC_SealWorkbench.description>',
        '  <MOC_ArcaneBookshelf.label>арканная книжная полка</MOC_ArcaneBookshelf.label>',
        '  <MOC_ArcaneBookshelf.description>Стеллаж гримуаров. Ускоряет исследования и работу за кафедрой и верстаком печатей.</MOC_ArcaneBookshelf.description>',
        '  <MOC_SerenityBrazier.label>чаша безмятежности</MOC_SerenityBrazier.label>',
        '  <MOC_SerenityBrazier.description>Успокаивающая жаровня на кристаллах маны. Снижает риск срыва и ускоряет регенерацию маны рядом.</MOC_SerenityBrazier.description>',
        '  <MOC_AetherLamp.label>эфирный светильник</MOC_AetherLamp.label>',
        '  <MOC_AetherLamp.description>Парящий кристальный фонарь без электричества. Даёт мягкий свет и поднимает настроение.</MOC_AetherLamp.description>',
        '  <MOC_StasisAnchor.label>обелиск стазиса</MOC_StasisAnchor.label>',
        '  <MOC_StasisAnchor.description>Нефритовый обелиск для тюрем. Сковывает и мягко усыпляет бунтующих пленников. Работает на кристаллах маны.</MOC_StasisAnchor.description>',
        '  <MOC_ManaBattery.label>накопитель маны</MOC_ManaBattery.label>',
        '  <MOC_ManaBattery.description>Хрустальный шпиль, накапливающий ману из воздуха. Маги могут забирать и вкладывать энергию через кнопку.</MOC_ManaBattery.description>',
        '  <MOC_ManaBed.label>кровать грёз</MOC_ManaBed.label>',
        '  <MOC_ManaBed.description>Кровать с нитями Сна и Нитей. Восстанавливает ману и ускоряет отдых во время сна.</MOC_ManaBed.description>',
        '  <MOC_AwakeningCradle.label>колыбель пробуждения</MOC_AwakeningCradle.label>',
        '  <MOC_AwakeningCradle.description>Одобренная академией кровать для легального и безопасного пробуждения не-магов (2 кристалла маны, 0 звёзд Совета).</MOC_AwakeningCradle.description>',
        '  <MOC_CoreExtractor.label>экстрактор ядра</MOC_CoreExtractor.label>',
        '  <MOC_CoreExtractor.description>Запретный алтарь, вырывающий живое ядро у пленного мага в Осколок с его стихией. Сильно повышает розыск Совета Магов.</MOC_CoreExtractor.description>',
        '  <MOC_StasisPod.label>стазис-капсула маны</MOC_StasisPod.label>',
        '  <MOC_StasisPod.description>Магический криосаркофаг для безопасного хранения пленных или раненых без кровопотери и голода.</MOC_StasisPod.description>',
        '  <MOC_Rune_Stun.label>руна оглушения</MOC_Rune_Stun.label>',
        '  <MOC_Rune_Drain.label>руна истощения маны</MOC_Rune_Drain.label>',
        '  <MOC_Rune_Pacify.label>руна усмирения</MOC_Rune_Pacify.label>',
        '  <MOC_DecoyBeacon.label>миражный двойник</MOC_DecoyBeacon.label>',
        # Awakening items
        '  <MOC_ElixirAwakening.label>эликсир ясного пробуждения</MOC_ElixirAwakening.label>',
        '  <MOC_ElixirAwakening.description>Безопасное зелье, легально пробуждающее не-мага (+2 очк. чар, 0 звёзд Совета).</MOC_ElixirAwakening.description>',
        '  <MOC_CouncilCharter.label>лицензия Совета</MOC_CouncilCharter.label>',
        '  <MOC_CouncilCharter.description>Официальный патент Совета Магов: легально пробуждает (+3 очк. чар) или отмывает нелегальное ядро, снижая розыск.</MOC_CouncilCharter.description>',
        '  <MOC_HarmonyFocus.label>фокус гармонии</MOC_HarmonyFocus.label>',
        '  <MOC_HarmonyFocus.description>Кристальная печать для легализации нелегального ядра и снятия части розыска Совета.</MOC_HarmonyFocus.description>',
        '  <MOC_BlackInjector.label>чёрный инъектор маны</MOC_BlackInjector.label>',
        '  <MOC_BlackInjector.description>Дешёвый подпольный шприц: мгновенное нелегальное пробуждение прямо в бою, но риск трещины ядра и рост розыска.</MOC_BlackInjector.description>',
        '  <MOC_StolenCoreShard.label>украденный осколок ядра</MOC_StolenCoreShard.label>',
        '  <MOC_StolenCoreShard.description>Живой фрагмент ядра, вырванный у пленного. Пробуждает получателя в стихии жертвы (нелегально!).</MOC_StolenCoreShard.description>',
        '  <MOC_ShadowContract.label>контракт с Бездной</MOC_ShadowContract.label>',
        '  <MOC_ShadowContract.description>Запретный свиток: даёт редкую стихию и +4 очка чар, но накладывает долг Бездны и +2 звезды розыска.</MOC_ShadowContract.description>',
        '  <MOC_CoreMutagen.label>мутаген ядра</MOC_CoreMutagen.label>',
        '  <MOC_CoreMutagen.description>Нелегальный препарат: пробуждает и открывает +1 слот стихии, но вызывает мутагенную дрожь и розыск.</MOC_CoreMutagen.description>',
        # Tactical items
        '  <MOC_SpellParchment.label>пергамент Конкорданса</MOC_SpellParchment.label>',
        '  <MOC_CaptureOrb.label>сфера захвата</MOC_CaptureOrb.label>',
        '  <MOC_CaptureOrb.description>Нелетальный шар: усыпляет, сковывает и помечает врагов вокруг для безопасного пленения.</MOC_CaptureOrb.description>',
        '  <MOC_RestraintCuffs.label>кандалы сдерживания</MOC_RestraintCuffs.label>',
        '  <MOC_RestraintCuffs.description>Мгновенно усмиряют и сковывают ближайшего врага или буйного заключённого.</MOC_RestraintCuffs.description>',
        '  <MOC_Scroll_Slumber.label>свиток дремоты</MOC_Scroll_Slumber.label>',
        '  <MOC_Scroll_Slumber.description>Одноразовый свиток массового безболезненного сна.</MOC_Scroll_Slumber.description>',
        '  <MOC_MemoryAnchor.label>якорь памяти</MOC_MemoryAnchor.label>',
        '  <MOC_MemoryAnchor.description>Стабилизирует ядро мага и частично снимает розыск Совета.</MOC_MemoryAnchor.description>',
        '  <MOC_AnomalyVoidTether.label>ампула пустотной связи</MOC_AnomalyVoidTether.label>',
        # Weapons & Apparel
        '  <MOC_Staff_Warden.label>посох надзирателя</MOC_Staff_Warden.label>',
        '  <MOC_Staff_Archivist.label>жезл архивариуса</MOC_Staff_Archivist.label>',
        '  <MOC_Staff_Gravitic.label>гравитационное копьё-якорь</MOC_Staff_Gravitic.label>',
        '  <MOC_Staff_Mirage.label>плеть миража</MOC_Staff_Mirage.label>',
        '  <MOC_Staff_Siphon.label>серп хирурга душ</MOC_Staff_Siphon.label>',
        '  <MOC_Apparel_WardenCoat.label>плащ стража покоя</MOC_Apparel_WardenCoat.label>',
        '  <MOC_Apparel_ContrabandHood.label>капюшон контрабандиста</MOC_Apparel_ContrabandHood.label>',
        '  <MOC_Apparel_ContrabandHood.description>Тканый тенью капюшон: почти вдвое снижает прирост звёзд Совета за нелегальные действия владельца.</MOC_Apparel_ContrabandHood.description>',
        '  <MOC_Apparel_ResonanceCirclet.label>обруч резонанса</MOC_Apparel_ResonanceCirclet.label>',
        '  <MOC_Apparel_LensOfRunes.label>линзы рун архивариуса</MOC_Apparel_LensOfRunes.label>',
        '  <MOC_Apparel_ConcordanceRobe.label>великая роба Конкорданса</MOC_Apparel_ConcordanceRobe.label>',
        '  <MOC_Apparel_VoidTravelMantle.label>грави-мантия Одиссеи</MOC_Apparel_VoidTravelMantle.label>',
    ]
    for sc in SCHOOLS:
        thing_ru.append(f'  <MO_ManaCrystal_{sc["key"]}.label>кристалл ({sc["ru_name"].lower()})</MO_ManaCrystal_{sc["key"]}.label>')
    save("ThingDef", "Concordance_Things_RU.xml", thing_ru)

    hediff_ru = [
        '  <MOC_LicensedMage.label>лицензированный маг</MOC_LicensedMage.label>',
        '  <MOC_UnregisteredCore.label>нелегальное ядро</MOC_UnregisteredCore.label>',
        '  <MOC_AwakeningRest.label>адаптация после пробуждения</MOC_AwakeningRest.label>',
        '  <MOC_CoreFracture.label>трещина ядра</MOC_CoreFracture.label>',
        '  <MOC_AbyssalDebt.label>долг Бездне</MOC_AbyssalDebt.label>',
        '  <MOC_ManaJitter.label>мутагенный всплеск</MOC_ManaJitter.label>',
        '  <MOC_HollowedCore.label>вырванное ядро</MOC_HollowedCore.label>',
        '  <MOC_Sedated.label>спокойный сон</MOC_Sedated.label>',
        '  <MOC_Shackled.label>магические оковы</MOC_Shackled.label>',
        '  <MOC_CaptureMark.label>метка захвата</MOC_CaptureMark.label>',
        '  <MOC_VowOfMercy.label>обет милосердия</MOC_VowOfMercy.label>',
        '  <MOC_Lifelinked.label>нить жизни</MOC_Lifelinked.label>',
        '  <MOC_SerenityAura.label>аура безмятежности</MOC_SerenityAura.label>',
        '  <MOC_WeaponEmpower.label>руническое усиление</MOC_WeaponEmpower.label>',
        '  <MOC_PhaseBanished.label>фазовое изгнание</MOC_PhaseBanished.label>',
        '  <MOC_MirageShroud.label>покров миража</MOC_MirageShroud.label>',
        '  <MOC_ZeroG.label>невесомость</MOC_ZeroG.label>',
        '  <MOC_HeavyField.label>сокрушающая гравитация</MOC_HeavyField.label>',
        '  <MOC_TruceSilence.label>печать перемирия</MOC_TruceSilence.label>',
        '  <MOC_LucidBliss.label>ясное блаженство</MOC_LucidBliss.label>',
        '  <MOC_SwornShield.label>щит клятвы</MOC_SwornShield.label>',
        '  <MOC_BannerUnity.label>знамя единства</MOC_BannerUnity.label>',
        '  <MOC_ManaSiphoned.label>истощённая мана</MOC_ManaSiphoned.label>',
        '  <MOC_Dazzled.label>ослепление миражом</MOC_Dazzled.label>',
    ]
    save("HediffDef", "Concordance_Hediffs_RU.xml", hediff_ru)

    trait_ru = []
    gene_ru = []
    for sc in SCHOOLS:
        k, rn = sc["key"], sc["ru_name"].lower()
        trait_ru.append(f'  <MO_Mage_{k}.degreeDatas.0.label>маг ({rn})</MO_Mage_{k}.degreeDatas.0.label>')
        gene_ru.append(f'  <MO_Gene_{k}.label>стихия: {rn}</MO_Gene_{k}.label>')
    trait_ru.append('  <MOC_Lawbound.degreeDatas.0.label>законопослушный учёный</MOC_Lawbound.degreeDatas.0.label>')
    trait_ru.append('  <MOC_BlackMarketMage.degreeDatas.0.label>теневой алхимик</MOC_BlackMarketMage.degreeDatas.0.label>')
    save("TraitDef", "Concordance_Traits_RU.xml", trait_ru)
    save("GeneDef", "Concordance_Genes_RU.xml", gene_ru)

    save("ThoughtDef", "Concordance_Thoughts_RU.xml", [
        '  <MOC_Thought_LegalAwakening.stages.0.label>законное пробуждение</MOC_Thought_LegalAwakening.stages.0.label>',
        '  <MOC_Thought_IllegalAwakening.stages.0.label>нелегальное пробуждение</MOC_Thought_IllegalAwakening.stages.0.label>',
        '  <MOC_Thought_ExtractedCoreWitness.stages.0.label>ужас извлечения ядра</MOC_Thought_ExtractedCoreWitness.stages.0.label>',
        '  <MOC_Thought_AbyssalDread.stages.0.label>зов Бездны</MOC_Thought_AbyssalDread.stages.0.label>',
        '  <MOC_Thought_LucidDream.stages.0.label>ясное сновидение</MOC_Thought_LucidDream.stages.0.label>',
        '  <MOC_Thought_Serenity.stages.0.label>магический покой</MOC_Thought_Serenity.stages.0.label>',
    ])

    save("XenotypeDef", "Concordance_Xenotype_RU.xml", [
        '  <MOC_Xenotype_Concordant.label>конкордант</MOC_Xenotype_Concordant.label>',
    ])


def generate_all_assets():
    # Crystals + Medallions
    for sc in SCHOOLS:
        generate_medallion(sc["key"], sc["color"])
        generate_crystal_icon(sc["key"], sc["color"])

    # Items
    items = [
        ("Things/Item/MOC_ElixirAwakening.png", "#6CE2D0", "potion"),
        ("Things/Item/MOC_CouncilCharter.png", "#F2DA8E", "scroll"),
        ("Things/Item/MOC_HarmonyFocus.png", "#9BE8F5", "relic"),
        ("Things/Item/MOC_BlackInjector.png", "#D93870", "injector"),
        ("Things/Item/MOC_StolenCoreShard.png", "#C4224E", "relic"),
        ("Things/Item/MOC_ShadowContract.png", "#6A2B8A", "scroll"),
        ("Things/Item/MOC_CoreMutagen.png", "#7AD640", "potion"),
        ("Things/Item/MOC_SpellParchment.png", "#E8D5A8", "scroll"),
        ("Things/Item/MOC_CaptureOrb.png", "#5EC2B7", "orb"),
        ("Things/Item/MOC_RestraintCuffs.png", "#5EC2B7", "cuffs"),
        ("Things/Item/MOC_Scroll_Slumber.png", "#9B72FF", "scroll"),
        ("Things/Item/MOC_MemoryAnchor.png", "#F5F0C4", "relic"),
        ("Things/Item/MOC_AnomalyVoidTether.png", "#8B2299", "injector"),
        # Weapons
        ("Things/Item/Weapons/MOC_Staff_Warden.png", "#5EC2B7", "staff"),
        ("Things/Item/Weapons/MOC_Staff_Archivist.png", "#F2B84B", "staff"),
        ("Things/Item/Weapons/MOC_Staff_Gravitic.png", "#7B68EE", "staff"),
        ("Things/Item/Weapons/MOC_Staff_Mirage.png", "#E392D8", "staff"),
        ("Things/Item/Weapons/MOC_Staff_Siphon.png", "#D93870", "staff"),
        # Apparel
        ("Things/Item/Apparel/MOC_Apparel_WardenCoat.png", "#5EC2B7", "robe"),
        ("Things/Item/Apparel/MOC_Apparel_ContrabandHood.png", "#423456", "hood"),
        ("Things/Item/Apparel/MOC_Apparel_ResonanceCirclet.png", "#F2DA8E", "circlet"),
        ("Things/Item/Apparel/MOC_Apparel_LensOfRunes.png", "#F2B84B", "glasses"),
        ("Things/Item/Apparel/MOC_Apparel_ConcordanceRobe.png", "#F5F0C4", "robe"),
        ("Things/Item/Apparel/MOC_Apparel_VoidTravelMantle.png", "#7B68EE", "robe"),
    ]
    for path, col, shape in items:
        generate_item_icon(path, col, shape)

    # Buildings
    buildings = [
        ("MOC_AcademicLectern", "#5EC2B7", "bench"),
        ("MOC_SealWorkbench", "#F2B84B", "bench"),
        ("MOC_ArcaneBookshelf", "#D9B25F", "bookshelf"),
        ("MOC_SerenityBrazier", "#5EC2B7", "brazier"),
        ("MOC_AetherLamp", "#8AD8FF", "lamp"),
        ("MOC_StasisAnchor", "#5EC2B7", "obelisk"),
        ("MOC_ManaBattery", "#4DB8FF", "battery"),
        ("MOC_ManaBed", "#9B72FF", "bed"),
        ("MOC_AwakeningCradle", "#F5F0C4", "bed"),
        ("MOC_CoreExtractor", "#D93870", "altar"),
        ("MOC_StasisPod", "#5EC2B7", "pod"),
        ("MOC_Rune_Stun", "#F2B84B", "rune"),
        ("MOC_Rune_Drain", "#D93870", "rune"),
        ("MOC_Rune_Pacify", "#5EC2B7", "rune"),
        ("MOC_DecoyBeacon", "#E392D8", "rune"),
    ]
    for name, col, kind in buildings:
        generate_building_icon(name, col, kind)


def main():
    spell_ru_all = []
    total_spells = 0
    for sc in SCHOOLS:
        ru_entries = build_spell_xml(sc)
        spell_ru_all.extend(ru_entries)
        total_spells += len(sc["spells"])
        build_tree_xml(sc)
    write_keyed()
    write_ru_def_injected(spell_ru_all)
    generate_all_assets()
    print(f"Generated {len(SCHOOLS)} schools, {total_spells} unique spells, 10 MagicTrees, RU+EN localization, and all PNG artwork.")


if __name__ == "__main__":
    main()
