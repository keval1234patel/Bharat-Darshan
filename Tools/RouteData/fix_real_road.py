"""
fix_real_road.py - the LAST step of the data pipeline: checks every board of india_network.json against the REAL
road (the OSRM driving path) and fixes what is wrong.

Why: build_network.py chose towns, rivers and famous places near a simplified straight line between ~10 waypoint
towns per highway, and add_city_icons.py stood hand-written city sights 12/18 km out of town as if right beside
the road. A data audit (Dec 2026) found river boards for rivers the road never crosses, big rivers with no
board, towns far away from the road, and famous places shown at the wrong distance.

What it does, road by road:
  1. Rivers the road crosses (River boards with offKm 0):
       - a board whose river the real road never crosses is removed,
       - a board in the wrong place is moved to the real crossing,
       - a real crossing of a known river that has no board gets one. Known = it has facts in india_facts.json
         (and, when those facts list states, it is in one of them, so the Gomti at Dwarka is not taken for the
         Gomti of Lucknow), or its river has a Wikidata entry.
     Crossings come from raw/real_rivers_<road>.json and raw/real_rivers_rel_<road>.json (fetch_real_rivers.py).
  2. Towns: a town TOWN_MAX_OFF_KM km or more from the real road is removed (cities always stay).
  3. Famous places: nothing is removed. Each board moves to where the road comes closest to the place, and its
     offKm/side say how far away the place really is and on which side ("Jim Corbett · 24 km →").
     Positions come from the OpenStreetMap caches in raw/, raw/extra_places_on_roads.json and, for the
     hand-written city sights, place_coords.json (kept in git, checked by hand against Wikidata).
  4. Boards are kept at least MIN_GAP_KM apart, so two never stand on top of each other.

Running it twice is safe: a second run finds nothing more to change.
Run:  python fix_real_road.py      (after fetch_real_rivers.py, add_city_icons.py and merge_city_quiz.py)
      python fix_real_road.py --dry-run   (only prints what would change)
"""

import difflib
import json
import math
import os
import re
import shutil
import sys
import unicodedata
from collections import Counter

# Reuse the name helpers of the network builder, so names match the boards it made
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import build_routes as br  # noqa: E402

# Downloaded map data (not in git)
RAW_DIR = os.path.join(HERE, "raw")
# The game's data folder
DATA_DIR = os.path.join(HERE, "..", "..", "Assets", "_Game", "Resources", "Data")
NETWORK_FILE = os.path.join(DATA_DIR, "india_network.json")
FACTS_FILE = os.path.join(DATA_DIR, "india_facts.json")
# Real positions of the hand-written city sights (name -> lat, lon, source)
PLACE_COORDS_FILE = os.path.join(HERE, "place_coords.json")

# A town this far (km) or more from the real road is not "on the road" and is removed
TOWN_MAX_OFF_KM = 7.0
# A river board this close (km) to its real crossing counts as right
RIVER_OK_KM = 3.0
# Two crossings of the same river closer than this (km) are one crossing (a river winding under the road)
SAME_CROSSING_KM = 5.0
# Famous-place boards stay this far (km) from both cities, where the road split prompt is on screen
CITY_CLEAR_KM = 8.0
# Boards never stand closer than this to each other (1 game km is only 13 m of running)
MIN_GAP_KM = 1.2
# How alike (0..1) two spellings must be to count as the same river name
SPELLING_OK = 0.85
# Two rivers with different names for the same water
# River names the map data spells differently from reputable sources: key -> the right board name
#   Sesa -> Sessa: the Dibrugarh river is "Sessa" in the Assam government's press notes, the Sentinel, the Assam
#   Tribune and the Sessa tea garden named after it; OSM copies the Survey of India spelling "Sesa".
RIVER_NAME_FIXES = {"sesa": "Sessa River"}
# A "name" that is really a map reference code (STR6, K100, BP142): never shown as a river
CODE_NAME = re.compile(r"^[A-Z]{1,5}[- ]?\d+[A-Z]?$")
# Famous-place boards whose map entry is wrong: map name -> None (removed) or the right name and type.
# Checked by hand in the OSM data (Jan 2027).
PLACE_FIXES = {
    "Were": None,   # a junk entry in Jamshedpur: name "were", house number "indi", tagged both Hindu and Sunni
    "Mosq": None,   # an unnamed place of worship in Kerala ("Mosq" is a shorthand, not a name)
    # a Baptist church in Nagaland ("Akukuho" means church in the Sumi language), not a temple
    "Sumi Baptist Akukuho PWD Colony": {"name": "Sumi Baptist Church, PWD Colony", "type": "Church"},
}
# Real rivers whose map line is not linked to a Wikidata river, checked by hand (each has an English Wikipedia
# article): they get a board like any known river
HAND_CHECKED_RIVERS = {"vaitarna"}
# No new river board within this many km of another one: it is the same river under another name ('Tawi' / 'Tavi',
# 'Dakshina Pinakini' / 'Ponnaiyar') or two rivers where they meet, and the game shows only one bridge there
SAME_SPOT_KM = 1.0
# ('Jamuna' is left out on purpose: on India's roads it is a small river of Assam, not the Yamuna or Brahmaputra)
RIVER_ALIASES = {"ganga": "ganges", "saryu": "ghaghara", "sarayu": "ghaghara"}


def load(path):
    """Reads a JSON file, or None when it is missing."""
    if not os.path.exists(path):
        return None
    with open(path, encoding="utf-8") as f:
        return json.load(f)


class Path:
    """The real road as a line in flat km, with the km along it of every point."""

    def __init__(self, latlon):
        self.ref = sum(p[0] for p in latlon) / len(latlon)  # middle latitude, for the flat projection
        self.xy = [self.to_xy(p[0], p[1]) for p in latlon]  # every point in flat km (x east, y north)
        self.cum = [0.0]  # km along the road at every point
        for a, b in zip(self.xy, self.xy[1:]):
            self.cum.append(self.cum[-1] + math.dist(a, b))

    def to_xy(self, lat, lon):
        """Latitude/longitude to flat km around this road's middle latitude."""
        return (lon * 111.32 * math.cos(math.radians(self.ref)), lat * 110.57)

    def project(self, lat, lon):
        """(distance from the road km, km along the road, 'L' or 'R') of a point."""
        p = self.to_xy(lat, lon)
        best = (1e9, 0.0, "R")
        for i in range(len(self.xy) - 1):
            a, b = self.xy[i], self.xy[i + 1]
            dx, dy = b[0] - a[0], b[1] - a[1]
            seg = dx * dx + dy * dy
            t = 0.0 if seg == 0 else max(0.0, min(1.0, ((p[0] - a[0]) * dx + (p[1] - a[1]) * dy) / seg))
            q = (a[0] + t * dx, a[1] + t * dy)
            d = math.dist(p, q)
            if d < best[0]:
                cross = dx * (p[1] - a[1]) - dy * (p[0] - a[0])  # > 0: the point is left of the driving direction
                best = (d, self.cum[i] + t * math.sqrt(seg), "L" if cross > 0 else "R")
        return best

    def point_at(self, km):
        """(flat point, driving direction) at a km along the road."""
        km = max(0.0, min(self.cum[-1], km))
        for i in range(len(self.xy) - 1):
            if self.cum[i + 1] >= km:
                a, b = self.xy[i], self.xy[i + 1]
                seg = self.cum[i + 1] - self.cum[i]
                t = 0.0 if seg == 0 else (km - self.cum[i]) / seg
                return (a[0] + t * (b[0] - a[0]), a[1] + t * (b[1] - a[1])), (b[0] - a[0], b[1] - a[1])
        return self.xy[-1], (self.xy[-1][0] - self.xy[-2][0], self.xy[-1][1] - self.xy[-2][1])

    def distance_from(self, km, lat, lon):
        """(straight distance km, 'L'/'R') from the road point at km to a place."""
        (x, y), (dx, dy) = self.point_at(km)
        p = self.to_xy(lat, lon)
        cross = dx * (p[1] - y) - dy * (p[0] - x)
        return math.dist((x, y), p), ("L" if cross > 0 else "R")

    def crossings(self, way_latlon):
        """km along the road of every place where a waterway line crosses it."""
        w = [self.to_xy(p[0], p[1]) for p in way_latlon]
        wx = [p[0] for p in w]
        wy = [p[1] for p in w]
        box = (min(wx) - 0.1, max(wx) + 0.1, min(wy) - 0.1, max(wy) + 0.1)  # quick filter
        hits = []
        for i in range(len(self.xy) - 1):
            a, b = self.xy[i], self.xy[i + 1]
            if max(a[0], b[0]) < box[0] or min(a[0], b[0]) > box[1] or max(a[1], b[1]) < box[2] or min(a[1], b[1]) > box[3]:
                continue
            for j in range(len(w) - 1):
                t = seg_intersect(a, b, w[j], w[j + 1])
                if t is not None:
                    hits.append(self.cum[i] + t * math.dist(a, b))
        return hits


def seg_intersect(a, b, c, d):
    """Fraction along a-b where it crosses c-d, or None when they do not cross."""
    r = (b[0] - a[0], b[1] - a[1])
    s = (d[0] - c[0], d[1] - c[1])
    den = r[0] * s[1] - r[1] * s[0]
    if abs(den) < 1e-12:
        return None
    t = ((c[0] - a[0]) * s[1] - (c[1] - a[1]) * s[0]) / den
    u = ((c[0] - a[0]) * r[1] - (c[1] - a[1]) * r[0]) / den
    return t if 0 <= t <= 1 and 0 <= u <= 1 else None


def plain(text):
    """Text without accent marks: 'Kāveri' -> 'Kaveri'."""
    return "".join(ch for ch in unicodedata.normalize("NFKD", text) if not unicodedata.combining(ch))


def river_key(name):
    """A river name reduced for matching: 'KALU NADI', 'Kalu River' and 'Kalu (fleuve)' all become 'kalu'."""
    name = re.sub(r"\(.*?\)", " ", plain(name))  # no accents, no "(river)" notes in other languages
    n = re.sub(r"\b(river|nadi|nala|nallah|nalla|nullah|odai|vagu|vanka|khadi|creek|canal|the)\b", " ", name.lower())
    n = re.sub(r"[^a-z]", "", n)
    return RIVER_ALIASES.get(n, n)


def known_rivers():
    """key -> list of (display name, set of states or empty = anywhere) of every river with facts in india_facts.json."""
    facts = load(FACTS_FILE) or {}
    known = {}
    for river in facts.get("rivers", []):
        states = {st.lower() for st in (river.get("states") or [])}
        for spelling in {river.get("key", ""), river.get("name", "")} | set(river.get("aliases") or []):
            if spelling:
                known.setdefault(river_key(spelling), []).append((river["name"], states))
    return known


def facts_name(key, state, known):
    """The facts name of the river 'key' at a bridge in 'state', or None when the game has no facts for it there."""
    for name, states in known.get(key, []):
        if not states or not state or state.lower() in states:
            return name
    return None


def state_at(road, km):
    """The state at a km of the road: that of the last town at or before it (as the game tells it)."""
    state = road["towns"][0].get("state", "") if road["towns"] else ""
    for town in road["towns"]:
        if town["km"] <= km:
            state = town.get("state", state)
    return state


def real_crossings(path, scale, road_id):
    """Every waterway the real road crosses: list of (game km, key, board name, is a river, has wikidata)."""
    data = load(os.path.join(RAW_DIR, f"real_rivers_{road_id}.json"))
    if data is None:
        return None
    # names of the whole rivers (with a Wikidata entry) that this road's river lines belong to
    rel_keys = set()
    for rel in (load(os.path.join(RAW_DIR, f"real_rivers_rel_{road_id}.json")) or {}).get("elements", []):
        rel_keys |= {river_key(rel["tags"][t]) for t in ("name:en", "name") if rel.get("tags", {}).get(t)}
    found = []
    for way in data.get("elements", []):
        tags = way.get("tags", {})
        if not way.get("geometry"):
            continue
        spellings = {tags.get(t) for t in ("name:en", "name", "alt_name", "old_name", "official_name") if tags.get(t)}
        keys = {river_key(s) for s in spellings} - {""}
        name = br.english_name(tags) or tags.get("name", "")
        for hit in path.crossings([(p["lat"], p["lon"]) for p in way["geometry"]]):
            found.append({"km": round(hit * scale, 1), "keys": keys, "name": name,
                          "river": tags.get("waterway") == "river",
                          "wikidata": bool(tags.get("wikidata")) or bool(keys & (rel_keys | HAND_CHECKED_RIVERS))})
    return found


def is_code(name):
    """True when a river 'name' is a map reference code ('STR6 River', 'K100'), not a real name."""
    return bool(CODE_NAME.match(re.sub(r"\s+(river|nadi)$", "", name.strip(), flags=re.I)))


def board_name(osm_name, key, state, known):
    """The board title for a new river crossing: the facts name when the river has facts there ('Ganga River')."""
    if key in RIVER_NAME_FIXES:
        return RIVER_NAME_FIXES[key]
    name = facts_name(key, state, known) or plain(br.tidy_name(osm_name))
    return name if name.lower().endswith(("river", "nadi")) else name + " River"


def fix_rivers(road, path, scale, known, stats):
    """Removes, moves and adds the boards of rivers the road crosses. Returns the new river boards."""
    crossings = real_crossings(path, scale, road["id"])
    old = [lm for lm in road["landmarks"] if lm["type"] == "River" and lm.get("offKm", 0) == 0]
    if crossings is None:  # no river data for this road: leave its boards as they are
        stats["rivers kept (no data)"] += len(old)
        return old
    kept, used_keys = [], set()
    for board in old:
        if is_code(board["name"]):
            stats["river boards removed (map code, not a name)"] += 1
            continue
        key = river_key(board["name"])  # matched with the map's spelling ...
        fixed = next((k for k, v in RIVER_NAME_FIXES.items() if river_key(v) == key), None)
        if fixed:  # ... a board already renamed ("Sessa") still finds its river ("Sesa") on the second run
            key = fixed
        board = {**board, "name": RIVER_NAME_FIXES.get(key, board["name"])}  # ... and shown with the right one
        hits = [c for c in crossings if key in c["keys"]]
        if not hits:  # near-identical spellings ('Vishwamitry' / 'Vishwamitri')
            hits = [c for c in crossings if any(difflib.SequenceMatcher(None, key, k).ratio() >= SPELLING_OK for k in c["keys"])]
        if not hits:
            stats["river boards removed (not crossed)"] += 1
            continue
        best = min(hits, key=lambda c: abs(c["km"] - board["km"]))
        if abs(best["km"] - board["km"]) > RIVER_OK_KM:
            stats["river boards moved"] += 1
        else:
            stats["river boards already right"] += 1
        # two old boards can land on the same crossing (Um Ngot / Umngot): keep one
        if any(river_key(k["name"]) == key and abs(k["km"] - best["km"]) < SAME_CROSSING_KM for k in kept):
            stats["river boards removed (duplicate)"] += 1
            continue
        kept.append({**board, "km": best["km"]})
        used_keys.add(key)
    # real crossings of known rivers with no board
    for c in sorted(crossings, key=lambda c: c["km"]):
        if not c["river"]:
            continue
        state = state_at(road, c["km"])
        key = next((k for k in c["keys"] if facts_name(k, state, known)), None) or (sorted(c["keys"])[0] if c["keys"] else "")
        if not key or not (facts_name(key, state, known) or c["wikidata"]):
            continue
        if key in used_keys or any(river_key(k["name"]) == key and abs(k["km"] - c["km"]) < SAME_CROSSING_KM for k in kept):
            continue
        if is_code(c["name"]):
            continue
        if any(abs(k["km"] - c["km"]) < SAME_SPOT_KM for k in kept):
            continue  # a board already stands here: the same river under another name, or where two rivers meet
        kept.append({"name": board_name(c["name"], key, state, known), "type": "River", "km": c["km"], "offKm": 0, "side": "L"})
        used_keys.add(key)
        stats["river boards added"] += 1
    return kept


def fix_towns(road, path, stats):
    """Removes towns that are not near the real road; cities and the end city always stay."""
    towns = road["towns"]
    kept = []
    for i, town in enumerate(towns):
        off = path.project(town["lat"], town["lon"])[0]
        if off >= TOWN_MAX_OFF_KM and not town.get("isCity") and i != len(towns) - 1:
            stats["towns removed (far from road)"] += 1
            continue
        kept.append(town)
    return kept


def place_positions(road_id, extra_by_road, place_coords):
    """name -> list of (lat, lon) candidates for the famous places of one road."""
    elements = ((load(os.path.join(RAW_DIR, f"landmarks_{road_id}.json")) or {}).get("elements", []) +
                (load(os.path.join(RAW_DIR, f"near_{road_id}.json")) or {}).get("elements", []))
    found = {}
    for e in elements:
        name = br.english_name(e.get("tags", {}))
        lat = e.get("lat") or e.get("center", {}).get("lat")
        lon = e.get("lon") or e.get("center", {}).get("lon")
        if name and lat is not None:
            found.setdefault(br.tidy_name(name), []).append((lat, lon))
    for x in extra_by_road.get(road_id, []):
        found.setdefault(x["name"], []).append((x["lat"], x["lon"]))
    for name, p in place_coords.items():
        found.setdefault(name, []).append((p["lat"], p["lon"]))
    return found


def fix_places(road, path, scale, positions, stats, missing):
    """Moves each famous-place board to where the road comes closest, with the real distance and side."""
    total = road["totalKm"]
    out = []
    for board in road["landmarks"]:
        if board["type"] == "River" and board.get("offKm", 0) == 0:
            continue  # rivers the road crosses are handled by fix_rivers
        fix = PLACE_FIXES.get(board["name"], "keep")
        if fix is None:
            stats["place boards removed (wrong map entry)"] += 1
            continue
        map_name = board["name"]
        if fix != "keep":  # the right name and type; the position is still found under the map's name
            board = {**board, **fix}
            stats["place boards renamed"] += 1
        else:  # already renamed on an earlier run: find its map name again
            map_name = next((k for k, v in PLACE_FIXES.items() if v and v["name"] == board["name"]), board["name"])
        cands = positions.get(map_name, [])
        if not cands:
            missing.append(f"{road['id']}: {board['name']}")
            out.append(board)
            continue
        def board_km(ll):
            """Where this candidate's board stands: the nearest road point, kept clear of both cities."""
            km = path.project(*ll)[1] * scale
            if total > 2 * CITY_CLEAR_KM + 2:
                km = max(CITY_CLEAR_KM, min(total - CITY_CLEAR_KM, km))
            return km

        # the candidate that fits the board best (a name can exist twice along a long road). It is compared by
        # where ITS board would stand, so a second run picks the same place again.
        lat, lon = min(cands, key=lambda ll: abs(board_km(ll) - board["km"]) + path.project(*ll)[0])
        km = board_km((lat, lon))
        dist, side = path.distance_from(km / scale, lat, lon)
        out.append({**board, "km": round(km, 1), "offKm": int(round(dist)), "side": side})
    return out


def is_crossing(board):
    """True for the board of a river the road crosses (a bridge)."""
    return board["type"] == "River" and board.get("offKm", 0) == 0


def board_tuple(board):
    """Everything a player sees of a board, to tell whether a run changed it."""
    return (board["name"], board["type"], board["km"], board.get("offKm"), board.get("side"))


def spread(landmarks, total):
    """Sorts boards by km and keeps them MIN_GAP_KM apart; river bridges stay where the river really is."""
    landmarks.sort(key=lambda lm: lm["km"])
    fixed = [lm["km"] for lm in landmarks if lm["type"] == "River" and lm.get("offKm", 0) == 0]
    placed = []
    for lm in landmarks:
        if lm["type"] == "River" and lm.get("offKm", 0) == 0:
            placed.append(lm)
            continue
        km = lm["km"]
        for _ in range(50):  # step forward until the spot is free of every board and bridge
            taken = [p["km"] for p in placed] + fixed
            if all(abs(km - t) >= MIN_GAP_KM for t in taken) or km + MIN_GAP_KM > total - 1:
                break
            km += MIN_GAP_KM / 2
        placed.append({**lm, "km": round(km, 1)})
    placed.sort(key=lambda lm: lm["km"])
    return placed


def main():
    """Fixes every road of india_network.json and writes it back (a backup is kept in raw/)."""
    network = load(NETWORK_FILE)
    known = known_rivers()
    extra = load(os.path.join(RAW_DIR, "extra_places_on_roads.json")) or []
    extra_by_road = {}
    for x in extra:
        extra_by_road.setdefault(x["road"], []).append(x)
    place_coords = {k: v for k, v in (load(PLACE_COORDS_FILE) or {}).items() if not k.startswith("_")}
    stats, missing = Counter(), []

    for road in network["roads"]:
        osrm = load(os.path.join(RAW_DIR, f"osrm_{road['id']}.json"))
        if not osrm:
            print(f"  {road['id']}: no real path cached (run real_road_km.py) - left as it is")
            continue
        path = Path(osrm)
        scale = road["totalKm"] / path.cum[-1]  # game km per path km
        road["landmarks"] = road.get("landmarks") or []
        rivers = fix_rivers(road, path, scale, known, stats)
        positions = place_positions(road["id"], extra_by_road, place_coords)
        places = fix_places(road, path, scale, positions, stats, missing)
        road["towns"] = fix_towns(road, path, stats)
        before = Counter(board_tuple(lm) for lm in road["landmarks"] if not is_crossing(lm))
        road["landmarks"] = spread(rivers + places, road["totalKm"])
        after = Counter(board_tuple(lm) for lm in road["landmarks"] if not is_crossing(lm))
        stats["place boards corrected"] += sum((after - before).values())

    if "--dry-run" not in sys.argv:
        shutil.copy(NETWORK_FILE, os.path.join(RAW_DIR, "india_network.before_fix_real_road.json"))
        with open(NETWORK_FILE, "w", encoding="utf-8") as f:
            json.dump(network, f, ensure_ascii=False, indent=1)
    for k, v in sorted(stats.items()):
        print(f"{k}: {v}")
    if missing:
        print(f"places with no known position ({len(missing)}), left as they were:")
        for m in missing:
            print("  " + m)


if __name__ == "__main__":
    main()
