using System;
using UnityEngine;

namespace InfiniteRoad.Core
{
    // One look for the runner that can be bought in the shop
    public class OutfitData
    {
        public string id;       // saved on the phone, never shown, e.g. "blue"
        public string name;     // shown in the shop, e.g. "India Blue"
        public int price;       // coins (0 = free)
        public Color shirt;     // vest colour
        public Color shorts;    // shorts colour
        public Color shoe;      // shoe colour

        public OutfitData(string id, string name, int price, Color shirt, Color shorts, Color shoe)
        {
            this.id = id;
            this.name = name;
            this.price = price;
            this.shirt = shirt;
            this.shorts = shorts;
            this.shoe = shoe;
        }
    }

    // The boosts that can be bought. Each one is used up on the next run.
    public enum ShopBoost
    {
        Shield,  // survive one crash: the runner passes through the obstacle
        Magnet   // coins in every lane fly to the runner for the whole run
    }

    // The shop: the coins the player has saved, the runner looks they own and wear, and their boosts.
    // Everything is saved on the phone (PlayerPrefs), so it is kept between runs and app restarts.
    // There is NO real money anywhere: coins are only collected by running (the game is for children).
    public static class Shop
    {
        // ---------- Saved keys ----------
        private const string CoinsKey = "coins_total";
        private const string OutfitKey = "outfit_equipped";
        private const string OwnedPrefix = "outfit_owned_";
        private const string BoostPrefix = "boost_count_";

        // The free look everyone starts with (the runner's original colours)
        public const string ClassicOutfitId = "classic";

        // Every runner look in the shop, cheapest first. Colours come from the game's Google palette where possible.
        public static readonly OutfitData[] Outfits =
        {
            new OutfitData(ClassicOutfitId, "Classic Red", 0, new Color(0.86f, 0.22f, 0.18f), new Color(0.09f, 0.11f, 0.17f), new Color(0.9f, 0.9f, 0.92f)),
            new OutfitData("blue", "India Blue", 400, new Color(0.1f, 0.45f, 0.91f), new Color(0.06f, 0.12f, 0.32f), new Color(1f, 0.55f, 0.1f)),
            new OutfitData("green", "Jungle Green", 800, new Color(0.2f, 0.66f, 0.33f), new Color(0.07f, 0.25f, 0.12f), new Color(0.97f, 0.97f, 0.95f)),
            new OutfitData("saffron", "Saffron", 800, new Color(1f, 0.55f, 0.1f), new Color(0.97f, 0.97f, 0.95f), new Color(0.2f, 0.66f, 0.33f)),
            new OutfitData("sunshine", "Sunshine", 1200, new Color(0.98f, 0.74f, 0.02f), new Color(0.13f, 0.13f, 0.14f), new Color(0.1f, 0.45f, 0.91f)),
            new OutfitData("gold", "Black & Gold", 2500, new Color(0.08f, 0.08f, 0.09f), new Color(0.08f, 0.08f, 0.09f), new Color(1f, 0.78f, 0.18f))
        };

        // Price of each boost (coins)
        public static int BoostPrice(ShopBoost boost) => boost == ShopBoost.Shield ? 300 : 500;

        // The name and a one-line explanation of each boost, for the shop
        public static string BoostName(ShopBoost boost) => boost == ShopBoost.Shield ? "Shield" : "Coin Magnet";
        public static string BoostDescription(ShopBoost boost) => boost == ShopBoost.Shield
            ? "Survive one crash"
            : "Pulls in coins from every lane";

        // Raised whenever coins, looks or boosts change (the shop screen and HUD refresh their texts)
        public static event Action Changed;

        // ------------------------------------------------------------------
        // Coins
        // ------------------------------------------------------------------

        // All the coins the player has saved up
        public static int Coins => PlayerPrefs.GetInt(CoinsKey, 0);

        // Adds collected coins to the savings
        public static void AddCoins(int amount)
        {
            if (amount <= 0) return;
            PlayerPrefs.SetInt(CoinsKey, Coins + amount);
            Changed?.Invoke();
        }

        // Takes coins out of the savings. Returns false (and takes nothing) when there are not enough.
        private static bool TrySpend(int amount)
        {
            if (amount < 0 || Coins < amount) return false;
            PlayerPrefs.SetInt(CoinsKey, Coins - amount);
            return true;
        }

        // Writes everything to the phone's storage now (after a run, or when the app goes to the background)
        public static void Save()
        {
            PlayerPrefs.Save();
        }

        // ------------------------------------------------------------------
        // Runner looks
        // ------------------------------------------------------------------

        // The look the runner wears now
        public static OutfitData EquippedOutfit => FindOutfit(PlayerPrefs.GetString(OutfitKey, ClassicOutfitId)) ?? Outfits[0];

        // Finds a look by its id (null when there is no such look)
        public static OutfitData FindOutfit(string id)
        {
            foreach (OutfitData outfit in Outfits)
            {
                if (outfit.id == id) return outfit;
            }
            return null;
        }

        // True when the player owns this look (the classic one is always owned)
        public static bool IsOwned(OutfitData outfit)
        {
            return outfit != null && (outfit.price <= 0 || PlayerPrefs.GetInt(OwnedPrefix + outfit.id, 0) == 1);
        }

        // Wears an owned look. Returns false for a look that is not owned.
        public static bool Equip(OutfitData outfit)
        {
            if (!IsOwned(outfit)) return false;
            PlayerPrefs.SetString(OutfitKey, outfit.id);
            Save();
            Changed?.Invoke();
            return true;
        }

        // Buys a look with coins and wears it. Returns false when there are not enough coins.
        public static bool TryBuy(OutfitData outfit)
        {
            if (outfit == null) return false;
            if (IsOwned(outfit)) return Equip(outfit);
            if (!TrySpend(outfit.price)) return false;
            PlayerPrefs.SetInt(OwnedPrefix + outfit.id, 1);
            return Equip(outfit); // also saves and tells the listeners
        }

        // ------------------------------------------------------------------
        // Boosts
        // ------------------------------------------------------------------

        // How many of a boost the player has waiting for their next runs
        public static int BoostCount(ShopBoost boost) => PlayerPrefs.GetInt(BoostPrefix + boost, 0);

        // Buys one boost. Returns false when there are not enough coins.
        public static bool TryBuy(ShopBoost boost)
        {
            if (!TrySpend(BoostPrice(boost))) return false;
            PlayerPrefs.SetInt(BoostPrefix + boost, BoostCount(boost) + 1);
            Save();
            Changed?.Invoke();
            return true;
        }

        // Uses up one of a boost for the run that is starting. Returns true when there was one to use.
        public static bool UseBoost(ShopBoost boost)
        {
            int count = BoostCount(boost);
            if (count <= 0) return false;
            PlayerPrefs.SetInt(BoostPrefix + boost, count - 1);
            Save();
            Changed?.Invoke();
            return true;
        }
    }
}
