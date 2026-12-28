using System.Collections.Generic;
using InfiniteRoad.Audio;
using InfiniteRoad.Core;
using InfiniteRoad.Journey;
using InfiniteRoad.World;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteRoad.UI
{
    // Treasures (the rest of GameUI is in GameUI.cs and the other GameUI.*.cs files):
    //  - catching a treasure for the first time slides down a card: "NEW TREASURE · GUJARAT", its name and a fact
    //  - catching one already in the collection gives bonus coins instead
    //  - the TREASURES page of the "My India" book shows every state's treasure: found ones in colour
    //    (tap one to read its fact again), the others as a "?" with the state where it hides
    public partial class GameUI
    {
        // Coins for catching a treasure that is already in the collection
        private const int TreasureRepeatCoins = 10;

        // TREASURES page: 4 tiles across (UI pixels)
        private const int TreasureColumns = 4;
        private const float TreasureTileHeight = 200f;
        private const float TreasureTileGapY = 16f;
        private const float TreasureSwatchSize = 84f;

        // ------------------------------------------------------------------
        // Catching
        // ------------------------------------------------------------------

        // The runner caught a treasure
        private void OnTreasureCollected(TreasureInfo treasure)
        {
            if (treasure == null) return;
            Missions.AddProgress(MissionKind.TreasuresTotal);
            GameManager.Instance?.StartSpeedRush(); // every treasure gives a short burst of speed (see OnRushStarted)

            if (IndiaProgress.AddTreasure(treasure.id))
            {
                ShowTreasureCard(treasure);
                return;
            }

            // Already found before: a few coins, and a nudge to look for the others
            GameManager.Instance?.AddBonusCoins(TreasureRepeatCoins);
            GameAudio.Play(Sfx.Buy);
            ShowBanner(treasure.name.ToUpperInvariant() + "  +" + TreasureRepeatCoins + " ●",
                "Speed rush! Now find the other states' treasures too", Dark);
        }

        // How long the "SPEED RUSH!" word floats above the runner (seconds)
        private const float RushPopSeconds = 1.8f;

        // A speed rush started: a whoosh, and "SPEED RUSH!" floats up above the runner
        private void OnRushStarted()
        {
            GameAudio.Play(Sfx.RoadChosen);
            ShowPop("SPEED RUSH!", Warning, RushPopSeconds);
        }

        // Shows a new treasure on the famous-place card (same place and look, its own words)
        private void ShowTreasureCard(TreasureInfo treasure)
        {
            if (famousGroup == null) return; // HUD not built yet
            GameAudio.Play(Sfx.FamousChime);
            ShowInfoCard("NEW TREASURE  ·  " + treasure.state.ToUpperInvariant(), treasure.name, treasure.fact,
                "You found a treasure: " + treasure.name + "! " + treasure.fact);
        }

        // Starts / stops listening for treasures
        private void SubscribeTreasures() { Treasure.Collected += OnTreasureCollected; }
        private void UnsubscribeTreasures() { Treasure.Collected -= OnTreasureCollected; }

        // ------------------------------------------------------------------
        // TREASURES page of the "My India" book
        // ------------------------------------------------------------------

        // One tile per treasure (tap one for its details). "page" is the scrolling content of the TREASURES page.
        private void BuildTreasurePage(RectTransform page)
        {
            ClearChildren(page);
            IReadOnlyList<TreasureInfo> treasures = Treasures.All;
            // The grid is as tall as its rows (taller than the page, so it scrolls), and opens at the top
            int rowCount = (treasures.Count + TreasureColumns - 1) / TreasureColumns;
            page.sizeDelta = new Vector2(0f, rowCount * (TreasureTileHeight + TreasureTileGapY));
            page.anchoredPosition = Vector2.zero;
            float tileWidth = (IndiaPageWidth - (TreasureColumns - 1) * TileGap * 0.8f) / TreasureColumns;

            for (int i = 0; i < treasures.Count; i++)
            {
                TreasureInfo treasure = treasures[i];
                bool found = IndiaProgress.HasTreasure(treasure.id);
                int column = i % TreasureColumns, row = i / TreasureColumns;
                float left = column * (tileWidth + TileGap * 0.8f);
                float top = -row * (TreasureTileHeight + TreasureTileGapY);

                Button tile = CreateButton("Treasure " + treasure.id, page, "", found ? Color.white : WithAlpha(CardMuted, 0.15f), 10);
                PlaceInCard((RectTransform)tile.transform, left, top, tileWidth, TreasureTileHeight);
                TreasureInfo tapped = treasure; // a copy for the click handler
                tile.onClick.AddListener(() => ShowTreasureDetails(tapped));
                RectTransform tileRect = (RectTransform)tile.transform;
                if (found)
                {
                    // A green border makes the found treasures stand out from the grey ones still to find
                    Outline border = tile.gameObject.AddComponent<Outline>();
                    border.effectColor = Success;
                    border.effectDistance = new Vector2(4f, -4f);
                }

                // A round swatch in the treasure's colours (accent ring around the main colour), or a "?"
                Image ring = CreateImage("Ring", tileRect, found ? treasure.AccentColor : WithAlpha(CardMuted, 0.25f), true);
                PlaceInCard(ring.rectTransform, (tileWidth - TreasureSwatchSize) * 0.5f, -14f, TreasureSwatchSize, TreasureSwatchSize);
                Outline ringEdge = ring.gameObject.AddComponent<Outline>();
                ringEdge.effectColor = WithAlpha(Dark, 0.25f);
                Image swatch = CreateImage("Swatch", ring.rectTransform, found ? treasure.MainColor : Color.clear, true);
                SetAnchors(swatch.rectTransform, Vector2.zero, Vector2.one, new Vector2(12f, 12f), new Vector2(-12f, -12f));
                if (!found)
                {
                    Text mark = CreateText("Mark", ring.rectTransform, "?", 56, FontStyle.Bold, TextAnchor.MiddleCenter, CardMuted);
                    SetAnchors(mark.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                    NoShadow(mark);
                }

                Text name = CreateText("Name", tileRect, found ? treasure.name : "? ? ?", 24, FontStyle.Bold, TextAnchor.MiddleCenter,
                    found ? Dark : CardMuted);
                SetAnchors(name.rectTransform, Vector2.zero, Vector2.one, new Vector2(8f, 44f), new Vector2(-8f, -104f));
                name.resizeTextForBestFit = true;
                name.resizeTextMinSize = 15;
                name.resizeTextMaxSize = 24;

                Text state = CreateText("State", tileRect, treasure.state, 19, FontStyle.Normal, TextAnchor.MiddleCenter, CardMuted);
                SetAnchors(state.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(8f, 10f), new Vector2(-8f, 44f));
                state.resizeTextForBestFit = true;
                state.resizeTextMinSize = 13;
                state.resizeTextMaxSize = 19;

                NoShadow(name);
                NoShadow(state);
            }

        }

        // Editor screenshot: the running HUD with a new treasure's card
        public void PreviewTreasureCard(string treasureId)
        {
            foreach (TreasureInfo treasure in Treasures.All)
            {
                if (treasure.id != treasureId) continue;
                startPanel.SetActive(false);
                hudRoot.SetActive(true);
                if (stateCardGroup != null) stateCardGroup.gameObject.SetActive(false);
                if (quizBox != null) quizBox.SetActive(false);
                if (forkPrompt != null) forkPrompt.SetActive(false);
                ShowTreasureCard(treasure);
                famousGroup.gameObject.SetActive(true);
                famousGroup.alpha = 1f;
                famousRect.anchoredPosition = new Vector2(0f, -FamousCardTop);
                return;
            }
        }
    }
}
