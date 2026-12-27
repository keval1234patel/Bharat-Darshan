using System;
using System.Collections.Generic;
using UnityEngine;

namespace InfiniteRoad.Journey
{
    // Facts about one state, shown on the "WELCOME TO <STATE>" card when the runner enters it
    [Serializable]
    public class StateFacts
    {
        public string name;       // as in the road data, e.g. "Gujarat"
        public string greeting;   // how people say hello there, e.g. "Kem cho!"
        public string language;   // main language(s)
        public string capital;    // capital city
        public string food;       // a famous food
        public string dance;      // a famous dance
        public string festival;   // a famous festival
        public string fact;       // one short, true fact
    }

    // A quiz question about a big city, asked at a road split ("Where is the Taj Mahal?")
    [Serializable]
    public class CityQuiz
    {
        public string id;         // the city id in the road data, e.g. "agra"
        public string question;   // the question, e.g. "Where is the Taj Mahal?"
        public string answer;     // the answer sentence shown afterwards, e.g. "The Taj Mahal is in Agra."
        public string fact;       // one short, interesting fact, shown on the "WELCOME TO" card
        public string famous;     // what the city is famous for, e.g. "Charminar, Golconda Fort, biryani"
        public CityHighlight[] highlights; // a few of those famous things, each with a short fact (shown while passing through)
    }

    // One famous thing of a city, e.g. "Hawa Mahal" with a one-line fact
    [Serializable]
    public class CityHighlight
    {
        public string name;   // "Hawa Mahal"
        public string fact;   // "The Palace of Winds has 953 small windows..."
    }

    // A short fact about a river, shown when the runner crosses it on a bridge
    [Serializable]
    public class RiverFact
    {
        public string key;        // a lower-case word to look for in the river's map name, e.g. "narmada"
        public string name;       // the name to show, e.g. "Narmada"
        public string fact;       // one short, true fact
    }

    // IndiaFacts reads Resources/Data/india_facts.json once: facts for every state on the roads,
    // and a quiz question for every big city. Edit that file to change or add facts.
    public static class IndiaFacts
    {
        // Where the file lives (inside a Resources folder, without the .json extension)
        private const string ResourcePath = "Data/india_facts";

        // The whole file, as JsonUtility reads it
        [Serializable]
        private class FactsFile
        {
            public StateFacts[] states;
            public CityQuiz[] cities;
            public RiverFact[] rivers;
            public string[] riverFallbacks; // general river facts for small rivers that have none of their own
        }

        // Filled the first time something is asked (lower-case names / ids as keys)
        private static Dictionary<string, StateFacts> statesByName;
        private static Dictionary<string, CityQuiz> quizByCity;
        private static List<string> stateNames;
        private static List<RiverFact> rivers;
        private static string[] riverFallbacks;

        // The facts for a state, or null if the file has none for it
        public static StateFacts State(string stateName)
        {
            if (string.IsNullOrEmpty(stateName)) return null;
            if (statesByName == null) Load();
            statesByName.TryGetValue(stateName.Trim().ToLowerInvariant(), out StateFacts facts);
            return facts;
        }

        // The quiz question about a city, or null if there is none
        public static CityQuiz Quiz(string cityId)
        {
            if (string.IsNullOrEmpty(cityId)) return null;
            if (quizByCity == null) Load();
            quizByCity.TryGetValue(cityId.Trim().ToLowerInvariant(), out CityQuiz quiz);
            return quiz;
        }

        // The short fact about a city (by its id, or its name in lower case), or null if there is none
        public static string CityFact(string cityIdOrName)
        {
            CityQuiz entry = Quiz(cityIdOrName);
            return entry != null && !string.IsNullOrEmpty(entry.fact) ? entry.fact : null;
        }

        // A city's famous things with their facts (an empty array if the file has none)
        public static CityHighlight[] CityHighlights(string cityIdOrName)
        {
            CityQuiz entry = Quiz(cityIdOrName);
            return entry != null && entry.highlights != null ? entry.highlights : new CityHighlight[0];
        }

        // What a city is famous for (its famous places and foods), or null if the file has nothing for it
        public static string CityFamous(string cityIdOrName)
        {
            CityQuiz entry = Quiz(cityIdOrName);
            return entry != null && !string.IsNullOrEmpty(entry.famous) ? entry.famous : null;
        }

        // A fact about a river from its map name ("Narmada River"). Small rivers without their own fact get one of
        // the general river facts (always the same one for the same river). Null when the file has none at all.
        public static string RiverFactFor(string riverName)
        {
            if (string.IsNullOrEmpty(riverName)) return null;
            if (rivers == null) Load();

            // Look at each word of the name, so "Nag River" matches "nag" but "Nagara Halla River" does not
            string[] words = riverName.ToLowerInvariant().Split(' ', '-');
            foreach (RiverFact river in rivers)
            {
                if (System.Array.IndexOf(words, river.key) >= 0) return river.fact;
            }

            if (riverFallbacks == null || riverFallbacks.Length == 0) return null;
            int pick = Mathf.Abs(StableHash(riverName)) % riverFallbacks.Length;
            return riverFallbacks[pick];
        }

        // A hash of a text that is the same on every device and every run (string.GetHashCode is not)
        private static int StableHash(string text)
        {
            int hash = 17;
            foreach (char letter in text) hash = unchecked(hash * 31 + letter);
            return hash == int.MinValue ? 0 : hash; // Mathf.Abs(int.MinValue) would overflow
        }

        // The names of every state the file knows (the states the game's roads pass through), in file order
        public static IReadOnlyList<string> StateNames
        {
            get
            {
                if (stateNames == null) Load();
                return stateNames;
            }
        }

        // Reads the file once. A missing or broken file just means no state cards and no quiz (the game still works).
        private static void Load()
        {
            statesByName = new Dictionary<string, StateFacts>();
            quizByCity = new Dictionary<string, CityQuiz>();
            stateNames = new List<string>();
            rivers = new List<RiverFact>();
            riverFallbacks = new string[0];

            TextAsset file = Resources.Load<TextAsset>(ResourcePath);
            if (file == null)
            {
                Debug.LogWarning("Bharat Darshan: " + ResourcePath + ".json not found, no state cards or quiz.");
                return;
            }

            try
            {
                FactsFile data = JsonUtility.FromJson<FactsFile>(file.text);
                if (data == null) return;
                if (data.states != null)
                {
                    foreach (StateFacts state in data.states)
                    {
                        if (state == null || string.IsNullOrEmpty(state.name)) continue; // a broken entry: skip it
                        statesByName[state.name.Trim().ToLowerInvariant()] = state;
                        stateNames.Add(state.name);
                    }
                }
                if (data.cities != null)
                {
                    foreach (CityQuiz quiz in data.cities)
                    {
                        if (quiz == null || string.IsNullOrEmpty(quiz.id)) continue;
                        quizByCity[quiz.id.Trim().ToLowerInvariant()] = quiz;
                    }
                }
                if (data.rivers != null)
                {
                    foreach (RiverFact river in data.rivers)
                    {
                        if (river == null || string.IsNullOrEmpty(river.key) || string.IsNullOrEmpty(river.fact)) continue;
                        river.key = river.key.Trim().ToLowerInvariant();
                        rivers.Add(river);
                    }
                }
                if (data.riverFallbacks != null) riverFallbacks = data.riverFallbacks;
            }
            catch (Exception error)
            {
                // A typo in the JSON file: say so in the log, carry on without facts
                Debug.LogWarning("Bharat Darshan: could not read india_facts.json: " + error.Message);
            }
        }
    }
}
