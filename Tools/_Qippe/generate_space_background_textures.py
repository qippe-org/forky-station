# Generates the noise maps used by the space background parallax shader:
#
#   Resources/Textures/_Qippe/Shaders/space_background.swsl
#
# Ported from "Space background shader" by Caaz (https://godotshaders.com/shader/space-background-shader/),
# which is itself based on DrSmey's space background shader. License: CC0.
#
# The original generated these maps in Godot. This reproduces the tileable fbm on a wrapping lattice,
# so the results repeat seamlessly at the texture edges. (The star field is not generated here: it is
# computed procedurally in the shader, since stars are pixel-sized and a baked map would blur.)
#
# Deliberately dependency free (no numpy/PIL), so it can be run anywhere:
#
#   python Tools/_Qippe/generate_space_background_textures.py
#
# Re-run this after changing any seeds/shapes, then commit the PNGs alongside it.

import math
import os
import struct
import zlib

OUT_DIR = os.path.join("Resources", "Textures", "_Qippe", "Parallaxes", "SpaceBackground")


# ---------------------------------------------------------------------------
# Minimal PNG writer (8-bit, greyscale or RGB)
# ---------------------------------------------------------------------------

def _byte(v):
    return 0 if v <= 0.0 else (255 if v >= 1.0 else int(v * 255.0 + 0.5))


def write_png(path, width, height, rows, channels):
    color_type = 0 if channels == 1 else 2
    raw = bytearray()
    for row in rows:
        raw.append(0)  # filter type 0 (None)
        raw.extend(row)

    def chunk(tag, data):
        out = struct.pack(">I", len(data)) + tag + data
        out += struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)
        return out

    ihdr = struct.pack(">IIBBBBB", width, height, 8, color_type, 0, 0, 0)
    png = (
        b"\x89PNG\r\n\x1a\n"
        + chunk(b"IHDR", ihdr)
        + chunk(b"IDAT", zlib.compress(bytes(raw), 9))
        + chunk(b"IEND", b"")
    )
    with open(path, "wb") as f:
        f.write(png)
    print(f"  wrote {path} ({width}x{height}, {channels}ch)")


def write_grey(path, size, values):
    rows = []
    for y in range(size):
        row = bytearray(size)
        for x in range(size):
            row[x] = _byte(values[y * size + x])
        rows.append(row)
    write_png(path, size, size, rows, 1)


def write_rgb(path, width, height, colors):
    rows = []
    for y in range(height):
        row = bytearray(width * 3)
        for x in range(width):
            r, g, b = colors[y * width + x]
            row[x * 3 + 0] = _byte(r)
            row[x * 3 + 1] = _byte(g)
            row[x * 3 + 2] = _byte(b)
        rows.append(row)
    write_png(path, width, height, rows, 3)


# ---------------------------------------------------------------------------
# Deterministic hashing
# ---------------------------------------------------------------------------

def hash2(ix, iy, seed):
    """Integer hash -> float in 0..1. Stable across runs and platforms."""
    h = (ix * 374761393 + iy * 668265263 + seed * 1013904223) & 0xFFFFFFFF
    h = ((h ^ (h >> 13)) * 1274126177) & 0xFFFFFFFF
    h ^= h >> 16
    return (h & 0xFFFFFF) / 16777216.0


# ---------------------------------------------------------------------------
# Tileable value noise / fbm
# ---------------------------------------------------------------------------

def _smooth(t):
    return t * t * (3.0 - 2.0 * t)


def clamp01(v):
    return 0.0 if v < 0.0 else (1.0 if v > 1.0 else v)


def smoothstep(edge0, edge1, x):
    if edge1 == edge0:
        return 0.0 if x < edge0 else 1.0
    return _smooth(clamp01((x - edge0) / (edge1 - edge0)))


def value_noise(u, v, cells, seed):
    """Tileable value noise in 0..1 on the unit square."""
    fx = u * cells
    fy = v * cells
    ix = math.floor(fx)
    iy = math.floor(fy)
    tx = _smooth(fx - ix)
    ty = _smooth(fy - iy)

    def corner(cx, cy):
        return hash2(cx % cells, cy % cells, seed)

    n00 = corner(ix, iy)
    n10 = corner(ix + 1, iy)
    n01 = corner(ix, iy + 1)
    n11 = corner(ix + 1, iy + 1)

    top = n00 + (n10 - n00) * tx
    bottom = n01 + (n11 - n01) * tx
    return top + (bottom - top) * ty


def fbm(u, v, cells, seed, octaves=4, gain=0.5, lacunarity=2.0):
    total = 0.0
    amp = 1.0
    norm = 0.0
    freq = float(cells)
    for i in range(octaves):
        total += amp * value_noise(u, v, int(freq), seed + i * 1013)
        norm += amp
        amp *= gain
        freq *= lacunarity
    return total / norm



def warp(u, v, cells, seed, amount):
    """Tileable domain warp offset in uv units."""
    wx = fbm(u, v, cells, seed) - 0.5
    wy = fbm(u, v, cells, seed + 5501) - 0.5
    return u + wx * amount, v + wy * amount



# ---------------------------------------------------------------------------
# Map parameters
# ---------------------------------------------------------------------------

# Dither mask: an fbm thresholded so only a minority of band edges get broken up.
DITHER_CELLS = 6
DITHER_THRESHOLD = 0.30

# --- Rift dust lanes ---
# Lane structure comes from a ridged noise field, which peaks along the n == 0.5 contour.
RIFT_CELLS = 2
RIFT_OCTAVES = 3
# Warping the field before taking the ridge stretches the lanes into long ribbons.
RIFT_WARP_CELLS = 2
RIFT_WARP_AMOUNT = 1.4
# Ridge power. Lower is a broader, softer band; higher is a tighter one.
RIFT_POWER = 2.5
# Ridge values below cut_lo are dropped, which is what keeps lane coverage sparse. Without this
# the ridge is nonzero almost everywhere and the nebula just goes uniformly dark.
RIFT_CUT_LO = 0.45
RIFT_CUT_HI = 0.72
# Low-frequency gate, so whole lanes fade in and out instead of every lane spanning the map.
RIFT_GATE_CELLS = 2
RIFT_GATE_LO = 0.40
RIFT_GATE_HI = 0.65

# Note: stars are not generated here. They are produced procedurally in space_background.swsl,
# because they are pixel-sized and a baked map would blur or soften as the viewport resizes.


# ---------------------------------------------------------------------------
# Maps
# ---------------------------------------------------------------------------

def gen_clouds(size=512):
    """Nebula density.

    Deliberately low frequency: the shader posterises this into bands and dithers the band
    edges, so high frequency detail turns into hairlines rather than soft nebula folds.
    """
    out = [0.0] * (size * size)
    for y in range(size):
        v = y / size
        for x in range(size):
            u = x / size
            wu, wv = warp(u, v, 2, 1111, 0.22)
            n = fbm(wu, wv, 2, 7777, octaves=4)
            out[y * size + x] = min(1.0, max(0.0, (n - 0.30) * 2.4))
    return out


def gen_dither_areas(size=256):
    """Mask selecting the patches where band edges get dithered."""
    out = [0.0] * (size * size)
    for y in range(size):
        v = y / size
        for x in range(size):
            u = x / size
            out[y * size + x] = 1.0 if fbm(u, v, DITHER_CELLS, 4451, octaves=4) > DITHER_THRESHOLD else 0.0
    return out


def gen_rifts(size=512):
    """Soft dust lanes cutting through the nebula.

    Built from a ridged noise field thresholded down to the strongest lanes, then multiplied by
    a low-frequency gate. Both parts matter:

    * The ridge supplies the lane-shaped structure. Raising it to a power (rather than carving a
      hard narrow band around one ridge value) gives a broad, soft falloff instead of a hairline.
    * The threshold keeps coverage sparse. A ridged field is above zero almost everywhere, so
      without it the whole nebula is darkened and the bright folds disappear.
    * The gate fades whole lanes in and out, so the texture doesn't read as a uniform web.

    The ridge is deliberately low frequency with few octaves: high-frequency ridge contours
    turn into speckled, dotted lines rather than flowing lanes.
    """
    out = [0.0] * (size * size)
    for y in range(size):
        v = y / size
        for x in range(size):
            u = x / size

            wu, wv = warp(u, v, RIFT_WARP_CELLS, 9091, RIFT_WARP_AMOUNT)
            n = fbm(wu, wv, RIFT_CELLS, 31337, octaves=RIFT_OCTAVES)
            ridge = (1.0 - abs(2.0 * n - 1.0)) ** RIFT_POWER

            lane = smoothstep(RIFT_CUT_LO, RIFT_CUT_HI, ridge)
            gate = smoothstep(RIFT_GATE_LO, RIFT_GATE_HI,
                              fbm(u, v, RIFT_GATE_CELLS, 6607, octaves=3))

            out[y * size + x] = lane * gate
    return out


def gen_color_ramp(width=256):
    """Deep space -> nebula gradient. Deliberately dark; the in-shader stars provide the highlights."""
    stops = [
        (0.00, (0.014, 0.020, 0.052)),
        (0.30, (0.030, 0.055, 0.135)),
        (0.55, (0.055, 0.090, 0.225)),
        (0.75, (0.095, 0.130, 0.330)),
        (0.90, (0.165, 0.190, 0.455)),
        (1.00, (0.330, 0.345, 0.625)),
    ]
    colors = []
    for x in range(width):
        t = x / (width - 1)
        lo, hi = stops[0], stops[-1]
        for i in range(len(stops) - 1):
            if stops[i][0] <= t <= stops[i + 1][0]:
                lo, hi = stops[i], stops[i + 1]
                break
        span = hi[0] - lo[0]
        k = 0.0 if span <= 0.0 else (t - lo[0]) / span
        k = _smooth(k)
        colors.append(tuple(lo[1][i] + (hi[1][i] - lo[1][i]) * k for i in range(3)))
    return colors

# ---------------------------------------------------------------------------
# .png.yml sidecars
# ---------------------------------------------------------------------------

SIDECAR_REPEAT = """sample:
  filter: true
  wrap: repeat
srgb: false
preload: false
"""

SIDECAR_NONE = """sample:
  filter: true
  wrap: none
srgb: false
preload: false
"""


def write_sidecar(png_path, contents):
    path = png_path + ".yml"
    with open(path, "w", newline="\n") as f:
        f.write(contents)
    print(f"  wrote {path}")


def gen_blank(size=1):
    """Fully black 1x1 placeholder, used where a sampler binding must exist but is unused."""
    return [0.0] * (size * size)


def main():
    os.makedirs(OUT_DIR, exist_ok=True)

    print("clouds...")
    write_grey(os.path.join(OUT_DIR, "clouds.png"), 512, gen_clouds(512))
    write_sidecar(os.path.join(OUT_DIR, "clouds.png"), SIDECAR_REPEAT)

    print("rifts...")
    write_grey(os.path.join(OUT_DIR, "rifts.png"), 512, gen_rifts(512))
    write_sidecar(os.path.join(OUT_DIR, "rifts.png"), SIDECAR_REPEAT)

    print("dither_areas...")
    write_grey(os.path.join(OUT_DIR, "dither_areas.png"), 256, gen_dither_areas(256))
    write_sidecar(os.path.join(OUT_DIR, "dither_areas.png"), SIDECAR_REPEAT)

    print("blank...")
    write_grey(os.path.join(OUT_DIR, "blank.png"), 1, gen_blank(1))
    write_sidecar(os.path.join(OUT_DIR, "blank.png"), SIDECAR_NONE)

    # One row per output sample, so the ramp can be sampled directly by the shader.
    print("color_ramp...")
    ramp = gen_color_ramp(256)
    write_rgb(os.path.join(OUT_DIR, "color_ramp.png"), 256, 1, ramp)
    write_sidecar(os.path.join(OUT_DIR, "color_ramp.png"), SIDECAR_NONE)


if __name__ == "__main__":
    main()
