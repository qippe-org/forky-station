# Generates the colour ramp used by the smoke/fog sky parallax shader:
#
#   Resources/Textures/_Qippe/Shaders/smoke_sky.swsl
#
# Ported from "Smoke or fog" by Ultipuk (https://ultipuk.xyz), https://godotshaders.com/shader/smoke-or-fog,
# which is itself based on "Wind of change" by FatumR (https://www.shadertoy.com/view/ldBSDd).
# License: CC0.
#
# The original sampled a user-supplied gradient texture. This bakes the sky ramp instead, so the
# look is versioned alongside the shader rather than depending on whatever asset was in the editor.
#
# Deliberately dependency free (no numpy/PIL), so it can be run anywhere:
#
#   python Tools/_Qippe/generate_smoke_sky_textures.py
#
# Re-run this after changing any stops, then commit the PNG alongside it.

import os
import struct
import zlib

OUT_DIR = os.path.join("Resources", "Textures", "_Qippe", "Parallaxes", "SmokeSky")


# ---------------------------------------------------------------------------
# Minimal PNG writer (8-bit RGB)
# ---------------------------------------------------------------------------

def _byte(v):
    return 0 if v <= 0.0 else (255 if v >= 1.0 else int(v * 255.0 + 0.5))


def write_rgb(path, width, height, colors):
    raw = bytearray()
    for y in range(height):
        raw.append(0)  # filter type 0 (None)
        for x in range(width):
            r, g, b = colors[y * width + x]
            raw.append(_byte(r))
            raw.append(_byte(g))
            raw.append(_byte(b))

    def chunk(tag, data):
        out = struct.pack(">I", len(data)) + tag + data
        out += struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)
        return out

    ihdr = struct.pack(">IIBBBBB", width, height, 8, 2, 0, 0, 0)
    png = (
        b"\x89PNG\r\n\x1a\n"
        + chunk(b"IHDR", ihdr)
        + chunk(b"IDAT", zlib.compress(bytes(raw), 9))
        + chunk(b"IEND", b"")
    )
    with open(path, "wb") as f:
        f.write(png)
    print(f"  wrote {path} ({width}x{height}, 3ch)")


def _smooth(t):
    return t * t * (3.0 - 2.0 * t)


# ---------------------------------------------------------------------------
# Colour ramp
# ---------------------------------------------------------------------------

def gen_smoke_ramp(width=256):
    """Ground haze through to open sky.

    The low end is a warm dust haze so the bottom of the screen reads as ground, and the high end
    is a pale blue so dense smoke dissolves into sky rather than into white.
    """
    stops = [
        (0.00, (0.129, 0.118, 0.106)),  # dark dust haze
        (0.22, (0.239, 0.204, 0.165)),  # warm ground haze
        (0.45, (0.404, 0.427, 0.439)),  # neutral haze
        (0.68, (0.588, 0.647, 0.702)),  # thinning smoke
        (0.85, (0.729, 0.788, 0.847)),  # pale sky
        (1.00, (0.855, 0.894, 0.933)),  # open sky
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


def main():
    os.makedirs(OUT_DIR, exist_ok=True)

    # One row per output sample, so the ramp can be sampled directly by the shader.
    print("smoke_color_ramp...")
    ramp = gen_smoke_ramp(256)
    write_rgb(os.path.join(OUT_DIR, "smoke_color_ramp.png"), 256, 1, ramp)
    write_sidecar(os.path.join(OUT_DIR, "smoke_color_ramp.png"), SIDECAR_NONE)


if __name__ == "__main__":
    main()