using System.Collections.Generic;
using InfiniteRoad.Audio;
using InfiniteRoad.Core;
using InfiniteRoad.Player;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteRoad.UI
{
    // Coins and the shop (the rest of GameUI is in GameUI.cs and the other GameUI.*.cs files):
    //  - start screen: a yellow "SHOP · ● 1,240" button in the top-right corner
    //  - the shop: runner looks (bought once with coins, then worn for free) and boosts for the next run
    //    (Shield: survive one crash, Coin Magnet: coins from every lane fly to the runner).
    //    The runner stays visible above the shop, so a new look can be seen straight away.
    //  - during a run: the coins of this run under the points, and small chips for an active shield or magnet
    //  - "SHIELD SAVED YOU!" when a shield takes a crash
    // There is no real money anywhere: coins are only collected by running.
    public partial class GameUI
    {
        // ---------- Shop button on the start screen ----------
        private Text shopButtonText;        // "SHOP  ·  ● 1,240"

        // ---------- Shop panel (UI pixels) ----------

        // Size of the shop card and the space kept below it
        private const float ShopCardWidth = 1000f;
        private const float ShopCardHeight = 1190f;
        private const float ShopCardBottom = 40f;

        // Outfit tiles: 3 across, and the gap between tiles
        private const int OutfitColumns = 3;
        private const float OutfitTileWidth = 300f;
        private const float OutfitTileHeight = 230f;
        private const float TileGap = 25f;

        // Boost tiles: 2 across
        private const float BoostTileWidth = 462f;
        private const float BoostTileHeight = 170f;

        // A darker grey for small text on the light card (the HUD grey is too light there)
        private static readonly Color CardMuted = Hex(0x5F6368);

        private RectTransform shopPanel;    // the whole shop (dim background + card)
        private RectTransform shopCard;     // the card, scaled down if the screen is short (landscape)
        private Text shopCoinsText;         // "● 1,240" in the card's corner
        private Text shopMessageText;       // "Need 120 more coins" / "New look!"

        // One entry per outfit tile and per boost tile, to refresh their texts
        private readonly List<Image> outfitTileBoxes = new List<Image>();
        private readonly List<Text> outfitTileStatus = new List<Text>();
        private readonly List<Text> boostTileCounts = new List<Text>();

        // ---------- HUD ----------
        private Text coinsText;             // "● 34": coins of this run
        private GameObject shieldChip;      // "SHIELD" while a shield is waiting to save the runner
        private GameObject magnetChip;      // "MAGNET" while the coin magnet is on

        // Size of the boost chips at the bottom-right of the screen (UI pixels)
        private const float ChipWidth = 210f;
        private const float ChipHeight = 64f;

        // ------------------------------------------------------------------
        // Events
        // ------------------------------------------------------------------

        // Starts listening to coins, shields and the shop, and dresses the runner in the chosen look
        private void SubscribeShop()
        {
            Shop.Changed += OnShopChanged;
            GameManager game = GameManager.Instance;
            if (game != null)
            {
                game.CoinCollected += OnCoinCollected;
                game.ShieldUsed += OnShieldUsed;
            }
            RunnerOutfit.ApplyEquipped();
        }

        // Stops listening
        private void UnsubscribeShop()
        {
            Shop.Changed -= OnShopChanged;
            GameManager game = GameManager.Instance;
            if (game != null)
            {
                game.CoinCollected -= OnCoinCollected;
                game.ShieldUsed -= OnShieldUsed;
            }
        }

        // Coins, looks or boosts changed: refresh every text that shows them
        private void OnShopChanged()
        {
            RefreshShopTexts();
        }

        // A coin was collected: update the run's coin counter
        private void OnCoinCollected(int runCoins)
        {
            if (coinsText != null) coinsText.text = CoinsLabel(runCoins);
        }

        // A shield took a crash: tell the player
        private void OnShieldUsed()
        {
            ShowBanner("SHIELD SAVED YOU!", "Keep running!", Primary);
        }

        // "● 1,240"
        private static string CoinsLabel(int coins)
        {
            return "● " + coins.ToString("N0");
        }

        // ------------------------------------------------------------------
        // Every frame
        // ------------------------------------------------------------------

        // Shows the shield and magnet chips while they are active in a run
        private void UpdateShopHud(GameManager game)
        {
            if (shieldChip == null) return;
            bool running = game.State == GameState.Running || game.State == GameState.Paused;
            bool shield = running && game.ShieldsLeft > 0;
            bool magnet = running && game.MagnetActive;
            if (shieldChip.activeSelf != shield) shieldChip.SetActive(shield);
            if (magnetChip.activeSelf != magnet) magnetChip.SetActive(magnet);

            // A new run (the scene reloads) starts at zero coins
            if (game.Coins == 0 && coinsText.text != CoinsLabel(0)) coinsText.text = CoinsLabel(0);
        }

        // ------------------------------------------------------------------
        // Shop actions
        // ------------------------------------------------------------------

        // Opens the shop over the start screen
        private void OpenShop()
        {
            CloseCityList();
            shopPanel.SetAsLastSibling(); // on top of everything else on the start screen
            shopPanel.gameObject.SetActive(true);
            FitShopCard();
            shopMessageText.text = "";
            RefreshShopTexts();
        }

        // Closes the shop
        private void CloseShop()
        {
            if (shopPanel != null) shopPanel.gameObject.SetActive(false);
        }

        // Shrinks the card when the screen is too short for it (a wide window), so it is never cut off
        private void FitShopCard()
        {
            RectTransform root = (RectTransform)canvas.transform;
            float available = root.rect.height - ShopCardBottom * 2f;
            float scale = Mathf.Min(1f, available / ShopCardHeight);
            shopCard.localScale = new Vector3(scale, scale, 1f);
        }

        // An outfit tile was tapped: wear it if owned, otherwise buy it (if there are enough coins)
        private void OnOutfitTapped(OutfitData outfit)
        {
            bool owned = Shop.IsOwned(outfit);
            if (!owned && Shop.Coins < outfit.price)
            {
                ShowShopMessage("Need " + (outfit.price - Shop.Coins).ToString("N0") + " more coins", Danger);
                GameAudio.Play(Sfx.Denied);
                return;
            }
            if (!Shop.TryBuy(outfit)) return; // should not happen: the coins were checked above
            RunnerOutfit.Apply(outfit);
            if (!owned) GameAudio.Play(Sfx.Buy); // coins pour out for a new look
            ShowShopMessage(owned ? "Now wearing " + outfit.name : "New look: " + outfit.name + "!", Success);
        }

        // A boost tile was tapped: buy one more (if there are enough coins)
        private void OnBoostTapped(ShopBoost boost)
        {
            int price = Shop.BoostPrice(boost);
            if (!Shop.TryBuy(boost))
            {
                ShowShopMessage("Need " + (price - Shop.Coins).ToString("N0") + " more coins", Danger);
                GameAudio.Play(Sfx.Denied);
                return;
            }
            ShowShopMessage(Shop.BoostName(boost) + " ready for your next run!", Success);
            GameAudio.Play(Sfx.Buy);
        }

        // Shows a short message under the boosts
        private void ShowShopMessage(string message, Color color)
        {
            shopMessageText.text = message;
            shopMessageText.color = color;
        }

        // Refreshes the coin totals and every tile's "WEARING / TAP TO WEAR / ● 400" line
        private void RefreshShopTexts()
        {
            if (shopButtonText != null) shopButtonText.text = "SHOP  ·  " + CoinsLabel(Shop.Coins);
            if (shopCoinsText != null) shopCoinsText.text = CoinsLabel(Shop.Coins);

            OutfitData wearing = Shop.EquippedOutfit;
            for (int i = 0; i < outfitTileStatus.Count; i++)
            {
                OutfitData outfit = Shop.Outfits[i];
                bool worn = outfit.id == wearing.id;
                bool owned = Shop.IsOwned(outfit);
                outfitTileStatus[i].text = worn ? "WEARING" : owned ? "TAP TO WEAR" : CoinsLabel(outfit.price);
                outfitTileStatus[i].color = worn ? Surface : owned ? Muted : Warning;
                outfitTileBoxes[i].color = worn ? Success : WithAlpha(Dark, owned ? 0.95f : 0.85f);
            }

            ShopBoost[] boosts = { ShopBoost.Shield, ShopBoost.Magnet };
            for (int i = 0; i < boostTileCounts.Count; i++)
            {
                int count = Shop.BoostCount(boosts[i]);
                boostTileCounts[i].text = count > 0 ? "You have " + count : "";
            }
        }

        // ------------------------------------------------------------------
        // Building
        // ------------------------------------------------------------------

        // The yellow shop button in the top-right corner of the start screen, and the shop itself (hidden)
        private void BuildShopButton(RectTransform startPanelRect)
        {
            Button button = CreateButton("ShopButton", startPanelRect, "", Warning, 40);
            SetAnchors((RectTransform)button.transform, Vector2.one, Vector2.one, new Vector2(-470f, -170f), new Vector2(-40f, -60f));
            button.onClick.AddListener(OpenShop);
            shopButtonText = button.GetComponentInChildren<Text>();
            shopButtonText.color = Dark;
            Shadow shadow = shopButtonText.GetComponent<Shadow>();
            if (shadow != null) shadow.enabled = false; // dark text on yellow needs no shadow

            BuildShopPanel(startPanelRect);
            RefreshShopTexts();
        }

        // The shop: a light dim over the start screen (tap it to close) and the card at the bottom
        private void BuildShopPanel(RectTransform startPanelRect)
        {
            shopPanel = CreateRect("Shop", startPanelRect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // Only a light dim, so the runner above the card can still be seen in its new look
            Button background = CreateButton("Background", shopPanel, "", new Color(0f, 0f, 0f, 0.35f), 10);
            SetAnchors((RectTransform)background.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            background.GetComponent<Image>().sprite = null; // square corners: covers the whole screen
            background.onClick.AddListener(CloseShop);

            Image card = CreateImage("Card", shopPanel, Surface, true);
            card.raycastTarget = true; // taps on the card itself must not close the shop
            shopCard = card.rectTransform;
            shopCard.anchorMin = new Vector2(0.5f, 0f);
            shopCard.anchorMax = new Vector2(0.5f, 0f);
            shopCard.pivot = new Vector2(0.5f, 0f); // shrinks towards the bottom of the screen
            shopCard.sizeDelta = new Vector2(ShopCardWidth, ShopCardHeight);
            shopCard.anchoredPosition = new Vector2(0f, ShopCardBottom);

            // Title and coin total
            float y = -30f; // the top of the next thing to place, measured down from the card's top
            Text title = CardText("Title", "SHOP", 60, FontStyle.Bold, TextAnchor.MiddleLeft, Dark, 40f, y, ShopCardWidth * 0.5f, 90f);
            Image coinPill = CreateImage("Coins", shopCard, Warning, true);
            PlaceInCard(coinPill.rectTransform, ShopCardWidth - 40f - 300f, y + -5f, 300f, 80f);
            shopCoinsText = CreateText("Label", coinPill.rectTransform, "", 42, FontStyle.Bold, TextAnchor.MiddleCenter, Dark);
            SetAnchors(shopCoinsText.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            NoShadow(shopCoinsText);
            NoShadow(title);
            y -= 100f;

            // Runner looks
            Text looks = CardText("LooksLabel", "RUNNER LOOKS", 30, FontStyle.Bold, TextAnchor.MiddleLeft, CardMuted, 40f, y, 900f, 44f);
            NoShadow(looks);
            y -= 52f;
            float gridLeft = (ShopCardWidth - (OutfitColumns * OutfitTileWidth + (OutfitColumns - 1) * TileGap)) * 0.5f;
            for (int i = 0; i < Shop.Outfits.Length; i++)
            {
                int column = i % OutfitColumns, row = i / OutfitColumns;
                BuildOutfitTile(Shop.Outfits[i], gridLeft + column * (OutfitTileWidth + TileGap), y - row * (OutfitTileHeight + TileGap));
            }
            int rows = (Shop.Outfits.Length + OutfitColumns - 1) / OutfitColumns;
            y -= rows * OutfitTileHeight + (rows - 1) * TileGap + 30f;

            // Boosts
            Text boostsLabel = CardText("BoostsLabel", "BOOSTS  ·  USED ON YOUR NEXT RUN", 30, FontStyle.Bold, TextAnchor.MiddleLeft, CardMuted, 40f, y, 900f, 44f);
            NoShadow(boostsLabel);
            y -= 52f;
            float boostLeft = (ShopCardWidth - (2f * BoostTileWidth + TileGap)) * 0.5f;
            BuildBoostTile(ShopBoost.Shield, boostLeft, y);
            BuildBoostTile(ShopBoost.Magnet, boostLeft + BoostTileWidth + TileGap, y);
            y -= BoostTileHeight + 14f;

            // Message line and the close button
            shopMessageText = CardText("Message", "", 32, FontStyle.Bold, TextAnchor.MiddleCenter, Success, 40f, y, ShopCardWidth - 80f, 56f);
            NoShadow(shopMessageText);
            y -= 66f;
            Button close = CreateButton("Close", shopCard, "CLOSE", Primary, 44);
            PlaceInCard((RectTransform)close.transform, (ShopCardWidth - 520f) * 0.5f, y, 520f, 100f);
            close.onClick.AddListener(CloseShop);

            shopPanel.gameObject.SetActive(false);
        }

        // One runner look: a little vest-and-shorts picture in its colours, its name, and its price or state
        private void BuildOutfitTile(OutfitData outfit, float left, float top)
        {
            Button tile = CreateButton("Outfit " + outfit.id, shopCard, "", Dark, 20);
            RectTransform rect = (RectTransform)tile.transform;
            PlaceInCard(rect, left, top, OutfitTileWidth, OutfitTileHeight);
            tile.onClick.AddListener(() => OnOutfitTapped(outfit));

            // The picture: vest on top, shorts below, two shoes at the bottom
            Image vest = CreateImage("Vest", rect, outfit.shirt, true);
            SetAnchors(vest.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-48f, -100f), new Vector2(48f, -18f));
            Image shorts = CreateImage("Shorts", rect, outfit.shorts, true);
            SetAnchors(shorts.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-48f, -128f), new Vector2(48f, -98f));
            foreach (float side in new[] { -1f, 1f })
            {
                Image shoe = CreateImage("Shoe", rect, outfit.shoe, true);
                SetAnchors(shoe.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(side * 30f - 20f, -146f), new Vector2(side * 30f + 20f, -132f));
            }

            Text name = CreateText("Name", rect, outfit.name, 28, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            SetAnchors(name.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(8f, 40f), new Vector2(-8f, 80f));
            name.resizeTextForBestFit = true;
            name.resizeTextMinSize = 18;
            name.resizeTextMaxSize = 28;

            Text status = CreateText("Status", rect, "", 26, FontStyle.Bold, TextAnchor.MiddleCenter, Warning);
            SetAnchors(status.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(8f, 8f), new Vector2(-8f, 42f));

            outfitTileBoxes.Add(tile.GetComponent<Image>());
            outfitTileStatus.Add(status);
        }

        // One boost: its name, what it does, its price and how many are waiting
        private void BuildBoostTile(ShopBoost boost, float left, float top)
        {
            Button tile = CreateButton("Boost " + boost, shopCard, "", Dark, 20);
            RectTransform rect = (RectTransform)tile.transform;
            PlaceInCard(rect, left, top, BoostTileWidth, BoostTileHeight);
            tile.onClick.AddListener(() => OnBoostTapped(boost));

            Text name = CreateText("Name", rect, Shop.BoostName(boost).ToUpperInvariant(), 36, FontStyle.Bold, TextAnchor.UpperLeft,
                boost == ShopBoost.Shield ? Hex(0x8AB4F8) : Warning); // light blue shield, gold magnet
            SetAnchors(name.rectTransform, Vector2.zero, Vector2.one, new Vector2(24f, 0f), new Vector2(-20f, -16f));

            Text description = CreateText("Description", rect, Shop.BoostDescription(boost), 26, FontStyle.Normal, TextAnchor.UpperLeft, Muted);
            SetAnchors(description.rectTransform, Vector2.zero, Vector2.one, new Vector2(24f, 0f), new Vector2(-20f, -62f));

            Text price = CreateText("Price", rect, CoinsLabel(Shop.BoostPrice(boost)), 30, FontStyle.Bold, TextAnchor.LowerLeft, Warning);
            SetAnchors(price.rectTransform, Vector2.zero, Vector2.one, new Vector2(24f, 16f), new Vector2(-20f, 0f));

            Text count = CreateText("Count", rect, "", 26, FontStyle.Bold, TextAnchor.LowerRight, Surface);
            SetAnchors(count.rectTransform, Vector2.zero, Vector2.one, new Vector2(20f, 16f), new Vector2(-22f, 0f));
            boostTileCounts.Add(count);
        }

        // The HUD part: the run's coins under the points, and the boost chips at the bottom right
        private void BuildCoinsHud(RectTransform hud)
        {
            coinsText = CreateText("Coins", hud, CoinsLabel(0), 40, FontStyle.Bold, TextAnchor.MiddleLeft, Warning);
            SetAnchors(coinsText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(168f, -170f), new Vector2(330f, -116f));
            coinsText.resizeTextForBestFit = true; // big totals shrink instead of running into the km
            coinsText.resizeTextMinSize = 22;
            coinsText.resizeTextMaxSize = 40;

            shieldChip = BuildChip(hud, "SHIELD", Primary, 0);
            magnetChip = BuildChip(hud, "MAGNET", Warning, 1);
        }

        // A small rounded chip at the bottom right ("SHIELD", "MAGNET"); index 0 is the lowest
        private GameObject BuildChip(RectTransform hud, string label, Color color, int index)
        {
            Image chip = CreateImage("Chip " + label, hud, WithAlpha(color, 0.92f), true);
            float bottom = 40f + index * (ChipHeight + 14f);
            SetAnchors(chip.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-40f - ChipWidth, bottom), new Vector2(-40f, bottom + ChipHeight));
            Text text = CreateText("Label", chip.rectTransform, label, 30, FontStyle.Bold, TextAnchor.MiddleCenter,
                color == Warning ? Dark : Color.white);
            SetAnchors(text.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            chip.gameObject.SetActive(false);
            return chip.gameObject;
        }

        // A text on the shop card, placed by its left edge and top (measured down from the card's top)
        private Text CardText(string objectName, string content, int size, FontStyle style, TextAnchor alignment, Color color,
            float left, float top, float width, float height)
        {
            Text text = CreateText(objectName, shopCard, content, size, style, alignment, color);
            PlaceInCard(text.rectTransform, left, top, width, height);
            return text;
        }

        // Places something on the shop card by its left edge and its top (measured down from the card's top-left corner)
        private static void PlaceInCard(RectTransform rect, float left, float top, float width, float height)
        {
            SetAnchors(rect, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(left, top - height), new Vector2(left + width, top));
        }

        // Turns off a text's drop shadow (dark text on a light background needs none)
        private static void NoShadow(Text text)
        {
            Shadow shadow = text.GetComponent<Shadow>();
            if (shadow != null) shadow.enabled = false;
        }

        // Editor preview only: the start screen with the shop open (a few coins so the prices make sense)
        public void PreviewShop()
        {
            ShowOnly(startPanel);
            hudRoot.SetActive(false);
            OpenShop();
            Canvas.ForceUpdateCanvases();
        }
    }
}
