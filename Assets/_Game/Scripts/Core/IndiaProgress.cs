using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace InfiniteRoad.Core
{
    // IndiaProgress remembers, on the phone, everything the player has discovered across all runs:
    //  - cities reached      -> stamps in the passport book
    //  - states visited      -> coloured in on the "My India" map
    //  - famous places seen  -> postcards in the album
    //  - treasures caught    -> the treasure collection
    // Each list is saved as one PlayerPrefs text with the items separated by "|".
    public static class IndiaProgress
    {
        // Saved keys
        private const string CitiesKey = "india_cities";
        private const string StatesKey = "india_states";
        private const string PlacesKey = "india_places";
        private const string TreasuresKey = "india_treasures";
        private const string AnimalsKey = "india_animals";
        // The river bridges crossed, each saved as "river|state|town" pieces joined by RiverPartMark
        private const string RiversKey = "india_rivers";
        // Splits the parts of one river crossing (never used in a name)
        private const char RiverPartMark = '~';

        // How far along each road the player has been, per direction: "roadId>fromCityId=km|..."
        private const string RoadsKey = "india_roads";
        private const char RoadDirectionMark = '>';
        private const char KmMark = '=';

        // Progress is only saved again once it has grown by at least this much (km), to keep saving rare
        private const float RoadSaveStepKm = 1f;

        // Counters (bridges crossed, right quiz answers, km travelled, nights) are saved as "india_count_<name>"
        private const string CountKeyPrefix = "india_count_";

        // The character between saved items (never used in a name)
        private const char Separator = '|';

        // The lists, loaded the first time they are used
        private static HashSet<string> cities;
        private static HashSet<string> states;
        private static HashSet<string> places;
        private static HashSet<string> treasures;
        private static HashSet<string> animals;
        private static HashSet<string> rivers;
        private static Dictionary<string, float> roadKm;

        // Raised when something new is discovered (the My India screen refreshes)
        public static event Action Changed;

        // Has the player reached this city (by id, e.g. "agra")?
        public static bool HasCity(string cityId) { return Cities.Contains(Key(cityId)); }

        // Has the player been in this state?
        public static bool HasState(string stateName) { return States.Contains(Key(stateName)); }

        // Has the player seen this famous place (by its title)?
        public static bool HasPlace(string title) { return Places.Contains(Key(title)); }

        // Has the player caught this treasure (by its id, e.g. "kite")?
        public static bool HasTreasure(string treasureId) { return Treasures.Contains(Key(treasureId)); }

        // True when this kind of animal (e.g. "peacock") has been seen beside the road
        public static bool HasAnimal(string animalId) { return Animals.Contains(Key(animalId)); }

        // How many of each have been discovered
        public static int CityCount => Cities.Count;
        public static int StateCount => States.Count;
        public static int PlaceCount => Places.Count;
        public static int TreasureCount => Treasures.Count;
        public static int AnimalCount => Animals.Count;

        // Records a city; returns true if it is a NEW stamp (first visit ever)
        public static bool AddCity(string cityId) { return Add(Cities, CitiesKey, cityId); }

        // Records a state; returns true the first time
        public static bool AddState(string stateName) { return Add(States, StatesKey, stateName); }

        // Records a famous place; returns true the first time
        public static bool AddPlace(string title) { return Add(Places, PlacesKey, title); }

        // Records a caught treasure; returns true the first time (a new one for the collection)
        public static bool AddTreasure(string treasureId) { return Add(Treasures, TreasuresKey, treasureId); }

        // Records a kind of animal seen; true if it was never seen before
        public static bool AddAnimal(string animalId) { return Add(Animals, AnimalsKey, animalId); }

        // The value of a counter, e.g. Count("bridges") (0 when it was never counted)
        public static int Count(string counterName)
        {
            return PlayerPrefs.GetInt(CountKeyPrefix + counterName, 0);
        }

        // Adds to a counter and tells the listeners (badges check whether one was earned).
        // It is not written to disk at once (km are counted very often); Shop.Save / PlayerPrefs.Save does that.
        public static void AddCount(string counterName, int amount)
        {
            if (amount <= 0 || string.IsNullOrEmpty(counterName)) return;
            PlayerPrefs.SetInt(CountKeyPrefix + counterName, Count(counterName) + amount);
            Changed?.Invoke();
        }

        // ---------- River crossings (for the RIVER CROSSER badge's details) ----------

        // One river bridge crossed: the river, the state it was in and the last town before it
        public struct RiverCrossing
        {
            public string River;   // e.g. "Yamuna"
            public string State;   // e.g. "Uttar Pradesh" (may be empty)
            public string Town;    // e.g. "Agra" (may be empty)
        }

        // Remembers a river crossed (each river once per state); the text is saved as typed, so names keep their capitals
        public static void AddRiverCrossing(string river, string state, string town)
        {
            if (string.IsNullOrEmpty(river)) return;
            string entry = Clean(river) + RiverPartMark + Clean(state) + RiverPartMark + Clean(town);
            // The same river in the same state counts once (the town is only where it was first crossed)
            foreach (string saved in Rivers)
            {
                string[] parts = saved.Split(RiverPartMark);
                if (parts.Length >= 2 && Key(parts[0]) == Key(river) && Key(parts[1]) == Key(state)) return;
            }
            Rivers.Add(entry);
            PlayerPrefs.SetString(RiversKey, string.Join(Separator.ToString(), Rivers));
            PlayerPrefs.Save();
        }

        // Every river crossing remembered, river names A to Z
        public static List<RiverCrossing> RiverCrossings()
        {
            List<RiverCrossing> result = new List<RiverCrossing>();
            foreach (string saved in Rivers)
            {
                string[] parts = saved.Split(RiverPartMark);
                result.Add(new RiverCrossing
                {
                    River = parts[0],
                    State = parts.Length > 1 ? parts[1] : "",
                    Town = parts.Length > 2 ? parts[2] : "",
                });
            }
            result.Sort((a, b) => string.Compare(a.River, b.River, StringComparison.OrdinalIgnoreCase));
            return result;
        }

        // A name made safe for saving: no separator characters, no extra spaces
        private static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return text.Replace(Separator, ' ').Replace(RiverPartMark, ' ').Trim();
        }

        // The lists, loaded on first use
        private static HashSet<string> Cities => cities ?? (cities = Load(CitiesKey));
        private static HashSet<string> States => states ?? (states = Load(StatesKey));
        private static HashSet<string> Places => places ?? (places = Load(PlacesKey));
        private static HashSet<string> Treasures => treasures ?? (treasures = Load(TreasuresKey));
        private static HashSet<string> Animals => animals ?? (animals = Load(AnimalsKey));
        private static HashSet<string> Rivers => rivers ?? (rivers = Load(RiversKey));

        // How far (km) the player has been along a road, driving it from one of its two end cities (0 = never)
        public static float RoadKm(string roadId, string fromCityId)
        {
            return RoadKmTable.TryGetValue(RoadKey(roadId, fromCityId), out float km) ? km : 0f;
        }

        // Remembers how far the player got along a road driven from "fromCityId" (only ever grows) and saves it
        public static void RecordRoadKm(string roadId, string fromCityId, float km)
        {
            if (string.IsNullOrEmpty(roadId) || string.IsNullOrEmpty(fromCityId) || km <= 0f) return; // nothing to save
            string key = RoadKey(roadId, fromCityId);
            if (RoadKmTable.TryGetValue(key, out float saved) && km < saved + RoadSaveStepKm) return; // no real progress

            RoadKmTable[key] = km;
            List<string> parts = new List<string>();
            foreach (KeyValuePair<string, float> road in RoadKmTable)
            {
                parts.Add(road.Key + KmMark + road.Value.ToString("0.#", CultureInfo.InvariantCulture));
            }
            PlayerPrefs.SetString(RoadsKey, string.Join(Separator.ToString(), parts));
            PlayerPrefs.Save();
        }

        // The road progress, loaded the first time it is used
        private static Dictionary<string, float> RoadKmTable => roadKm ?? (roadKm = LoadRoadKm());

        // Reads the saved road progress (entries that cannot be read are skipped)
        private static Dictionary<string, float> LoadRoadKm()
        {
            Dictionary<string, float> table = new Dictionary<string, float>();
            string saved = PlayerPrefs.GetString(RoadsKey, "");
            foreach (string entry in saved.Split(new[] { Separator }, StringSplitOptions.RemoveEmptyEntries))
            {
                int mark = entry.LastIndexOf(KmMark);
                if (mark <= 0) continue; // damaged entry
                if (float.TryParse(entry.Substring(mark + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out float km))
                {
                    table[entry.Substring(0, mark)] = km;
                }
            }
            return table;
        }

        // The saved name of one road driven in one direction
        private static string RoadKey(string roadId, string fromCityId)
        {
            return Key(roadId) + RoadDirectionMark + Key(fromCityId);
        }

        // Adds an item to a list and saves it; false if it was already there (or empty)
        private static bool Add(HashSet<string> set, string saveKey, string item)
        {
            if (string.IsNullOrEmpty(item)) return false;
            if (!set.Add(Key(item))) return false; // already discovered
            PlayerPrefs.SetString(saveKey, string.Join(Separator.ToString(), set));
            PlayerPrefs.Save();
            Changed?.Invoke();
            return true;
        }

        // Reads a saved list
        private static HashSet<string> Load(string saveKey)
        {
            HashSet<string> set = new HashSet<string>();
            string saved = PlayerPrefs.GetString(saveKey, "");
            foreach (string item in saved.Split(new[] { Separator }, StringSplitOptions.RemoveEmptyEntries)) set.Add(item);
            return set;
        }

        // Names are compared without caring about upper/lower case or extra spaces
        private static string Key(string name)
        {
            return string.IsNullOrEmpty(name) ? "" : name.Trim().ToLowerInvariant();
        }
    }
}
