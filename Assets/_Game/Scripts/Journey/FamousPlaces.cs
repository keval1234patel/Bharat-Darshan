using System;
using System.Collections.Generic;
using UnityEngine;

namespace InfiniteRoad.Journey
{
    // One truly famous place with a short, kid-friendly fact (from Resources/Data/famous_places.json)
    [Serializable]
    public class FamousPlace
    {
        public string[] names;  // landmark names in the road data that mean this place, lower case ("taj mahal")
        public string title;    // the name to show, e.g. "Taj Mahal"
        public string kind;     // what it is, e.g. "World Heritage Site", "Fort", "River"
        public string fact;     // one short, true fact
        public bool river;      // rivers are shown less often than monuments
        public string model;    // which 3D model stands beside the road, e.g. "Taj" or "Fort" (empty = none)
        public string color;    // the model's main colour as hex, e.g. "F4F1EA" (white marble)
        public string accent;   // its second colour (domes, trims)
        public string animal;   // for zoos and wildlife parks: the AnimalKind that flies in, e.g. "Tiger" (empty = none)

        // True when this place has a 3D model beside the road
        public bool HasModel => !string.IsNullOrEmpty(model);

        // True when an animal flies in for this place (zoos, national parks and sanctuaries)
        public bool HasAnimal => !string.IsNullOrEmpty(animal);

        // The two colours as Unity colours (light stone if the hex text is missing or broken)
        public Color MainColor => ParseHex(color);
        public Color AccentColor => ParseHex(accent);

        // Turns "F4F1EA" into a colour
        private static Color ParseHex(string hex)
        {
            return !string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString("#" + hex, out Color parsed) ? parsed : new Color(0.85f, 0.8f, 0.72f);
        }
    }

    // The hand-written list of famous places. Only landmarks on this list pop up as a notification
    // while running, so the player learns about the really special places without being flooded.
    public static class FamousPlaces
    {
        // Where the list lives (inside a Resources folder, without the .json extension)
        private const string ResourcePath = "Data/famous_places";

        // The whole file, as JsonUtility reads it
        [Serializable]
        private class FamousPlaceFile
        {
            public FamousPlace[] places;
        }

        // Landmark name (lower case) -> famous place; filled the first time it is needed
        private static Dictionary<string, FamousPlace> byName;

        // Every famous place once, in file order (for the postcard album)
        private static List<FamousPlace> all;

        // Every famous place on the list (the postcard album shows them all, found or not)
        public static IReadOnlyList<FamousPlace> All
        {
            get
            {
                if (byName == null) Load();
                return all;
            }
        }

        // Finds the famous place for a landmark name from the road data, or null when it is not on the list
        public static FamousPlace Find(string landmarkName)
        {
            if (string.IsNullOrEmpty(landmarkName)) return null;
            if (byName == null) Load();
            byName.TryGetValue(landmarkName.Trim().ToLowerInvariant(), out FamousPlace place);
            return place;
        }

        // Reads the list once. A missing or broken file just means no notifications (the game still works).
        private static void Load()
        {
            byName = new Dictionary<string, FamousPlace>();
            all = new List<FamousPlace>();
            TextAsset file = Resources.Load<TextAsset>(ResourcePath);
            if (file == null)
            {
                Debug.LogWarning("Bharat Darshan: " + ResourcePath + ".json not found, no famous place notifications.");
                return;
            }

            try
            {
                FamousPlaceFile data = JsonUtility.FromJson<FamousPlaceFile>(file.text);
                if (data == null || data.places == null) return;
                foreach (FamousPlace place in data.places)
                {
                    if (place == null || place.names == null) continue; // a broken entry: skip it
                    all.Add(place);
                    foreach (string name in place.names)
                    {
                        if (!string.IsNullOrEmpty(name)) byName[name.Trim().ToLowerInvariant()] = place;
                    }
                }
            }
            catch (Exception error)
            {
                // A typo in the JSON file: say so in the log, carry on without notifications
                Debug.LogWarning("Bharat Darshan: could not read famous_places.json: " + error.Message);
            }
        }
    }
}
