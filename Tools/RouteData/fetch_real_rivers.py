"""
fetch_real_rivers.py - downloads, for every highway of the game, the named rivers and streams that the REAL road
(the OSRM driving path in raw/osrm_<road>.json, made by real_road_km.py) passes over.

Why: build_network.py picked river boards near a simplified straight line between waypoint towns, so many boards
named rivers the real road never crosses (for example "Paora River" near Bhilad) and missed big ones it does
cross (the Narmada at Bharuch). fix_real_road.py uses these files to put river boards only where the road
really crosses a river.

What it does:
  1. asks OpenStreetMap (Overpass) for every named waterway within 80 m of the road line and saves the answer in
     raw/real_rivers_<road>.json;
  2. asks which whole rivers (OSM river relations with a Wikidata entry) those waterways belong to, and saves them
     in raw/real_rivers_rel_<road>.json. A single river line seldom carries a Wikidata tag, but its river does, so
     this tells a real named river (Vaitarna, Daman Ganga) from a nameless village stream.
Roads already saved are skipped, so a stopped run can simply be restarted.

Run:  python fetch_real_rivers.py          (after real_road_km.py; about 1 minute per road when the server is free)

Map data (c) OpenStreetMap contributors (ODbL).
"""

import json
import math
import os
import time
import urllib.parse
import urllib.request

# Where this script lives, so the paths work from any folder
HERE = os.path.dirname(os.path.abspath(__file__))
# Downloaded map data (not kept in git)
RAW_DIR = os.path.join(HERE, "raw")
# The game's road network file
NETWORK_FILE = os.path.join(HERE, "..", "..", "Assets", "_Game", "Resources", "Data", "india_network.json")
# Overpass servers, tried in turn when one is busy
SERVERS = ["https://overpass-api.de/api/interpreter", "https://overpass.private.coffee/api/interpreter"]
# A plain name for this tool (no personal details are sent)
AGENT = "BharatDarshanRouteData/1.0"
# Keep one road point about every this many km; the query treats the points as one line
STEP_KM = 0.3
# How close (metres) a waterway must come to the road line to be downloaded
AROUND_METRES = 80


def out_file(road_id):
    """The cache file of one road's waterways."""
    return os.path.join(RAW_DIR, f"real_rivers_{road_id}.json")


def rel_file(road_id):
    """The cache file of the whole rivers (with Wikidata) that one road's waterways belong to."""
    return os.path.join(RAW_DIR, f"real_rivers_rel_{road_id}.json")


def post(text, label):
    """Sends one Overpass query. Returns the answer, or None after several failures."""
    body = urllib.parse.urlencode({"data": text}).encode()
    for attempt in range(6):
        url = SERVERS[attempt % len(SERVERS)]
        try:
            request = urllib.request.Request(url, data=body, headers={"User-Agent": AGENT})
            with urllib.request.urlopen(request, timeout=700) as answer:
                return json.loads(answer.read().decode())
        except Exception as error:  # busy server: wait longer each time, then try the other one
            print(f"  {label}: {url.split('/')[2]} failed ({error}), retrying", flush=True)
            time.sleep(20 * (attempt + 1))
    return None


def query_relations(road_id, ways):
    """Asks which river relations (with a Wikidata entry) the given river ways belong to. Returns the answer or None."""
    ids = ",".join(str(w["id"]) for w in ways if w.get("tags", {}).get("waterway") == "river")
    if not ids:
        return {"elements": []}
    return post(f'[out:json][timeout:300];way(id:{ids});rel(bw)["waterway"]["wikidata"];out tags;', road_id)


def thin(path):
    """Keeps a path point about every STEP_KM km (plus the last one), so the query stays small."""
    kept, last = [path[0]], path[0]
    for point in path[1:]:
        dy = (point[0] - last[0]) * 110.57
        dx = (point[1] - last[1]) * 111.32 * math.cos(math.radians(point[0]))
        if math.hypot(dx, dy) >= STEP_KM:
            kept.append(point)
            last = point
    if kept[-1] != path[-1]:
        kept.append(path[-1])
    return kept


def query(road_id, path):
    """Asks Overpass for the named waterways along one road. Returns the answer, or None after several failures."""
    coords = ",".join(f"{lat:.5f},{lon:.5f}" for lat, lon in thin(path))
    text = (f'[out:json][timeout:600];way["waterway"~"^(river|stream|canal|drain)$"]["name"]'
            f"(around:{AROUND_METRES},{coords});out tags geom;")
    return post(text, road_id)


def main():
    """Downloads every road that is not saved yet."""
    network = json.load(open(NETWORK_FILE, encoding="utf-8"))
    roads = network["roads"]
    for index, road in enumerate(roads):
        if not os.path.exists(out_file(road["id"])):
            path = json.load(open(os.path.join(RAW_DIR, f"osrm_{road['id']}.json"), encoding="utf-8"))
            data = query(road["id"], path)
            if data is None:
                print(f"GAVE UP {road['id']} - run again later", flush=True)
                continue
            json.dump(data, open(out_file(road["id"]), "w", encoding="utf-8"), ensure_ascii=False)
            print(f"{index + 1}/{len(roads)} {road['id']}: {len(data.get('elements', []))} waterways", flush=True)
            time.sleep(3)  # be polite to the free server
        if not os.path.exists(rel_file(road["id"])):
            ways = json.load(open(out_file(road["id"]), encoding="utf-8")).get("elements", [])
            rels = query_relations(road["id"], ways)
            if rels is None:
                print(f"GAVE UP rivers of {road['id']} - run again later", flush=True)
                continue
            json.dump(rels, open(rel_file(road["id"]), "w", encoding="utf-8"), ensure_ascii=False)
            print(f"{index + 1}/{len(roads)} {road['id']}: {len(rels.get('elements', []))} whole rivers", flush=True)
            time.sleep(2)


if __name__ == "__main__":
    main()
