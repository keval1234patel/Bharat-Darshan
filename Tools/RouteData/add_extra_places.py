"""
add_extra_places.py - puts famous tunnels, waterfalls and mountain passes on the game's roads.

fetch_extra_places.py finds every named waterfall, pass and tunnel near our roads in OpenStreetMap,
but most of them are small city underpasses. This script holds a short, hand-picked list of the
truly famous ones (Atal Tunnel, Sissu waterfall, Zoji La ...), each with a kid-friendly fact, and:
  1. adds each one as a roadside landmark to india_network.json (a brown tourist board), and
  2. adds a famous_places.json entry so the place flies in as a 3D animation with its fact.

The road positions (km, side) come from raw/extra_places_on_roads.json, so they match the real map.
Running it twice is safe: places already on a road or in the famous list are left alone.
"""
import json
import os
import shutil

# Where this script lives, so the paths work from any folder
HERE = os.path.dirname(os.path.abspath(__file__))
# The game's data folder (Unity "Resources/Data")
DATA_DIR = os.path.join(HERE, "..", "..", "Assets", "_Game", "Resources", "Data")
NETWORK_FILE = os.path.join(DATA_DIR, "india_network.json")
FAMOUS_FILE = os.path.join(DATA_DIR, "famous_places.json")
# The places fetch_extra_places.py found beside the roads
FOUND_FILE = os.path.join(HERE, "raw", "extra_places_on_roads.json")

# A new board is moved along the road when it would stand closer than this (km) to another board,
# so two boards never overlap (1 game km is only 13 m of running)
MIN_GAP_KM = 1.2
# How far (km) a board may be moved to find a free spot
MAX_NUDGE_KM = 4.0

# Colours of the 3D models (hex, no #): rock, water, concrete and snow
ROCK = "948A80"
WATER = "E8F4FA"
CONCRETE = "CFCAC2"
SNOW = "F4F7FA"

# The hand-picked places.
#   osm      - the name in OpenStreetMap (to find it in FOUND_FILE)
#   road     - which road it belongs to (several roads can share a place; give the one we want)
#   title    - the name shown in the game
#   type     - the words on the brown road board
#   model    - which 3D model flies in (Waterfall, Tunnel or Pass)
#   fact     - one or two short, true sentences for kids
#   existing - the name of a board already on the road for this place (it is renamed, not duplicated)
PLACES = [
    # --- Leh - Manali highway ---
    dict(osm="Tanglang La", road="leh-manali", title="Tanglang La", type="Mountain Pass", model="Pass",
         fact="At about 5,300 metres, this is one of the highest roads in the world. The air is so thin that walking feels like running!"),
    dict(osm="Lachalung La", road="leh-manali", title="Lachalung La", type="Mountain Pass", model="Pass",
         fact="A pass over 5,000 metres high. Just before it, the road climbs the famous Gata Loops: 21 hairpin bends, one after another!"),
    dict(osm="Baralacha Pass", road="leh-manali", title="Baralacha La", type="Mountain Pass", model="Pass",
         existing="Baralacha Pass",
         fact="A snowy pass about 4,900 metres high. The Bhaga and Chandra rivers start near here and later join to make the Chenab."),
    dict(osm="Sissu waterfall", road="leh-manali", title="Sissu Waterfall", type="Waterfall", model="Waterfall",
         fact="Melting snow and glaciers pour down this tall cliff in Lahaul. It is one of the first sights after you come out of the Atal Tunnel."),
    dict(osm="Atal Tunnel", road="leh-manali", title="Atal Tunnel", type="Tunnel", model="Tunnel",
         fact="At 9 km long, it is the world's longest highway tunnel above 10,000 feet. It goes right under the Rohtang Pass, so the road stays open even in snowy winter!"),
    dict(osm="Lower Jogini Falls", road="leh-manali", title="Jogini Falls", type="Waterfall", model="Waterfall",
         fact="A waterfall above Vashisht village near Manali. People walk up through apple orchards and pine forest to see it."),
    # --- Srinagar - Kargil - Leh highway ---
    dict(osm="Zoji La", road="srinagar-kargil", title="Zoji La", type="Mountain Pass", model="Pass",
         fact="About 3,500 metres high, it is the gateway from green Kashmir to cold, dry Ladakh. Snow closes it for months every winter."),
    dict(osm="Namika- La", road="kargil-leh", title="Namika La", type="Mountain Pass", model="Pass",
         fact="Its name means 'pillar of the sky', after a tall rock peak that looks like it holds up the sky above the pass."),
    dict(osm="Fotu La", road="kargil-leh", title="Fotu La", type="Mountain Pass", model="Pass",
         fact="At about 4,100 metres, this is the highest point on the road from Srinagar to Leh. Prayer flags flutter in the wind at the top."),
    # --- Jammu - Udhampur - Srinagar highway ---
    dict(osm="Dr. Syama Prasad Mookerjee Tunnel", road="udhampur-srinagar", title="Chenani-Nashri Tunnel", type="Tunnel", model="Tunnel",
         existing="Chenani- Nashri (patnitop) Tunnel",
         fact="Over 9 km long, it opened in 2017 as India's longest road tunnel. It saves about 30 km of twisty, snowy mountain road."),
    dict(osm="Banihal Qazigund Tunnel", road="udhampur-srinagar", title="Banihal-Qazigund Tunnel", type="Tunnel", model="Tunnel",
         fact="This 8.5 km tunnel goes under the Pir Panjal mountains. Opened in 2021, it links Jammu with the Kashmir valley all year round."),
    # --- Western Ghats ---
    dict(osm="Bhor Ghat Pass", road="mumbai-pune", title="Bhor Ghat", type="Mountain Pass", model="Pass",
         fact="Here the road climbs the steep Sahyadri hills near Khandala. In the monsoon, dozens of little waterfalls stream down the green cliffs."),
    dict(osm="Thull Ghat", road="mumbai-sambhajinagar", title="Thal Ghat", type="Mountain Pass", model="Pass",
         fact="Also called Kasara Ghat. The hills are so steep that trains climbing here once needed extra engines to push them up!"),
    dict(osm="Thull Ghat", road="mumbai-nashik", title="Thal Ghat", type="Mountain Pass", model="Pass",
         fact="Also called Kasara Ghat. The hills are so steep that trains climbing here once needed extra engines to push them up!"),
    dict(osm="Khambatki Ghat Tunnel", road="pune-hubballi", title="Khambatki Tunnel", type="Tunnel", model="Tunnel",
         fact="This tunnel through the Sahyadri hills lets cars skip the steep, twisty Khambatki ghat road on the way south from Pune."),
    dict(osm="Apsarakonda Falls", road="panaji-mangaluru", title="Apsarakonda Falls", type="Waterfall", model="Waterfall",
         fact="'Apsara' means a heavenly dancer. An old story says the apsaras came down from the sky to bathe in this pool near Honnavar."),
    # --- North-east ---
    dict(osm="Sweet Falls", road="shillong-jowai", title="Sweet Falls", type="Waterfall", model="Waterfall",
         fact="A tall, thin ribbon of white water near Shillong, falling down a deep rocky gorge in the green Meghalaya hills."),
]


def load_json(path):
    """Reads a JSON file. Stops with a clear message if the file is missing or broken."""
    try:
        with open(path, encoding="utf8") as handle:
            return json.load(handle)
    except (OSError, json.JSONDecodeError) as error:
        raise SystemExit(f"Could not read {path}: {error}")


def save_json(path, data):
    """Writes a JSON file in the same pretty style the other tools use."""
    with open(path, "w", encoding="utf8") as handle:
        json.dump(data, handle, ensure_ascii=False, indent=1)


def backup(path):
    """Copies a file to <name>.before_extra_places once, so the original can always be restored."""
    copy = path + ".before_extra_places"
    if not os.path.exists(copy):
        shutil.copyfile(path, copy)


def find_spot(place_km, landmarks, total_km):
    """Finds a km near place_km that is at least MIN_GAP_KM from every other board on the road.
    Tries the real spot first, then a little further each way. Returns None if nothing is free."""
    step = 0.2  # how far each try moves (km)
    tries = int(MAX_NUDGE_KM / step)
    for i in range(tries + 1):
        for direction in (1, -1):
            km = round(place_km + direction * i * step, 1)
            if km < 0 or km > total_km:
                continue
            if all(abs(km - other["km"]) >= MIN_GAP_KM for other in landmarks):
                return km
    return None


def add_landmarks(network, found):
    """Adds (or renames) one roadside board per hand-picked place. Returns how many changed."""
    roads = {road["id"]: road for road in network["roads"]}
    changed = 0
    for place in PLACES:
        road = roads.get(place["road"])
        if road is None:
            print(f"  road {place['road']} not in the network, skipped {place['title']}")
            continue
        landmarks = road["landmarks"]
        if any(l["name"] == place["title"] for l in landmarks):
            continue  # already added on an earlier run

        # An older board for the same place: give it the proper name and type instead of adding a second
        old_name = place.get("existing")
        old = next((l for l in landmarks if old_name and l["name"] == old_name), None)
        if old is not None:
            old["name"], old["type"] = place["title"], place["type"]
            changed += 1
            continue

        # Where OpenStreetMap puts it: the closest match on this road
        matches = [p for p in found if p["road"] == place["road"] and p["name"] == place["osm"]]
        if not matches:
            print(f"  {place['osm']} not found beside {place['road']}, skipped")
            continue
        spot = min(matches, key=lambda p: p["offKm"])
        km = find_spot(spot["km"], landmarks, road["totalKm"])
        if km is None:
            print(f"  no free spot for {place['title']} on {place['road']}, skipped")
            continue
        landmarks.append({"name": place["title"], "type": place["type"], "km": km,
                          "offKm": int(round(spot["offKm"])), "side": spot["side"]})
        landmarks.sort(key=lambda l: l["km"])
        changed += 1
    return changed


def model_colours(model):
    """The main and accent colours for each new model."""
    if model == "Waterfall":
        return ROCK, WATER
    if model == "Tunnel":
        return ROCK, CONCRETE
    return ROCK, SNOW  # Pass: rock and snow


def add_famous(famous):
    """Adds one fly-in entry per place title (shared by roads with the same place). Returns how many."""
    known = {name for entry in famous["places"] for name in entry["names"]}
    added = 0
    for place in PLACES:
        key = place["title"].lower()
        if key in known:
            continue
        names = [key]
        if place.get("existing"):
            names.append(place["existing"].lower())  # old saves or boards may still use the old name
        main, accent = model_colours(place["model"])
        famous["places"].append({"names": names, "title": place["title"], "kind": place["type"],
                                 "fact": place["fact"], "model": place["model"], "color": main,
                                 "accent": accent, "river": False})
        known.update(names)
        added += 1
    return added


def main():
    """Backs up both files, merges the places in, and prints what changed."""
    found = load_json(FOUND_FILE)
    network = load_json(NETWORK_FILE)
    famous = load_json(FAMOUS_FILE)
    backup(NETWORK_FILE)
    backup(FAMOUS_FILE)
    boards = add_landmarks(network, found)
    entries = add_famous(famous)
    save_json(NETWORK_FILE, network)
    save_json(FAMOUS_FILE, famous)
    print(f"{boards} road boards added or renamed, {entries} famous places added")


if __name__ == "__main__":
    main()
