"""
build_network.py - makes the game's road network file (india_network.json) from OpenStreetMap data.

The game is an endless trip across India: the player starts in a big city, runs along a real highway,
and at every big city on the way chooses which road to take next. This script builds that map:

  - CITIES: the big cities where roads meet (the junctions, and the cities a run can start from)
  - ROADS:  the highways between two cities, each with real waypoint towns in driving order

For every road it uses the same steps as build_routes.py (whose functions it reuses):
  1. picks the real towns along the highway (from the cached list of all towns of India),
  2. fills long empty stretches with highway villages,
  3. looks up the state of every town,
  4. finds famous places along the road (temples, forts, palaces, lakes, city areas, rivers crossed...).

The game reads the result offline: Assets/_Game/Resources/Data/india_network.json
A road is stored in one direction (from -> to); the game drives it backwards too, by mirroring the km.

Run it from anywhere:   python build_network.py
Downloads are cached in raw/ (delete a file there to download it again).

Data (c) OpenStreetMap contributors, available under the Open Database License (ODbL).
"""

import json
import math
import time
import urllib.parse
import urllib.request
import os
import sys

# Reuse everything from the route builder (downloading, town picking, landmark picking)
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_routes as br  # noqa: E402  (must come after the path change)

# Where the finished file goes
OUTPUT_FILE = os.path.join(br.PROJECT_DIR, "Assets", "_Game", "Resources", "Data", "india_network.json")

# Middle latitude of India, for the flat-map conversion
REF_LAT = 22.0

# ---------------------------------------------------------------------------
# The cities (junctions). id, English name, Hindi name, state, latitude, longitude
# "start": True marks the cities offered on the start screen.
# ---------------------------------------------------------------------------
CITIES = [
    ("delhi", "Delhi", "दिल्ली", "Delhi", 28.614, 77.209, True),
    ("jaipur", "Jaipur", "जयपुर", "Rajasthan", 26.912, 75.787, True),
    ("agra", "Agra", "आगरा", "Uttar Pradesh", 27.177, 78.008, False),
    ("lucknow", "Lucknow", "लखनऊ", "Uttar Pradesh", 26.847, 80.947, True),
    ("jhansi", "Jhansi", "झाँसी", "Uttar Pradesh", 25.448, 78.568, False),
    ("varanasi", "Varanasi", "वाराणसी", "Uttar Pradesh", 25.317, 82.974, False),
    ("ahmedabad", "Ahmedabad", "अहमदाबाद", "Gujarat", 23.023, 72.571, True),
    ("mumbai", "Mumbai", "मुंबई", "Maharashtra", 19.076, 72.878, True),
    ("pune", "Pune", "पुणे", "Maharashtra", 18.520, 73.857, False),
    ("indore", "Indore", "इंदौर", "Madhya Pradesh", 22.719, 75.857, False),
    ("bhopal", "Bhopal", "भोपाल", "Madhya Pradesh", 23.260, 77.413, False),
    ("nagpur", "Nagpur", "नागपुर", "Maharashtra", 21.1497, 79.0806, True),
    ("raipur", "Raipur", "रायपुर", "Chhattisgarh", 21.251, 81.630, False),
    ("hyderabad", "Hyderabad", "हैदराबाद", "Telangana", 17.385, 78.487, True),
    ("bengaluru", "Bengaluru", "बेंगलुरु", "Karnataka", 12.972, 77.594, True),
    ("chennai", "Chennai", "चेन्नई", "Tamil Nadu", 13.083, 80.270, True),
    ("vijayawada", "Vijayawada", "विजयवाड़ा", "Andhra Pradesh", 16.506, 80.648, False),
    ("visakhapatnam", "Visakhapatnam", "विशाखापत्तनम", "Andhra Pradesh", 17.687, 83.218, False),
    ("bhubaneswar", "Bhubaneswar", "भुवनेश्वर", "Odisha", 20.296, 85.825, False),
    ("kolkata", "Kolkata", "कोलकाता", "West Bengal", 22.573, 88.364, True),
]

# ---------------------------------------------------------------------------
# The roads: from-city id, to-city id, highway name, approximate real road km,
# and real towns on the highway in driving order (name, latitude, longitude).
# Every city has at least two roads, so a run never hits a dead end.
# ---------------------------------------------------------------------------
ROADS = [
    ("nagpur", "jhansi", "NH44", 600, [
        ("Seoni", 22.085, 79.550), ("Lakhnadon", 22.600, 79.600), ("Narsinghpur", 22.947, 79.194),
        ("Sagar", 23.838, 78.738), ("Lalitpur", 24.690, 78.419)]),
    ("jhansi", "agra", "NH44", 235, [
        ("Datia", 25.667, 78.461), ("Gwalior", 26.218, 78.182), ("Morena", 26.497, 78.000),
        ("Dholpur", 26.702, 77.893)]),
    ("agra", "delhi", "NH19", 235, [
        ("Mathura", 27.492, 77.673), ("Palwal", 28.144, 77.326), ("Faridabad", 28.408, 77.317)]),
    ("delhi", "jaipur", "NH48", 280, [
        ("Gurugram", 28.459, 77.027), ("Dharuhera", 28.206, 76.797), ("Behror", 27.889, 76.287),
        ("Shahpura", 27.389, 75.959)]),
    ("jaipur", "agra", "NH21", 240, [
        ("Dausa", 26.893, 76.336), ("Mahwa", 27.046, 76.930), ("Bharatpur", 27.217, 77.490)]),
    ("jaipur", "ahmedabad", "NH48", 665, [
        ("Kishangarh", 26.590, 74.854), ("Nasirabad", 26.302, 74.735), ("Bhilwara", 25.347, 74.640),
        ("Chittorgarh", 24.879, 74.629), ("Udaipur", 24.585, 73.712), ("Kherwara", 23.986, 73.587),
        ("Himmatnagar", 23.598, 72.966)]),
    ("ahmedabad", "mumbai", "NH48", 530, [
        ("Nadiad", 22.693, 72.861), ("Vadodara", 22.307, 73.181), ("Bharuch", 21.705, 72.998),
        ("Surat", 21.170, 72.831), ("Navsari", 20.951, 72.923), ("Valsad", 20.599, 72.934),
        ("Vapi", 20.371, 72.905), ("Virar", 19.455, 72.811)]),
    ("ahmedabad", "indore", "NH47", 400, [
        ("Godhra", 22.776, 73.615), ("Dahod", 22.836, 74.256), ("Jhabua", 22.768, 74.594),
        ("Betma", 22.685, 75.616)]),
    ("mumbai", "pune", "Mumbai-Pune Expressway", 150, [
        ("Panvel", 18.989, 73.117), ("Khopoli", 18.786, 73.346), ("Lonavala", 18.754, 73.405),
        ("Talegaon Dabhade", 18.735, 73.676)]),
    ("mumbai", "indore", "NH52", 585, [
        ("Bhiwandi", 19.296, 73.063), ("Igatpuri", 19.695, 73.563), ("Nashik", 19.998, 73.790),
        ("Malegaon", 20.549, 74.534), ("Dhule", 20.902, 74.775), ("Shirpur", 21.348, 74.880),
        ("Sendhwa", 21.685, 75.096), ("Dhamnod", 22.209, 75.470)]),
    ("mumbai", "nagpur", "Samruddhi Mahamarg", 700, [
        ("Bhiwandi", 19.296, 73.063), ("Igatpuri", 19.695, 73.563), ("Sinnar", 19.845, 74.000),
        ("Shirdi", 19.766, 74.477), ("Vaijapur", 19.923, 74.728), ("Chhatrapati Sambhajinagar", 19.877, 75.343),
        ("Jalna", 19.841, 75.886), ("Mehkar", 20.150, 76.567), ("Karanja", 20.483, 77.483),
        ("Wardha", 20.745, 78.602)]),
    ("pune", "hyderabad", "NH65", 560, [
        ("Indapur", 18.116, 75.028), ("Solapur", 17.659, 75.906), ("Naldurg", 17.816, 76.290),
        ("Umarga", 17.840, 76.620), ("Zahirabad", 17.681, 77.607), ("Sangareddy", 17.624, 78.087)]),
    ("pune", "bengaluru", "NH48", 840, [
        ("Satara", 17.680, 74.018), ("Karad", 17.289, 74.182), ("Kolhapur", 16.705, 74.243),
        ("Belagavi", 15.850, 74.498), ("Dharwad", 15.458, 75.008), ("Hubballi", 15.365, 75.124),
        ("Haveri", 14.794, 75.399), ("Davanagere", 14.464, 75.922), ("Chitradurga", 14.226, 76.398),
        ("Tumakuru", 13.341, 77.101)]),
    ("indore", "bhopal", "NH46", 195, [
        ("Dewas", 22.966, 76.051), ("Sonkatch", 22.972, 76.347), ("Ashta", 23.017, 76.722),
        ("Sehore", 23.200, 77.085)]),
    ("bhopal", "jhansi", "NH146", 330, [
        ("Vidisha", 23.525, 77.806), ("Ganj Basoda", 23.852, 77.937), ("Bina", 24.180, 78.198),
        ("Lalitpur", 24.690, 78.419)]),
    ("bhopal", "nagpur", "NH46 / NH47", 355, [
        ("Obedullaganj", 23.000, 77.584), ("Itarsi", 22.614, 77.762), ("Betul", 21.905, 77.898),
        ("Multai", 21.770, 78.255), ("Saoner", 21.385, 78.920)]),
    ("jhansi", "lucknow", "NH27", 300, [
        ("Moth", 25.722, 78.950), ("Orai", 25.990, 79.450), ("Kalpi", 26.117, 79.737),
        ("Kanpur", 26.449, 80.331), ("Unnao", 26.540, 80.488)]),
    ("agra", "lucknow", "Agra-Lucknow Expressway", 335, [
        ("Firozabad", 27.151, 78.396), ("Shikohabad", 27.108, 78.587), ("Kannauj", 27.055, 79.914)]),
    ("delhi", "lucknow", "NH9 / NH30", 555, [
        ("Ghaziabad", 28.669, 77.454), ("Hapur", 28.730, 77.776), ("Gajraula", 28.846, 78.236),
        ("Moradabad", 28.839, 78.773), ("Rampur", 28.807, 79.026), ("Bareilly", 28.367, 79.430),
        ("Shahjahanpur", 27.880, 79.910), ("Sitapur", 27.568, 80.683)]),
    ("lucknow", "varanasi", "NH731", 300, [
        ("Sultanpur", 26.258, 82.072), ("Jaunpur", 25.746, 82.684)]),
    ("varanasi", "kolkata", "NH19", 680, [
        ("Sasaram", 24.951, 84.031), ("Aurangabad", 24.752, 84.374), ("Dhanbad", 23.795, 86.430),
        ("Asansol", 23.685, 86.983), ("Durgapur", 23.520, 87.312), ("Bardhaman", 23.232, 87.863)]),
    ("kolkata", "bhubaneswar", "NH16", 445, [
        ("Howrah", 22.596, 88.264), ("Uluberia", 22.470, 88.110), ("Kharagpur", 22.346, 87.232),
        ("Balasore", 21.494, 86.933), ("Bhadrak", 21.054, 86.516), ("Cuttack", 20.463, 85.883)]),
    ("bhubaneswar", "visakhapatnam", "NH16", 445, [
        ("Khordha", 20.182, 85.617), ("Brahmapur", 19.315, 84.793), ("Ichchapuram", 19.114, 84.687),
        ("Srikakulam", 18.297, 83.897), ("Vizianagaram", 18.117, 83.411)]),
    ("visakhapatnam", "vijayawada", "NH16", 350, [
        ("Anakapalle", 17.691, 83.004), ("Tuni", 17.359, 82.546), ("Rajahmundry", 17.000, 81.804),
        ("Eluru", 16.711, 81.095)]),
    ("vijayawada", "chennai", "NH16", 450, [
        ("Guntur", 16.307, 80.436), ("Ongole", 15.506, 80.049), ("Kavali", 14.913, 79.993),
        ("Nellore", 14.443, 79.987), ("Gudur", 14.150, 79.851)]),
    ("hyderabad", "vijayawada", "NH65", 275, [
        ("Choutuppal", 17.251, 78.896), ("Suryapet", 17.140, 79.623), ("Kodad", 16.998, 79.966),
        ("Nandigama", 16.773, 80.287)]),
    ("nagpur", "hyderabad", "NH44", 500, [
        ("Hinganghat", 20.548, 78.839), ("Pandharkawada", 20.020, 78.530), ("Adilabad", 19.664, 78.532),
        ("Nirmal", 19.096, 78.344), ("Kamareddy", 18.320, 78.341)]),
    ("hyderabad", "bengaluru", "NH44", 570, [
        ("Shadnagar", 17.070, 78.200), ("Jadcherla", 16.763, 78.138), ("Kurnool", 15.828, 78.037),
        ("Dhone", 15.395, 77.871), ("Gooty", 15.113, 77.640), ("Anantapur", 14.682, 77.600),
        ("Penukonda", 14.081, 77.596), ("Bagepalli", 13.783, 77.790), ("Devanahalli", 13.247, 77.712)]),
    ("bengaluru", "chennai", "NH48", 345, [
        ("Hosur", 12.740, 77.825), ("Krishnagiri", 12.519, 78.214), ("Ambur", 12.792, 78.716),
        ("Vellore", 12.916, 79.132), ("Sriperumbudur", 12.967, 79.942)]),
    ("nagpur", "raipur", "NH53", 290, [
        ("Bhandara", 21.167, 79.651), ("Sakoli", 21.080, 79.980), ("Deori", 21.070, 80.370),
        ("Rajnandgaon", 21.097, 81.033), ("Durg", 21.190, 81.284), ("Bhilai", 21.209, 81.429)]),
    ("raipur", "bhubaneswar", "NH53 / NH55", 560, [
        ("Arang", 21.196, 81.970), ("Mahasamund", 21.107, 82.095), ("Saraipali", 21.330, 83.000),
        ("Bargarh", 21.333, 83.619), ("Sambalpur", 21.467, 83.973), ("Angul", 20.840, 85.101),
        ("Dhenkanal", 20.659, 85.596), ("Cuttack", 20.463, 85.883)]),
    ("raipur", "visakhapatnam", "NH30 / NH26", 530, [
        ("Dhamtari", 20.707, 81.549), ("Kanker", 20.272, 81.493), ("Kondagaon", 19.590, 81.664),
        ("Jagdalpur", 19.082, 82.021), ("Jeypore", 18.856, 82.571), ("Koraput", 18.812, 82.712),
        ("Araku Valley", 18.327, 82.875)]),
]

# ---------------------------------------------------------------------------
# One combined "near the road" download per road (villages + places of worship + city areas).
# build_routes.py asks for these separately; one query per road halves the number of downloads.
# ---------------------------------------------------------------------------

# Answers already downloaded in this run, by road id
_near_cache = {}


def download_near(route_id, line_latlon):
    """Villages, named places of worship and named city areas close to one road line (one query)."""
    if route_id in _near_cache:
        return _near_cache[route_id]
    coords = ",".join(f"{lat:.4f},{lon:.4f}" for lat, lon in line_latlon)
    village_m = int(br.VILLAGE_DISTANCE_KM * 1000)
    worship_m = int(br.NEARBY_WORSHIP_KM * 1000)
    area_m = int(br.NEARBY_AREA_KM * 1000)
    query = f"""
    [out:json][timeout:300]{br.bbox_setting(line_latlon, br.NEARBY_AREA_KM)};
    (
      node["place"="village"](around:{village_m},{coords});
      nwr["amenity"="place_of_worship"]["name"](around:{worship_m},{coords});
      node["place"~"^(suburb|quarter|neighbourhood)$"]["name"](around:{area_m},{coords});
    );
    out center tags;
    """
    elements = br.overpass(query, f"near_{route_id}.json")["elements"]
    # "out center" gives ways/relations a centre instead of lat/lon: copy it so all elements look alike
    for element in elements:
        if "lat" not in element and "center" in element:
            element["lat"], element["lon"] = element["center"]["lat"], element["center"]["lon"]
    _near_cache[route_id] = elements
    return elements


def villages_from_near(route_id, line_latlon):
    """Only the villages of the combined download (replaces build_routes.download_villages)."""
    return [e for e in download_near(route_id, line_latlon) if e.get("tags", {}).get("place") == "village"]


def nearby_from_near(route_id, line_latlon):
    """Only the temples and city areas of the combined download (replaces build_routes.download_nearby_places)."""
    return [e for e in download_near(route_id, line_latlon) if e.get("tags", {}).get("place") != "village"]


# Plug the combined download into the route builder
br.download_villages = villages_from_near
br.download_nearby_places = nearby_from_near


# ---------------------------------------------------------------------------
# Quick mode (python build_network.py --quick)
# The public Overpass servers are often overloaded. In quick mode every download gets ONE try per
# server with a short timeout, and after a fixed time budget no new downloads are started at all.
# A missing answer becomes an empty list (that road simply gets fewer villages / famous places) and
# is NOT cached, so a later normal run fills it in. Cached answers are always used.
# ---------------------------------------------------------------------------

# --offline: use only the downloads already cached (no internet at all); implies quick mode
OFFLINE_MODE = "--offline" in sys.argv

# True when the script was started with --quick (or --offline)
QUICK_MODE = "--quick" in sys.argv or OFFLINE_MODE

# Seconds one quick download may take before we give up on that server
QUICK_TIMEOUT_SECONDS = 90

# Total seconds of downloading allowed in quick mode; after that only cached data is used
QUICK_BUDGET_SECONDS = 0 if OFFLINE_MODE else 25 * 60

# When the quick run started (to measure the budget)
_quick_started = time.time()

# The careful downloader of build_routes (retries, long waits) - used when not in quick mode
_careful_overpass = br.overpass


def quick_overpass(query, cache_name):
    """Like build_routes.overpass, but fast: one try per server and an empty answer on failure."""
    cache_path = os.path.join(br.RAW_DIR, cache_name)
    if os.path.exists(cache_path):
        with open(cache_path, "r", encoding="utf-8") as cached:
            return json.load(cached)
    if time.time() - _quick_started > QUICK_BUDGET_SECONDS:
        print(f"  skipped {cache_name} (quick-mode time budget used up)")
        return {"elements": []}
    os.makedirs(br.RAW_DIR, exist_ok=True)
    body = urllib.parse.urlencode({"data": query}).encode("utf-8")
    for url in br.OVERPASS_URLS:
        request = urllib.request.Request(url, data=body, headers={"User-Agent": br.USER_AGENT})
        try:
            print(f"  quick download {cache_name} from {url.split('/')[2]}...")
            with urllib.request.urlopen(request, timeout=QUICK_TIMEOUT_SECONDS) as response:
                data = json.loads(response.read().decode("utf-8"))
            with open(cache_path, "w", encoding="utf-8") as out:
                json.dump(data, out, ensure_ascii=False)
            return data
        except Exception as error:  # busy server, timeout, bad answer: try the next server
            print(f"  failed: {error}")
    print(f"  gave up on {cache_name} for now (empty answer, not cached)")
    return {"elements": []}


def pooled_cache(prefixes, keep=None):
    """Every element of all cached files whose names start with one of the prefixes (no repeats).
    Used when a road's own download is missing: build_landmarks keeps only what lies near the road,
    so famous places downloaded for other, overlapping roads still land on the right road."""
    pool, seen = [], set()
    try:
        names = sorted(os.listdir(br.RAW_DIR))
    except OSError:  # no cache folder yet: nothing to pool
        return pool
    for name in names:
        if not name.startswith(prefixes):
            continue
        try:
            with open(os.path.join(br.RAW_DIR, name), "r", encoding="utf-8") as f:
                elements = json.load(f).get("elements", [])
        except (OSError, ValueError) as error:  # a damaged file: skip it, the others still help
            print(f"  note: skipped damaged cache file {name} ({error})")
            continue
        for element in elements:
            key = (element.get("type"), element.get("id"))
            if key in seen or (keep and not keep(element)):
                continue
            seen.add(key)
            if "lat" not in element and "center" in element:
                element["lat"], element["lon"] = element["center"]["lat"], element["center"]["lon"]
            pool.append(element)
    return pool


def with_pool_fallback(download, prefixes, keep=None):
    """Wraps a download: when it comes back empty (quick mode gave up), use the pooled cache instead."""
    def wrapped(route_id, line_latlon):
        elements = download(route_id, line_latlon)
        if not elements:
            elements = pooled_cache(prefixes, keep)
            print(f"  {route_id}: using {len(elements)} cached elements from nearby roads ({prefixes[0]}...)")
        return elements
    return wrapped


def is_not_village(element):
    """True for temples and city areas (the non-village part of the combined downloads)."""
    return element.get("tags", {}).get("place") != "village"


if QUICK_MODE:
    br.overpass = quick_overpass
    br.download_landmarks = with_pool_fallback(br.download_landmarks, ("landmarks_",))
    br.download_rivers = with_pool_fallback(br.download_rivers, ("rivers_",))
    br.download_nearby_places = with_pool_fallback(br.download_nearby_places, ("nearby_", "near_"), is_not_village)


# Well-known towns and their states, spread over every state the network crosses (thicker near
# state borders). Used only when the OpenStreetMap state lookup could not be downloaded: a town
# without a state takes the state of the closest of these (or of an earlier real lookup).
# (state, [(lat, lon), ...])
REFERENCE_TOWNS = [
    ("Gujarat", [(20.37, 72.90), (20.61, 72.93), (20.95, 72.92), (21.17, 72.83), (21.70, 72.98), (22.31, 73.18),
                 (22.78, 73.61), (22.83, 74.25), (24.17, 72.43), (23.60, 72.97), (23.02, 72.57), (20.47, 72.92)]),
    ("Maharashtra", [(19.97, 72.73), (19.70, 72.77), (20.00, 73.79), (20.90, 74.77), (21.00, 75.56), (20.93, 77.75),
                     (20.70, 77.00), (19.95, 79.30), (17.66, 75.91), (16.70, 74.24), (19.88, 75.34), (19.15, 77.30), (21.35, 74.88), (21.50, 75.00),
                     (17.84, 76.62), (16.22, 74.35), (17.79, 76.33),
                     (18.40, 76.56), (18.52, 73.86), (19.08, 72.88), (21.15, 79.08), (21.21, 72.98), (20.15, 72.80)]),
    ("Haryana", [(28.46, 77.03), (28.41, 77.32), (28.19, 76.62), (28.14, 77.33), (28.99, 77.02), (29.39, 76.97),
                 (28.89, 76.61), (28.36, 76.94), (28.25, 76.55)]),
    ("Delhi", [(28.61, 77.21), (28.70, 77.10), (28.55, 77.25)]),
    ("Rajasthan", [(28.21, 76.86), (27.89, 76.28), (27.99, 76.43), (27.55, 76.60), (27.22, 77.49), (26.70, 77.89),
                   (27.70, 76.20), (26.45, 74.64), (24.58, 73.71), (25.35, 74.63), (24.88, 74.62), (25.18, 75.83),
                   (23.84, 73.71), (24.48, 72.78), (24.89, 72.86), (26.91, 75.79), (27.10, 76.30)]),
    ("Uttar Pradesh", [(27.49, 77.67), (27.18, 78.01), (28.57, 77.32), (28.67, 77.44), (25.45, 78.57), (24.69, 78.41),
                       (26.45, 80.33), (25.44, 81.85), (25.32, 82.97), (25.26, 83.27), (26.85, 80.95), (27.88, 78.08),
                       (26.78, 79.02), (25.75, 82.68), (25.72, 79.15), (25.99, 79.45), (26.93, 77.95), (27.00, 77.96), (24.45, 78.49)]),
    ("Madhya Pradesh", [(26.22, 78.18), (26.50, 78.00), (25.67, 78.46), (23.84, 78.74), (22.72, 75.86), (22.97, 76.05),
                        (23.18, 75.78), (22.77, 74.59), (21.90, 77.90), (22.06, 78.94), (22.08, 79.54), (21.80, 80.18),
                        (21.31, 76.23), (21.83, 76.35), (21.68, 75.09), (21.60, 78.52), (23.26, 77.41), (24.57, 77.73),
                        (24.18, 78.20), (24.03, 78.33), (23.85, 77.94)]),
    ("Bihar", [(24.95, 84.03), (24.79, 85.00), (24.75, 84.37), (25.17, 83.62), (25.59, 85.14)]),
    ("Jharkhand", [(23.80, 86.43), (24.30, 85.42), (23.99, 85.36), (23.34, 85.31), (24.48, 85.88)]),
    ("West Bengal", [(23.68, 86.98), (23.55, 87.32), (23.23, 87.86), (22.33, 87.32), (22.57, 88.36), (22.20, 87.75)]),
    ("Odisha", [(21.49, 86.93), (21.05, 86.50), (20.46, 85.88), (20.30, 85.82), (19.31, 84.79), (21.47, 83.97),
                (21.86, 87.00), (21.20, 83.40), (18.86, 82.57), (18.81, 82.71), (19.05, 82.55), (18.50, 82.80)]),
    ("Andhra Pradesh", [(18.30, 83.90), (17.69, 83.22), (17.00, 81.80), (16.71, 81.10), (16.51, 80.65), (15.50, 80.05),
                        (14.44, 79.99), (15.83, 78.04), (14.68, 77.60), (13.22, 79.10), (18.80, 84.40), (13.63, 79.42), (13.70, 80.02), (13.95, 79.95), (19.11, 84.69), (16.89, 80.10), (16.77, 80.29),
                        (16.67, 80.42)]),
    ("Telangana", [(19.67, 78.53), (19.10, 78.34), (18.32, 78.34), (17.39, 78.49), (16.74, 78.00), (17.14, 79.62),
                   (16.99, 79.97), (17.68, 77.61), (18.68, 79.00), (16.30, 77.80)]),
    ("Karnataka", [(17.91, 77.52), (17.33, 76.83), (15.85, 74.50), (15.36, 75.12), (14.46, 75.92), (14.23, 76.40), (16.40, 74.38), (16.27, 74.48), (16.06, 74.42), (17.80, 76.95),
                   (13.34, 77.10), (12.97, 77.59), (13.14, 78.13), (12.99, 78.18)]),
    ("Tamil Nadu", [(12.74, 77.83), (12.52, 78.21), (12.92, 79.13), (13.08, 80.27), (13.41, 80.11), (12.83, 79.70)]),
    ("Chhattisgarh", [(21.25, 81.63), (21.19, 81.28), (21.10, 81.03), (21.10, 82.10), (21.33, 83.00), (19.07, 82.03),
                      (20.70, 81.55), (20.27, 81.49)]),
]


def cached_real_states():
    """{town node id: state} from every saved OpenStreetMap state lookup (raw/states_*.json)."""
    found = {}
    try:
        names = [n for n in os.listdir(br.RAW_DIR) if n.startswith("states_")]
    except OSError:  # no cache folder: nothing saved yet
        return found
    for name in names:
        try:
            with open(os.path.join(br.RAW_DIR, name), "r", encoding="utf-8") as f:
                elements = json.load(f).get("elements", [])
        except (OSError, ValueError) as error:  # a damaged file: skip it
            print(f"  note: skipped damaged state file {name} ({error})")
            continue
        for element in elements:
            tags = element.get("tags", {})
            state = tags.get("state") or tags.get("state_local") or ""
            if state and "<" not in state and tags.get("node_id"):
                found[int(tags["node_id"])] = state
    return found


def known_town_states(cities):
    """(lat, lon, state) of every town whose state is already known: from earlier state downloads and the cities."""
    known = [(city["lat"], city["lon"], city["state"]) for city in cities.values()]
    known += [(lat, lon, state) for state, points in REFERENCE_TOWNS for lat, lon in points]
    try:
        with open(os.path.join(br.RAW_DIR, "places.json"), "r", encoding="utf-8") as f:
            positions = {e["id"]: (e["lat"], e["lon"]) for e in json.load(f)["elements"]}
        for name in os.listdir(br.RAW_DIR):
            if not name.startswith("states_"):
                continue
            with open(os.path.join(br.RAW_DIR, name), "r", encoding="utf-8") as f:
                for element in json.load(f).get("elements", []):
                    tags = element.get("tags", {})
                    state = tags.get("state") or ""
                    node_id = int(tags.get("node_id", 0))
                    if state and "<" not in state and node_id in positions:
                        known.append((*positions[node_id], state))
    except (OSError, ValueError, KeyError) as error:  # a damaged cache file: the cities alone still work
        print(f"  note: could not read old state data ({error})")
    return known


def nearest_state(lat, lon, known):
    """The state of the closest town with a known state (a good guess away from state borders)."""
    best = min(known, key=lambda k: (k[0] - lat) ** 2 + ((k[1] - lon) * math.cos(math.radians(lat))) ** 2)
    return best[2]


# ---------------------------------------------------------------------------
# Building
# ---------------------------------------------------------------------------

def road_id(from_id, to_id):
    """A road's id, e.g. "nagpur-jhansi" (also the name of its download files)."""
    return f"{from_id}-{to_id}"


def check_network(cities):
    """Makes sure every road joins two known cities and every city has at least two roads (no dead ends)."""
    roads_per_city = {city_id: 0 for city_id in cities}
    for from_id, to_id, *_ in ROADS:
        if from_id not in cities or to_id not in cities:
            sys.exit(f"Road {from_id} -> {to_id} uses an unknown city id.")
        roads_per_city[from_id] += 1
        roads_per_city[to_id] += 1
    dead_ends = [city_id for city_id, count in roads_per_city.items() if count < 2]
    if dead_ends:
        sys.exit(f"These cities have fewer than two roads (a run would get stuck): {dead_ends}")


def main():
    cities = {c[0]: {"id": c[0], "name": c[1], "nameHi": c[2], "state": c[3], "lat": c[4], "lon": c[5],
                     "start": c[6]} for c in CITIES}
    check_network(cities)

    print("1/4 Reading the towns of India...")
    places = br.download_places()

    print("2/4 Picking the towns along each road...")
    built = {}
    for from_id, to_id, highway, road_km, waypoints in ROADS:
        start, end = cities[from_id], cities[to_id]
        route = {
            "id": road_id(from_id, to_id), "highway": highway, "roadKm": road_km,
            "start": (start["name"], start["lat"], start["lon"]),
            # The destination city is the last waypoint, so the road ends exactly there
            "waypoints": waypoints + [(end["name"], end["lat"], end["lon"])],
        }
        towns, line, line_latlon, road_factor = br.build_route(route, places, REF_LAT)
        built[route["id"]] = (route, towns, line, line_latlon, road_factor)

    print("3/4 Looking up the state of each town...")
    all_ids = {town["id"] for (_, towns, *_rest) in built.values() for town in towns}
    states = br.download_states(all_ids)
    # Every real state lookup saved by earlier runs counts too (matched by OpenStreetMap id), so a
    # change in the number of towns never throws away real answers
    for node_id, state in cached_real_states().items():
        states.setdefault(node_id, state)
    # Towns still without a state take the state of the nearest known town
    known = known_town_states(cities)
    for (_, towns, *_rest) in built.values():
        for town in towns:
            if town["id"] not in states:
                states[town["id"]] = nearest_state(town["lat"], town["lon"], known)

    print("4/4 Finding famous places along each road...")
    city_names = {city["name"] for city in cities.values()}
    roads = []
    for from_id, to_id, *_ in ROADS:
        route, towns, line, line_latlon, road_factor = built[road_id(from_id, to_id)]
        end = cities[to_id]
        town_names = {town["name"] for town in towns} | city_names
        landmarks = br.build_landmarks(route, line, line_latlon, road_factor, REF_LAT, town_names)

        town_list = [
            {"name": t["name"], "nameHi": t["nameHi"], "state": states.get(t["id"], ""),
             "km": t["km"], "isCity": t["isCity"], "lat": round(t["lat"], 4), "lon": round(t["lon"], 4)}
            for t in towns
        ]
        # The road must end at its city, with the city's own name and state (the junction)
        if town_list and town_list[-1]["name"] != end["name"]:
            if town_list[-1]["km"] >= route["roadKm"] - br.MIN_SPACING_KM:
                town_list.pop()  # a suburb sitting where the city should be
            town_list.append({})
        if not town_list:
            town_list.append({})
        town_list[-1] = {"name": end["name"], "nameHi": end["nameHi"], "state": end["state"],
                         "km": route["roadKm"], "isCity": True, "lat": end["lat"], "lon": end["lon"]}
        # Other network cities inside the list (passing through) keep their names; drop repeated names
        # (OpenStreetMap sometimes has a second node with a town's name, e.g. a district centre point)
        seen_names = set()
        unique_towns = []
        for town in town_list:
            if town["name"] not in seen_names:
                unique_towns.append(town)
                seen_names.add(town["name"])
        town_list = unique_towns
        # A lone town just off the highway across a state border (towns before and after it are in the
        # same other state) would make the boards say "Welcome A ... Welcome B ... Welcome A" although
        # the highway never crosses back: leave such a town out (never the road's end city)
        town_list = [town for i, town in enumerate(town_list)
                     if not (0 < i < len(town_list) - 1
                             and town_list[i - 1]["state"] == town_list[i + 1]["state"] != town["state"])]
        roads.append({
            "id": route["id"], "from": from_id, "to": to_id, "highway": route["highway"],
            "totalKm": route["roadKm"], "towns": town_list, "landmarks": landmarks,
        })
        print(f"  {route['id']}: {len(town_list)} towns, {len(landmarks)} famous places")

    output = {
        "source": "(c) OpenStreetMap contributors",
        "license": "Open Database License (ODbL)",
        "note": "Each road is stored from 'from' to 'to'; town and landmark km are road km from the 'from' city.",
        "cities": list(cities.values()),
        "roads": roads,
    }
    os.makedirs(os.path.dirname(OUTPUT_FILE), exist_ok=True)
    with open(OUTPUT_FILE, "w", encoding="utf-8") as out:
        json.dump(output, out, ensure_ascii=False, indent=1)
    print(f"Saved {OUTPUT_FILE} ({os.path.getsize(OUTPUT_FILE) // 1024} KB, "
          f"{len(cities)} cities, {len(roads)} roads)")


if __name__ == "__main__":
    main()
