"""Run with Python 3 to rebuild the linear R16 distance map for the finish wall."""

import math
from pathlib import Path
import re
import struct
import xml.etree.ElementTree as ET
import zlib

ROOT = Path(__file__).resolve().parents[1]
SVG = ROOT / "Art/gellu-type.svg"
OUT = ROOT / "Assets/Gellu/Resources/GelluType.png"
W, H = 2048, 512
STEP = 12 / W  # Wall units per texel in both directions
WORD_WIDTH = 14.2 * 0.75


def outline(data, scale):
    """Read the closed line and cubic paths used by the supplied artwork."""
    tokens = re.findall(r"[a-zA-Z]|-?(?:\d*\.)?\d+", data)[::-1]
    def point():
        return complex(float(tokens.pop()), float(tokens.pop()))

    if tokens.pop() != "M":
        raise ValueError("Each letter must start with an absolute move")
    start = here = point()
    command, control = "L", start
    yield start
    while tokens:
        if tokens[-1].isalpha():
            command = tokens.pop()
        relative = here if command.islower() else 0j
        op = command.upper()
        if op == "H":
            here = complex(relative.real + float(tokens.pop()), here.imag)
        elif op == "V":
            here = complex(here.real, relative.imag + float(tokens.pop()))
        elif op == "L":
            here = relative + point()
        elif op in ("C", "S"):
            a = relative + point() if op == "C" else 2 * here - control
            control, end = relative + point(), relative + point()
            # Subdivide until the worst-case chord error is below 0.01 texel.
            curvature = 6 * max(abs(here - 2*a + control), abs(a - 2*control + end))
            count = math.ceil(math.sqrt(curvature * scale / (8 * .01 * STEP)))
            for i in range(1, count):
                t = i / count
                u = 1 - t
                yield here*u**3 + 3*a*t*u*u + 3*control*t*t*u + end*t**3
            here = end
        elif op == "Z":
            here = start
        else:
            raise ValueError(f"Unsupported path command {command}")
        if op not in ("C", "S"):
            control = here
        yield here


def scanline(y, edges):
    # Only distances below half a unit are representable. Clip each
    # segment's scan bounds accordingly, then sign by crossing parity.
    distances = [.25] * W
    crossings = []
    for a, b in edges:
        if y < min(a.imag, b.imag) - .5 or y > max(a.imag, b.imag) + .5:
            continue
        dx, dy = (b-a).real, (b-a).imag
        v = y - a.imag
        if (a.imag > y) != (b.imag > y):
            crossings.append(a.real + v * dx / dy)
        left = max(0, math.floor((min(a.real, b.real) - .5) / STEP))
        right = min(W, math.ceil((max(a.real, b.real) + .5) / STEP))
        inv = 1 / (dx*dx + dy*dy)
        for i in range(left, right):
            u = (i + .5) * STEP - a.real
            f = (u*dx + v*dy) * inv
            f = 0 if f < 0 else 1 if f > 1 else f
            x1, y1 = u - f*dx, v - f*dy
            d = x1*x1 + y1*y1
            if d < distances[i]:
                distances[i] = d
    crossings.sort(reverse=True)
    sign = 1
    for i, d in enumerate(distances):
        while crossings and crossings[-1] <= (i + .5) * STEP:
            crossings.pop()
            sign *= -1
        yield round((.5 + sign * math.sqrt(d)) * 65535)


def chunk(tag, data):
    return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data))


if __name__ == "__main__":
    svg = ET.parse(SVG).getroot()
    x, y, width, height = map(float, svg.attrib["viewBox"].split())
    scale = WORD_WIDTH / width
    origin = complex(6, 1.5) - scale * complex(x + width/2, y + height/2)
    edges = []
    for path in svg.iter("{http://www.w3.org/2000/svg}path"):
        points = [origin + scale * p for p in outline(path.attrib["d"], scale)]
        edges.extend((a, b) for a, b in zip(points, points[1:]) if abs(a-b) > 1e-10)
    # SVG and PNG both start at the top left. Unity maps row zero to v=1.
    pixels = b"".join(b"\0" + struct.pack(f">{W}H", *scanline((row+.5)*STEP, edges))
                      for row in range(H))
    header = struct.pack(">IIBBBBB", W, H, 16, 0, 0, 0, 0)
    OUT.write_bytes(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", header)
                    + chunk(b"IDAT", zlib.compress(pixels, 9)) + chunk(b"IEND", b""))
