using System.Collections.Generic;
using InfiniteRoad.Audio;
using InfiniteRoad.Core;
using InfiniteRoad.Journey;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteRoad.UI
{
    // Missions (the rest of GameUI is in GameUI.cs and the other GameUI.*.cs files):
    //  - an orange "MISSIONS" button on the start screen opens a card with the three active missions,
    //    each with a progress bar and its coin reward
    //  - during a run, finishing a mission shows a "MISSION COMPLETE! +100 ●" banner (the coins are paid at once)
    //  - this file also reports what happens in a run (coins, points, km, states) to the Missions system
    public partial class GameUI
    {
        // ---------- Look ----------

        // The card (UI pixels): width, height and its distance from the bottom of the screen
        private const float MissionsCardWidth = 1000f;
        private const float MissionsCardHeight = 1200f;
        private const float MissionsCardBottom = 200f;

        // The close button: its size and how far its top sits above the card's bottom edge (UI pixels)
        private const float MissionsCloseWidth = 520f;
        private const float MissionsCloseHeight = 100f;
        private const float MissionsCloseFromBottom = 130f;

        // One mission row (UI pixels): size, the space between rows and where the first row starts
        private const float MissionRowWidth = 920f;
        private const float MissionRowHeight = 230f;
        private const float MissionRowGap = 24f;
        private const float MissionRowsTop = -190f;

        // The progress bar inside a row (UI pixels)
        private const float MissionBarHeight = 34f;
        private const float MissionBarWidth = 600f;

        private RectTransform missionsPanel;   // dim background + card
        private RectTransform missionsCard;    // the card
        private RectTransform missionRows;     // the three rows are rebuilt here each time the card opens
        private Text missionsDoneText;         // "Missions completed: 4"

        // The states visited in this run (for the "visit N states in one run" mission)
        private readonly HashSet<string> statesThisRun = new HashSet<string>();

        // ------------------------------------------------------------------
        // Building
        // ------------------------------------------------------------------

        // The orange "MISSIONS" button under the MY INDIA button, and its card (hidden until opened)
        private void BuildMissionsButton(RectTransform startPanelRect)
        {
            Button button = CreateButton("MissionsButton", startPanelRect, "MISSIONS", ExplorerColor, 40);
            SetAnchors((RectTransform)button.transform, Vector2.one, Vector2.one, new Vector2(-470f, -410f), new Vector2(-40f, -300f));
            button.onClick.AddListener(OpenMissions);
            BuildMissionsPanel(startPanelRect);
        }

        // Builds the card: title, the rows area, the "completed" count and a close button
        private void BuildMissionsPanel(RectTransform startPanelRect)
        {
            missionsPanel = CreateRect("Missions", startPanelRect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            Button background = CreateButton("Background", missionsPanel, "", new Color(0f, 0f, 0f, 0.5f), 10);
            SetAnchors((RectTransform)background.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            background.GetComponent<Image>().sprite = null; // square corners: covers the whole screen
            background.onClick.AddListener(CloseMissions);

            Image card = CreateImage("Card", missionsPanel, Surface, true);
            card.raycastTarget = true; // taps on the card must not close it
            missionsCard = card.rectTransform;
            missionsCard.anchorMin = missionsCard.anchorMax = new Vector2(0.5f, 0f);
            missionsCard.pivot = new Vector2(0.5f, 0f);
            missionsCard.sizeDelta = new Vector2(MissionsCardWidth, MissionsCardHeight);
            missionsCard.anchoredPosition = new Vector2(0f, MissionsCardBottom);

            Text title = IndiaText(missionsCard, "Title", "MISSIONS", 60, FontStyle.Bold, TextAnchor.MiddleLeft, Dark, 40f, -30f, 600f, 90f);
            Text hint = IndiaText(missionsCard, "Hint", "Finish a mission to win coins. A new one takes its place!", 28, FontStyle.Normal,
                TextAnchor.MiddleLeft, CardMuted, 40f, -118f, 920f, 50f);
            NoShadow(title);
            NoShadow(hint);

            missionRows = CreateRect("Rows", missionsCard, new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero);

            float rowsBottom = MissionRowsTop - Missions.ActiveCount * (MissionRowHeight + MissionRowGap);
            missionsDoneText = IndiaText(missionsCard, "Done", "", 30, FontStyle.Bold, TextAnchor.MiddleCenter, CardMuted,
                40f, rowsBottom - 4f, 920f, 50f);
            NoShadow(missionsDoneText);

            Button close = CreateButton("Close", missionsCard, "CLOSE", Primary, 44);
            PlaceInCard((RectTransform)close.transform, (MissionsCardWidth - MissionsCloseWidth) * 0.5f,
                -MissionsCardHeight + MissionsCloseFromBottom, MissionsCloseWidth, MissionsCloseHeight);
            close.onClick.AddListener(CloseMissions);

            missionsPanel.gameObject.SetActive(false);
        }

        // Opens the card with fresh rows
        private void OpenMissions()
        {
            if (missionsPanel == null) return;
            CloseCityList();
            CloseShop();
            CloseIndia();
            missionsPanel.gameObject.SetActive(true);
            missionsPanel.SetAsLastSibling();
            FitMissionsCard();
            RefreshMissions();
        }

        // Closes the card
        private void CloseMissions()
        {
            if (missionsPanel != null) missionsPanel.gameObject.SetActive(false);
        }

        // Shrinks the card when the screen is too short for it
        private void FitMissionsCard()
        {
            RectTransform root = (RectTransform)canvas.transform;
            float available = root.rect.height - MissionsCardBottom - IndiaCardBottom;
            float scale = Mathf.Min(1f, available / MissionsCardHeight);
            missionsCard.localScale = new Vector3(scale, scale, 1f);
        }

        // Builds one row per active mission: what to do, a progress bar, "12 / 60" and the reward
        private void RefreshMissions()
        {
            ClearChildren(missionRows);
            IReadOnlyList<Mission> missions = Missions.Active;
            for (int i = 0; i < missions.Count; i++)
            {
                Mission mission = missions[i];
                float top = MissionRowsTop - i * (MissionRowHeight + MissionRowGap);

                Image row = CreateImage("Mission " + i, missionRows, Color.white, true);
                PlaceInCard(row.rectTransform, 40f, top, MissionRowWidth, MissionRowHeight);

                // "ONE RUN" or "ALL RUNS": tells the player whether it must be done in a single run
                Text when = CreateText("When", row.rectTransform, mission.InRun ? "IN ONE RUN" : "OVER ALL YOUR RUNS", 22, FontStyle.Bold,
                    TextAnchor.MiddleLeft, mission.InRun ? Danger : Primary);
                PlaceInCard(when.rectTransform, 30f, -16f, 600f, 34f);

                Text description = CreateText("Description", row.rectTransform, mission.Description, 36, FontStyle.Bold, TextAnchor.MiddleLeft, Dark);
                PlaceInCard(description.rectTransform, 30f, -50f, 640f, 80f);
                description.resizeTextForBestFit = true;
                description.resizeTextMinSize = 24;
                description.resizeTextMaxSize = 36;

                // Progress bar: a grey track with a green fill
                Image track = CreateImage("Track", row.rectTransform, WithAlpha(CardMuted, 0.2f), true);
                PlaceInCard(track.rectTransform, 30f, -150f, MissionBarWidth, MissionBarHeight);
                if (mission.Fraction > 0f)
                {
                    Image fill = CreateImage("Fill", track.rectTransform, Success, true);
                    SetAnchors(fill.rectTransform, Vector2.zero, new Vector2(Mathf.Max(mission.Fraction, 0.06f), 1f), Vector2.zero, Vector2.zero);
                }
                Text count = CreateText("Count", row.rectTransform, mission.progress + " / " + mission.target, 28, FontStyle.Bold,
                    TextAnchor.MiddleLeft, CardMuted);
                PlaceInCard(count.rectTransform, 30f + MissionBarWidth + 20f, -146f, 200f, 42f);

                // The reward, in a yellow chip on the right
                Image chip = CreateImage("Reward", row.rectTransform, Warning, true);
                PlaceInCard(chip.rectTransform, MissionRowWidth - 210f, -50f, 180f, 80f);
                Text reward = CreateText("Label", chip.rectTransform, "+" + mission.reward + " ●", 34, FontStyle.Bold, TextAnchor.MiddleCenter, Dark);
                SetAnchors(reward.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

                NoShadow(when);
                NoShadow(description);
                NoShadow(count);
                NoShadow(reward);
            }
            missionsDoneText.text = "Missions completed: " + Missions.DoneCount;
        }

        // ------------------------------------------------------------------
        // Reporting what happens in a run
        // ------------------------------------------------------------------

        // A new run: one-run missions start again, and the start state counts as visited
        private void OnMissionsRunStarted(string startState)
        {
            Missions.OnRunStarted();
            statesThisRun.Clear();
            CountStateThisRun(startState);
        }

        // Counts a state for "visit N states in one run"
        private void CountStateThisRun(string state)
        {
            if (string.IsNullOrEmpty(state) || !statesThisRun.Add(state)) return;
            Missions.SetRunValue(MissionKind.StatesInRun, statesThisRun.Count);
        }

        // Every frame during a run: the km travelled in this run
        private void UpdateMissionKm(GameManager game, JourneyManager journey)
        {
            if (game == null || journey == null || game.State != GameState.Running) return;
            Missions.SetRunValue(MissionKind.KmInRun, Mathf.FloorToInt(journey.KmTravelled));
        }

        // A coin was collected (the run's new total)
        private void OnMissionCoins(int coinsThisRun)
        {
            Missions.SetRunValue(MissionKind.CoinsInRun, coinsThisRun);
        }

        // A point was scored (the run's new total)
        private void OnMissionPoints(int pointsThisRun)
        {
            Missions.SetRunValue(MissionKind.PointsInRun, pointsThisRun);
        }

        // A mission was finished: a cheerful banner with the coins won
        private void OnMissionCompleted(Mission mission)
        {
            GameAudio.Play(Sfx.Buy);
            RefreshShopTexts(); // the coin total on the shop button
            ShowBanner("MISSION COMPLETE!  +" + mission.reward + " ●", mission.Description, ExplorerColor);
        }

        // Starts / stops listening to the game for missions
        private void SubscribeMissions()
        {
            Missions.Completed += OnMissionCompleted;
            GameManager game = GameManager.Instance;
            if (game == null) return;
            game.CoinCollected += OnMissionCoins;
            game.PointScored += OnMissionPoints;
        }

        private void UnsubscribeMissions()
        {
            Missions.Completed -= OnMissionCompleted;
            GameManager game = GameManager.Instance;
            if (game == null) return;
            game.CoinCollected -= OnMissionCoins;
            game.PointScored -= OnMissionPoints;
        }

        // Editor screenshot: the start screen with the missions card open
        public void PreviewMissions()
        {
            startPanel.SetActive(true);
            CloseIndia();
            OpenMissions();
        }
    }
}
