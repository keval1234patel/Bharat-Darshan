"""
fetch_extra_places.py - finds the tunnels, waterfalls and mountain passes that lie on (or right beside)
the game's highways, such as the Atal Tunnel or the waterfall at Sissu.

The main road builder (build_routes.py) only asks OpenStreetMap for temples, forts, parks and other
"Wikidata" places, so road tunnels, waterfalls and mountain passes were never found. This script:
  1. downloads every NAMED waterfall, mountain pass and road tunnel in India in ONE Overpass query
     (cached in raw/extra_places_india.json, so it is only downloaded once)
  2. measures how far each one is from every highway of the game, using the real road shapes from OSRM
     (raw/osrm_<road>.json, saved by real_road_km.py)
  3. writes raw/extra_places_on_roads.json: each place that is close enough, with its road, the km along
     the road where the runner passes it, how far off the road it is and on which side

A person then picks the truly famous ones and writes their facts (add_extra_places.py does the merge).

Run:  python fetch_extra_places.py
Data: (c) OpenStreetMap contributors, ODbL.
"""

import json
import math
import os
import sys
import time
import urllib.parse
import urllib.request

# The folder of this script, and the shared settings and helpers of the route builder
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import build_routes as br  # noqa: E402  (must come after the path change)

# Where the downloaded and measured data go
RAW_DIR = os.path.join(HERE, "raw")
DOWNLOAD_FILE = os.path.join(RAW_DIR, "extra_places_india.json")
RESULT_FILE = os.path.join(RAW_DIR, "extra_places_on_roads.json")

# The game's road network (for road ids and their real lengths)
NETWORK_FILE = os.path.join(HERE, "..", "..", "Assets", "_Game", "Resources", "Data", "india_network.json")

# India's bounding box (south, west, north, east) for the Overpass query
INDIA_BBOX = "6.0,68.0,37.6,97.6"

# How close to the road a place must be (km). A tunnel must be ON the road (the road goes through it);
# a waterfall or pass may be a little off it (a pass is often a few hundred metres above the road line).
MAX_OFF_ROAD_KM = {"Tunnel": 0.4, "Waterfall": 2.0, "Mountain Pass": 2.0}

# The road shapes are simplified to points about this far apart (km) before measuring, to keep it quick
SIMPLIFY_STEP_KM = 0.25

# The middle latitude used for the flat-map conversion (like build_routes.py)
REFERENCE_LATITUDE = 22.0

# Seconds to wait for the (big) Overpass answer
DOWNLOAD_TIMEOUT_SECONDS = 600


def overpass_query():
    """The one Overpass query: named waterfalls, named mountain passes and named road tunnels in India."""
    return f"""
    [out:json][timeout:{DOWNLOAD_TIMEOUT_SECONDS}][bbox:{INDIA_BBOX}];
    (
      nwr["waterway"="waterfall"]["name"];
      node["mountain_pass"="yes"]["name"];
      way["highway"]["tunnel"="yes"]["name"];
    );
    out center tags;
    """


def download_places():
    """Downloads the places once (or reads the cached copy). Tries each Overpass server in turn."""
    if os.path.exists(DOWNLOAD_FILE):
        with open(DOWNLOAD_FILE, "r", encoding="utf-8") as cached:
            return json.load(cached)["elements"]
    body = urllib.parse.urlencode({"data": overpass_query()}).encode("utf-8")
    for url in br.OVERPASS_URLS:
        try:
            print(f"downloading from {url.split('/')[2]} ...")
            request = urllib.request.Request(url, data=body, headers={"User-Agent": br.USER_AGENT})
            with urllib.request.urlopen(request, timeout=DOWNLOAD_TIMEOUT_SECONDS) as response:
                data = json.loads(response.read().decode("utf-8"))
            os.makedirs(RAW_DIR, exist_ok=True)
            with open(DOWNLOAD_FILE, "w", encoding="utf-8") as out:
                json.dump(data, out, ensure_ascii=False)
            return data["elements"]
        except Exception as error:  # a busy server, a timeout or a broken answer: try the next server
            print(f"  failed: {error}")
            time.sleep(10)
    raise SystemExit("No Overpass server answered. Try again later.")


def kind_of(tags):
    """What kind of place an OpenStreetMap element is (None when it is none of ours)."""
    if tags.get("waterway") == "waterfall":
        return "Waterfall"
    if tags.get("mountain_pass") == "yes":
        return "Mountain Pass"
    if tags.get("tunnel") == "yes":
        return "Tunnel"
    return None


def simplified_road(points):
    """The road shape as flat x/y km points, keeping only points about SIMPLIFY_STEP_KM apart."""
    flat = [br.to_xy(lat, lon, REFERENCE_LATITUDE) for lat, lon in points]
    kept = [flat[0]]
    for point in flat[1:]:
        if br.distance_km(point, kept[-1]) >= SIMPLIFY_STEP_KM:
            kept.append(point)
    if kept[-1] != flat[-1]:
        kept.append(flat[-1])  # always keep the road's end
    return kept


def line_length_km(line):
    """The length of a flat x/y line in km."""
    return sum(br.distance_km(a, b) for a, b in zip(line, line[1:]))


def main():
    elements = download_places()
    print(f"{len(elements)} named waterfalls, passes and tunnels in India")

    with open(NETWORK_FILE, "r", encoding="utf-8") as network_file:
        roads = json.load(network_file)["roads"]

    # Each road's simplified shape and the factor from shape km to the game's real road km
    shapes = {}
    for road in roads:
        path = os.path.join(RAW_DIR, f"osrm_{road['id']}.json")
        if not os.path.exists(path):
            print(f"  no road shape for {road['id']}, skipped")
            continue
        with open(path, "r", encoding="utf-8") as shape_file:
            line = simplified_road(json.load(shape_file))
        length = line_length_km(line)
        if length > 0:
            # A box around the road (plus the widest allowed distance), so far-away places are skipped quickly
            margin = max(MAX_OFF_ROAD_KM.values())
            box = (min(x for x, _ in line) - margin, min(y for _, y in line) - margin,
                   max(x for x, _ in line) + margin, max(y for _, y in line) + margin)
            shapes[road["id"]] = (line, road["totalKm"] / length, box)

    found = []
    for element in elements:
        tags = element.get("tags", {})
        kind = kind_of(tags)
        name = tags.get("name:en") or tags.get("name")
        lat = element.get("lat") or element.get("center", {}).get("lat")
        lon = element.get("lon") or element.get("center", {}).get("lon")
        if not kind or not name or lat is None or lon is None:
            continue  # no usable name or position
        point = br.to_xy(lat, lon, REFERENCE_LATITUDE)
        for road_id, (line, factor, box) in shapes.items():
            if not (box[0] <= point[0] <= box[2] and box[1] <= point[1] <= box[3]):
                continue  # outside the road's box: cannot be near it
            off, along, side = br.project_with_side(point, line)
            if off <= MAX_OFF_ROAD_KM[kind]:
                found.append({"road": road_id, "name": name, "kind": kind, "km": round(along * factor, 1),
                              "offKm": round(off, 2), "side": side, "lat": round(lat, 5), "lon": round(lon, 5),
                              "wikidata": tags.get("wikidata", ""), "length": tags.get("length", "")})

    found.sort(key=lambda place: (place["road"], place["km"]))
    with open(RESULT_FILE, "w", encoding="utf-8") as out:
        json.dump(found, out, ensure_ascii=False, indent=1)
    print(f"{len(found)} places on or beside the game's roads -> {RESULT_FILE}")


if __name__ == "__main__":
    main()
