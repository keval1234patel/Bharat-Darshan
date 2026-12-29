using System.Collections.Generic;
using UnityEngine;

namespace InfiniteRoad.Journey
{
    // RouteGeometry knows the real SHAPE of one road on the map of India.
    // It joins the start city and every town of the road (using their real latitude/longitude) into a line,
    // flattened into kilometres east (x) and north (y) of Nagpur, the centre of India. From that line it can tell:
    //   - where on the map the runner is at any road km (for the mini-map),
    //   - which way the road is heading (north, north-west ...),
    //   - and whether the road turns left or right a little further ahead (to bend the road on screen).
    public class RouteGeometry
    {
        // One corner of the road line
        public struct Point
        {
            public float km;      // road km from the start city
            public Vector2 map;   // position in km east (x) and north (y) of Nagpur
            public bool isCity;   // big cities get a dot on the mini-map
            public string name;   // the town's name
        }

        // Every corner of the line, from the start city to the end, in order of km
        public readonly List<Point> Points = new List<Point>();

        // Kilometres per degree of latitude (and of longitude at the equator)
        private const float KmPerDegree = 111.32f;

        // Every map position is measured from Nagpur's Zero Mile Stone, so all roads share one map
        private const float OriginLatitude = 21.1497f;
        private const float OriginLongitude = 79.0806f;

        // How far before and after a point the heading is measured (km). Towns are not exactly on the road,
        // so measuring over a longer stretch smooths out their small zig-zags.
        private const float HeadingWindowKm = 12f;

        // Builds the line for one road. Towns without a position (hand-edited data) are skipped.
        public RouteGeometry(TownData start, IList<TownData> towns)
        {
            if (start == null || towns == null) return;

            AddPoint(start, 0f);
            foreach (TownData town in towns)
            {
                if (Mathf.Approximately(town.lat, 0f) && Mathf.Approximately(town.lon, 0f)) continue;
                AddPoint(town, town.km);
            }
        }

        // True when there are enough points to say anything about the shape
        public bool IsValid => Points.Count >= 2;

        // Turns a latitude/longitude into map km east and north of Nagpur (a flat map is fine at this size)
        public static Vector2 ToMap(float lat, float lon)
        {
            float east = (lon - OriginLongitude) * KmPerDegree * Mathf.Cos(OriginLatitude * Mathf.Deg2Rad);
            float north = (lat - OriginLatitude) * KmPerDegree;
            return new Vector2(east, north);
        }

        // Adds one town to the line
        private void AddPoint(TownData town, float km)
        {
            Points.Add(new Point { km = km, map = ToMap(town.lat, town.lon), isCity = town.isCity, name = town.name });
        }

        // Where on the map the runner is at a given road km (between the two nearest towns)
        public Vector2 PositionAtKm(float km)
        {
            if (Points.Count == 0) return Vector2.zero;
            if (km <= Points[0].km) return Points[0].map;
            for (int i = 1; i < Points.Count; i++)
            {
                if (km <= Points[i].km)
                {
                    float span = Mathf.Max(Points[i].km - Points[i - 1].km, 0.001f);
                    return Vector2.Lerp(Points[i - 1].map, Points[i].map, (km - Points[i - 1].km) / span);
                }
            }
            return Points[Points.Count - 1].map;
        }

        // The compass direction of the road at a given km, in degrees: 0 = north, 90 = east, 180 = south, 270 = west
        public float HeadingAtKm(float km)
        {
            // Near (or past) either end of the road the measuring window is kept fully on the road. Otherwise
            // both of its ends would sit on the last point, the direction would read as 0 ("north"), and the
            // curved road would swing hard to one side for no reason (seen after a split with several roads,
            // when the runner goes on past the end of the old road until the next split).
            if (Points.Count > 0)
            {
                float lastKm = Points[Points.Count - 1].km;
                km = Mathf.Clamp(km, HeadingWindowKm, Mathf.Max(HeadingWindowKm, lastKm - HeadingWindowKm));
            }
            Vector2 from = PositionAtKm(km - HeadingWindowKm);
            Vector2 to = PositionAtKm(km + HeadingWindowKm);
            Vector2 direction = to - from;
            if (direction.sqrMagnitude < 0.0001f) return 0f;
            float degrees = Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg; // atan2(east, north) = compass bearing
            return Mathf.Repeat(degrees, 360f);
        }

        // How much the road turns between "km" and "km + aheadKm", in degrees.
        // Positive = it turns right (clockwise), negative = it turns left.
        public float TurnAhead(float km, float aheadKm)
        {
            return Mathf.DeltaAngle(HeadingAtKm(km), HeadingAtKm(km + aheadKm));
        }

        // A compass heading in words, e.g. "NORTH-WEST"
        public static string HeadingName(float degrees)
        {
            string[] names = { "NORTH", "NORTH-EAST", "EAST", "SOUTH-EAST", "SOUTH", "SOUTH-WEST", "WEST", "NORTH-WEST" };
            int index = Mathf.RoundToInt(Mathf.Repeat(degrees, 360f) / 45f) % names.Length;
            return names[index];
        }
    }
}
