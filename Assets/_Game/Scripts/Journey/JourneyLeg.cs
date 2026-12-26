using UnityEngine;

namespace InfiniteRoad.Journey
{
    // A JourneyLeg is one road of the network, driven in one direction: from one city to the next.
    // Roads are stored only once in the data file (from -> to). When the runner drives a road the
    // other way, the leg mirrors it: km are counted from the other end, the towns come in the
    // opposite order, and famous places swap sides (left becomes right).
    public class JourneyLeg
    {
        public readonly RoadData road;           // the road in the data file
        public readonly CityData from;           // the city the leg starts in
        public readonly CityData to;             // the city at the end (the next junction)
        public readonly TownData[] towns;        // the stops in driving order, km from 'from'; the last one is 'to'
        public readonly LandmarkData[] landmarks; // famous places in driving order, km from 'from'
        public readonly RouteGeometry geometry;  // the leg's shape on the map

        // The run distance (game meters) where the leg starts; set when the leg is chosen
        public float startRun;

        // Towns closer than this to the start city (km) are left out: they are part of the city itself
        private const int MinTownKm = 3;

        // Road km from one city to the other
        public int TotalKm => road.totalKm;

        // The highway's name, e.g. "NH44"
        public string Highway => road.highway;

        // Builds a leg that drives "road" starting from the city "fromCityId"
        public JourneyLeg(NetworkDatabase database, RoadData road, string fromCityId)
        {
            this.road = road;
            bool reversed = road.to == fromCityId;
            from = database.City(reversed ? road.to : road.from);
            to = database.City(reversed ? road.from : road.to);
            towns = reversed ? ReverseTowns(road, from, to) : ForwardTowns(road, to);
            landmarks = reversed ? ReverseLandmarks(road) : (road.landmarks ?? new LandmarkData[0]);
            geometry = new RouteGeometry(from.AsTown(0), towns);
        }

        // The road as stored: the towns are already in order; make sure the last one is the destination city
        private static TownData[] ForwardTowns(RoadData road, CityData to)
        {
            TownData[] source = road.towns ?? new TownData[0];
            if (source.Length > 0 && source[source.Length - 1].name == to.name) return source;

            // Old or hand-edited data without the city at the end: add it
            TownData[] result = new TownData[source.Length + 1];
            source.CopyTo(result, 0);
            result[source.Length] = to.AsTown(road.totalKm);
            return result;
        }

        // The road driven backwards: towns in reverse order, km counted from the other end.
        // The stored road ends with its 'to' city - now the start - so that one is left out,
        // and the stored start city (not in the list) is added as the destination.
        private static TownData[] ReverseTowns(RoadData road, CityData from, CityData to)
        {
            TownData[] source = road.towns ?? new TownData[0];
            System.Collections.Generic.List<TownData> result = new System.Collections.Generic.List<TownData>();
            for (int i = source.Length - 1; i >= 0; i--)
            {
                TownData town = source[i];
                if (town.name == from.name) continue; // the city we start in
                int km = road.totalKm - town.km;
                if (km < MinTownKm || km >= road.totalKm) continue; // inside the start city, or the far city itself
                result.Add(new TownData
                {
                    name = town.name, nameHi = town.nameHi, state = town.state, km = km,
                    isCity = town.isCity, lat = town.lat, lon = town.lon
                });
            }
            result.Add(to.AsTown(road.totalKm));
            return result.ToArray();
        }

        // Famous places driven backwards: reverse order, km from the other end, and left/right swapped
        private static LandmarkData[] ReverseLandmarks(RoadData road)
        {
            LandmarkData[] source = road.landmarks ?? new LandmarkData[0];
            LandmarkData[] result = new LandmarkData[source.Length];
            for (int i = 0; i < source.Length; i++)
            {
                LandmarkData landmark = source[source.Length - 1 - i];
                result[i] = new LandmarkData
                {
                    name = landmark.name, type = landmark.type, offKm = landmark.offKm,
                    km = Mathf.Max(0f, road.totalKm - landmark.km),
                    side = landmark.side == "L" ? "R" : "L"
                };
            }
            return result;
        }

        // The compass direction (degrees, 0 = north) the leg sets off in, measured over its first stretch.
        // Used to decide which of two roads at a junction is on the left and which on the right.
        public float StartBearing()
        {
            const float measureKm = 60f; // far enough to ignore the zig-zags of city streets
            Vector2 start = geometry.PositionAtKm(0f);
            Vector2 ahead = geometry.PositionAtKm(Mathf.Min(measureKm, TotalKm));
            Vector2 direction = ahead - start;
            if (direction.sqrMagnitude < 0.0001f) return 0f;
            return Mathf.Repeat(Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg, 360f);
        }
    }
}
