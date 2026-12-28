"""
add_city_icons.py - makes sure every city has its most famous sights in the game.

Many cities had no famous place near the roads in the OpenStreetMap data (Lucknow, Varanasi, Bhopal ...),
and some big cities were missing their best-known sight (Golden Temple, Gateway of India ...).
This script holds a hand-written list of each city's icons with a short, true fact for kids, and:
  1. puts a brown board for each icon on EVERY road that touches the city, a little way out of town,
     so the player sees it whichever road they arrive (or leave) by, and
  2. adds a famous_places.json entry so the icon flies in as a 3D model with its fact.

The boards stand ICON_KM_FROM_CITY km from the city, not right at it, because near the city the road
split prompt is on screen and the fly-in would have to wait. A place is shown once per run, so passing a
second board for the same icon does nothing.
Running it twice is safe: boards and entries that already exist are left alone.
"""
import json
import os
import shutil
import sys

# Where this script lives, so the paths work from any folder
HERE = os.path.dirname(os.path.abspath(__file__))
# The game's data folder (Unity "Resources/Data")
DATA_DIR = os.path.join(HERE, "..", "..", "Assets", "_Game", "Resources", "Data")
NETWORK_FILE = os.path.join(DATA_DIR, "india_network.json")
FAMOUS_FILE = os.path.join(DATA_DIR, "famous_places.json")

# How far from the city (km of road) the first and second icon boards stand
ICON_KM_FROM_CITY = [12.0, 18.0]
# Boards never stand closer than this to another board (1 game km is only 13 m of running)
MIN_GAP_KM = 1.2
# How far (km) a board may be moved to find a free spot
MAX_NUDGE_KM = 4.0
# On short roads, boards stay in the city's half of the road (minus this margin, km)
HALF_ROAD_MARGIN_KM = 2.0

# Each city's icons: (title, board type, model, main colour, accent colour, fact, animal[, roads])
#   roads  - optional list of road ids: the icon stands only on these roads (where it really is)
#   model  - one of LandmarkBuilder.ModelNames
#   colour - hex without '#'
#   animal - an AnimalKind name to fly in instead of a building, or "" for none
CITY_ICONS = {
    "lucknow": [
        ("Bara Imambara", "Monument", "Palace", "EFE0BC", "C9A36A",
         "Built by Nawab Asaf-ud-Daula in 1784. On top is the Bhool Bhulaiya, a maze of passages where it is very easy to get lost!", ""),
    ],
    "varanasi": [
        ("Kashi Vishwanath Temple", "Temple", "Temple", "F3E6C8", "D4A017",
         "One of the holiest temples of Lord Shiva, in one of the oldest living cities in the world. Maharaja Ranjit Singh gifted gold to cover its spires.", ""),
        ("Dashashwamedh Ghat", "Ghat", "Stepwell", "E8D2A8", "C56A3A",
         "Long stone steps lead down to the Ganga here. Every evening, priests wave big brass lamps in the Ganga Aarti while bells ring.", ""),
    ],
    "bhopal": [
        ("Taj-ul-Masajid", "Mosque", "Tomb", "E8B8A8", "F8F4EE",
         "One of the biggest mosques in India, with pink walls, white domes and two tall minarets. Bhopal is called the City of Lakes.", ""),
    ],
    "nagpur": [
        ("Deekshabhoomi", "Monument", "Stupa", "F7F5F0", "D9C9A8",
         "In 1956, Dr. B. R. Ambedkar became a Buddhist here together with lakhs of his followers. Its giant hollow stupa shines white.", ""),
        ("Zero Mile Stone", "Monument", "Minar", "D9B98C", "A8865A",
         "The British used this stone as the centre point of India to measure distances. Four stone horses stand around its pillar.", ""),
    ],
    "raipur": [
        ("Nandanvan Jungle Safari", "Jungle Safari", "", "", "",
         "In Nava Raipur, visitors ride through the forest in safari buses to see tigers, lions and bears roaming freely.", "Tiger"),
    ],
    "panipat": [
        ("Kala Amb", "Battlefield", "Minar", "B5523B", "E3D3B8",
         "Three great battles that changed India's history were fought at Panipat. A memorial stands where a big black mango tree, the Kala Amb, once grew.", ""),
    ],
    "jammu": [
        ("Bahu Fort", "Fort", "Fort", "C9A27A", "8C6A4A",
         "An old fort high above the Tawi river. Inside is the Bawe Wali Mata temple, and a big garden called Bagh-e-Bahu lies below.", ""),
        ("Raghunath Temple", "Temple", "Temple", "F2E6CC", "D4A017",
         "One of the biggest temple groups in north India, with seven shrines. The walls inside its main shrine are covered in gold.", ""),
    ],
    "dehradun": [
        ("Forest Research Institute", "Heritage Building", "Palace", "B5523B", "EDE3D0",
         "A grand red-brick building opened in 1929, with huge lawns and forests all around. Scientists here study India's trees.", ""),
        ("Robber's Cave", "Caves", "Caves", "8C8279", "A8C8D8",
         "A narrow cave where a river flows through the rocks and suddenly disappears underground, then pops up again further on!", ""),
    ],
    "darjeeling": [
        ("Batasia Loop", "Toy Train", "Pass", "948A80", "F4F7FA",
         "The little toy train of the Darjeeling Himalayan Railway, a World Heritage Site, curls round in a full loop here, with snowy Kanchenjunga behind.", ""),
        ("Japanese Peace Pagoda", "Pagoda", "Stupa", "F7F5F0", "D4A017",
         "A bright white peace pagoda with golden Buddha statues, high on a hill above Darjeeling.", ""),
    ],
    "silchar": [
        ("Khaspur", "Heritage Site", "Gate", "B8A58A", "8C6A4A",
         "The ruins of a capital of the old Dimasa Kachari kings. Its stone gates, the Lion Gate and the Sun Gate, still stand.", ""),
    ],
    "aizawl": [
        ("Solomon's Temple", "Church", "Church", "F8F8F6", "1A73E8",
         "A huge, bright-white church on a hill in Aizawl, one of the biggest in the north-east. Most people in Mizoram are Christians.", ""),
    ],
    "kohima": [
        ("Kohima War Cemetery", "Memorial", "Gate", "D8D2C4", "4E7A3A",
         "In 1944, one of the fiercest battles of World War II was fought here, even around a tennis court. The cemetery remembers the soldiers who died.", ""),
    ],
    "itanagar": [
        ("Ita Fort", "Fort", "Fort", "B5523B", "8C3A2A",
         "A very old fort built with lakhs of bricks. 'Ita' means brick, and the city of Itanagar is named after this fort!", ""),
        ("Itanagar Buddhist Gompa", "Monastery", "Monastery", "F2EEE6", "C0392B",
         "A Buddhist temple with a yellow roof on a hilltop in Itanagar. It was blessed by the Dalai Lama.", ""),
    ],
    "mangaluru": [
        ("Kadri Manjunath Temple", "Temple", "Temple", "D9C7A8", "8C6A4A",
         "An old temple of Lord Shiva on Kadri hill. Behind it are caves and ponds fed by natural springs.", ""),
    ],
    "thiruvananthapuram": [
        ("Sree Padmanabhaswamy Temple", "Temple", "Temple", "E8D8B8", "D4A017",
         "Lord Vishnu rests here on a giant snake. In 2011, huge treasures of gold and jewels were found in its secret vaults!", ""),
    ],
    # --- Big cities that were missing their best-known sight ---
    "amritsar": [
        ("Golden Temple", "Gurdwara", "Gurdwara", "F4F1EA", "D4A017",
         "Harmandir Sahib, the holiest gurdwara of the Sikhs, covered in gold and sitting in a lake. Its kitchen serves free food to everyone, day and night!", ""),
        ("Jallianwala Bagh", "Memorial", "Gate", "B5523B", "E3D3B8",
         "A garden where, in 1919, British soldiers fired on a peaceful crowd. Bullet marks are still in the walls. It reminds us of India's fight for freedom.", ""),
    ],
    "mumbai": [
        ("Gateway of India", "Monument", "Gate", "E8D2A8", "C9A36A",
         "A giant stone arch by the sea, built in 1924. Boats leave from here for the Elephanta Caves.", ""),
        ("Chhatrapati Shivaji Terminus", "Railway Station", "Palace", "D9B98C", "6E7A5A",
         "A grand railway station that looks like a palace, and a World Heritage Site. Lakhs of people catch trains here every day!", ""),
    ],
    "kolkata": [
        ("Victoria Memorial", "Monument", "Dome", "F7F5F0", "E8E2D8",
         "A huge white marble hall with a big dome, built in memory of Queen Victoria. On top stands a bronze Angel of Victory.", ""),
    ],
    "delhi": [
        ("India Gate", "Memorial", "Gate", "D9A57A", "B07A4A",
         "A 42-metre-tall arch remembering Indian soldiers who died in World War I. Their names are carved on its walls.", ""),
        ("Lotus Temple", "Temple", "Dome", "F8F8F6", "E8ECEE",
         "A temple shaped like a white lotus flower with 27 marble petals. People of every religion can come here to pray quietly.", ""),
    ],
    "chennai": [
        ("Kapaleeshwarar Temple", "Temple", "Temple", "E8C8A0", "C0392B",
         "A temple of Lord Shiva in Mylapore, with a tall gopuram covered in hundreds of colourful statues.", ""),
    ],
    "jaipur": [
        ("Hawa Mahal", "Palace", "Palace", "E8967A", "F4E4D0",
         "The Palace of Winds has 953 little windows! Royal ladies could watch the street below without being seen.", ""),
    ],
    "guwahati": [
        ("Kamakhya Temple", "Temple", "Temple", "E8D8B8", "C0392B",
         "An ancient temple of the goddess on Nilachal hill, above the Brahmaputra river. It has a beehive-shaped dome.", ""),
    ],
    "pune": [
        ("Aga Khan Palace", "Palace", "Palace", "F2EEE6", "C9A36A",
         "Mahatma Gandhi and Kasturba Gandhi were kept prisoner here during the freedom struggle. Kasturba's memorial is in its garden.", ""),
    ],
    "ahmedabad": [
        ("Sabarmati Ashram", "Ashram", "Palace", "E8DCC4", "8C6A4A",
         "Mahatma Gandhi lived here by the Sabarmati river. In 1930 he set off from here on the famous Salt March to Dandi.", ""),
    ],
    "srinagar": [
        ("Shankaracharya Temple", "Temple", "Temple", "B8A58A", "8C7A62",
         "An ancient stone temple of Lord Shiva on a hill, looking down over Dal Lake and its floating houseboats.", ""),
    ],
    "patna": [
        ("Golghar", "Monument", "Dome", "E8D8B8", "C9A36A",
         "A giant beehive-shaped granary built in 1786 to store grain. Steps wind round the outside all the way to the top!", ""),
    ],
    "gangtok": [
        ("Rumtek Monastery", "Monastery", "Monastery", "F2EEE6", "C0392B",
         "One of the biggest monasteries in Sikkim, with golden roofs and colourful painted halls, on a hill facing Gangtok.", ""),
    ],
    "chandigarh": [
        ("Rock Garden", "Garden", "Statue", "B8B2A8", "D9A57A",
         "Nek Chand secretly built this garden from broken tiles, bangles and old junk. Today thousands of his funny figures stand here.", ""),
    ],
}

# The famous sights of the cities added for every state (kept in their own file with the cities' quiz)
sys.path.insert(0, HERE)
from new_city_content import NEW_CITY_ICONS  # noqa: E402  (needs the path above)
for _city, _icons in NEW_CITY_ICONS.items():
    CITY_ICONS.setdefault(_city, []).extend(_icons)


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
    """Copies a file to <name>.before_city_icons once, so the original can always be restored."""
    copy = path + ".before_city_icons"
    if not os.path.exists(copy):
        shutil.copyfile(path, copy)


def find_spot(wanted_km, landmarks, low_km, high_km):
    """Finds a km near wanted_km, between low_km and high_km, at least MIN_GAP_KM from every other board.
    Tries the wanted spot first, then a little further each way. Returns None if nothing is free."""
    step = 0.2  # how far each try moves (km)
    for i in range(int(MAX_NUDGE_KM / step) + 1):
        for direction in (1, -1):
            km = round(wanted_km + direction * i * step, 1)
            if km < low_km or km > high_km:
                continue
            if all(abs(km - other["km"]) >= MIN_GAP_KM for other in landmarks):
                return km
    return None


def add_boards(network):
    """Puts each city's icon boards on every road touching the city. Returns how many boards were added."""
    added = 0
    for road in network["roads"]:
        total = road["totalKm"]
        half = total / 2.0 - HALF_ROAD_MARGIN_KM
        for city_id, at_start in ((road["from"], True), (road["to"], False)):
            for index, icon in enumerate(CITY_ICONS.get(city_id, [])):
                title = icon[0]
                # An icon that names its roads (8th field) stands only on those roads, e.g. a park beside one highway
                only_roads = icon[7] if len(icon) > 7 else None
                if only_roads and road["id"] not in only_roads:
                    continue
                landmarks = road["landmarks"]
                if any(l["name"] == title for l in landmarks):
                    continue  # already on this road
                distance = min(ICON_KM_FROM_CITY[index % len(ICON_KM_FROM_CITY)], half)
                if distance <= 0:
                    continue  # road too short to hold a board for this city
                # Road km counts from the 'from' city, so the 'to' city's boards count back from the end
                wanted = distance if at_start else total - distance
                low, high = (0.0, total / 2.0) if at_start else (total / 2.0, total)
                km = find_spot(wanted, landmarks, low, high)
                if km is None:
                    print(f"  no free spot for {title} on {road['id']}")
                    continue
                side = "R" if (added % 2 == 0) else "L"  # alternate sides so boards do not all line up
                landmarks.append({"name": title, "type": icon[1], "km": km, "offKm": 0, "side": side})
                landmarks.sort(key=lambda l: l["km"])
                added += 1
    return added


def add_famous(famous):
    """Adds one fly-in entry per icon. Returns how many were added."""
    known = {name for entry in famous["places"] for name in entry["names"]}
    added = 0
    for icons in CITY_ICONS.values():
        for title, kind, model, main, accent, fact, animal, *_roads in icons:
            key = title.lower()
            if key in known:
                continue
            entry = {"names": [key], "title": title, "kind": kind, "fact": fact, "model": model,
                     "color": main, "accent": accent, "river": False}
            if animal:
                entry["animal"] = animal
            famous["places"].append(entry)
            known.add(key)
            added += 1
    return added


def main():
    """Backs up both files, adds the icons, and prints what changed."""
    network = load_json(NETWORK_FILE)
    famous = load_json(FAMOUS_FILE)
    missing = [city for city in CITY_ICONS if city not in {c["id"] for c in network["cities"]}]
    if missing:
        raise SystemExit(f"Unknown city ids: {missing}")
    backup(NETWORK_FILE)
    backup(FAMOUS_FILE)
    boards = add_boards(network)
    entries = add_famous(famous)
    save_json(NETWORK_FILE, network)
    save_json(FAMOUS_FILE, famous)
    print(f"{boards} boards added, {entries} famous places added")


if __name__ == "__main__":
    main()
