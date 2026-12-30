using System;
using System.Collections.Generic;
using UnityEngine;

namespace InfiniteRoad.Journey
{
    // TownFacts: what well-known towns on the roads are famous for (Surat's diamonds, Anand's Amul milk ...).
    // Read from Resources/Data/town_facts.json. Only towns really famous for something are in it;
    // the many small villages have no entry (so every card stays true and interesting).
    // The big cities have their own famous things in india_facts.json (IndiaFacts.CityHighlights).
    public static class TownFacts
    {
        // The data file, inside a Resources folder
        private const string ResourcePath = "Data/town_facts";

        // One town in the file
        [Serializable]
        private class TownEntry
        {
            public string name;                 // as in the road data, e.g. "Surat"
            public string state;                // its state (some town names are used in two states)
            public CityHighlight[] highlights;  // its famous things, each with a short fact
            public CityHighlight bornHere;      // a famous person born there (empty name when none)
        }

        // The whole file, as JsonUtility reads it
        [Serializable]
        private class TownFile
        {
            public TownEntry[] towns;
        }

        // "name|state" in lower case -> famous things (filled on first use)
        private static Dictionary<string, CityHighlight[]> byTown;

        // "name|state" in lower case -> the famous person born there (only towns that have one)
        private static Dictionary<string, CityHighlight> bornByTown;

        // Nothing to show for a town
        private static readonly CityHighlight[] None = new CityHighlight[0];

        // The famous things of a town (an empty array for towns without any)
        public static CityHighlight[] Highlights(string townName, string stateName)
        {
            if (byTown == null) Load();
            return byTown.TryGetValue(Key(townName, stateName), out CityHighlight[] found) ? found : None;
        }

        // A famous person born in a town, or null when the file names nobody for it
        public static CityHighlight BornHere(string townName, string stateName)
        {
            if (byTown == null) Load();
            return bornByTown.TryGetValue(Key(townName, stateName), out CityHighlight found) ? found : null;
        }

        // The look-up key of a town
        private static string Key(string townName, string stateName)
        {
            return (townName ?? "").Trim().ToLowerInvariant() + "|" + (stateName ?? "").Trim().ToLowerInvariant();
        }

        // Reads the file (a missing or broken file just means no town cards)
        private static void Load()
        {
            byTown = new Dictionary<string, CityHighlight[]>();
            bornByTown = new Dictionary<string, CityHighlight>();
            TextAsset file = Resources.Load<TextAsset>(ResourcePath);
            if (file == null)
            {
                Debug.LogWarning("Bharat Darshan: " + ResourcePath + ".json not found, no famous town cards.");
                return;
            }
            try
            {
                TownFile data = JsonUtility.FromJson<TownFile>(file.text);
                if (data == null || data.towns == null) return;
                foreach (TownEntry town in data.towns)
                {
                    if (town == null || string.IsNullOrEmpty(town.name) || town.highlights == null) continue; // a broken entry
                    byTown[Key(town.name, town.state)] = town.highlights;
                    if (town.bornHere != null && !string.IsNullOrEmpty(town.bornHere.name)) bornByTown[Key(town.name, town.state)] = town.bornHere;
                }
            }
            catch (Exception error)
            {
                // A typing mistake in the file: play on without town cards
                Debug.LogWarning("Bharat Darshan: could not read " + ResourcePath + ".json: " + error.Message);
            }
        }
    }
}
