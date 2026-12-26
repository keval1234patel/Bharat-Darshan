using System;
using System.Collections.Generic;
using UnityEngine;

namespace InfiniteRoad.Journey
{
    // The shapes a treasure can have (each is built from simple 3D pieces by the Treasure script)
    public enum TreasureShape
    {
        Fruit,   // a round fruit with a leaf (mango, litchi)
        Bowl,    // a bowl heaped with food (rice, poha)
        Cup,     // a cup or glass with a drink (chai, lassi)
        Kite,    // a diamond kite with a tail
        Drum,    // a drum lying on its side
        Flower,  // a flower with petals
        Sweet,   // a pointed dumpling (modak)
        Wheel,   // a carved wheel with spokes (Konark)
        Pot,     // a round pot with a neck
        Diya,    // a little clay lamp with a flame
        Pearl,   // three pearls
        Cube,    // a soft sweet cube (petha)
        Balls    // a bowl of round sweets (rasgulla)
    }

    // One treasure: a famous thing from one state, floating on the road to be caught
    [Serializable]
    public class TreasureInfo
    {
        public string id;       // short id, saved when found, e.g. "kite"
        public string state;    // the state it belongs to, as in the road data, e.g. "Gujarat"
        public string name;     // shown on screen, e.g. "Uttarayan Kite"
        public string shape;    // one of the TreasureShape names, e.g. "Kite"
        public string color;    // main colour as hex, e.g. "E91E63"
        public string accent;   // second colour as hex
        public string fact;     // one short, true fact

        // The shape as an enum (a wrong name in the file falls back to Fruit instead of breaking the game)
        public TreasureShape Shape => Enum.TryParse(shape, true, out TreasureShape parsed) ? parsed : TreasureShape.Fruit;

        // The two colours as Unity colours (white if the hex text is broken)
        public Color MainColor => ParseHex(color);
        public Color AccentColor => ParseHex(accent);

        // Turns "E91E63" into a colour
        private static Color ParseHex(string hex)
        {
            return ColorUtility.TryParseHtmlString("#" + hex, out Color parsed) ? parsed : Color.white;
        }
    }

    // Treasures reads Resources/Data/treasures.json once: one treasure per state.
    // The road places the treasure of the state the runner is in; catching it for the first time
    // adds it to the TREASURES page of the "My India" book.
    public static class Treasures
    {
        // Where the file lives (inside a Resources folder, without the .json extension)
        private const string ResourcePath = "Data/treasures";

        // The whole file, as JsonUtility reads it
        [Serializable]
        private class TreasureFile
        {
            public TreasureInfo[] treasures;
        }

        // Filled the first time something is asked
        private static Dictionary<string, TreasureInfo> byState;  // lower-case state name -> treasure
        private static List<TreasureInfo> all;                     // every treasure, in file order

        // The treasure of a state, or null if the state has none
        public static TreasureInfo ForState(string stateName)
        {
            if (string.IsNullOrEmpty(stateName)) return null;
            if (byState == null) Load();
            byState.TryGetValue(stateName.Trim().ToLowerInvariant(), out TreasureInfo treasure);
            return treasure;
        }

        // Every treasure, in file order (for the TREASURES page)
        public static IReadOnlyList<TreasureInfo> All
        {
            get
            {
                if (all == null) Load();
                return all;
            }
        }

        // Reads the file once. A missing or broken file just means no treasures (the game still works).
        private static void Load()
        {
            byState = new Dictionary<string, TreasureInfo>();
            all = new List<TreasureInfo>();

            TextAsset file = Resources.Load<TextAsset>(ResourcePath);
            if (file == null)
            {
                Debug.LogWarning("Infinite World: " + ResourcePath + ".json not found, no treasures.");
                return;
            }

            try
            {
                TreasureFile data = JsonUtility.FromJson<TreasureFile>(file.text);
                if (data == null || data.treasures == null) return;
                foreach (TreasureInfo treasure in data.treasures)
                {
                    if (treasure == null || string.IsNullOrEmpty(treasure.id) || string.IsNullOrEmpty(treasure.state)) continue; // broken entry
                    byState[treasure.state.Trim().ToLowerInvariant()] = treasure;
                    all.Add(treasure);
                }
            }
            catch (Exception error)
            {
                // A typo in the JSON file: say so in the log, carry on without treasures
                Debug.LogWarning("Infinite World: could not read treasures.json: " + error.Message);
            }
        }
    }
}
