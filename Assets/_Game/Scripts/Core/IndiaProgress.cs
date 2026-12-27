using System;
using System.Collections.Generic;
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

        // The lists, loaded on first use
        private static HashSet<string> Cities => cities ?? (cities = Load(CitiesKey));
        private static HashSet<string> States => states ?? (states = Load(StatesKey));
        private static HashSet<string> Places => places ?? (places = Load(PlacesKey));
        private static HashSet<string> Treasures => treasures ?? (treasures = Load(TreasuresKey));
        private static HashSet<string> Animals => animals ?? (animals = Load(AnimalsKey));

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
