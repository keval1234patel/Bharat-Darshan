"""
build_routes.py - makes the game's route file (india_routes.json) from OpenStreetMap data.

What it does, step by step:
  1. Downloads every city and town in India from OpenStreetMap (Overpass API) - once, then cached.
  2. For each route (Nagpur -> Delhi, Bengaluru, Kolkata, Ahmedabad), draws a line through
     real waypoint towns on that highway and keeps the towns that lie close to the line.
  3. Asks OpenStreetMap which state each kept town is in (second small query, also cached).
  4. Finds famous places near each route - temples, forts, palaces, monuments, museums, lakes, dams,
     waterfalls, national parks, well-known city areas and the rivers the highway crosses - and keeps
     the best-known ones (those with a Wikipedia/Wikidata link), spread out along the road.
  5. Writes the clean file the game reads: Assets/_Game/Resources/Data/india_routes.json
     Every town also gets its map position (lat/lon), so the game can show the real turns of the road
     and draw the route on a mini-map.

Run it from anywhere:   python build_routes.py
Delete the files in raw/ to download fresh data.

Data (c) OpenStreetMap contributors, available under the Open Database License (ODbL).
The game must show "(c) OpenStreetMap contributors" (it does, on the start screen).
"""

import json
import math
import os
import sys
import time
import urllib.parse
import urllib.request

# ---------------------------------------------------------------------------
# Settings
# ---------------------------------------------------------------------------

# Folder of this script, and where raw downloads and the final file go
SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
RAW_DIR = os.path.join(SCRIPT_DIR, "raw")
PROJECT_DIR = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
OUTPUT_FILE = os.path.join(PROJECT_DIR, "Assets", "_Game", "Resources", "Data", "india_routes.json")

# (free servers; please keep requests few and small)
# Public Overpass servers (same OpenStreetMap data). Each retry uses the next one, so a busy server is skipped.
OVERPASS_URLS = [
    "https://overpass-api.de/api/interpreter",          # answered best in December 2026
    "https://overpass.private.coffee/api/interpreter",
]

# A generic name for this tool, sent with each request (no personal details)
USER_AGENT = "InfiniteRunRouteBuilder/1.0 (offline game data extraction)"

# A town is "on the route" when it is at most this many km from the route line
MAX_DISTANCE_FROM_ROUTE_KM = 7.0

# Towns closer together than this (along the route) are thinned out, keeping the bigger one,
# so the player is not flooded with names (cities and waypoints are always kept)
MIN_SPACING_KM = 12.0

# Long empty stretches are filled with villages on the highway, so the player meets a new
# name regularly. A gap longer than MAX_GAP_KM gets a village near its middle.
MAX_GAP_KM = 40.0

# Villages must be this close to the route line (much closer than towns: villages are many)
VILLAGE_DISTANCE_KM = 3.0

# A gap-filling village must be at least this far from the stops on either side
MIN_FILL_SPACING_KM = 15.0

# Ignore towns this close to the start (they are suburbs of Nagpur)
START_EXCLUSION_KM = 12.0

# Places to leave out after checking the results by hand:
#   "Town House" - a mislabelled place in the map data, not a town
#   "Parshivni"  - close to the straight line, but about 10 km off the real NH44
EXCLUDED_NAMES = {"Town House", "Parshivni"}

# Earth radius, for turning latitude/longitude into kilometres
EARTH_RADIUS_KM = 6371.0

# ---------- Famous places (landmarks) ----------

# How far from the route line a famous place may be (km). The roadside board says how far away it is.
LANDMARK_DISTANCE_KM = 12.0  # bigger radii make the query too slow for the public server

# City areas (suburbs) must be much closer: the road really passes through them
AREA_DISTANCE_KM = 4.0

# A river counts as "crossed by the highway" if it comes this close to the route line (km)
RIVER_CROSSING_KM = 3.0

# Landmarks are at least this far apart along the road, so the boards do not crowd each other (km)
MIN_LANDMARK_SPACING_KM = 5.0

# Places of worship and city areas WITHOUT a Wikidata link are also used, but only when they are right
# next to the highway (km), so players really pass them
NEARBY_WORSHIP_KM = 1.5
NEARBY_AREA_KM = 2.5

# Such lesser-known places score this much lower than famous ones of the same kind
NOT_FAMOUS_PENALTY = 2

# At most this many lesser-known rivers per route (famous rivers are not limited)
MAX_MINOR_RIVERS = 10

# Names that are only a word like "Temple" say nothing; they are skipped
GENERIC_NAMES = {"temple", "mandir", "masjid", "mosque", "church", "gurudwara", "dargah", "shiv mandir",
                 "hanuman mandir", "ram mandir", "jama masjid", "durga mandir", "mazar", "idgah", "eidgah",
                 "cantonment", "colony", "township"}

# At most this many landmarks per route (the best-known ones win)
MAX_LANDMARKS_PER_ROUTE = 70

# How interesting each kind of place is (higher = more likely to get a board)
# Temples, forts and famous city areas come first: they are what players recognise.
LANDMARK_TYPE_SCORE = {
    "River": 5, "Fort": 6, "Palace": 6, "Heritage Site": 5, "Waterfall": 5, "National Park": 5,
    "Wildlife Sanctuary": 4, "Monument": 4, "Dam": 4, "Temple": 6, "Jain Temple": 5, "Buddhist Site": 5,
    "Mosque": 5, "Dargah": 5, "Church": 5, "Gurudwara": 5, "Lake": 3, "Museum": 4, "Zoo": 4,
    "Theme Park": 4, "Hill": 3, "Viewpoint": 2, "Attraction": 4, "Area": 5,
}

# Small streams ("nala", "jhor" ...) are only kept when they have a Wikidata/Wikipedia link;
# otherwise the boards would be mostly unknown streams. Big rivers (Narmada, Godavari ...) all have one.
MINOR_STREAM_WORDS = ("nala", "nallah", "jhor", "jore", "vagu", "vanka", "escape", "canal", "drain")

# Extra score for places with a Wikipedia article (the famous ones)
WIKIPEDIA_BONUS = 2

# World-famous places that must win a board even next to another famous place (Agra Fort is 3 km from
# the Taj Mahal, and boards need 5 km between them): extra points, checked by name
WORLD_FAMOUS_NAMES = {"Taj Mahal", "Qutub Minar", "Red Fort", "India Gate", "Hawa Mahal", "Gateway of India",
                      "Charminar", "Victoria Memorial", "Howrah Bridge", "Konark Sun Temple"}
WORLD_FAMOUS_BONUS = 4

# Extra points for UNESCO World Heritage Sites (Taj Mahal, Qutub Minar ...): they always deserve a board
WORLD_HERITAGE_BONUS = 5

# ---------------------------------------------------------------------------
# The start point and the four routes.
# Waypoints are real towns on each highway, in driving order, with approximate
# coordinates. The script snaps each one to the matching OpenStreetMap town.
# roadKm is the approximate real road distance from Nagpur to the destination;
# straight-line distances along the waypoints are scaled to match it.
# ---------------------------------------------------------------------------

START = ("Nagpur", 21.1497, 79.0806)  # Zero Mile Stone, the centre of India

ROUTES = [
    {
        "id": "north", "direction": "north", "highway": "NH44",
        "destination": "Delhi", "roadKm": 1090,
        "waypoints": [
            ("Seoni", 22.085, 79.550), ("Lakhnadon", 22.600, 79.600), ("Narsinghpur", 22.947, 79.194),
            ("Sagar", 23.838, 78.738), ("Lalitpur", 24.690, 78.419), ("Jhansi", 25.448, 78.568),
            ("Datia", 25.667, 78.461), ("Gwalior", 26.218, 78.182), ("Morena", 26.497, 78.000),
            ("Dholpur", 26.702, 77.893), ("Agra", 27.177, 78.008), ("Mathura", 27.492, 77.673),
            ("Palwal", 28.144, 77.326), ("Faridabad", 28.408, 77.317), ("Delhi", 28.614, 77.209),
        ],
    },
    {
        "id": "south", "direction": "south", "highway": "NH44",
        "destination": "Bengaluru", "roadKm": 1070,
        "waypoints": [
            ("Hinganghat", 20.548, 78.839), ("Pandharkawada", 20.020, 78.530), ("Adilabad", 19.664, 78.532),
            ("Nirmal", 19.096, 78.344), ("Kamareddy", 18.320, 78.341), ("Hyderabad", 17.385, 78.487),
            ("Shadnagar", 17.070, 78.200), ("Jadcherla", 16.763, 78.138), ("Kurnool", 15.828, 78.037),
            ("Dhone", 15.395, 77.871), ("Gooty", 15.113, 77.640), ("Anantapur", 14.682, 77.600),
            ("Penukonda", 14.081, 77.596), ("Bagepalli", 13.783, 77.790), ("Devanahalli", 13.247, 77.712),
            ("Bengaluru", 12.972, 77.594),
        ],
    },
    {
        "id": "east", "direction": "east", "highway": "NH53 / NH49",
        "destination": "Kolkata", "roadKm": 1100,
        "waypoints": [
            ("Bhandara", 21.167, 79.651), ("Sakoli", 21.080, 79.980), ("Deori", 21.070, 80.370),
            ("Rajnandgaon", 21.097, 81.033), ("Durg", 21.190, 81.284), ("Bhilai", 21.209, 81.429),
            ("Raipur", 21.251, 81.630), ("Arang", 21.196, 81.970), ("Mahasamund", 21.107, 82.095),
            ("Saraipali", 21.330, 83.000), ("Bargarh", 21.333, 83.619), ("Sambalpur", 21.467, 83.973),
            ("Deogarh", 21.537, 84.733), ("Pallahara", 21.450, 85.180), ("Kendujhar", 21.629, 85.582),
            ("Baharagora", 22.270, 86.720), ("Kharagpur", 22.346, 87.232), ("Uluberia", 22.470, 88.110),
            ("Howrah", 22.596, 88.264), ("Kolkata", 22.573, 88.364),
        ],
    },
    {
        "id": "west", "direction": "west", "highway": "NH47",
        "destination": "Ahmedabad", "roadKm": 850,
        "waypoints": [
            ("Saoner", 21.385, 78.920), ("Multai", 21.770, 78.255), ("Betul", 21.905, 77.898),
            ("Harda", 22.344, 77.095), ("Kannod", 22.668, 76.744), ("Indore", 22.719, 75.857),
            ("Jhabua", 22.768, 74.594), ("Dahod", 22.836, 74.256), ("Godhra", 22.776, 73.615),
            ("Ahmedabad", 23.023, 72.571),
        ],
    },
]


# ---------------------------------------------------------------------------
# Downloading
# ---------------------------------------------------------------------------

def overpass(query, cache_name):
    """Runs an Overpass query, or reads the cached answer if it was downloaded before."""
    cache_path = os.path.join(RAW_DIR, cache_name)
    if os.path.exists(cache_path):
        with open(cache_path, "r", encoding="utf-8") as cached:
            return json.load(cached)

    os.makedirs(RAW_DIR, exist_ok=True)
    body = urllib.parse.urlencode({"data": query}).encode("utf-8")

    # The public server is sometimes busy; try a few times, waiting longer each time
    for attempt in range(1, 5):
        url = OVERPASS_URLS[(attempt - 1) % len(OVERPASS_URLS)]  # take turns between the servers
        request = urllib.request.Request(url, data=body, headers={"User-Agent": USER_AGENT})
        try:
            print(f"  downloading {cache_name} from {url.split('/')[2]} (attempt {attempt})...")
            with urllib.request.urlopen(request, timeout=400) as response:
                data = json.loads(response.read().decode("utf-8"))
            with open(cache_path, "w", encoding="utf-8") as out:
                json.dump(data, out, ensure_ascii=False)
            return data
        except Exception as error:  # network error, server busy (429/504), bad answer...
            print(f"  failed: {error}")
            time.sleep(30 * attempt)
    sys.exit("Could not download from OpenStreetMap. Check the internet connection and try again later.")


def download_places():
    """Every city and town node in India, with names and population."""
    query = """
    [out:json][timeout:300];
    area["ISO3166-1"="IN"]["admin_level"="2"]->.india;
    node["place"~"^(city|town)$"](area.india);
    out body;
    """
    return overpass(query, "places.json")["elements"]


def download_villages(route_id, line_latlon):
    """Villages within a few km of one route line (Overpass can search around a whole line)."""
    radius_m = int(VILLAGE_DISTANCE_KM * 1000)
    coords = ",".join(f"{lat:.4f},{lon:.4f}" for lat, lon in line_latlon)
    query = f"""
    [out:json][timeout:300];
    node["place"="village"](around:{radius_m},{coords});
    out body;
    """
    return overpass(query, f"villages_{route_id}.json")["elements"]


def download_states(node_ids):
    """Which state (admin level 4 area) each of the given town nodes lies in."""
    ids = ",".join(str(i) for i in sorted(node_ids))
    query = f"""
    [out:json][timeout:300];
    node(id:{ids});
    foreach->.town(
      .town is_in->.areas;
      area.areas["admin_level"="4"]["boundary"="administrative"]->.state;
      make town_state node_id=town.u(id()), state=state.u(t["name:en"]), state_local=state.u(t["name"]);
      out;
    );
    """
    # The file name carries the number of towns and the smallest id, so two different questions with the
    # same number of towns never share one cached answer
    elements = overpass(query, f"states_{len(node_ids)}_{min(node_ids)}.json")["elements"]
    states = {}
    for element in elements:
        tags = element.get("tags", {})
        name = tags.get("state") or tags.get("state_local") or ""
        if name and "<" not in name:  # "< multiple values found >" means the lookup was unclear
            states[int(tags["node_id"])] = name
    return states


# ---------------------------------------------------------------------------
# Geometry helpers
# ---------------------------------------------------------------------------

def to_xy(lat, lon, ref_lat):
    """Turns latitude/longitude into flat x/y kilometres (good enough over a few hundred km)."""
    x = math.radians(lon) * EARTH_RADIUS_KM * math.cos(math.radians(ref_lat))
    y = math.radians(lat) * EARTH_RADIUS_KM
    return x, y


def distance_km(a, b):
    """Straight distance between two x/y points in km."""
    return math.hypot(a[0] - b[0], a[1] - b[1])


def project_on_polyline(point, line):
    """Finds the closest spot on the route line.
    Returns (distance from the line in km, km along the line from its start)."""
    best = (float("inf"), 0.0)
    travelled = 0.0
    for start, end in zip(line, line[1:]):
        segment = distance_km(start, end)
        if segment > 0:
            # How far along this segment the closest spot is (0 = start, 1 = end)
            t = ((point[0] - start[0]) * (end[0] - start[0]) + (point[1] - start[1]) * (end[1] - start[1])) / (segment ** 2)
            t = max(0.0, min(1.0, t))
            closest = (start[0] + t * (end[0] - start[0]), start[1] + t * (end[1] - start[1]))
            off = distance_km(point, closest)
            if off < best[0]:
                best = (off, travelled + t * segment)
        travelled += segment
    return best


# ---------------------------------------------------------------------------
# Building the routes
# ---------------------------------------------------------------------------

def english_name(tags):
    """The English name of a place, or None if it has none we can show."""
    name = tags.get("name:en") or tags.get("name") or ""
    return name if name and name.isascii() else None


def population(tags):
    """Population as a number (0 when missing or unreadable)."""
    try:
        return int(str(tags.get("population", "0")).replace(",", "").split()[0])
    except ValueError:
        return 0


def snap_waypoint(name, lat, lon, places, ref_lat):
    """Finds the OpenStreetMap town matching a waypoint name near the given position."""
    target = to_xy(lat, lon, ref_lat)
    best, best_distance = None, 40.0  # must be within 40 km of where we expect it
    for place in places:
        tags = place.get("tags", {})
        names = {tags.get("name", ""), tags.get("name:en", ""), tags.get("alt_name", ""), tags.get("old_name", "")}
        if name.lower() in {n.lower() for n in names if n}:
            d = distance_km(target, to_xy(place["lat"], place["lon"], ref_lat))
            if d < best_distance:
                best, best_distance = place, d
    return best


def build_route(route, places, ref_lat):
    """Picks the towns along one route, in order, with their distance from Nagpur."""
    start = route.get("start", START)       # where the route begins (Nagpur unless the route says otherwise)
    line_latlon = [(start[1], start[2])]   # the route line as latitude/longitude (for the village search)
    waypoint_ids = set()
    for name, lat, lon in route["waypoints"]:
        match = snap_waypoint(name, lat, lon, places, ref_lat)
        if match:
            line_latlon.append((match["lat"], match["lon"]))
            waypoint_ids.add(match["id"])
        else:
            print(f"  note: waypoint {name} not found in OpenStreetMap towns, using the given position")
            line_latlon.append((lat, lon))
    line = [to_xy(lat, lon, ref_lat) for lat, lon in line_latlon]

    # Scale straight-line km so the destination matches the real road distance
    line_length = sum(distance_km(a, b) for a, b in zip(line, line[1:]))
    road_factor = route["roadKm"] / line_length
    print(f"  {route['id']}: line {line_length:.0f} km, road factor {road_factor:.2f}")

    # Every town close to the line, with its position along the route
    candidates = []
    for place in places:
        tags = place.get("tags", {})
        name = english_name(tags)
        if not name or name in EXCLUDED_NAMES:
            continue
        off, along = project_on_polyline(to_xy(place["lat"], place["lon"], ref_lat), line)
        is_waypoint = place["id"] in waypoint_ids
        if (off <= MAX_DISTANCE_FROM_ROUTE_KM or is_waypoint) and along >= START_EXCLUSION_KM:
            candidates.append({
                "id": place["id"], "name": name, "nameHi": tags.get("name:hi", ""),
                "lat": place["lat"], "lon": place["lon"],
                "km": round(along * road_factor), "isCity": tags.get("place") == "city",
                "population": population(tags), "keep": is_waypoint or tags.get("place") == "city",
            })
    candidates.sort(key=lambda town: town["km"])

    # Thin out towns that are too close together, always keeping waypoints and cities
    chosen = []
    for town in candidates:
        if chosen and town["km"] - chosen[-1]["km"] < MIN_SPACING_KM:
            previous = chosen[-1]
            if town["keep"] and not previous["keep"]:
                chosen[-1] = town            # a waypoint/city beats an ordinary town
            elif town["keep"] == previous["keep"] and town["population"] > previous["population"]:
                chosen[-1] = town            # otherwise the bigger town wins
            continue
        chosen.append(town)

    # The destination is the last stop, exactly at the road distance.
    # Some famous destinations (Kaziranga, Hampi, Ooty ...) are villages, not in the town list: then the
    # last town found is somewhere along the road, so the destination itself is added as the last stop
    # (id 0 = "not an OpenStreetMap town"; the network builder fills in its real name and state)
    end_name, end_lat, end_lon = route["waypoints"][-1]
    if not chosen or chosen[-1]["km"] < route["roadKm"] - MIN_SPACING_KM:
        chosen.append({"id": 0, "name": end_name, "nameHi": "", "lat": end_lat, "lon": end_lon,
                       "km": route["roadKm"], "isCity": True, "population": 0, "keep": True})
    chosen[-1]["km"] = route["roadKm"]

    fill_gaps_with_villages(route, chosen, line, line_latlon, road_factor, ref_lat)
    return chosen, line, line_latlon, road_factor


def fill_gaps_with_villages(route, chosen, line, line_latlon, road_factor, ref_lat):
    """Adds highway villages wherever two stops are more than MAX_GAP_KM apart."""
    villages = []
    for place in download_villages(route["id"], line_latlon):
        tags = place.get("tags", {})
        name = english_name(tags)
        if not name or name in EXCLUDED_NAMES:
            continue
        off, along = project_on_polyline(to_xy(place["lat"], place["lon"], ref_lat), line)
        if off <= VILLAGE_DISTANCE_KM and along >= START_EXCLUSION_KM:
            villages.append({
                "id": place["id"], "name": name, "nameHi": tags.get("name:hi", ""),
                "lat": place["lat"], "lon": place["lon"],
                "km": round(along * road_factor), "isCity": False,
                "population": population(tags), "keep": False,
                # Villages with a Hindi name or a population are usually the better-known ones
                "known": bool(tags.get("name:hi")) or population(tags) > 0,
            })

    added = 0
    changed = True
    while changed:
        changed = False
        stops = [0] + [town["km"] for town in chosen]   # km of every stop, starting at Nagpur (0)
        for i in range(len(stops) - 1):
            low, high = stops[i], stops[i + 1]
            if high - low <= MAX_GAP_KM:
                continue
            middle = (low + high) / 2
            options = [v for v in villages
                       if low + MIN_FILL_SPACING_KM <= v["km"] <= high - MIN_FILL_SPACING_KM]
            if not options:
                continue
            # Closest to the middle of the gap, preferring better-known villages
            best = min(options, key=lambda v: abs(v["km"] - middle) - (10 if v["known"] else 0))
            chosen.insert(i, best)   # stops has Nagpur at index 0, so gap i ends at chosen[i]
            villages.remove(best)
            added += 1
            changed = True
            break
    print(f"  {route['id']}: {len(villages) + added} villages near the road, {added} used to fill long gaps")


# ---------------------------------------------------------------------------
# Famous places (landmarks)
# ---------------------------------------------------------------------------

def bbox_setting(line_latlon, margin_km):
    """An Overpass [bbox:...] setting around the route line plus a margin.
    Without it the server checks the tag filters against the whole world, which is far too slow."""
    margin_deg = margin_km / 111.0  # about 111 km per degree (latitude; a little generous for longitude)
    south = min(lat for lat, _ in line_latlon) - margin_deg
    north = max(lat for lat, _ in line_latlon) + margin_deg
    west = min(lon for _, lon in line_latlon) - margin_deg
    east = max(lon for _, lon in line_latlon) + margin_deg
    return f"[bbox:{south:.4f},{west:.4f},{north:.4f},{east:.4f}]"


def download_landmarks(route_id, line_latlon):
    """Famous places near one route line. Only places with a Wikidata link are asked for:
    that filters out the thousands of small local shrines and parks and keeps the notable ones."""
    coords = ",".join(f"{lat:.4f},{lon:.4f}" for lat, lon in line_latlon)
    radius = int(LANDMARK_DISTANCE_KM * 1000)
    area_radius = int(AREA_DISTANCE_KM * 1000)
    query = f"""
    [out:json][timeout:300]{bbox_setting(line_latlon, LANDMARK_DISTANCE_KM)};
    (
      nwr["historic"~"^(fort|castle|monument|palace|archaeological_site|memorial|ruins|temple)$"]["wikidata"](around:{radius},{coords});
      nwr["tourism"~"^(attraction|museum|zoo|theme_park|viewpoint)$"]["wikidata"](around:{radius},{coords});
      nwr["amenity"="place_of_worship"]["wikidata"](around:{radius},{coords});
      nwr["leisure"="nature_reserve"]["wikidata"](around:{radius},{coords});
      nwr["boundary"="national_park"]["wikidata"](around:{radius},{coords});
      nwr["natural"~"^(water|peak)$"]["wikidata"](around:{radius},{coords});
      nwr["waterway"~"^(dam|waterfall)$"]["wikidata"](around:{radius},{coords});
      nwr["place"~"^(suburb|quarter|neighbourhood)$"]["wikidata"](around:{area_radius},{coords});
    );
    out center tags;
    """
    return overpass(query, f"landmarks_{route_id}.json")["elements"]


def download_nearby_places(route_id, line_latlon):
    """Named places of worship and city areas right beside the route line, famous or not."""
    coords = ",".join(f"{lat:.4f},{lon:.4f}" for lat, lon in line_latlon)
    worship_radius = int(NEARBY_WORSHIP_KM * 1000)
    area_radius = int(NEARBY_AREA_KM * 1000)
    query = f"""
    [out:json][timeout:300]{bbox_setting(line_latlon, NEARBY_AREA_KM)};
    (
      nwr["amenity"="place_of_worship"]["name"](around:{worship_radius},{coords});
      node["place"~"^(suburb|quarter|neighbourhood)$"]["name"](around:{area_radius},{coords});
    );
    out center tags;
    """
    return overpass(query, f"nearby_{route_id}.json")["elements"]


def download_rivers(route_id, line_latlon):
    """Named rivers close to the route line, with their shape, to find where the highway crosses them."""
    coords = ",".join(f"{lat:.4f},{lon:.4f}" for lat, lon in line_latlon)
    radius = int(RIVER_CROSSING_KM * 1000)
    query = f"""
    [out:json][timeout:300]{bbox_setting(line_latlon, RIVER_CROSSING_KM)};
    way["waterway"="river"]["name"](around:{radius},{coords});
    out tags geom;
    """
    return overpass(query, f"rivers_{route_id}.json")["elements"]


def project_with_side(point, line):
    """Like project_on_polyline, but also says on which side of the road the point lies.
    Returns (distance from the line in km, km along the line, "L" or "R" seen in the driving direction)."""
    best = (float("inf"), 0.0, "L")
    travelled = 0.0
    for start, end in zip(line, line[1:]):
        segment = distance_km(start, end)
        if segment > 0:
            dx, dy = end[0] - start[0], end[1] - start[1]
            t = ((point[0] - start[0]) * dx + (point[1] - start[1]) * dy) / (segment ** 2)
            t = max(0.0, min(1.0, t))
            closest = (start[0] + t * dx, start[1] + t * dy)
            off = distance_km(point, closest)
            if off < best[0]:
                # Cross product: positive means the point is to the left of the driving direction
                cross = dx * (point[1] - start[1]) - dy * (point[0] - start[0])
                best = (off, travelled + t * segment, "L" if cross > 0 else "R")
        travelled += segment
    return best


# Common spelling mistakes found in OpenStreetMap names (word -> fixed word)
# "ahmadabad": the UNESCO spelling; the game spells the city "Ahmedabad" everywhere, so boards match
NAME_FIXES = {"tempie": "Temple", "templ": "Temple", "wls": "Sanctuary", "ahmadabad": "Ahmedabad"}  # WLS = wildlife sanctuary

# All-capital words longer than this many letters are written in normal capitals ("TEMPLE" -> "Temple")
SHORT_CAPS_LETTERS = 3

# Joining words written in lower case inside a name
SMALL_WORDS = {"of", "the", "and"}

# Names shorter than this (letters) are usually mistakes like "g"
MIN_NAME_LETTERS = 4

# Words that mean a place is not right for a children's game board (cremation grounds, graveyards ...)
UNSUITABLE_WORDS = ("cremation", "crematorium", "burial", "cemetery", "graveyard", "kabrastan", "qabristan",
                    "shamshan", "smashan", "mortuary")

# Words / bits that mean the "name" is really an address or housing estate, not a famous place
ADDRESS_BITS = (" - ", "sector", "phase ", "block ", "matrimony", "office", "pvt", "ltd")

# Single names known to be broken or meaningless on a board (checked by hand)
BAD_NAMES = {"kalayn pophle", "temple complex", "hill fort", "sica school temple"}


def tidy_name(name):
    """Cleans a place name for a road board: single spaces, sensible capitals, known typos fixed.
    Returns None when the name looks broken (stray symbols, too short)."""
    name = " ".join(name.split())  # collapse double spaces
    name = name.replace(" ,", ",").strip(" .,;:-")  # "Temple , Etcherla." -> "Temple, Etcherla"
    if sum(ch.isalpha() for ch in name) < MIN_NAME_LETTERS or any(ch in name for ch in "\\/|_*#@"):
        return None
    lower = name.lower()
    if any(word in lower for word in UNSUITABLE_WORDS) or any(bit in lower for bit in ADDRESS_BITS) or lower in BAD_NAMES:
        return None  # not a place for a kids' road board, or not really a place name
    words = []
    for word in name.split(" "):
        fixed = NAME_FIXES.get(word.lower())
        if fixed:
            word = fixed
        elif word.islower() or (len(word) > 2 and word[1].isupper() and not word.isupper()):
            word = word[:1].upper() + word[1:].lower()  # "temple" -> "Temple", "FOrt" -> "Fort"
        elif word.isupper() and sum(ch.isalpha() for ch in word) > SHORT_CAPS_LETTERS:
            # shouting "SAI BABA TEMPLE" -> "Sai Baba Temple" (short ones like "JK" or "MKB" stay)
            word = "-".join(part[:1].upper() + part[1:].lower() for part in word.split("-"))
        words.append(word)
    # little joining words read better in lower case inside a name ("Historic City of Ahmedabad")
    words = [w.lower() if i > 0 and w.lower() in SMALL_WORDS else w for i, w in enumerate(words)]
    name = " ".join(words)
    if " " not in name and name.lower().endswith(("temple", "mandir")) and len(name) > 7:
        return None  # glued words like "Babatemple" look broken on a board
    return name


def landmark_type(tags, name):
    """A short, kid-friendly label for what kind of place this is (Temple, Fort, Lake ...)."""
    lower = name.lower()
    religion = tags.get("religion", "")
    if "gurudwara" in lower or "gurdwara" in lower:
        return "Gurudwara"
    if "masjid" in lower or "mosque" in lower:
        return "Mosque"
    if "church" in lower or "cathedral" in lower:
        return "Church"
    if "dargah" in lower or "ziyarat" in lower or "mazar" in lower:
        return "Dargah"  # Sufi shrines
    if "tomb" in lower or "maqbara" in lower or "taj mahal" in lower:
        return "Monument"  # the Taj Mahal is a tomb, not a palace
    if "cave" in lower:
        return "Heritage Site"  # ancient rock-cut caves
    if tags.get("amenity") == "place_of_worship" or tags.get("historic") == "temple":
        if religion == "jain":
            return "Jain Temple"
        if religion == "buddhist":
            return "Buddhist Site"
        if religion == "muslim":
            return "Dargah" if "dargah" in lower else "Mosque"
        if religion == "christian":
            return "Church"
        if religion == "sikh":
            return "Gurudwara"
        return "Temple"
    historic = tags.get("historic", "")
    if " temple" in f" {lower}" or "mandir" in lower:
        return "Temple"  # temples mapped as monuments or heritage sites
    if historic == "palace" or tags.get("castle_type") in ("palace", "manor") or "palace" in lower or "mahal" in lower:
        return "Palace"
    if historic in ("fort", "castle"):
        return "Fort"
    if historic == "palace":
        return "Palace"
    if historic in ("monument", "memorial"):
        return "Monument"
    if historic in ("archaeological_site", "ruins"):
        return "Heritage Site"
    tourism = tags.get("tourism", "")
    if tourism == "museum":
        return "Museum"
    if tourism == "zoo":
        return "Zoo"
    if tourism == "theme_park":
        return "Theme Park"
    if tags.get("leisure") == "nature_reserve" or tags.get("boundary") in ("national_park", "protected_area"):
        return "National Park" if "national park" in lower or tags.get("boundary") == "national_park" else "Wildlife Sanctuary"
    if tags.get("waterway") == "dam":
        return "Dam"
    if tags.get("waterway") == "waterfall":
        return "Waterfall"
    if tags.get("natural") == "water":
        return "Lake"
    if tags.get("natural") == "peak":
        return "Hill"
    if tags.get("place"):
        return "Area"
    if tourism == "viewpoint":
        return "Viewpoint"
    # A tourist attraction: guess from its name
    for word, label in (("temple", "Temple"), ("mandir", "Temple"), ("fort", "Fort"), ("qila", "Fort"),
                        ("lake", "Lake"), ("talab", "Lake"), ("dam", "Dam"), ("falls", "Waterfall"),
                        ("palace", "Palace"), ("park", "Park"), ("garden", "Park")):
        if word in lower:
            return label
    return "Attraction"


def build_landmarks(route, line, line_latlon, road_factor, ref_lat, town_names):
    """Picks the best-known famous places along one route, spread out along the road."""
    candidates = []
    elements = download_landmarks(route["id"], line_latlon) + download_nearby_places(route["id"], line_latlon)
    for element in elements:
        tags = element.get("tags", {})
        name = english_name(tags)
        name = tidy_name(name) if name else None
        if not name or name in town_names or any(ch.isdigit() for ch in name):
            continue  # no readable name, same as a town (already has its own board), or a code like "Ward 12"
        if name.lower().strip() in GENERIC_NAMES or len(name) > 34:
            continue  # just "Temple" says nothing; very long names do not fit on a board
        lat = element.get("lat") or element.get("center", {}).get("lat")
        lon = element.get("lon") or element.get("center", {}).get("lon")
        if lat is None or lon is None:
            continue
        kind = landmark_type(tags, name)
        off, along, side = project_with_side(to_xy(lat, lon, ref_lat), line)
        limit = AREA_DISTANCE_KM if kind == "Area" else LANDMARK_DISTANCE_KM
        if off > limit:
            continue
        famous_place = bool(tags.get("wikidata"))
        world_heritage = bool(tags.get("ref:whc")) or tags.get("heritage:operator") == "whc"
        score = (LANDMARK_TYPE_SCORE.get(kind, 2) + (WIKIPEDIA_BONUS if tags.get("wikipedia") else 0)
                 + (WORLD_HERITAGE_BONUS if world_heritage else 0)
                 + (WORLD_FAMOUS_BONUS if name in WORLD_FAMOUS_NAMES else 0)
                 - (0 if famous_place else NOT_FAMOUS_PENALTY) - off / 10.0)
        candidates.append({"name": name, "type": kind, "km": along * road_factor, "offKm": off, "side": side, "score": score})

    # Rivers: the closest point of each river to the road is where the highway crosses it
    for way in download_rivers(route["id"], line_latlon):
        tags = way.get("tags", {})
        name = english_name(tags)
        if not name:
            continue
        closest = min((project_with_side(to_xy(p["lat"], p["lon"], ref_lat), line) for p in way.get("geometry", [])),
                      default=None, key=lambda result: result[0])
        famous = bool(tags.get("wikipedia") or tags.get("wikidata"))
        if not famous and any(word in name.lower() for word in MINOR_STREAM_WORDS):
            continue  # a small unknown stream: not worth a board
        if closest and closest[0] <= RIVER_CROSSING_KM:
            if not name.lower().endswith(("river", "nadi", "nala", "nallah")):
                name += " River"
            candidates.append({"name": name, "type": "River", "km": closest[1] * road_factor, "offKm": 0.0, "minor": not famous,
                               "side": "L", "score": LANDMARK_TYPE_SCORE["River"] + (WIKIPEDIA_BONUS if famous else -3)})

    # Best first, then keep only those that are not too close (along the road) to one already kept.
    # The same name is never used twice (long rivers are made of many pieces).
    candidates.sort(key=lambda c: -c["score"])
    chosen, used_names, minor_rivers = [], set(), 0
    for candidate in candidates:
        if len(chosen) >= MAX_LANDMARKS_PER_ROUTE:
            break
        if candidate["name"] in used_names or candidate["km"] > route["roadKm"]:
            continue
        if candidate.get("minor") and minor_rivers >= MAX_MINOR_RIVERS:
            continue  # enough little rivers already
        if any(abs(candidate["km"] - other["km"]) < MIN_LANDMARK_SPACING_KM for other in chosen):
            continue
        chosen.append(candidate)
        used_names.add(candidate["name"])
        minor_rivers += 1 if candidate.get("minor") else 0
    chosen.sort(key=lambda c: c["km"])
    print(f"  {route['id']}: {len(candidates)} famous places found, {len(chosen)} kept")
    return [{"name": c["name"], "type": c["type"], "km": round(c["km"], 1), "offKm": round(c["offKm"]),
             "side": c["side"]} for c in chosen]


def main():
    print("1/4 Downloading towns of India from OpenStreetMap...")
    places = download_places()
    print(f"  {len(places)} cities and towns")

    print("2/5 Picking the towns along each route...")
    ref_lat = 22.0  # middle latitude of our routes, for the flat-map conversion
    built = {route["id"]: build_route(route, places, ref_lat) for route in ROUTES}
    routes = {route_id: result[0] for route_id, result in built.items()}

    print("3/5 Looking up the state of each town...")
    all_ids = {town["id"] for towns in routes.values() for town in towns}
    states = download_states(all_ids)

    print("4/5 Finding famous places along each route...")
    landmarks = {}
    for route in ROUTES:
        towns, line, line_latlon, road_factor = built[route["id"]]
        town_names = {town["name"] for town in towns} | {START[0]}
        landmarks[route["id"]] = build_landmarks(route, line, line_latlon, road_factor, ref_lat, town_names)

    print("5/5 Writing the game file...")
    output = {
        "source": "(c) OpenStreetMap contributors",
        "license": "Open Database License (ODbL)",
        "note": "Distances are approximate road kilometres from the Zero Mile Stone, Nagpur.",
        "start": {"name": "Nagpur", "nameHi": "नागपुर", "state": "Maharashtra", "km": 0, "isCity": True,
                  "lat": START[1], "lon": START[2]},
        "routes": [],
    }
    for route in ROUTES:
        towns = routes[route["id"]]
        output["routes"].append({
            "id": route["id"],
            "direction": route["direction"],
            "destination": route["destination"],
            "highway": route["highway"],
            "totalKm": route["roadKm"],
            "towns": [
                {"name": t["name"], "nameHi": t["nameHi"], "state": states.get(t["id"], ""),
                 "km": t["km"], "isCity": t["isCity"], "lat": round(t["lat"], 4), "lon": round(t["lon"], 4)}
                for t in towns
            ],
            "landmarks": landmarks[route["id"]],
        })
        names = ", ".join(t["name"] for t in towns)
        print(f"  {route['id']} ({len(towns)} towns): {names}")

    os.makedirs(os.path.dirname(OUTPUT_FILE), exist_ok=True)
    with open(OUTPUT_FILE, "w", encoding="utf-8") as out:
        json.dump(output, out, ensure_ascii=False, indent=2)
    print(f"Saved {OUTPUT_FILE} ({os.path.getsize(OUTPUT_FILE) // 1024} KB)")


if __name__ == "__main__":
    main()
