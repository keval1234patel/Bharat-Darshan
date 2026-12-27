using System;
using System.Collections.Generic;
using UnityEngine;

namespace InfiniteRoad.Journey
{
    // IndiaStates: the states and union territories of India with their real shapes, for the big route map,
    // read from Resources/Data/india_states.json (made by Tools/RouteData/build_states.py).
    // The boundaries follow India's OFFICIAL map: Jammu and Kashmir and Ladakh in full (with Gilgit-Baltistan
    // and Aksai Chin), all of Arunachal Pradesh, and the islands.
    // Everything is turned into map km once (the same km the roads use), so the map only has to place it.
    public static class IndiaStates
    {
        // The data file, inside a Resources folder
        private const string ResourcePath = "Data/india_states";

        // ---------- The file, as JsonUtility reads it ----------

        // One piece of a state (the mainland part, or one island), already cut into triangles
        [Serializable]
        private class ShapeData
        {
            public float[] lon;       // longitude of each corner, going round the shape
            public float[] lat;       // latitude of each corner (same order)
            public int[] triangles;   // the filled shape: three corner numbers per triangle
        }

        // A tiny island, drawn as a dot so it can be seen
        [Serializable]
        private class DotData
        {
            public float lon;
            public float lat;
        }

        // One state or union territory
        [Serializable]
        private class StateData
        {
            public string name;       // as the rest of the game spells it, e.g. "Himachal Pradesh"
            public float labelLon;    // where its name is written
            public float labelLat;
            public float sizeKm;      // how big its biggest piece is (km across): small states only get a name when zoomed in
            public ShapeData[] shapes;
            public DotData[] dots;
        }

        // A line (a border between two states, or a piece of India's coast and border)
        [Serializable]
        private class LineData
        {
            public float[] lon;
            public float[] lat;
        }

        // The whole file
        [Serializable]
        private class StatesFile
        {
            public StateData[] states;
            public LineData[] stateBorders;
            public LineData[] countryBorder;
        }

        // ---------- Ready to draw (map km) ----------

        // One state, ready for the map
        public class State
        {
            public string Name;                 // e.g. "Himachal Pradesh"
            public Vector2 Label;               // where its name goes (map km)
            public float SizeKm;                // how big it is (km across)
            public Vector2[] Triangles;         // the filled land, three corners per triangle (map km)
            public Vector2[] Dots;              // tiny islands (map km)
        }

        // Every state, big ones first (small ones, drawn later, sit on top of their big neighbours)
        public static IReadOnlyList<State> States { get { Load(); return states; } }

        // The borders between states (map km)
        public static IReadOnlyList<Vector2[]> StateBorders { get { Load(); return stateBorders; } }

        // India's coast and international border (map km)
        public static IReadOnlyList<Vector2[]> CountryBorder { get { Load(); return countryBorder; } }

        // The box around all of India, islands included (map km); empty when the file is missing
        public static Rect Bounds { get { Load(); return bounds; } }

        private static List<State> states;
        private static List<Vector2[]> stateBorders;
        private static List<Vector2[]> countryBorder;
        private static Rect bounds;

        // Reads the file once. A missing or broken file only means the map shows roads without states.
        private static void Load()
        {
            if (states != null) return;
            states = new List<State>();
            stateBorders = new List<Vector2[]>();
            countryBorder = new List<Vector2[]>();
            bounds = new Rect();

            TextAsset file = Resources.Load<TextAsset>(ResourcePath);
            if (file == null)
            {
                Debug.LogWarning("Bharat Darshan: " + ResourcePath + ".json not found, the route map has no states. Run Tools/RouteData/build_states.py.");
                return;
            }

            StatesFile data;
            try
            {
                data = JsonUtility.FromJson<StatesFile>(file.text);
            }
            catch (Exception error)
            {
                // A broken file: show the map without states rather than stop the game
                Debug.LogWarning("Bharat Darshan: could not read " + ResourcePath + ".json: " + error.Message);
                return;
            }
            if (data == null || data.states == null) return;

            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            foreach (StateData stateData in data.states)
            {
                if (stateData == null || stateData.shapes == null) continue; // skip a broken entry
                List<Vector2> triangles = new List<Vector2>();
                foreach (ShapeData shape in stateData.shapes)
                {
                    if (shape?.lon == null || shape.lat == null || shape.triangles == null) continue;
                    int count = Mathf.Min(shape.lon.Length, shape.lat.Length);
                    Vector2[] corners = new Vector2[count];
                    for (int i = 0; i < count; i++)
                    {
                        corners[i] = RouteGeometry.ToMap(shape.lat[i], shape.lon[i]);
                        min = Vector2.Min(min, corners[i]);
                        max = Vector2.Max(max, corners[i]);
                    }
                    foreach (int index in shape.triangles)
                    {
                        if (index < 0 || index >= count) { triangles.Clear(); break; } // bad data: drop this piece
                        triangles.Add(corners[index]);
                    }
                    // Keep whole triangles only (a dropped piece above can leave a partial one)
                    while (triangles.Count % 3 != 0) triangles.RemoveAt(triangles.Count - 1);
                }

                List<Vector2> dots = new List<Vector2>();
                if (stateData.dots != null)
                {
                    foreach (DotData dot in stateData.dots) dots.Add(RouteGeometry.ToMap(dot.lat, dot.lon));
                }

                states.Add(new State
                {
                    Name = stateData.name,
                    Label = RouteGeometry.ToMap(stateData.labelLat, stateData.labelLon),
                    SizeKm = stateData.sizeKm,
                    Triangles = triangles.ToArray(),
                    Dots = dots.ToArray(),
                });
            }

            AddLines(data.stateBorders, stateBorders);
            AddLines(data.countryBorder, countryBorder);
            if (min.x < max.x) bounds = new Rect(min, max - min);
        }

        // Turns the file's lines into map km lines
        private static void AddLines(LineData[] lines, List<Vector2[]> into)
        {
            if (lines == null) return;
            foreach (LineData line in lines)
            {
                if (line?.lon == null || line.lat == null) continue;
                int count = Mathf.Min(line.lon.Length, line.lat.Length);
                if (count < 2) continue; // a single point is not a line
                Vector2[] points = new Vector2[count];
                for (int i = 0; i < count; i++) points[i] = RouteGeometry.ToMap(line.lat[i], line.lon[i]);
                into.Add(points);
            }
        }
    }
}
