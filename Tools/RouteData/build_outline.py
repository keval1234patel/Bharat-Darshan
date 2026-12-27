"""
build_outline.py - makes the outline of India for the "My India" map (india_outline.json).

The outline follows India's OFFICIAL boundary (the way the Survey of India draws it): all of Jammu and Kashmir
and Ladakh, including Gilgit-Baltistan and Aksai Chin, plus the Andaman and Nicobar Islands and Lakshadweep.
Maps shown in India must use this boundary, so the game must not use a "world view" outline.

Source: Natural Earth 1:10m "admin 0 countries, India point of view" (public domain, naturalearthdata.com).
The file is downloaded once into raw/ (about 13 MB) and cached there.

What it does:
  1. Takes India's mainland (the biggest shape) and the island shapes.
  2. Simplifies the mainland (Douglas-Peucker) to a few hundred points, but keeps it detailed enough that
     EVERY city of india_network.json is inside it, with a little room to spare.
  3. Checks the simplified line never crosses itself (a crossing would break the colour fill).
  4. Cuts every shape into triangles (ear clipping), so the game can fill the land with colour.
  5. Island groups: big islands are kept as shapes, the tiny ones (all of Lakshadweep) become dots.

The game reads the result offline: Assets/_Game/Resources/Data/india_outline.json
Points are stored as longitude / latitude; the game turns them into map km itself (RouteGeometry.ToMap).

Run it from anywhere:   python build_outline.py
"""

import json
import math
import os
import sys
import urllib.request

# The folder of this script, the project folder, and the download cache folder
SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_DIR = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
RAW_DIR = os.path.join(SCRIPT_DIR, "raw")

# Where the boundary file comes from, and where it is cached
SOURCE_URL = ("https://raw.githubusercontent.com/nvkelso/natural-earth-vector/master/geojson/"
              "ne_10m_admin_0_countries_ind.geojson")
SOURCE_FILE = os.path.join(RAW_DIR, "ne_10m_admin_0_countries_ind.geojson")

# The game's city list (every city must be inside the outline) and the finished file
NETWORK_FILE = os.path.join(PROJECT_DIR, "Assets", "_Game", "Resources", "Data", "india_network.json")
OUTPUT_FILE = os.path.join(PROJECT_DIR, "Assets", "_Game", "Resources", "Data", "india_outline.json")

# Simplification of the mainland, in degrees (0.01 degree is about 1 km). We start coarse and make it finer
# until every city is inside; MAX_MAINLAND_POINTS stops it getting too heavy for the phone.
START_TOLERANCE = 0.08
SMALLEST_TOLERANCE = 0.01
MAX_MAINLAND_POINTS = 900

# A city must be at least this far inside the coast or border (km), so its dot is never drawn in the sea.
# Small on purpose: port cities like Panaji, Kochi and Puducherry are only 1-2 km from the real coast.
CITY_MARGIN_KM = 0.5

# The coast and border within this distance of a city keep their full detail (km)
KEEP_DETAIL_KM = 15.0

# Simplification of the islands (degrees), and the smallest island kept as a shape (km across);
# smaller islands are drawn as a dot
ISLAND_TOLERANCE = 0.02
SMALLEST_ISLAND_KM = 12.0

# The island groups: name shown on the map, and a box (lon min, lon max, lat min, lat max) that holds them
ISLAND_GROUPS = [
    ("Andaman and Nicobar Islands", (91.5, 94.5, 6.0, 14.5)),
    ("Lakshadweep", (71.0, 74.5, 7.5, 12.5)),
]

# About how many km one degree of latitude is (longitude degrees are shorter, see km_between)
KM_PER_DEGREE = 111.32


def download_source():
    """Downloads the boundary file once (cached in raw/)."""
    if os.path.exists(SOURCE_FILE):
        return
    os.makedirs(RAW_DIR, exist_ok=True)
    print(f"Downloading {SOURCE_URL} ...")
    request = urllib.request.Request(SOURCE_URL, headers={"User-Agent": "map-outline-builder"})
    with urllib.request.urlopen(request, timeout=300) as response, open(SOURCE_FILE, "wb") as out:
        out.write(response.read())


def india_shapes():
    """Every outer ring of India's shapes, as lists of (lon, lat), biggest first."""
    with open(SOURCE_FILE, "r", encoding="utf-8") as f:
        data = json.load(f)
    for feature in data["features"]:
        properties = feature["properties"]
        if properties.get("ADM0_A3") == "IND":
            geometry = feature["geometry"]
            polygons = geometry["coordinates"] if geometry["type"] == "MultiPolygon" else [geometry["coordinates"]]
            # Only the outer ring of each polygon (India's shapes have no holes worth drawing)
            rings = [[(float(lon), float(lat)) for lon, lat in polygon[0]] for polygon in polygons]
            for ring in rings:
                if ring[0] == ring[-1]:
                    ring.pop()  # GeoJSON repeats the first point at the end; we close the ring ourselves
            return sorted(rings, key=len, reverse=True)
    sys.exit("India was not found in the boundary file.")


def km_between(a, b):
    """Rough distance in km between two (lon, lat) points (flat map, fine for short distances)."""
    middle_lat = math.radians((a[1] + b[1]) / 2)
    dx = (a[0] - b[0]) * KM_PER_DEGREE * math.cos(middle_lat)
    dy = (a[1] - b[1]) * KM_PER_DEGREE
    return math.hypot(dx, dy)


def distance_to_segment(p, a, b):
    """Distance in degrees from point p to the segment a-b (used by the simplification)."""
    ax, ay = a
    bx, by = b
    px, py = p
    dx, dy = bx - ax, by - ay
    length_squared = dx * dx + dy * dy
    t = 0.0 if length_squared == 0 else max(0.0, min(1.0, ((px - ax) * dx + (py - ay) * dy) / length_squared))
    return math.hypot(px - (ax + t * dx), py - (ay + t * dy))


def simplify_open(points, tolerance):
    """Douglas-Peucker on an open line: keeps the first and last point and every point that matters."""
    keep = [False] * len(points)
    keep[0] = keep[-1] = True
    stack = [(0, len(points) - 1)]
    while stack:
        first, last = stack.pop()
        farthest, farthest_distance = -1, tolerance
        for i in range(first + 1, last):
            d = distance_to_segment(points[i], points[first], points[last])
            if d > farthest_distance:
                farthest, farthest_distance = i, d
        if farthest >= 0:
            keep[farthest] = True
            stack.append((first, farthest))
            stack.append((farthest, last))
    return [p for p, k in zip(points, keep) if k]


def simplify_ring(ring, tolerance, keep_near=()):
    """Douglas-Peucker on a closed ring. Points within KEEP_DETAIL_KM of a point in keep_near (the cities) are
    always kept, so river mouths and bays next to a port city are not cut off (the city would land in the sea).
    The ring is split at those kept points (and at its farthest point) and each piece is simplified on its own."""
    far = max(range(len(ring)), key=lambda i: (ring[i][0] - ring[0][0]) ** 2 + (ring[i][1] - ring[0][1]) ** 2)
    fixed = {0, far}
    for i, p in enumerate(ring):
        if any(km_between(p, city) <= KEEP_DETAIL_KM for city in keep_near):
            fixed.add(i)
    fixed = sorted(fixed)
    result = []
    for k, first in enumerate(fixed):
        last = fixed[(k + 1) % len(fixed)]
        piece = ring[first:last + 1] if last > first else ring[first:] + ring[:last + 1]
        result += simplify_open(piece, tolerance)[:-1]  # the piece's last point starts the next piece
    return result


def segments_cross(a, b, c, d):
    """True when segment a-b properly crosses segment c-d."""
    def side(p, q, r):
        return (q[0] - p[0]) * (r[1] - p[1]) - (q[1] - p[1]) * (r[0] - p[0])
    d1, d2 = side(c, d, a), side(c, d, b)
    d3, d4 = side(a, b, c), side(a, b, d)
    return ((d1 > 0) != (d2 > 0)) and ((d3 > 0) != (d4 > 0)) and d1 * d2 != 0 and d3 * d4 != 0


def crosses_itself(ring):
    """True when any two edges of the ring cross (neighbouring edges share a point, that is fine)."""
    n = len(ring)
    for i in range(n):
        a, b = ring[i], ring[(i + 1) % n]
        for j in range(i + 2, n):
            if i == 0 and j == n - 1:
                continue  # the first and last edge are neighbours
            if segments_cross(a, b, ring[j], ring[(j + 1) % n]):
                return True
    return False


def inside(ring, point):
    """True when the point (lon, lat) is inside the ring (ray casting)."""
    x, y = point
    result = False
    for i in range(len(ring)):
        x1, y1 = ring[i]
        x2, y2 = ring[(i + 1) % len(ring)]
        if (y1 > y) != (y2 > y) and x < x1 + (y - y1) * (x2 - x1) / (y2 - y1):
            result = not result
    return result


def km_to_edge(ring, point):
    """Shortest distance in km from the point to the ring's line."""
    best = float("inf")
    for i in range(len(ring)):
        a, b = ring[i], ring[(i + 1) % len(ring)]
        # Measure in a local km grid around the point, so east-west and north-south count the same
        scale = math.cos(math.radians(point[1]))
        pa = ((a[0] - point[0]) * scale, a[1] - point[1])
        pb = ((b[0] - point[0]) * scale, b[1] - point[1])
        best = min(best, distance_to_segment((0.0, 0.0), pa, pb) * KM_PER_DEGREE)
    return best


def signed_area(ring):
    """Area of the ring (positive when it goes round anticlockwise)."""
    return sum(ring[i][0] * ring[(i + 1) % len(ring)][1] - ring[(i + 1) % len(ring)][0] * ring[i][1]
               for i in range(len(ring))) / 2


def triangulate(ring):
    """Cuts a simple ring into triangles (ear clipping). Returns indices, three per triangle."""
    order = list(range(len(ring)))
    if signed_area(ring) < 0:
        order.reverse()  # work anticlockwise, so "convex" means a left turn

    def cross(o, a, b):
        return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])

    def in_triangle(p, a, b, c):
        return cross(a, b, p) >= 0 and cross(b, c, p) >= 0 and cross(c, a, p) >= 0

    triangles = []
    guard = 0
    while len(order) > 3:
        guard += 1
        if guard > len(ring) * len(ring):
            sys.exit("Could not cut the outline into triangles (does it cross itself?).")
        cut = False
        for k in range(len(order)):
            i_prev, i, i_next = order[k - 1], order[k], order[(k + 1) % len(order)]
            a, b, c = ring[i_prev], ring[i], ring[i_next]
            if cross(a, b, c) <= 0:
                continue  # a dent, not an ear
            # No other corner may sit inside the ear
            if any(in_triangle(ring[j], a, b, c) for j in order if j not in (i_prev, i, i_next)):
                continue
            triangles += [i_prev, i, i_next]
            order.pop(k)
            cut = True
            break
        if not cut:
            sys.exit("Could not cut the outline into triangles (no ear found).")
    triangles += order
    return triangles


def load_cities():
    """The game's cities as (name, (lon, lat))."""
    with open(NETWORK_FILE, "r", encoding="utf-8") as f:
        return [(c["name"], (c["lon"], c["lat"])) for c in json.load(f)["cities"]]


def build_mainland(ring, cities):
    """The simplest mainland outline that still has every city inside, with room to spare."""
    tolerance = START_TOLERANCE
    while True:
        simple = simplify_ring(ring, tolerance, [point for _, point in cities])
        outside = [name for name, point in cities
                   if not inside(simple, point) or km_to_edge(simple, point) < CITY_MARGIN_KM]
        if not outside and not crosses_itself(simple):
            print(f"  mainland: {len(simple)} points (tolerance {tolerance:.3f} degrees), all {len(cities)} cities inside")
            return simple
        if tolerance <= SMALLEST_TOLERANCE or len(simple) > MAX_MAINLAND_POINTS:
            sys.exit(f"Cities still outside or on the line at the finest outline: {outside}")
        print(f"  tolerance {tolerance:.3f}: {len(simple)} points, outside or too close: {outside or 'none'}"
              f"{', crosses itself' if crosses_itself(simple) else ''}")
        tolerance *= 0.8


def size_km(ring):
    """How big a shape is: the longer side of its box, in km."""
    lons = [p[0] for p in ring]
    lats = [p[1] for p in ring]
    middle = ((min(lons) + max(lons)) / 2, (min(lats) + max(lats)) / 2)
    return max(km_between((min(lons), middle[1]), (max(lons), middle[1])),
               km_between((middle[0], min(lats)), (middle[0], max(lats))))


def shape_entry(name, ring):
    """One shape for the JSON file: points (lon, lat, rounded) and its triangles.
    Rounded first, then cut, so the triangles fit the stored points exactly."""
    rounded = []
    for lon, lat in ring:
        point = (round(lon, 3), round(lat, 3))
        if not rounded or point != rounded[-1]:
            rounded.append(point)  # two points that round to the same place become one
    if len(rounded) > 1 and rounded[0] == rounded[-1]:
        rounded.pop()
    if crosses_itself(rounded):
        sys.exit(f"{name}: the rounded outline crosses itself.")
    return {
        "name": name,
        "lon": [p[0] for p in rounded],
        "lat": [p[1] for p in rounded],
        "triangles": triangulate(rounded),
    }


def main():
    download_source()
    rings = india_shapes()
    cities = load_cities()

    print("1/2 Mainland...")
    mainland = build_mainland(rings[0], cities)
    shapes = [shape_entry("India", mainland)]

    print("2/2 Islands...")
    dots, groups = [], []
    for group_name, (lon_min, lon_max, lat_min, lat_max) in ISLAND_GROUPS:
        members = [r for r in rings[1:]
                   if all(lon_min <= p[0] <= lon_max and lat_min <= p[1] <= lat_max for p in r)]
        kept_shapes, kept_dots = 0, 0
        for ring in members:
            simple = simplify_ring(ring, ISLAND_TOLERANCE)
            if size_km(ring) >= SMALLEST_ISLAND_KM and len(simple) >= 3 and not crosses_itself(simple):
                shapes.append(shape_entry(group_name, simple))
                kept_shapes += 1
            else:
                # A tiny island: one dot in its middle
                dots.append({"lon": round(sum(p[0] for p in ring) / len(ring), 3),
                             "lat": round(sum(p[1] for p in ring) / len(ring), 3)})
                kept_dots += 1
        all_points = [p for r in members for p in r]
        groups.append({
            "name": group_name,
            "lon": round(sum(p[0] for p in all_points) / len(all_points), 3),
            "lat": round(sum(p[1] for p in all_points) / len(all_points), 3),
        })
        print(f"  {group_name}: {len(members)} islands -> {kept_shapes} shapes, {kept_dots} dots")

    output = {
        "source": "Natural Earth (public domain), India point of view boundary",
        "note": "Official boundary of India. Points are longitude/latitude; triangles index into each shape's points.",
        "shapes": shapes,
        "dots": dots,
        "groups": groups,
    }
    with open(OUTPUT_FILE, "w", encoding="utf-8") as out:
        json.dump(output, out, ensure_ascii=False, separators=(",", ":"))
    print(f"Saved {OUTPUT_FILE} ({os.path.getsize(OUTPUT_FILE) // 1024} KB)")


if __name__ == "__main__":
    main()
