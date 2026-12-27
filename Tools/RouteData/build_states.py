"""
build_states.py - makes the state map of India for the game's big map (india_states.json).

Every state and union territory is drawn with its real shape, so the map looks like the official map of India:
the land is filled state by state (visited states can be coloured), the borders between states are thin lines,
and the country's own border (coast and international border) is a stronger line.

The boundaries follow India's OFFICIAL map (the way the Survey of India draws it): Jammu and Kashmir includes
the area under Pakistani occupation, Ladakh includes Gilgit-Baltistan and Aksai Chin, and all of Arunachal
Pradesh is shown. The Andaman and Nicobar Islands and Lakshadweep are included. Maps shown in India must use
this boundary.

Source: "India Maps" by udit-001 (https://github.com/udit-001/india-maps-data), TopoJSON of all of India with
36 states and union territories (current ones: Ladakh, and Dadra and Nagar Haveli and Daman and Diu merged).
The file is downloaded once into raw/ (about 0.9 MB) and cached there.

Why TopoJSON: in it, the border between two states is stored ONCE (an "arc") and both states point to it.
So we simplify each arc once, and the two neighbouring states still fit together exactly, with no gaps or
overlaps. An arc used by two states is a state border; an arc used by one state is India's own border.

What it does:
  1. Decodes the arcs (they are stored as small whole-number steps).
  2. Simplifies every arc (Douglas-Peucker), keeping its two ends, so neighbours keep matching.
  3. Builds every state's rings from its arcs and cuts each ring into triangles (ear clipping) for the fill.
     A ring that the simplification made cross itself is filled from its full-detail points instead.
  4. Writes the state borders and the country border as lines, and a label point and size for each state.

The game reads the result offline: Assets/_Game/Resources/Data/india_states.json
Points are stored as longitude / latitude; the game turns them into map km itself (RouteGeometry.ToMap).

Run it from anywhere:   python build_states.py
"""

import json
import math
import os
import sys
import urllib.request

# The helpers already written for the country outline (simplification, crossing test, area)
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from build_outline import simplify_open, crosses_itself, signed_area, inside, km_between  # noqa: E402

# The folder of this script, the project folder, and the download cache folder
SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_DIR = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
RAW_DIR = os.path.join(SCRIPT_DIR, "raw")

# Where the map comes from (a fixed version, so the map never changes by surprise), and where it is cached
SOURCE_URL = "https://cdn.jsdelivr.net/gh/udit-001/india-maps-data@2884453/topojson/india.json"
SOURCE_FILE = os.path.join(RAW_DIR, "india_districts.topo.json")

# The game's state facts (every state there must be on the map) and the finished file
FACTS_FILE = os.path.join(PROJECT_DIR, "Assets", "_Game", "Resources", "Data", "india_facts.json")
OUTPUT_FILE = os.path.join(PROJECT_DIR, "Assets", "_Game", "Resources", "Data", "india_states.json")

# How much the borders are simplified, in degrees (0.01 degree is about 1 km). The whole map is about
# 600 pixels tall on the phone, so one pixel is about 5 km: 0.02 degrees still looks exact.
ARC_TOLERANCE = 0.02

# Coordinates are stored with this many decimals (0.001 degree is about 100 m)
DECIMALS = 3

# Islands smaller than this (km across) also get a dot, so they can be seen on the whole-India map
# (Lakshadweep's islands are only 1-10 km long, far smaller than one pixel)
DOT_ISLAND_KM = 15.0

# The game's name for a state when the map file spells it differently (none needed now; kept for safety)
NAME_FIXES = {}


def download_source():
    """Downloads the map file once (cached in raw/)."""
    if os.path.exists(SOURCE_FILE):
        return
    os.makedirs(RAW_DIR, exist_ok=True)
    print(f"Downloading {SOURCE_URL} ...")
    request = urllib.request.Request(SOURCE_URL, headers={"User-Agent": "map-outline-builder"})
    try:
        with urllib.request.urlopen(request, timeout=300) as response, open(SOURCE_FILE, "wb") as out:
            out.write(response.read())
    except OSError as error:
        # No internet, or the server is down: nothing can be built without the file
        sys.exit(f"Could not download the map: {error}")


def decode_arcs(topology):
    """Turns the stored arcs (whole-number steps) into lists of (lon, lat) points."""
    scale_x, scale_y = topology["transform"]["scale"]
    shift_x, shift_y = topology["transform"]["translate"]
    arcs = []
    for arc in topology["arcs"]:
        x = y = 0
        points = []
        for step_x, step_y in arc:
            x += step_x
            y += step_y
            points.append((x * scale_x + shift_x, y * scale_y + shift_y))
        arcs.append(points)
    return arcs


def rounded(point):
    """A point rounded to the stored precision."""
    return (round(point[0], DECIMALS), round(point[1], DECIMALS))


def ring_from_arcs(arc_indexes, arcs):
    """Joins arcs into one closed ring. A negative index (~i) means arc i walked backwards."""
    ring = []
    for index in arc_indexes:
        points = arcs[index] if index >= 0 else arcs[~index][::-1]
        ring.extend(points if not ring else points[1:])  # each arc starts where the last one ended
    clean = []
    for point in ring:
        point = rounded(point)
        if not clean or point != clean[-1]:
            clean.append(point)
    if len(clean) > 1 and clean[0] == clean[-1]:
        clean.pop()  # the ring closes by itself; no need to repeat the first point
    return clean


def triangulate(ring):
    """Cuts a simple ring into triangles (ear clipping). Returns indices, three per triangle.
    Raises ValueError when the ring cannot be cut (it crosses itself)."""
    order = list(range(len(ring)))
    if signed_area(ring) < 0:
        order.reverse()  # work anticlockwise, so "convex" means a left turn

    def cross(o, a, b):
        return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])

    def in_triangle(p, a, b, c):
        return cross(a, b, p) >= 0 and cross(b, c, p) >= 0 and cross(c, a, p) >= 0

    triangles = []
    start = 0  # where to look for the next ear (going on from the last one is much faster)
    while len(order) > 3:
        cut = False
        count = len(order)
        for step in range(count):
            k = (start + step) % count
            i_prev, i, i_next = order[k - 1], order[k], order[(k + 1) % count]
            a, b, c = ring[i_prev], ring[i], ring[i_next]
            if cross(a, b, c) <= 0:
                continue  # a dent, not an ear
            # No other corner may sit inside the ear (only dents can; checking all keeps it simple and safe)
            if any(in_triangle(ring[j], a, b, c) for j in order if j not in (i_prev, i, i_next)):
                continue
            triangles += [i_prev, i, i_next]
            order.pop(k)
            start = k % len(order)
            cut = True
            break
        if not cut:
            raise ValueError("no ear found")
    triangles += order
    return triangles


def ring_size_km(ring):
    """How big a ring is: the longer side of its box, in km."""
    lons = [p[0] for p in ring]
    lats = [p[1] for p in ring]
    middle = ((min(lons) + max(lons)) / 2, (min(lats) + max(lats)) / 2)
    return max(km_between((min(lons), middle[1]), (max(lons), middle[1])),
               km_between((middle[0], min(lats)), (middle[0], max(lats))))


def label_point(ring):
    """A good place for the state's name: the middle of the widest east-west line through the ring,
    looked for on many north-south levels (works for odd shapes where the plain centre falls outside)."""
    lats = [p[1] for p in ring]
    low, high = min(lats), max(lats)
    best, best_width = None, -1.0
    levels = 40  # how many east-west lines are tried
    for step in range(1, levels):
        lat = low + (high - low) * step / levels
        # Where this line crosses the ring's edges, sorted west to east; inside parts are between pairs
        crossings = []
        for i in range(len(ring)):
            (x1, y1), (x2, y2) = ring[i], ring[(i + 1) % len(ring)]
            if (y1 > lat) != (y2 > lat):
                crossings.append(x1 + (lat - y1) * (x2 - x1) / (y2 - y1))
        crossings.sort()
        for west, east in zip(crossings[0::2], crossings[1::2]):
            # Prefer lines near the middle height a little, so names don't sit at a thin tip
            middle_bonus = 1.0 - 0.3 * abs(step / levels - 0.5)
            width = (east - west) * middle_bonus
            if width > best_width:
                best_width = width
                best = ((west + east) / 2, lat)
    return best if best else ring[0]


def main():
    download_source()
    with open(SOURCE_FILE, "r", encoding="utf-8") as f:
        topology = json.load(f)
    with open(FACTS_FILE, "r", encoding="utf-8") as f:
        wanted_states = {s["name"] for s in json.load(f)["states"]}

    raw_arcs = decode_arcs(topology)
    geometries = topology["objects"]["states"]["geometries"]

    # 1) How many states use each arc: 2 = a border between states, 1 = India's own border
    use_count = [0] * len(raw_arcs)
    for geometry in geometries:
        polygons = geometry["arcs"] if geometry["type"] == "MultiPolygon" else [geometry["arcs"]]
        for polygon in polygons:
            for ring in polygon:
                for index in ring:
                    use_count[index if index >= 0 else ~index] += 1

    # 2) Simplify every arc once (both neighbours use the same simplified line)
    simple_arcs = [simplify_open(arc, ARC_TOLERANCE) if len(arc) > 2 else arc for arc in raw_arcs]

    # 3) Every state's fill
    states = []
    full_detail_rings = 0
    for geometry in geometries:
        name = geometry["properties"]["st_nm"]
        name = NAME_FIXES.get(name, name)
        polygons = geometry["arcs"] if geometry["type"] == "MultiPolygon" else [geometry["arcs"]]
        shapes = []
        dots = []
        biggest_ring, biggest_size = None, -1.0
        for polygon in polygons:
            outer = polygon[0]  # holes (polygon[1:]) are left out: the state inside the hole is drawn on top
            ring = ring_from_arcs(outer, simple_arcs)
            try:
                if len(ring) < 3 or crosses_itself(ring):
                    raise ValueError("simplified ring is broken")
                triangles = triangulate(ring)
            except ValueError:
                # The simplification broke this ring: fill it from the full-detail points instead
                ring = ring_from_arcs(outer, raw_arcs)
                if len(ring) < 3:
                    continue  # a speck too small to draw at all
                try:
                    triangles = triangulate(ring)
                except ValueError:
                    print(f"  WARNING {name}: one small ring could not be filled and is left out")
                    continue
                full_detail_rings += 1
            shapes.append({"lon": [p[0] for p in ring], "lat": [p[1] for p in ring], "triangles": triangles})
            size = ring_size_km(ring)
            is_island = all(use_count[i if i >= 0 else ~i] == 1 for i in outer)  # only sea around it
            if size < DOT_ISLAND_KM and is_island:
                # A tiny island: also a dot at its middle, so it shows up on the whole-India map
                # (stored as {lon, lat} objects: Unity's JSON reader cannot read lists inside lists)
                dots.append({"lon": round(sum(p[0] for p in ring) / len(ring), DECIMALS),
                             "lat": round(sum(p[1] for p in ring) / len(ring), DECIMALS)})
            if size > biggest_size:
                biggest_ring, biggest_size = ring, size

        if not shapes:
            sys.exit(f"{name}: nothing could be drawn")
        label = label_point(biggest_ring)
        states.append({
            "name": name,
            "labelLon": round(label[0], DECIMALS),
            "labelLat": round(label[1], DECIMALS),
            "sizeKm": round(biggest_size),
            "shapes": shapes,
            "dots": dots,
        })

    # Big states first: small ones (Delhi, Chandigarh, Puducherry, inside or between big ones) are drawn on top
    states.sort(key=lambda s: -s["sizeKm"])

    # 4) The lines: state borders and India's own border
    def line(arc):
        points = []
        for point in arc:
            point = rounded(point)
            if not points or point != points[-1]:
                points.append(point)
        return {"lon": [p[0] for p in points], "lat": [p[1] for p in points]}

    state_borders = [line(simple_arcs[i]) for i in range(len(simple_arcs)) if use_count[i] >= 2]
    country_border = [line(simple_arcs[i]) for i in range(len(simple_arcs)) if use_count[i] == 1]

    # Checks: every state of the game is on the map, and Chandigarh, Delhi and Himachal are really there
    names = {s["name"] for s in states}
    missing = sorted(wanted_states - names)
    if missing:
        sys.exit(f"States of the game missing from the map: {missing}")
    for name, (lon, lat) in {"Chandigarh": (76.78, 30.73), "Delhi": (77.21, 28.61), "Himachal Pradesh": (77.17, 31.10)}.items():
        state = next(s for s in states if s["name"] == name)
        if not any(inside(list(zip(shape["lon"], shape["lat"])), (lon, lat)) for shape in state["shapes"]):
            sys.exit(f"{name}: its capital is not inside its shape (the data looks wrong)")

    output = {
        "source": "India Maps by udit-001 (github.com/udit-001/india-maps-data), official boundary of India",
        "note": "States and union territories of India. Points are longitude/latitude; triangles index into each "
                "shape's points. stateBorders are lines between states, countryBorder is India's coast and border.",
        "states": states,
        "stateBorders": state_borders,
        "countryBorder": country_border,
    }
    with open(OUTPUT_FILE, "w", encoding="utf-8") as f:
        json.dump(output, f, separators=(",", ":"))

    points = sum(len(shape["lon"]) for s in states for shape in s["shapes"])
    print(f"{len(states)} states, {points} fill points ({full_detail_rings} rings at full detail), "
          f"{len(state_borders)} state border lines, {len(country_border)} country border lines")
    print(f"Wrote {OUTPUT_FILE} ({os.path.getsize(OUTPUT_FILE) // 1024} KB)")


if __name__ == "__main__":
    main()
