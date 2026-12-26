using System;
using System.Collections.Generic;
using UnityEngine;

namespace InfiniteRoad.Journey
{
    // These classes match the layout of Resources/Data/india_network.json, which is made by
    // Tools/RouteData/build_network.py from OpenStreetMap data. Unity's JsonUtility fills them in.
    // Field names must stay exactly as in the JSON file.

    // One town or city along a road
    [Serializable]
    public class TownData
    {
        public string name;     // English name, e.g. "Jhansi"
        public string nameHi;   // Hindi name, e.g. "झाँसी" (empty when OpenStreetMap has none)
        public string state;    // state it lies in, e.g. "Uttar Pradesh"
        public int km;          // road km from the start of the road (the city the road leaves from)
        public bool isCity;     // true for big cities (shown more prominently)
        public float lat;       // map position: latitude (degrees north)
        public float lon;       // map position: longitude (degrees east)
    }

    // A famous place near a road (temple, fort, lake, river ...), shown on a brown roadside board
    [Serializable]
    public class LandmarkData
    {
        public string name;     // English name, e.g. "Gwalior Fort"
        public string type;     // what it is: "Temple", "Fort", "River", "Lake", "National Park" ...
        public float km;        // road km from the start of the road where the board stands
        public int offKm;       // how far the place is from the road, in km (0 = right beside it, or a river it crosses)
        public string side;     // "L" or "R": which side of the road it lies on, in the driving direction
    }

    // A big city where highways meet. Runs start in one of these, and the player picks a road at each one.
    [Serializable]
    public class CityData
    {
        public string id;       // short id used by the roads, e.g. "ahmedabad"
        public string name;     // English name, e.g. "Ahmedabad"
        public string nameHi;   // Hindi name
        public string state;    // state it lies in
        public float lat;       // map position: latitude
        public float lon;       // map position: longitude
        public bool start;      // true when the start screen offers this city as a starting point

        // The city as a town on a road, at the given road km (used for boards, banners and the map)
        public TownData AsTown(int km)
        {
            return new TownData { name = name, nameHi = nameHi, state = state, km = km, isCity = true, lat = lat, lon = lon };
        }
    }

    // One highway between two cities. It is stored in one direction (from -> to);
    // a run can drive it either way (see JourneyLeg, which mirrors it when needed).
    [Serializable]
    public class RoadData
    {
        public string id;           // e.g. "nagpur-jhansi"
        public string from;         // id of the city at km 0
        public string to;           // id of the city at the end
        public string highway;      // e.g. "NH44"
        public int totalKm;         // road km from one city to the other
        public TownData[] towns;    // every stop from 'from' to 'to'; the last one is the 'to' city
        public LandmarkData[] landmarks; // famous places along the way, in order (may be empty)
    }

    // The whole road network file
    [Serializable]
    public class NetworkDatabase
    {
        public string source;       // the credit that must be shown: "(c) OpenStreetMap contributors"
        public string license;      // the data licence (ODbL)
        public string note;         // a short note about the distances
        public CityData[] cities;   // every junction city
        public RoadData[] roads;    // every highway between two cities

        // Where the file lives inside a "Resources" folder (without the .json extension)
        private const string ResourcePath = "Data/india_network";

        // The file is read only once and then kept
        private static NetworkDatabase cached;

        // Loads the network file. Returns null (and logs an error) if it is missing or damaged,
        // so the game can still run without journey features instead of crashing.
        public static NetworkDatabase Load()
        {
            if (cached != null) return cached;

            TextAsset file = Resources.Load<TextAsset>(ResourcePath);
            if (file == null)
            {
                Debug.LogError("Bharat Darshan: network file Resources/" + ResourcePath + ".json is missing. Run Tools/RouteData/build_network.py.");
                return null;
            }

            try
            {
                NetworkDatabase database = JsonUtility.FromJson<NetworkDatabase>(file.text);
                if (database == null || database.cities == null || database.roads == null ||
                    database.cities.Length == 0 || database.roads.Length == 0)
                {
                    Debug.LogError("Bharat Darshan: network file has no cities or roads.");
                    return null;
                }
                cached = database;
                return cached;
            }
            catch (Exception exception)
            {
                // A hand edit broke the JSON (missing comma, quote...): say so clearly
                Debug.LogError("Bharat Darshan: network file could not be read: " + exception.Message);
                return null;
            }
        }

        // Finds a city by its id ("delhi"...), or null
        public CityData City(string cityId)
        {
            foreach (CityData city in cities)
            {
                if (city.id == cityId) return city;
            }
            return null;
        }

        // The cities offered on the start screen, in file order
        public List<CityData> StartCities()
        {
            List<CityData> result = new List<CityData>();
            foreach (CityData city in cities)
            {
                if (city.start) result.Add(city);
            }
            if (result.Count == 0) result.AddRange(cities); // no city marked: offer them all
            return result;
        }

        // Every road that touches a city (in either direction)
        public List<RoadData> RoadsAt(string cityId)
        {
            List<RoadData> result = new List<RoadData>();
            foreach (RoadData road in roads)
            {
                if (road.from == cityId || road.to == cityId) result.Add(road);
            }
            return result;
        }
    }
}
