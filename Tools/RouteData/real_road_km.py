"""
real_road_km.py - makes the km of every town on the game's highways match the REAL road distance.

Why: build_network.py places towns along a simplified line (straight between ~10 waypoint towns per highway),
scaled to the highway's total length. Totals are right, but gaps between neighbouring towns can be 10-40 % short
where the real road curves (example: Sindkhed Raja -> Mandwa showed 25 km; by road it is about 40 km).

What it does, for each of the 32 highways in india_network.json:
  1. Asks the free OpenStreetMap routing service (OSRM) for the real driving path through the highway's
     waypoint towns (only map coordinates are sent). Answers are cached in raw/osrm_<road>.json.
  2. Removes the little "in and out" detours into waypoint town centres, so the path follows the highway itself.
  3. Measures each town's km along that real path (towns are projected onto it in driving order),
     sets the highway's total km to the real path length, and moves the landmarks along with the towns around them.
  4. Writes india_network.json again (a backup of the old file is kept in raw/).

Run:  python real_road_km.py            (downloads what is not cached yet, about 2 seconds per highway)
      python real_road_km.py --offline  (uses only cached paths)

Routing data (c) OpenStreetMap contributors (ODbL), route service: project-osrm.org.
"""

import json
import math
import os
import shutil
import sys
import time
import urllib.request

# Reuse the road list and helpers of the network builder
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_routes as br       # noqa: E402
import build_network as bn      # noqa: E402

# The public OSRM demo server (OpenStreetMap roads). Kept to one request every PAUSE_SECONDS, as its rules ask.
OSRM_URL = "https://router.project-osrm.org/route/v1/driving/"
PAUSE_SECONDS = 2.0
TIMEOUT_SECONDS = 90
RETRIES = 3

# Detour removal: when the path comes back within this distance of a point it already passed, after going at least
# MIN_LOOP_KM and at most MAX_LOOP_KM, the part in between was an in-and-out detour (into a town centre) and is cut
SAME_POINT_KM = 0.04
MIN_LOOP_KM = 0.3
MAX_LOOP_KM = 40.0
GRID_KM = 0.1   # size of the look-up grid cells for that search

# A town may be found this far back from the town before it (a town at a junction can project a little behind)
BACKTRACK_KM = 1.0

NETWORK_FILE = bn.OUTPUT_FILE
BACKUP_FILE = os.path.join(br.RAW_DIR, "india_network_before_real_km.json")


def road_id(from_id, to_id):
    """The id a highway has in india_network.json ("mumbai-nagpur")."""
    return from_id + "-" + to_id


def city_coordinates():
    """city id -> (lat, lon) from the network builder's city list."""
    return {c[0]: (c[4], c[5]) for c in bn.CITIES}


def fetch_path(rid, points, offline):
    """The real driving path through the points (lat, lon), as a list of (lat, lon). Cached in raw/."""
    cache = os.path.join(br.RAW_DIR, "osrm_" + rid + ".json")
    if os.path.exists(cache):
        with open(cache, encoding="utf-8") as f:
            return json.load(f)
    if offline:
        return None

    coords = ";".join("{:.5f},{:.5f}".format(lon, lat) for lat, lon in points)
    url = OSRM_URL + coords + "?overview=full&geometries=geojson&steps=false"
    for attempt in range(1, RETRIES + 1):
        try:
            time.sleep(PAUSE_SECONDS)
            request = urllib.request.Request(url, headers={"User-Agent": br.USER_AGENT})
            with urllib.request.urlopen(request, timeout=TIMEOUT_SECONDS) as answer:
                data = json.loads(answer.read().decode("utf-8"))
            if data.get("code") != "Ok" or not data.get("routes"):
                print("   OSRM said:", data.get("code"), data.get("message", ""))
                return None
            path = [(lat, lon) for lon, lat in data["routes"][0]["geometry"]["coordinates"]]
            os.makedirs(br.RAW_DIR, exist_ok=True)
            with open(cache, "w", encoding="utf-8") as f:
                json.dump(path, f)
            return path
        except Exception as error:  # network trouble or a busy server: wait longer and try again
            print("   try", attempt, "failed:", error)
            time.sleep(PAUSE_SECONDS * 5 * attempt)
    return None


def remove_detours(xy):
    """Cuts in-and-out detours: whenever the path returns to a point it passed a little earlier, the loop goes."""
    out, cum = [], []          # kept points and the km travelled up to each
    grid = {}                  # grid cell -> indices into out (some may be stale after cuts; checked on use)

    def cell(p):
        return (int(math.floor(p[0] / GRID_KM)), int(math.floor(p[1] / GRID_KM)))

    for p in xy:
        cut_to = None
        if out:
            cx, cy = cell(p)
            here = cum[-1] + br.distance_km(out[-1], p)
            for dx in (-1, 0, 1):
                for dy in (-1, 0, 1):
                    for j in grid.get((cx + dx, cy + dy), ()):
                        if j >= len(out):
                            continue  # removed by an earlier cut
                        loop = here - cum[j]
                        if MIN_LOOP_KM < loop < MAX_LOOP_KM and br.distance_km(out[j], p) < SAME_POINT_KM:
                            if cut_to is None or j < cut_to:
                                cut_to = j
        if cut_to is not None:
            del out[cut_to + 1:]
            del cum[cut_to + 1:]
            continue  # p is (almost) out[cut_to] itself
        cum.append(cum[-1] + br.distance_km(out[-1], p) if out else 0.0)
        out.append(p)
        grid.setdefault(cell(p), []).append(len(out) - 1)
    return out, cum


def project_forward(point, line, cum, min_along):
    """The closest spot on the path at or after min_along km. Returns (km off the road, km along the road)."""
    best = (float("inf"), min_along)
    for i in range(len(line) - 1):
        if cum[i + 1] < min_along:
            continue
        a, b = line[i], line[i + 1]
        seg = cum[i + 1] - cum[i]
        if seg <= 0:
            continue
        t = ((point[0] - a[0]) * (b[0] - a[0]) + (point[1] - a[1]) * (b[1] - a[1])) / (seg * seg)
        t = max(0.0, min(1.0, t))
        along = cum[i] + t * seg
        if along < min_along:
            continue
        closest = (a[0] + t * (b[0] - a[0]), a[1] + t * (b[1] - a[1]))
        off = br.distance_km(point, closest)
        if off < best[0]:
            best = (off, along)
    return best


def remap(old_km, anchors):
    """Moves a km on the old line to the new one, in proportion between the two nearest towns (anchors: (old, new))."""
    for (o1, n1), (o2, n2) in zip(anchors, anchors[1:]):
        if o1 <= old_km <= o2:
            return n1 if o2 == o1 else n1 + (old_km - o1) / (o2 - o1) * (n2 - n1)
    return anchors[-1][1] if old_km > anchors[-1][0] else anchors[0][1]


# Written into the network file's note once its km are measured (tells a fresh file from a measured one)
MEASURED_MARKER = "Town km measured along real road paths (OSRM, OpenStreetMap)."


def main():
    offline = "--offline" in sys.argv
    # Always start from the original (simplified-line) data, so running this again never measures twice.
    # A network file that has not been measured yet (just made by build_network.py, perhaps with new roads)
    # becomes the new original; an already measured one is measured again from the saved original.
    with open(NETWORK_FILE, encoding="utf-8") as f:
        current = json.load(f)
    if not os.path.exists(BACKUP_FILE) or MEASURED_MARKER not in current.get("note", ""):
        shutil.copyfile(NETWORK_FILE, BACKUP_FILE)
    with open(BACKUP_FILE, encoding="utf-8") as f:
        network = json.load(f)

    cities = city_coordinates()
    waypoints = {road_id(r[0], r[1]): r[4] for r in bn.ROADS}
    changed = 0

    for road in network["roads"]:
        rid = road["id"]
        start, end = cities[road["from"]], cities[road["to"]]
        points = [start] + [(lat, lon) for _, lat, lon in waypoints.get(rid, [])] + [end]
        path = fetch_path(rid, points, offline)
        if not path:
            print(rid, ": no real path, kept as it was")
            continue

        ref_lat = sum(p[0] for p in path) / len(path)
        xy, cum = remove_detours([br.to_xy(lat, lon, ref_lat) for lat, lon in path])
        total = cum[-1]

        # Towns in driving order: each one at or after the town before it
        towns = road["towns"]
        old_total = road["totalKm"]
        anchors = [(0.0, 0.0)]
        along_so_far = 0.0
        for i, town in enumerate(towns):
            old = town["km"]
            if i == len(towns) - 1 and town.get("isCity") and old >= old_total:
                new = total  # the destination city is the end of the road
            elif old <= 0:
                new = 0.0
            else:
                off, new = project_forward(br.to_xy(town["lat"], town["lon"], ref_lat), xy, cum, max(0.0, along_so_far - BACKTRACK_KM))
                new = max(new, along_so_far)
            along_so_far = new
            anchors.append((float(old), new))
            town["km"] = int(round(new))
        anchors.append((float(old_total), total))
        anchors.sort(key=lambda a: a[0])
        for k in range(1, len(anchors)):  # never backwards
            anchors[k] = (anchors[k][0], max(anchors[k][1], anchors[k - 1][1]))

        for landmark in road.get("landmarks", []):  # never past the (rounded) end of the road
            landmark["km"] = round(min(float(int(round(total))), remap(landmark["km"], anchors)), 1)

        print("{:28s} {:>5} km -> {:>5} km   (detours removed: {:.0f} km)".format(
            rid, old_total, int(round(total)), sum(br.distance_km(a, b) for a, b in zip(
                [br.to_xy(lat, lon, ref_lat) for lat, lon in path], [br.to_xy(lat, lon, ref_lat) for lat, lon in path[1:]])) - total))
        road["totalKm"] = int(round(total))
        # Two stops that ended up at the same km (a filler village right where a town is) would pop up
        # together: keep only the first one, and always the road's last town (its city)
        kept = []
        for i, town in enumerate(road["towns"]):
            last = i == len(road["towns"]) - 1
            if kept and not last and town["km"] <= kept[-1]["km"]:
                continue
            kept.append(town)
        road["towns"] = kept
        changed += 1

    if MEASURED_MARKER not in network.get("note", ""):
        network["note"] = (network.get("note", "") + " " + MEASURED_MARKER).strip()
    with open(NETWORK_FILE, "w", encoding="utf-8") as f:
        json.dump(network, f, ensure_ascii=False, indent=1)
    print("updated", changed, "of", len(network["roads"]), "highways ->", NETWORK_FILE)


if __name__ == "__main__":
    main()
