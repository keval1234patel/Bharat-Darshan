using System.Collections.Generic;

namespace InfiniteRoad.World
{
    // The kinds of countryside India's highways run through. Each state gets one, so the land beside
    // the road changes as the runner crosses India.
    public enum ScenicRegion
    {
        Plains,    // the Ganga plains (Uttar Pradesh, Bihar, Delhi, Haryana): green wheat, yellow mustard, mango trees
        Desert,    // the Thar desert (Rajasthan): sand, dunes, thorny khejri trees, cactus and camels
        Tropical,  // the south and east coast: coconut palms, banana plants, bright green paddy
        Forest,    // central India (Madhya Pradesh, Chhattisgarh, Jharkhand): dense teak and sal forest, green hills
        Deccan,    // the Deccan plateau (Maharashtra, Telangana, Gujarat): dry fields, dark soil, granite boulders
        Mountain,  // the Himalaya and the northeast hills: deodar and pine, bamboo, terraced fields, snowy peaks
        ColdDesert // Ladakh: bare brown mountains with snow on top, gravel, poplars, chortens and prayer flags
    }

    // Which countryside each state has
    public static class ScenicRegions
    {
        // State name (lower case) -> its countryside. States not listed get the plains.
        private static readonly Dictionary<string, ScenicRegion> byState = new Dictionary<string, ScenicRegion>
        {
            { "rajasthan", ScenicRegion.Desert },
            { "tamil nadu", ScenicRegion.Tropical },
            { "andhra pradesh", ScenicRegion.Tropical },
            { "karnataka", ScenicRegion.Tropical },
            { "odisha", ScenicRegion.Tropical },
            { "west bengal", ScenicRegion.Tropical },
            { "madhya pradesh", ScenicRegion.Forest },
            { "chhattisgarh", ScenicRegion.Forest },
            { "jharkhand", ScenicRegion.Forest },
            { "maharashtra", ScenicRegion.Deccan },
            { "telangana", ScenicRegion.Deccan },
            { "gujarat", ScenicRegion.Deccan },
            { "dadra and nagar haveli and daman and diu", ScenicRegion.Deccan },
            // The rest of India's states, added with the all-India roads
            { "kerala", ScenicRegion.Tropical },
            { "goa", ScenicRegion.Tropical },
            { "puducherry", ScenicRegion.Tropical },
            { "assam", ScenicRegion.Tropical },      // paddy, banana, betel palms and tea gardens in the Brahmaputra valley
            { "tripura", ScenicRegion.Tropical },
            { "uttarakhand", ScenicRegion.Forest },  // the sal forest of the Doon valley
            { "himachal pradesh", ScenicRegion.Mountain },
            { "jammu and kashmir", ScenicRegion.Mountain },
            { "sikkim", ScenicRegion.Mountain },
            { "arunachal pradesh", ScenicRegion.Mountain },
            { "meghalaya", ScenicRegion.Mountain },
            { "nagaland", ScenicRegion.Mountain },
            { "manipur", ScenicRegion.Mountain },
            { "mizoram", ScenicRegion.Mountain },
            { "ladakh", ScenicRegion.ColdDesert }
        };

        // Parts of a state whose land is different from the rest of it (a box of latitude and longitude):
        // the Darjeeling hills of West Bengal, the plains around Jammu, the forested Western Ghats of Coorg,
        // the Nilgiris and Munnar, and the Kumaon hills around Nainital
        private struct RegionPatch
        {
            public string state;                       // lower case
            public float minLat, maxLat, minLon, maxLon;
            public ScenicRegion region;

            public RegionPatch(string state, float minLat, float maxLat, float minLon, float maxLon, ScenicRegion region)
            {
                this.state = state; this.minLat = minLat; this.maxLat = maxLat; this.minLon = minLon; this.maxLon = maxLon; this.region = region;
            }

            // True when a place of this state lies inside the box
            public bool Contains(string lowerState, float lat, float lon)
            {
                return lowerState == state && lat >= minLat && lat <= maxLat && lon >= minLon && lon <= maxLon;
            }
        }

        private static readonly RegionPatch[] patches =
        {
            new RegionPatch("west bengal", 26.8f, 27.4f, 87.9f, 88.9f, ScenicRegion.Mountain),         // Darjeeling and Kurseong
            new RegionPatch("jammu and kashmir", 32.3f, 32.85f, 74.6f, 75.7f, ScenicRegion.Plains),     // Kathua, Samba, Jammu
            new RegionPatch("karnataka", 12.2f, 12.85f, 75.15f, 76.05f, ScenicRegion.Forest),          // Coorg (Madikeri, Sullia)
            // Hill roads added with the famous cities of every state
            new RegionPatch("karnataka", 11.6f, 11.95f, 76.4f, 76.8f, ScenicRegion.Forest),            // Bandipur tiger forest
            new RegionPatch("tamil nadu", 11.25f, 11.75f, 76.4f, 76.95f, ScenicRegion.Forest),         // the Nilgiris: Mudumalai, Ooty
            new RegionPatch("kerala", 9.95f, 10.25f, 76.75f, 77.3f, ScenicRegion.Forest),              // Munnar's tea and forest hills
            new RegionPatch("uttarakhand", 29.25f, 29.6f, 79.2f, 79.7f, ScenicRegion.Mountain)         // Nainital in the Kumaon hills
        };

        // The countryside of a place: its state's, unless the place lies in one of the special patches
        public static ScenicRegion ForPlace(string stateName, float lat, float lon)
        {
            if (PreviewOverride.HasValue) return PreviewOverride.Value;
            if (!string.IsNullOrEmpty(stateName))
            {
                string lower = stateName.Trim().ToLowerInvariant();
                foreach (RegionPatch patch in patches)
                {
                    if (patch.Contains(lower, lat, lon)) return patch.region;
                }
            }
            return ForState(stateName);
        }

        // Editor screenshots only: when set, every chunk uses this countryside instead of its state's
        public static ScenicRegion? PreviewOverride;

        // Editor screenshots: forces snowy land on (true) or off (false); null = decided by the state
        public static bool? PreviewSnowOverride;

        // The states where the mountains are covered in snow and ice: Jammu and Kashmir and Ladakh
        private static readonly HashSet<string> SnowyStates = new HashSet<string> { "jammu and kashmir", "ladakh" };

        // True where the land is snowy (snow on every peak, snow banks by the road, frozen ponds)
        public static bool IsSnowy(string stateName)
        {
            if (PreviewSnowOverride.HasValue) return PreviewSnowOverride.Value;
            return !string.IsNullOrEmpty(stateName) && SnowyStates.Contains(stateName.Trim().ToLowerInvariant());
        }

        // The countryside of a state (plains when the state is unknown)
        public static ScenicRegion ForState(string stateName)
        {
            if (PreviewOverride.HasValue) return PreviewOverride.Value;
            if (string.IsNullOrEmpty(stateName)) return ScenicRegion.Plains;
            return byState.TryGetValue(stateName.Trim().ToLowerInvariant(), out ScenicRegion region) ? region : ScenicRegion.Plains;
        }
    }
}
