using System.Collections.Generic;

namespace InfiniteRoad.Journey
{
    // The six parts (zones) of India, as the Government of India groups the states in its Zonal Councils.
    // The passport stamps are coloured by zone, so a child learns which part of India each city is in.
    public enum IndiaZone
    {
        North,      // Northern Zonal Council
        Central,    // Central Zonal Council
        East,       // Eastern Zonal Council
        West,       // Western Zonal Council
        South,      // Southern Zonal Council
        NorthEast   // North Eastern Council (with Sikkim)
    }

    // Which zone each state is in, and the zones' names
    public static class IndiaZones
    {
        // Every zone in the order the colour key shows them (north to south, then the north-east)
        public static readonly IndiaZone[] All =
            { IndiaZone.North, IndiaZone.Central, IndiaZone.East, IndiaZone.West, IndiaZone.South, IndiaZone.NorthEast };

        // State name (lower case) -> zone
        private static readonly Dictionary<string, IndiaZone> zoneOfState = new Dictionary<string, IndiaZone>
        {
            { "jammu and kashmir", IndiaZone.North }, { "ladakh", IndiaZone.North }, { "himachal pradesh", IndiaZone.North },
            { "punjab", IndiaZone.North }, { "chandigarh", IndiaZone.North }, { "haryana", IndiaZone.North },
            { "delhi", IndiaZone.North }, { "rajasthan", IndiaZone.North },

            { "uttar pradesh", IndiaZone.Central }, { "uttarakhand", IndiaZone.Central },
            { "madhya pradesh", IndiaZone.Central }, { "chhattisgarh", IndiaZone.Central },

            { "bihar", IndiaZone.East }, { "jharkhand", IndiaZone.East }, { "odisha", IndiaZone.East },
            { "west bengal", IndiaZone.East },

            { "gujarat", IndiaZone.West }, { "maharashtra", IndiaZone.West }, { "goa", IndiaZone.West },
            { "dadra and nagar haveli and daman and diu", IndiaZone.West },

            { "andhra pradesh", IndiaZone.South }, { "telangana", IndiaZone.South }, { "karnataka", IndiaZone.South },
            { "kerala", IndiaZone.South }, { "tamil nadu", IndiaZone.South }, { "puducherry", IndiaZone.South },
            { "lakshadweep", IndiaZone.South }, { "andaman and nicobar islands", IndiaZone.South },

            { "assam", IndiaZone.NorthEast }, { "arunachal pradesh", IndiaZone.NorthEast }, { "nagaland", IndiaZone.NorthEast },
            { "manipur", IndiaZone.NorthEast }, { "mizoram", IndiaZone.NorthEast }, { "tripura", IndiaZone.NorthEast },
            { "meghalaya", IndiaZone.NorthEast }, { "sikkim", IndiaZone.NorthEast },
        };

        // The zone of a state (North when the name is unknown, so a typo never breaks the screen)
        public static IndiaZone Of(string stateName)
        {
            if (string.IsNullOrEmpty(stateName)) return IndiaZone.North;
            return zoneOfState.TryGetValue(stateName.Trim().ToLowerInvariant(), out IndiaZone zone) ? zone : IndiaZone.North;
        }

        // The name shown on screen, e.g. "North-East India"
        public static string Name(IndiaZone zone)
        {
            switch (zone)
            {
                case IndiaZone.NorthEast: return "North-East";
                default: return zone.ToString();
            }
        }
    }
}
