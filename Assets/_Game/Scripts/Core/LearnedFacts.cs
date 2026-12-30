using System;
using System.Collections.Generic;
using UnityEngine;

namespace InfiniteRoad.Core
{
    // The kinds of things the player can learn on the road (each kind gets its own quiz questions)
    public enum LearnedKind
    {
        Famous,   // a famous thing of a city or town ("Hawa Mahal" in Jaipur)
        Place,    // a famous place passed on the road, shown with its 3D model ("Taj Mahal" in Uttar Pradesh)
        Person,   // a famous person born in a city or town ("Rabindranath Tagore" in Kolkata)
        Word      // the word of a state ("Aavjo" = Goodbye, in Gujarati)
    }

    // One thing the player learned from a card on the road
    [Serializable]
    public class LearnedFact
    {
        public LearnedKind kind;   // what sort of fact it is
        public string state;       // the state it belongs to ("Rajasthan")
        public string place;       // the city or town it belongs to ("Jaipur"); for a word, its language ("Gujarati")
        public string title;       // the big name on the card ("Hawa Mahal"; for a word, the word itself)
        public string fact;        // the short fact ("The Palace of Winds has 953 windows..."; for a word, its meaning)
    }

    // LearnedFacts remembers every fact card the player has seen:
    //  - ThisTrip: the cards of the current run (the end-of-trip quiz asks only about these)
    //  - the album: every card ever seen, saved on the phone (the LEARNED page of MY INDIA)
    public static class LearnedFacts
    {
        // Saved key of the album
        private const string AlbumKey = "india_learned";

        // Characters that join the saved album: between entries, and between the parts of one entry.
        // They are removed from the text before saving, so they can never break an entry apart.
        private const char EntryMark = '|';
        private const char PartMark = '~';

        // The parts saved for one entry: kind, state, place, title, fact
        private const int PartCount = 5;

        // The facts seen on this run, in the order they were shown
        private static readonly List<LearnedFact> thisTrip = new List<LearnedFact>();

        // The album, loaded the first time it is used, and the keys already in it (no duplicates)
        private static List<LearnedFact> album;
        private static HashSet<string> albumKeys;

        // The facts seen on this run
        public static IReadOnlyList<LearnedFact> ThisTrip => thisTrip;

        // Every fact ever seen (oldest first)
        public static IReadOnlyList<LearnedFact> Album
        {
            get { EnsureAlbum(); return album; }
        }

        // A new run begins: forget the last trip's facts (a CONTINUE after a crash is the same trip, so it keeps them)
        public static void StartTrip()
        {
            thisTrip.Clear();
        }

        // A card was shown: remember it for this trip and add it to the album if it is new
        public static void Learn(LearnedKind kind, string state, string place, string title, string fact)
        {
            if (string.IsNullOrEmpty(title)) return; // nothing to remember
            LearnedFact learned = new LearnedFact
            {
                kind = kind,
                state = Clean(state),
                place = Clean(place),
                title = Clean(title),
                fact = Clean(fact)
            };
            string key = KeyOf(learned);

            // This trip: once each (the same city can be passed twice on one run)
            bool inTrip = false;
            foreach (LearnedFact seen in thisTrip) if (KeyOf(seen) == key) { inTrip = true; break; }
            if (!inTrip) thisTrip.Add(learned);

            // The album: once ever, saved straight away
            EnsureAlbum();
            if (albumKeys.Add(key))
            {
                album.Add(learned);
                SaveAlbum();
            }
        }

        // What makes two facts "the same": their kind, place and title, without caring about case
        private static string KeyOf(LearnedFact learned)
        {
            return ((int)learned.kind) + PartMark.ToString() + learned.place.ToLowerInvariant() + PartMark + learned.title.ToLowerInvariant();
        }

        // Trims a text and removes the characters used to save the album
        private static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return text.Replace(EntryMark, ' ').Replace(PartMark, ' ').Trim();
        }

        // Loads the album from the phone the first time it is needed (damaged entries are skipped)
        private static void EnsureAlbum()
        {
            if (album != null) return;
            album = new List<LearnedFact>();
            albumKeys = new HashSet<string>();
            string saved = PlayerPrefs.GetString(AlbumKey, "");
            foreach (string entry in saved.Split(new[] { EntryMark }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] parts = entry.Split(PartMark);
                if (parts.Length != PartCount || !int.TryParse(parts[0], out int kindNumber)) continue; // damaged entry
                if (!Enum.IsDefined(typeof(LearnedKind), kindNumber)) continue; // a kind this version does not know
                LearnedFact learned = new LearnedFact
                {
                    kind = (LearnedKind)kindNumber,
                    state = parts[1],
                    place = parts[2],
                    title = parts[3],
                    fact = parts[4]
                };
                if (albumKeys.Add(KeyOf(learned))) album.Add(learned);
            }
        }

        // Saves the whole album as one text on the phone
        private static void SaveAlbum()
        {
            List<string> entries = new List<string>(album.Count);
            foreach (LearnedFact learned in album)
            {
                entries.Add(string.Join(PartMark.ToString(),
                    ((int)learned.kind).ToString(), learned.state, learned.place, learned.title, learned.fact));
            }
            PlayerPrefs.SetString(AlbumKey, string.Join(EntryMark.ToString(), entries));
            PlayerPrefs.Save();
        }
    }
}
