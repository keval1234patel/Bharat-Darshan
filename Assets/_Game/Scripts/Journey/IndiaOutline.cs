using System;
using UnityEngine;

namespace InfiniteRoad.Journey
{
    // IndiaOutline: the shape of India for the "My India" map, read from Resources/Data/india_outline.json.
    // It follows India's OFFICIAL boundary (all of Jammu and Kashmir and Ladakh), with the Andaman and Nicobar
    // Islands and Lakshadweep. Made by Tools/RouteData/build_outline.py from Natural Earth (public domain).
    // Every shape comes already cut into triangles, so the map can fill the land with colour.
    public static class IndiaOutline
    {
        // The data file, inside a Resources folder
        private const string ResourcePath = "Data/india_outline";

        // One shape: the mainland or one island
        [Serializable]
        public class Shape
        {
            public string name;       // "India", or the island group it belongs to
            public float[] lon;       // longitude of each corner, going round the shape
            public float[] lat;       // latitude of each corner (same order)
            public int[] triangles;   // the filled shape: three corner numbers per triangle
        }

        // A tiny island, drawn as a dot
        [Serializable]
        public class Dot
        {
            public float lon;         // longitude
            public float lat;         // latitude
        }

        // An island group's name and where it is (for its label on the map)
        [Serializable]
        public class Group
        {
            public string name;       // e.g. "Lakshadweep"
            public float lon;         // middle of the group
            public float lat;
        }

        // The whole file, as JsonUtility reads it
        [Serializable]
        public class OutlineFile
        {
            public Shape[] shapes;    // the mainland first, then the bigger islands
            public Dot[] dots;        // the tiny islands
            public Group[] groups;    // the island groups, for their names
        }

        // The file once read (null until first use; an empty file if it is missing or broken)
        private static OutlineFile cached;

        // The outline (never null; its arrays may be empty if the file is missing)
        public static OutlineFile Load()
        {
            if (cached != null) return cached;
            cached = new OutlineFile { shapes = new Shape[0], dots = new Dot[0], groups = new Group[0] };

            TextAsset file = Resources.Load<TextAsset>(ResourcePath);
            if (file == null)
            {
                Debug.LogWarning("Bharat Darshan: " + ResourcePath + ".json not found, the India map has no outline. Run Tools/RouteData/build_outline.py.");
                return cached;
            }
            try
            {
                OutlineFile data = JsonUtility.FromJson<OutlineFile>(file.text);
                if (data != null)
                {
                    cached.shapes = data.shapes ?? cached.shapes;
                    cached.dots = data.dots ?? cached.dots;
                    cached.groups = data.groups ?? cached.groups;
                }
            }
            catch (Exception error)
            {
                // A broken file: show the map without an outline rather than stop the game
                Debug.LogWarning("Bharat Darshan: could not read " + ResourcePath + ".json: " + error.Message);
            }
            return cached;
        }
    }
}
