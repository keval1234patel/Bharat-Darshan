using System;
using System.Collections.Generic;
using InfiniteRoad.Journey;
using InfiniteRoad.World;
using UnityEngine;

namespace InfiniteRoad.Core
{
    // One badge: a little medal earned once for a travel goal (shown on the BADGES page of MY INDIA)
    public class BadgeInfo
    {
        public readonly string id;          // saved name, never shown
        public readonly string title;       // "RIVER CROSSER"
        public readonly string description; // "Cross 5 river bridges"
        public readonly Func<int> progress; // how far the player has got
        public readonly Func<int> target;   // how far they must get (a function: some totals come from the data files)

        // Makes a badge
        public BadgeInfo(string id, string title, string description, Func<int> progress, Func<int> target)
        {
            this.id = id;
            this.title = title;
            this.description = description;
            this.progress = progress;
            this.target = target;
        }

        // The progress, never more than the target (for "3/5" labels)
        public int ProgressClamped => Mathf.Min(SafeProgress(), Mathf.Max(1, target()));

        // The progress, or 0 if it could not be worked out (a missing data file must not break the game)
        private int SafeProgress()
        {
            try { return progress(); }
            catch (Exception error)
            {
                Debug.LogWarning("Badge '" + id + "' progress failed: " + error.Message);
                return 0;
            }
        }

        // True when the goal has been reached
        public bool Reached => SafeProgress() >= Mathf.Max(1, target());
    }

    // Badges: the travel goals and which ones the player has earned (saved on the device).
    //  - IndiaProgress (cities, states, animals, counters...) is the record; a badge is earned when a goal is reached
    //  - CheckAll runs whenever that record changes; each new badge raises Earned once (for a banner, chime and voice)
    public static class Badges
    {
        // Where the earned badges are saved ("|"-separated ids)
        private const string EarnedKey = "india_badges";
        private const char Separator = '|';

        // Counter names in IndiaProgress (also used by the game code that adds to them)
        public const string BridgesCounter = "bridges";
        public const string NightsCounter = "nights";
        public const string QuizCounter = "quiz";
        public const string KilometresCounter = "km";

        // Raised once for each badge as it is earned
        public static event Action<BadgeInfo> Earned;

        private static List<BadgeInfo> all;        // every badge, in the order shown
        private static HashSet<string> earned;     // ids of the earned badges
        private static int cityTotal = -1;         // cities on the road network (read once)

        // Every badge, easiest first
        public static IReadOnlyList<BadgeInfo> All
        {
            get
            {
                if (all == null) all = MakeBadges();
                return all;
            }
        }

        // How many badges have been earned
        public static int EarnedCount
        {
            get
            {
                LoadEarned();
                return earned.Count;
            }
        }

        // True when this badge has been earned
        public static bool HasBadge(string badgeId)
        {
            LoadEarned();
            return earned.Contains(badgeId);
        }

        // Checks every badge, saves the new ones and (unless silent) announces them
        public static void CheckAll() { CheckAll(false); }

        // silent: earn badges without announcing them (at start-up, for goals reached in older versions)
        public static void CheckAll(bool silent)
        {
            LoadEarned();
            List<BadgeInfo> newlyEarned = null;
            foreach (BadgeInfo badge in All)
            {
                if (earned.Contains(badge.id) || !badge.Reached) continue;
                earned.Add(badge.id);
                if (newlyEarned == null) newlyEarned = new List<BadgeInfo>();
                newlyEarned.Add(badge);
            }
            if (newlyEarned == null) return;

            PlayerPrefs.SetString(EarnedKey, string.Join(Separator.ToString(), earned));
            PlayerPrefs.Save();
            if (silent) return;
            foreach (BadgeInfo badge in newlyEarned) Earned?.Invoke(badge);
        }

        // Reads the earned badges from the device (once)
        private static void LoadEarned()
        {
            if (earned != null) return;
            earned = new HashSet<string>();
            string saved = PlayerPrefs.GetString(EarnedKey, "");
            foreach (string id in saved.Split(new[] { Separator }, StringSplitOptions.RemoveEmptyEntries)) earned.Add(id);
        }

        // The number of cities on the road network (20), read from the route file once
        private static int CityTotal()
        {
            if (cityTotal >= 0) return cityTotal;
            NetworkDatabase database = null;
            try { database = NetworkDatabase.Load(); }
            catch (Exception error) { Debug.LogWarning("Badges: could not read the road network: " + error.Message); }
            cityTotal = database != null && database.cities != null ? database.cities.Length : 0;
            return cityTotal;
        }

        // The fourteen badges
        private static List<BadgeInfo> MakeBadges()
        {
            return new List<BadgeInfo>
            {
                new BadgeInfo("explorer", "EXPLORER", "Visit 3 states", () => IndiaProgress.StateCount, () => 3),
                new BadgeInfo("city_hopper", "CITY HOPPER", "Reach 5 cities", () => IndiaProgress.CityCount, () => 5),
                new BadgeInfo("river_crosser", "RIVER CROSSER", "Cross 5 river bridges", () => IndiaProgress.Count(BridgesCounter), () => 5),
                new BadgeInfo("night_runner", "NIGHT RUNNER", "Run through the night", () => IndiaProgress.Count(NightsCounter), () => 1),
                new BadgeInfo("animal_spotter", "ANIMAL SPOTTER", "Spot 4 kinds of animals", () => IndiaProgress.AnimalCount, () => 4),
                new BadgeInfo("treasure_hunter", "TREASURE HUNTER", "Catch 5 state treasures", () => IndiaProgress.TreasureCount, () => 5),
                new BadgeInfo("quiz_star", "QUIZ STAR", "Answer 5 quiz questions right", () => IndiaProgress.Count(QuizCounter), () => 5),
                new BadgeInfo("traveller", "TRAVELLER", "Visit 8 states", () => IndiaProgress.StateCount, () => 8),
                new BadgeInfo("postcards", "POSTCARD COLLECTOR", "Collect 10 postcards", () => IndiaProgress.PlaceCount, () => 10),
                new BadgeInfo("wildlife_friend", "WILDLIFE FRIEND", "Spot all " + Animals.All.Length + " kinds of animals", () => IndiaProgress.AnimalCount, () => Animals.All.Length),
                new BadgeInfo("long_road", "LONG ROAD", "Travel 1000 km in all", () => IndiaProgress.Count(KilometresCounter), () => 1000),
                new BadgeInfo("passport_pro", "PASSPORT PRO", "Reach every city", () => IndiaProgress.CityCount, CityTotal),
                new BadgeInfo("treasure_master", "TREASURE MASTER", "Catch every treasure", () => IndiaProgress.TreasureCount, () => Treasures.All.Count),
                new BadgeInfo("grand_tour", "GRAND TOUR", "Visit every state", () => IndiaProgress.StateCount, () => IndiaFacts.StateNames.Count)
            };
        }
    }
}
