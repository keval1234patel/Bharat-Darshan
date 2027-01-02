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

        // The "word of the state", taught on its own card after the state card (empty when there is none)
        public string word;          // e.g. "Aavjo"
        public string wordMeaning;   // what it means, short, e.g. "Goodbye"
        public string wordLanguage;  // the language it is from, e.g. "Gujarati"
        public string wordNote;      // a fun extra line, e.g. "It really means 'please come again'!" (may be empty)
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
        public CityHighlight bornHere;     // a famous person born in the city, with a short fact (empty name when none)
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
        public string[] aliases;  // other spellings of the key word, e.g. "ganga" for "ganges" (may be empty)
        public string[] more;     // more facts: each crossing of the same river shows the next one (may be empty)
        public string[] states;   // the states it flows through (may be empty = anywhere). Another river with the
                                  // same name elsewhere (the Gomti at Dwarka, the Kaveri in Gujarat) then gets its
                                  // state's general river facts instead of this river's
    }

    // General facts about the rivers of one state, for its small rivers that have no fact of their own
    [Serializable]
    public class StateRiverFacts
    {
        public string state;      // the state's name, as in the road data, e.g. "Kerala"
        public string[] facts;    // short, true facts about that state's rivers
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
            public StateRiverFacts[] riverStates; // facts about each state's rivers (also for small rivers)
        }

        // Filled the first time something is asked (lower-case names / ids as keys)
        private static Dictionary<string, StateFacts> statesByName;
        private static Dictionary<string, CityQuiz> quizByCity;
        private static List<string> stateNames;
        private static List<RiverFact> rivers;
        private static string[] riverFallbacks;
        private static Dictionary<string, string[]> riverFactsByState;

        // How many times each river's fact has been shown in this game session (river name in lower case -> count),
        // so crossing the same river again tells something new instead of repeating the same sentence
        private static readonly Dictionary<string, int> riverFactsShown = new Dictionary<string, int>();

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

        // All the road-quiz questions about a city: its own question, then "Which city is famous for ...?" for each
        // of its famous things, and "In which city was ... born?" for its famous person. The answer is always the city,
        // so each one works as a "left road or right road" question. Empty when the file has nothing for the city.
        //   cityName - the city's name as shown to the player ("Jaipur"), used in the answer sentences
        public static List<CityQuiz> QuizPool(string cityId, string cityName)
        {
            List<CityQuiz> pool = new List<CityQuiz>();
            CityQuiz entry = Quiz(cityId);
            if (entry == null) return pool;
            if (!string.IsNullOrEmpty(entry.question)) pool.Add(entry);
            if (entry.highlights != null)
            {
                foreach (CityHighlight highlight in entry.highlights)
                {
                    if (highlight == null || string.IsNullOrEmpty(highlight.name)) continue; // a broken entry
                    pool.Add(new CityQuiz
                    {
                        id = entry.id,
                        question = "Which city is famous for " + highlight.name + "?",
                        answer = cityName + " is famous for " + highlight.name + ".",
                        famous = highlight.name // remembered, so a split between two cities famous for it can skip it
                    });
                }
            }
            CityHighlight person = CityBornHere(cityId);
            if (person != null)
            {
                pool.Add(new CityQuiz
                {
                    id = entry.id,
                    question = "In which city was " + person.name + " born?",
                    answer = person.name + " was born in " + cityName + ".",
                    famous = person.name
                });
            }
            return pool;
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

        // A famous person born in a city, or null if the file names nobody for it
        public static CityHighlight CityBornHere(string cityIdOrName)
        {
            CityQuiz entry = Quiz(cityIdOrName);
            return entry != null && entry.bornHere != null && !string.IsNullOrEmpty(entry.bornHere.name) ? entry.bornHere : null;
        }

        // What a city is famous for (its famous places and foods), or null if the file has nothing for it
        public static string CityFamous(string cityIdOrName)
        {
            CityQuiz entry = Quiz(cityIdOrName);
            return entry != null && !string.IsNullOrEmpty(entry.famous) ? entry.famous : null;
        }

        // A fact about a river from its map name ("Narmada River").
        //   - a known river gives its own facts, the next one each time it is crossed again
        //   - a small river without its own facts gives a fact about the rivers of its state, or a general river
        //     fact (a different one for different rivers, and the next one on the next crossing)
        // Null when the file has no river facts at all.
        //   stateName - the state where the bridge is (may be empty)
        public static string RiverFactFor(string riverName, string stateName = null)
        {
            if (string.IsNullOrEmpty(riverName)) return null;
            if (rivers == null) Load();

            List<string> choices = new List<string>();
            RiverFact known = FindRiver(riverName, stateName);
            if (known != null)
            {
                choices.Add(known.fact);
                if (known.more != null) choices.AddRange(known.more);
            }
            else
            {
                // A small river: its state's river facts first, then the general ones
                if (!string.IsNullOrEmpty(stateName) &&
                    riverFactsByState.TryGetValue(stateName.Trim().ToLowerInvariant(), out string[] stateFacts))
                {
                    choices.AddRange(stateFacts);
                }
                if (riverFallbacks != null) choices.AddRange(riverFallbacks);
            }
            choices.RemoveAll(string.IsNullOrEmpty);
            if (choices.Count == 0) return null;

            // Start at a place picked from the river's name (so different rivers start differently),
            // then move one step on every crossing in this session
            string countKey = riverName.Trim().ToLowerInvariant();
            riverFactsShown.TryGetValue(countKey, out int shown);
            riverFactsShown[countKey] = shown + 1;
            int start = known != null ? 0 : Mathf.Abs(StableHash(riverName));
            return choices[(start + shown) % choices.Count];
        }

        // The river whose key word (or another spelling of it) is one of the words of the map name, or null.
        // Whole words only, so "Nag River" matches "nag" but "Nagara Halla River" does not.
        // A river with a states list is found only for a bridge in one of those states (when the state is known).
        //   stateName - the state where the bridge is (may be empty)
        private static RiverFact FindRiver(string riverName, string stateName)
        {
            string[] words = riverName.ToLowerInvariant().Split(' ', '-');
            string state = string.IsNullOrEmpty(stateName) ? "" : stateName.Trim().ToLowerInvariant(); // lower-case, for comparing
            foreach (RiverFact river in rivers)
            {
                if (!FlowsThrough(river, state)) continue; // a different river with the same name
                if (System.Array.IndexOf(words, river.key) >= 0) return river;
                if (river.aliases == null) continue;
                foreach (string alias in river.aliases)
                {
                    if (!string.IsNullOrEmpty(alias) && System.Array.IndexOf(words, alias) >= 0) return river;
                }
            }
            return null;
        }

        // True when the river may be the one at a bridge in this state: it has no states list, the state is
        // unknown, or the state is in its list.
        //   state - the bridge's state in lower case (may be empty)
        private static bool FlowsThrough(RiverFact river, string state)
        {
            if (river.states == null || river.states.Length == 0 || state.Length == 0) return true;
            foreach (string name in river.states)
            {
                if (!string.IsNullOrEmpty(name) && name.Trim().ToLowerInvariant() == state) return true;
            }
            return false;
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
            riverFactsByState = new Dictionary<string, string[]>();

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
                if (data.riverStates != null)
                {
                    foreach (StateRiverFacts entry in data.riverStates)
                    {
                        if (entry == null || string.IsNullOrEmpty(entry.state) || entry.facts == null) continue; // a broken entry
                        riverFactsByState[entry.state.Trim().ToLowerInvariant()] = entry.facts;
                    }
                }
            }
            catch (Exception error)
            {
                // A typo in the JSON file: say so in the log, carry on without facts
                Debug.LogWarning("Bharat Darshan: could not read india_facts.json: " + error.Message);
            }
        }
    }
}
