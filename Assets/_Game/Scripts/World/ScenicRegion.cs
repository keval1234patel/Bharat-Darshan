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
        Deccan     // the Deccan plateau (Maharashtra, Telangana, Gujarat): dry fields, dark soil, granite boulders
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
            { "gujarat", ScenicRegion.Deccan }
        };

        // Editor screenshots only: when set, every chunk uses this countryside instead of its state's
        public static ScenicRegion? PreviewOverride;

        // The countryside of a state (plains when the state is unknown)
        public static ScenicRegion ForState(string stateName)
        {
            if (PreviewOverride.HasValue) return PreviewOverride.Value;
            if (string.IsNullOrEmpty(stateName)) return ScenicRegion.Plains;
            return byState.TryGetValue(stateName.Trim().ToLowerInvariant(), out ScenicRegion region) ? region : ScenicRegion.Plains;
        }
    }
}
