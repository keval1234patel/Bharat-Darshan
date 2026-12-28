"""
merge_city_quiz.py - copies the quiz and welcome facts of the new cities (new_city_content.CITY_QUIZ)
into the game's india_facts.json, in the "cities" list the game reads at every road split.

Cities already in the file are left alone, so running it twice is safe. It also reports any city of
the road network that still has no quiz entry, so none is forgotten.
"""
import json
import os
import shutil
import sys

# Where this script lives, so the paths work from any folder
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from new_city_content import CITY_QUIZ  # noqa: E402  (needs the path above)

# The game's data files
DATA_DIR = os.path.join(HERE, "..", "..", "Assets", "_Game", "Resources", "Data")
FACTS_FILE = os.path.join(DATA_DIR, "india_facts.json")
NETWORK_FILE = os.path.join(DATA_DIR, "india_network.json")


def load_json(path):
    """Reads a JSON file. Stops with a clear message if the file is missing or broken."""
    try:
        with open(path, encoding="utf8") as handle:
            return json.load(handle)
    except (OSError, json.JSONDecodeError) as error:
        raise SystemExit(f"Could not read {path}: {error}")


def quiz_entry(city_id, quiz):
    """Turns one CITY_QUIZ line into the shape the game reads (IndiaFacts.CityQuiz)."""
    question, answer, fact, famous, highlights = quiz
    return {"id": city_id, "question": question, "answer": answer, "fact": fact, "famous": famous,
            "highlights": [{"name": name, "fact": text} for name, text in highlights]}


def main():
    """Adds the missing city entries and lists network cities that still have none."""
    facts = load_json(FACTS_FILE)
    backup = FACTS_FILE + ".before_new_cities"
    if not os.path.exists(backup):
        shutil.copyfile(FACTS_FILE, backup)

    known = {entry["id"] for entry in facts["cities"]}
    added = 0
    for city_id, quiz in CITY_QUIZ.items():
        if city_id not in known:
            facts["cities"].append(quiz_entry(city_id, quiz))
            added += 1
    with open(FACTS_FILE, "w", encoding="utf8") as handle:
        json.dump(facts, handle, ensure_ascii=False, indent=1)

    network_cities = {city["id"] for city in load_json(NETWORK_FILE)["cities"]}
    missing = sorted(network_cities - {entry["id"] for entry in facts["cities"]})
    print(f"{added} city quiz entries added; cities still without one: {missing or 'none'}")


if __name__ == "__main__":
    main()
