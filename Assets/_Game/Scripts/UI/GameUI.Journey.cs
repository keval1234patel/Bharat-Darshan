using System.Collections.Generic;
using InfiniteRoad.Audio;
using InfiniteRoad.Core;
using InfiniteRoad.Input;
using InfiniteRoad.Journey;
using InfiniteRoad.Player;
using InfiniteRoad.World;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteRoad.UI
{
    // The journey parts of the user interface (the rest of GameUI is in GameUI.cs):
    //  - start screen: pick the starting city ("← AHMEDABAD ▼ →", the name opens a dropdown list) and see its roads
    //  - HUD: km travelled, "NEXT  NADIAD · 42 km", and a progress bar from the last city to the next one
    //  - a "choose your road" panel when the road is about to split ("← JAIPUR  |  MUMBAI →"),
    //    lighting up the side the runner's lane will take
    //  - a mini-map of India's highways with the trip so far, and the road's compass heading
    //  - a banner when a town is passed, and when a new road is taken ("HEADING TO MUMBAI")
    //  - a big "WELCOME TO JAIPUR" card that slides down at the top when a big city is reached
    //  - game over: the place reached, km, the cities on the trip, and the best from this city
    public partial class GameUI
    {
        // ---------- Starting city selector ----------

        // Size of the arrow buttons and of the city name box, and the gap between them (UI pixels)
        private const float CityArrowSize = 95f;
        private const float CityNameWidth = 660f;  // wide enough for "CHHATRAPATI SAMBHAJINAGAR" on one line
        private const float CitySelectorGap = 14f;

        // The city name's letter size: the biggest it can be, and the smallest it may shrink to so a long name fits on one line
        private const int CityNameMaxFont = 46;
        private const int CityNameMinFont = 22;

        // Empty space kept at each end of the city name, inside its yellow box (UI pixels)
        private const float CityNamePadding = 12f;

        // Distance of the selector from the bottom of the screen (UI pixels)
        private const float CitySelectorBottom = 392f;

        private Text cityNameText;          // the starting city, e.g. "AHMEDABAD  ▼"
        private Text cityDescriptionText;   // e.g. "Gujarat  ·  roads to Jaipur, Mumbai and Indore"

        // ---------- Starting city dropdown ----------

        // Size of the dropdown card, one row of the list, and the gap between rows (UI pixels)
        private const float CityListWidth = 860f;
        private const float CityRowHeight = 104f;
        private const float CityRowGap = 10f;

        // Space for the title at the top of the card, and padding around the rows (UI pixels)
        private const float CityListTitleHeight = 120f;
        private const float CityListPadding = 30f;

        // With more starting cities than this, the list is shown in two columns (so it fits on the screen),
        // in a wider card; the state is then written under the city name instead of beside it
        private const int MaxSingleColumnCities = 10;
        private const float TwoColumnListWidth = 1000f;
        private const float CityColumnGap = 16f;
        // The tallest the dropdown card may be (UI pixels; the screen is 1920 tall). A longer list scrolls inside it.
        private const float MaxCityListHeight = 1450f;
        // Rows may shrink to fit a short list on the card, but never below this (UI pixels): a smaller row
        // is hard for a child's finger to tap, so a long list scrolls instead
        private const float MinCityRowHeight = 92f;
        // Sizing a city's name to fit its row on one line: the row's side padding (UI pixels), how wide one
        // capital letter is compared with the font size, and the smallest font a name may get
        private const float CityNameSidePadding = 60f;
        private const float CityNameCharWidthShare = 0.68f;
        private const int MinCityNameFontSize = 22;
        // The card starts this far below the top of the screen, under the SOUND / SHOP / MY INDIA buttons
        // (they are drawn on top of the start screen, so a taller card would hide its first rows behind them)
        private const float CityListTopGap = 430f;

        private RectTransform cityListPanel;               // the whole dropdown (dim background + card)
        private RectTransform cityListCard;                // the card holding the rows
        private readonly List<Image> cityRowBoxes = new List<Image>();   // one box per city (highlighted when chosen)
        private readonly List<Text> cityRowNames = new List<Text>();     // the city name in each row
        private readonly List<Text> cityRowStates = new List<Text>();    // the state in each row
        private readonly List<CityData> cityRowCities = new List<CityData>(); // the city each row stands for
        private RectTransform cityListContent;             // the part of the card that scrolls (holds the rows)
        private float cityListRowStep;                     // height of one row plus the gap (for scrolling to a row)
        private int cityListRowsPerColumn;                 // rows in each column (to find a city's row)

        // ---------- HUD ----------

        // Width of the progress bar between two cities (UI pixels)
        private const float ProgressBarWidth = 600f;

        private Text nextTownText;          // "NEXT  NADIAD  ·  42 km"
        private RectTransform progressFill; // the filled part of the progress bar
        private Text progressStartText;     // the city the current road started in, under the left end of the bar
        private Text progressEndText;       // the city at the end of the current road, under the right end

        // ---------- "Choose your road" panel ----------

        // The panel appears when the split is this close (game meters)
        private const float ForkPromptMeters = 330f;

        // After a run starts, the player first looks around for this long before the road choice and quiz appear
        // (the first split is close to the start, so they would otherwise pop up at once) (seconds of running)
        private const float FirstPromptDelaySeconds = 3f;

        // The road choice waits for a state or city card to finish. Once the split is this close (game meters)
        // the card is sent away early instead, so the player still has time to pick a road.
        private const float ForkHurryCardMeters = 120f;

        // Where the panel sits, measured down from the top of the screen, and its size (UI pixels)
        private const float ForkPromptTop = 440f;
        private const float ForkPromptHeight = 150f;
        private const float ForkPromptHalfWidth = 470f;

        // How see-through the side that will NOT be taken is
        private const float ForkUnchosenAlpha = 0.35f;

        private GameObject forkPrompt;      // the whole panel
        private Image forkLeftBox;          // left half (the left road)
        private Image forkRightBox;         // right half (the right road)
        private Text forkLeftText;          // "← JAIPUR"
        private Text forkRightText;         // "MUMBAI →"
        private Text forkHintText;          // "CHOOSE YOUR ROAD" / "MOVE LEFT OR RIGHT!"

        // ---------- Mini-map ----------

        // Size of the square mini-map and its distance from the bottom-left corner (UI pixels)
        private const float MiniMapSize = 340f;
        private const float MiniMapMargin = 24f;
        private const float MiniMapBottom = 40f;

        // Height of the "HEADING NORTH" line above the mini-map (UI pixels)
        private const float HeadingHeight = 34f;

        private RouteMapGraphic routeMap;   // India's highways with the trip drawn on them, north up
        private Text headingText;           // "HEADING NORTH-WEST": which way the road goes right now

        // ---------- Banner ----------

        // How long a banner stays up, and how long it takes to fade in and out (seconds).
        // Kept long enough to read calmly; the player can swipe it up to close it sooner.
        private const float ToastDuration = 5f;
        private const float ToastFadeTime = 0.25f;

        // Where the banner sits, measured down from the top of the screen (UI pixels)
        private const float ToastTop = 300f;
        private const float ToastHeight = 112f;

        private CanvasGroup toastGroup;     // used to fade the banner
        private Image toastBackground;      // banner colour: dark (town), blue (city), green (new state or new road)
        private Text toastTitle;            // the town name, big
        private Text toastSubtitle;         // "Welcome!  ·  Uttar Pradesh" or "Now entering Uttar Pradesh"
        private float toastTimer;           // seconds the banner has left on screen

        // ---------- Big city card ----------

        // How long the card stays (time to read its fact; swipe up closes it sooner), and how long it slides in and out (seconds)
        private const float CityCardDuration = 9f;
        private const float CityCardSlideTime = 0.35f;

        // Where the card sits (measured down from the top of the screen), its size, and how far above
        // its place it starts sliding from (UI pixels)
        private const float CityCardTop = 300f;
        private const float CityCardHeight = 400f;
        private const float CityCardHalfWidth = 490f;
        private const float CityCardSlideDistance = 90f;

        private CanvasGroup cityCardGroup;  // used to fade the card
        private RectTransform cityCardRect; // moved to slide the card down
        private Text cityCardName;          // "JAIPUR", very big
        private Text cityCardSubtitle;      // "Rajasthan" or "Now entering Rajasthan"
        private Text cityCardFact;          // one short, interesting fact about the city
        private Text cityCardFamous;        // "FAMOUS FOR  Charminar · Golconda Fort · biryani"
        private float cityCardTimer;        // seconds the card has left on screen (0 = hidden)

        // A banner that arrived while the city card was showing: shown once the card has gone
        private bool bannerWaiting;
        private string waitingTitle, waitingSubtitle;
        private Color waitingColor;

        // ---------- Game over ----------
        private Text gameOverTitleText;     // "CRASHED!"
        private Text gameOverDetailText;    // "Uttar Pradesh  ·  619 km travelled"
        private Text gameOverTripText;      // "Ahmedabad → Mumbai → Pune"

        // ------------------------------------------------------------------
        // Events
        // ------------------------------------------------------------------

        // Starts listening to the journey
        private void SubscribeJourney()
        {
            JourneyManager journey = JourneyManager.Instance;
            if (journey == null) return;
            journey.TownReached += OnTownReached;
            journey.StartCityChanged += OnStartCityChanged;
            journey.RoadChosen += OnRoadChosen;
        }

        // Stops listening to the journey
        private void UnsubscribeJourney()
        {
            JourneyManager journey = JourneyManager.Instance;
            if (journey == null) return;
            journey.TownReached -= OnTownReached;
            journey.StartCityChanged -= OnStartCityChanged;
            journey.RoadChosen -= OnRoadChosen;
        }

        // A town was passed: big cities get the large "WELCOME TO" card; other towns a banner
        // (green when entering a new state)
        // A new state also queues its state card (facts about the state); a city reached for the first time
        // ever gets a "NEW PASSPORT STAMP" banner after its card.
        private void OnTownReached(TownData town, bool newState)
        {
            bool newStamp = RecordTownDiscovery(town);
            RecordRoadProgress(town); // the big route map remembers how far along this road the player got
            if (newState) QueueStateCard(town.state, 0f);

            if (town.isCity)
            {
                ShowCityCard(town, newState);
                if (newStamp) ShowBanner("NEW PASSPORT STAMP!", town.name + " is now in your passport (MY INDIA)", Primary);
                return;
            }
            // A well-known town (Surat, Anand, Mathura ...): what it is famous for follows its banner
            // (and the word of a newly entered state first, and a famous person born there last)
            CityHighlight[] townHighlights = TownFacts.Highlights(town.name, town.state);
            CityHighlight townBornHere = TownFacts.BornHere(town.name, town.state);
            if (townHighlights.Length > 0 || townBornHere != null || newState)
            {
                QueueHighlights(town.name, town.state, townHighlights, townBornHere, newState ? town.state : null);
            }

            if (newState)
            {
                ShowBanner(town.name.ToUpperInvariant(), "Now entering " + town.state, Success);
            }
            else
            {
                string subtitle = string.IsNullOrEmpty(town.state) ? "Welcome!" : "Welcome!  ·  " + town.state;
                ShowBanner(town.name.ToUpperInvariant(), subtitle, town.isCity ? Primary : Dark);
            }
        }

        // A new road was taken: say where it goes, and update the progress bar labels.
        // leg is null when the side taken leads to several roads: one more split follows, between just those.
        private void OnRoadChosen(JourneyLeg leg, int side)
        {
            string title, subtitle;
            if (leg != null)
            {
                title = "HEADING TO " + leg.to.name.ToUpperInvariant();
                subtitle = leg.Highway + "  ·  " + leg.TotalKm.ToString("N0") + " km";
            }
            else
            {
                // e.g. "ONE MORE SPLIT AHEAD" - "Jhansi or Lucknow"
                JourneyManager journey = JourneyManager.Instance;
                title = "ONE MORE SPLIT AHEAD";
                subtitle = journey != null
                    ? JourneyManager.ChoiceNames(journey.LeftChoices, " or ") + " or " + JourneyManager.ChoiceNames(journey.RightChoices, " or ")
                    : "";
            }

            // At a split with a quiz question, the answer is shown instead
            if (side != 0 && TryShowQuizResult(title))
            {
                RefreshProgressLabels();
                return;
            }
            ShowBanner(title, subtitle, Success);
            RefreshProgressLabels();
        }

        // Shows the big "WELCOME TO" card for a city (it slides down at the top of the screen)
        private void ShowCityCard(TownData town, bool newState)
        {
            if (cityCardGroup == null) return; // HUD not built yet
            cityCardName.text = town.name.ToUpperInvariant();
            FitOneLine(cityCardName, 96, 40);
            string state = string.IsNullOrEmpty(town.state) ? "" : town.state;
            cityCardSubtitle.text = newState && state.Length > 0 ? "Now entering " + state : state;
            FitOneLine(cityCardSubtitle, 34, 18); // a long state name stays on one line
            cityCardFact.text = IndiaFacts.CityFact(town.name) ?? "";
            string famous = IndiaFacts.CityFamous(town.name);
            cityCardFamous.text = famous != null ? "<b>FAMOUS FOR</b>   " + famous.Replace(", ", "  ·  ") : "";
            cityCardTimer = CityCardDuration;
            // Its famous things follow, one card each (after the word of a newly entered state), then who was born there
            QueueHighlights(town.name, town.state, IndiaFacts.CityHighlights(town.name), IndiaFacts.CityBornHere(town.name),
                newState ? town.state : null);
            Speech.Speak("Welcome to " + town.name + "! " + cityCardFact.text +
                         (famous != null ? " It is famous for " + famous + "." : ""), Speech.CityTag);
            GameAudio.Play(Sfx.CityChime); // a happy chime for arriving in a big city

            // The small banner would sit on top of the card: hide it (its message is shown later if it was new)
            toastTimer = 0f;
            if (toastGroup != null) toastGroup.gameObject.SetActive(false);
        }

        // Slides the city card in, holds it, slides it out; then shows a banner that was waiting for it
        private void UpdateCityCard()
        {
            if (cityCardGroup == null) return;
            if (cityCardTimer <= 0f)
            {
                if (cityCardGroup.gameObject.activeSelf) cityCardGroup.gameObject.SetActive(false);
                if (bannerWaiting && famousTimer <= 0f && stateCardTimer <= 0f)
                {
                    bannerWaiting = false;
                    ShowBanner(waitingTitle, waitingSubtitle, waitingColor);
                }
                return;
            }

            // Paused: hold the card as it is
            GameManager game = GameManager.Instance;
            if (game != null && game.State == GameState.Paused) return;

            cityCardTimer -= Time.unscaledDeltaTime;
            if (!cityCardGroup.gameObject.activeSelf) cityCardGroup.gameObject.SetActive(true);

            float shown = CityCardDuration - cityCardTimer; // seconds since it appeared
            float slideIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(shown / CityCardSlideTime));
            float slideOut = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(cityCardTimer / CityCardSlideTime));
            float visible = Mathf.Min(slideIn, slideOut);
            cityCardGroup.alpha = visible;
            cityCardRect.anchoredPosition = new Vector2(0f, -CityCardTop + CityCardSlideDistance * (1f - visible));
        }

        // Shows the banner with a title, a smaller line and a background colour
        private void ShowBanner(string title, string subtitle, Color color)
        {
            if (toastGroup == null) return; // HUD not built yet
            if (cityCardTimer > 0f || famousTimer > 0f || stateCardTimer > 0f)
            {
                // The city card, a famous place card or a state card is showing: keep this message until it has gone
                bannerWaiting = true;
                waitingTitle = title;
                waitingSubtitle = subtitle;
                waitingColor = color;
                return;
            }
            toastTitle.text = title;
            FitOneLine(toastTitle, 50, 22); // a long town name shrinks instead of covering the line under it
            toastSubtitle.text = subtitle;
            FitOneLine(toastSubtitle, 28, 16); // "Now entering Dadra and Nagar Haveli and Daman and Diu" too
            toastBackground.color = new Color(color.r, color.g, color.b, 0.88f);
            toastTimer = ToastDuration;
        }

        // The player picked another starting city: update the selector, the map and the texts
        private void OnStartCityChanged(CityData city)
        {
            RefreshCitySelector();
        }

        // Left / right arrow keys or swipes on the start screen step through the starting cities
        private void SelectCityByCommand(RunnerCommand command)
        {
            if (command == RunnerCommand.Left) StepStartCity(-1);
            else if (command == RunnerCommand.Right) StepStartCity(1);
        }

        // Opens the dropdown list of starting cities (built the first time it is needed)
        private void OpenCityList()
        {
            // The journey's map data while playing; loaded straight from the file in the editor preview
            JourneyManager journey = JourneyManager.Instance;
            NetworkDatabase database = journey != null ? journey.Database : NetworkDatabase.Load();
            if (database == null) return; // no map data: nothing to choose from
            if (cityRowBoxes.Count == 0) BuildCityRows(database.StartCities());
            cityListPanel.SetAsLastSibling(); // drawn on top of everything else on the start screen
            cityListPanel.gameObject.SetActive(true);
            RefreshCityList();
            ScrollCityListToStart();
        }

        // Scrolls the dropdown so the current starting city's row is in view (a little below the top)
        private void ScrollCityListToStart()
        {
            CityData chosen = CurrentStartCity();
            if (cityListContent == null || chosen == null) return;
            int index = cityRowCities.FindIndex(c => c.id == chosen.id);
            if (index < 0 || cityListRowsPerColumn <= 0) return; // not a starting city: leave the list at the top
            const int RowsShownAbove = 2; // show a couple of rows above it, so the child sees where they are
            int rowIndex = Mathf.Max(0, index % cityListRowsPerColumn - RowsShownAbove);
            RectTransform viewport = (RectTransform)cityListContent.parent;
            float maxScroll = Mathf.Max(0f, cityListContent.sizeDelta.y - viewport.rect.height);
            cityListContent.anchoredPosition = new Vector2(0f, Mathf.Min(rowIndex * cityListRowStep, maxScroll));
        }

        // Closes the dropdown list
        private void CloseCityList()
        {
            if (cityListPanel != null) cityListPanel.gameObject.SetActive(false);
        }

        // A city in the dropdown was tapped: start from it and close the list
        private void PickCityFromList(CityData city)
        {
            JourneyManager journey = JourneyManager.Instance;
            if (journey != null && city != null) journey.SetStartCity(city.id);
            CloseCityList();
        }

        // Highlights the chosen city in the dropdown (yellow box, dark text); the others stay dark
        private void RefreshCityList()
        {
            if (cityListPanel == null || !cityListPanel.gameObject.activeSelf) return;
            CityData chosen = CurrentStartCity();
            for (int i = 0; i < cityRowBoxes.Count; i++)
            {
                bool selected = chosen != null && cityRowCities[i].id == chosen.id;
                cityRowBoxes[i].color = selected ? Warning : new Color(Dark.r, Dark.g, Dark.b, 0.92f);
                cityRowNames[i].color = selected ? Dark : Color.white;
                cityRowStates[i].color = selected ? WithAlpha(Dark, 0.75f) : WithAlpha(Surface, 0.7f); // readable on both
            }
        }

        // Picks the previous (-1) or next (+1) starting city, going round at the ends of the list
        private void StepStartCity(int direction)
        {
            JourneyManager journey = JourneyManager.Instance;
            if (journey == null || journey.Database == null) return;
            List<CityData> cities = journey.Database.StartCities();
            int index = Mathf.Max(0, cities.IndexOf(journey.StartCity));
            int next = (index + direction + cities.Count) % cities.Count;
            journey.SetStartCity(cities[next].id);
        }

        // ------------------------------------------------------------------
        // Every frame
        // ------------------------------------------------------------------

        // Updates the km counter, next town, progress bar, the split panel and the mini-map
        private void UpdateJourneyHud(GameManager game)
        {
            JourneyManager journey = JourneyManager.Instance;
            if (journey == null || !journey.HasNetwork)
            {
                // No network file: fall back to plain meters so the game still works
                distanceText.text = Mathf.FloorToInt(game.Distance).ToString("N0") + " m";
                nextTownText.text = "";
                return;
            }

            distanceText.text = Mathf.FloorToInt(journey.KmTravelled).ToString("N0") + " km";

            TownData next = journey.NextTown;
            string nextLine;
            if (journey.CurrentLeg == null) nextLine = "LEAVING " + journey.StartCity.name.ToUpperInvariant();
            else if (next != null) nextLine = "NEXT  " + next.name.ToUpperInvariant() + "  ·  " + Mathf.CeilToInt(journey.KmToNextTown) + " km";
            else nextLine = journey.ForkPending ? "CHOOSE YOUR ROAD" : journey.CurrentLeg.to.name.ToUpperInvariant();
            if (nextLine != nextTownText.text)
            {
                nextTownText.text = nextLine;
                FitOneLine(nextTownText, 34, 18); // only when the words change (measuring text every frame is wasteful)
            }

            progressFill.anchorMax = new Vector2(journey.LegProgress, 1f);
            UpdateForkPrompt(journey, game);

            // Mini-map dot and the compass direction of the road
            if (routeMap != null)
            {
                routeMap.Refresh();
                headingText.text = journey.Geometry != null && journey.Geometry.IsValid
                    ? "HEADING " + RouteGeometry.HeadingName(journey.Geometry.HeadingAtKm(journey.LegKm))
                    : "CHOOSE YOUR ROAD";
            }
        }

        // Makes one half of the "choose your road" panel a button that moves the runner to its lane
        private static void AddForkTap(Image half, int lane)
        {
            half.raycastTarget = true;
            Button button = half.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None; // the colour already shows the choice
            button.onClick.AddListener(() =>
            {
                PlayerController runner = PlayerController.Current;
                if (runner != null) runner.MoveToLane(lane);
            });
        }

        // Which split the "which way?" voice was said for (so it is said once per split)
        private float forkWaitSpokenAt = float.NaN;

        // Shows the "choose your road" panel while a split is close, lighting up the side the runner's lane will take.
        // A runner who has not picked a side stands still before the divider until the player swipes or taps a road.
        private void UpdateForkPrompt(JourneyManager journey, GameManager game)
        {
            bool show = journey.ForkPending && game.State == GameState.Running &&
                        journey.MetersToFork > 0f && journey.MetersToFork <= ForkPromptMeters &&
                        game.RunTime >= FirstPromptDelaySeconds;

            // One thing at a time: a state or city card on screen finishes first (or leaves early near the split)
            if (show && !forkPrompt.activeSelf && BigCardOnScreen())
            {
                if (journey.MetersToFork <= ForkHurryCardMeters) HurryBigCardsAway();
                show = false;
            }
            if (forkPrompt.activeSelf != show) forkPrompt.SetActive(show);
            if (!show) return;

            // A side leading to several roads shows them all, e.g. "JHANSI / LUCKNOW →" (another split follows)
            forkLeftText.text = "← " + JourneyManager.ChoiceNames(journey.LeftChoices).ToUpperInvariant();
            forkRightText.text = JourneyManager.ChoiceNames(journey.RightChoices).ToUpperInvariant() + " →";

            // Lane 0 takes the left road, lane 2 the right one; the middle lane is blocked at the split
            PlayerController runner = PlayerController.Current;
            int lane = runner != null ? runner.CurrentLane : 1;
            bool left = lane == 0, right = lane == 2;
            forkLeftBox.color = WithAlpha(left ? Success : Dark, left || lane == 1 ? 0.92f : ForkUnchosenAlpha);
            forkRightBox.color = WithAlpha(right ? Success : Dark, right || lane == 1 ? 0.92f : ForkUnchosenAlpha);
            bool waiting = game.WaitingAtFork;
            forkHintText.text = waiting ? "SWIPE OR TAP A ROAD TO GO ON" : (lane == 1 ? "MOVE LEFT OR RIGHT!" : "CHOOSE YOUR ROAD");
            forkHintText.color = lane == 1 ? Warning : Surface;

            // Standing at the split: ask once which way to go
            if (waiting && !Mathf.Approximately(forkWaitSpokenAt, journey.ForkRun))
            {
                forkWaitSpokenAt = journey.ForkRun;
                Speech.Speak("Which way? Swipe left for " + JourneyManager.ChoiceNames(journey.LeftChoices, " or ") +
                             ", or right for " + JourneyManager.ChoiceNames(journey.RightChoices, " or ") + ".");
            }
        }

        // True while the state card or the city card is on screen (they sit where the road choice and quiz go)
        private bool BigCardOnScreen()
        {
            return stateCardTimer > 0f || cityCardTimer > 0f;
        }

        // Starts the normal slide-out of the state and city cards now (cards already leaving are left alone)
        private void HurryBigCardsAway()
        {
            if (stateCardTimer > StateCardSlideTime) stateCardTimer = StateCardSlideTime;
            if (cityCardTimer > CityCardSlideTime) cityCardTimer = CityCardSlideTime;
        }

        // A colour with a different transparency
        private static Color WithAlpha(Color color, float alpha)
        {
            return new Color(color.r, color.g, color.b, alpha);
        }

        // Fades the banner in, holds it, then fades it out
        private void UpdateTownToast()
        {
            if (toastGroup == null) return;
            if (toastTimer <= 0f)
            {
                if (toastGroup.gameObject.activeSelf) toastGroup.gameObject.SetActive(false);
                return;
            }

            // Paused: hold the banner as it is
            GameManager game = GameManager.Instance;
            if (game != null && game.State == GameState.Paused) return;

            toastTimer -= Time.unscaledDeltaTime;
            if (!toastGroup.gameObject.activeSelf) toastGroup.gameObject.SetActive(true);

            float shown = ToastDuration - toastTimer; // seconds since it appeared
            float fadeIn = Mathf.Clamp01(shown / ToastFadeTime);
            float fadeOut = Mathf.Clamp01(toastTimer / ToastFadeTime);
            toastGroup.alpha = Mathf.Min(fadeIn, fadeOut);

            // A small "pop" when it appears
            float scale = 0.9f + 0.1f * Mathf.SmoothStep(0f, 1f, fadeIn);
            toastGroup.transform.localScale = new Vector3(scale, scale, 1f);
        }

        // Hides the banner, the city card and the split panel at once (game over)
        private void HideTownToast()
        {
            toastTimer = 0f;
            cityCardTimer = 0f;
            bannerWaiting = false;
            if (cityCardGroup != null) cityCardGroup.gameObject.SetActive(false);
            if (toastGroup != null) toastGroup.gameObject.SetActive(false);
            HideFamousCard();
            if (forkPrompt != null) forkPrompt.SetActive(false);
        }

        // ------------------------------------------------------------------
        // Texts
        // ------------------------------------------------------------------

        // The starting city: the JourneyManager's while playing, or the saved one (editor preview)
        private static CityData CurrentStartCity()
        {
            JourneyManager journey = JourneyManager.Instance;
            if (journey != null) return journey.StartCity;
            NetworkDatabase database = NetworkDatabase.Load();
            return database != null ? (database.City(JourneyManager.SavedStartCityId) ?? database.cities[0]) : null;
        }

        // Picks the letter size that keeps the city name on one line inside its box:
        // full size for short names, smaller (down to CityNameMinFont) for long ones like "CHHATRAPATI SAMBHAJINAGAR"
        private void FitCityName()
        {
            float available = CityNameWidth - 2f * CityNamePadding;
            cityNameText.fontSize = CityNameMaxFont;
            float fullWidth = cityNameText.preferredWidth; // the name's width on one line at full size
            if (fullWidth <= available || fullWidth <= 0f) return;
            int fitted = Mathf.FloorToInt(CityNameMaxFont * available / fullWidth);
            cityNameText.fontSize = Mathf.Clamp(fitted, CityNameMinFont, CityNameMaxFont);
        }

        // Shows the chosen starting city and where its roads go
        private void RefreshCitySelector()
        {
            CityData city = CurrentStartCity();
            NetworkDatabase database = NetworkDatabase.Load();
            cityNameText.text = city != null ? city.name.ToUpperInvariant() + "  ▼" : "NO MAP DATA";
            FitCityName();
            cityDescriptionText.text = city != null && database != null ? CityDescription(database, city) : "";
            RefreshCityList();

            if (routeMap != null) routeMap.Show(JourneyManager.Instance);
            RefreshProgressLabels();
            RefreshBestLabels();
        }

        // Updates the city names under the two ends of the progress bar
        private void RefreshProgressLabels()
        {
            if (progressStartText == null) return; // HUD not built yet
            JourneyManager journey = JourneyManager.Instance;
            if (journey != null && journey.CurrentLeg != null)
            {
                progressStartText.text = journey.CurrentLeg.from.name.ToUpperInvariant();
                progressEndText.text = journey.CurrentLeg.to.name.ToUpperInvariant();
            }
            else
            {
                CityData city = CurrentStartCity();
                progressStartText.text = city != null ? city.name.ToUpperInvariant() : "";
                progressEndText.text = "?";
            }
        }

        // "Gujarat  ·  roads to Jaipur, Mumbai and Indore"
        private static string CityDescription(NetworkDatabase database, CityData city)
        {
            List<string> names = new List<string>();
            foreach (RoadData road in database.RoadsAt(city.id))
            {
                CityData other = database.City(road.from == city.id ? road.to : road.from);
                if (other != null) names.Add(other.name);
            }
            string roads = names.Count switch
            {
                0 => "",
                1 => names[0],
                _ => string.Join(", ", names.GetRange(0, names.Count - 1)) + " and " + names[names.Count - 1]
            };
            return city.state + (roads.Length > 0 ? "  ·  roads to " + roads : "");
        }

        // The best from the current starting city in the current mode
        //   shortForm - "BEST 730 km" (HUD corner) instead of "BEST: GWALIOR, 730 km"
        private static string JourneyBestText(bool shortForm)
        {
            JourneyManager journey = JourneyManager.Instance;
            int bestKm = journey != null ? journey.BestKm : 0;
            if (bestKm <= 0) return shortForm ? "none yet" : "NO BEST YET";
            if (shortForm) return bestKm.ToString("N0") + " km";

            // e.g. "BEST TRIP: AHMEDABAD → GWALIOR · 730 km" (from any starting city)
            string from = journey.BestFrom ?? "";
            string to = journey.BestPlace ?? "";
            string route = from.Length > 0 && to.Length > 0 && !string.Equals(from, to, System.StringComparison.OrdinalIgnoreCase)
                ? from.ToUpperInvariant() + " → " + to.ToUpperInvariant() + "  ·  "
                : to.Length > 0 ? to.ToUpperInvariant() + "  ·  " : "";
            return "BEST TRIP: " + route + bestKm.ToString("N0") + " km";
        }

        // The credit the map data licence asks for
        private static string MapCreditText()
        {
            NetworkDatabase database = NetworkDatabase.Load();
            string source = database != null && !string.IsNullOrEmpty(database.source) ? database.source : "(c) OpenStreetMap contributors";
            return "Map data " + source.Replace("(c)", "©");
        }

        // Fills in the game over card: where the runner got to, the trip, the best, and the continue offer
        private void FillGameOverTexts(GameManager game)
        {
            // A trip the player ended is a happy summary; only a real crash says "CRASHED!"
            gameOverTitleText.text = game.TripEnded ? "TRIP COMPLETE!" : "CRASHED!";
            gameOverTitleText.color = game.TripEnded ? Success : Danger;
            RefreshContinueButtons(game);
            RefreshTripQuizButton(); // the quiz about this trip, when it taught enough

            JourneyManager journey = JourneyManager.Instance;
            if (journey == null || !journey.HasNetwork)
            {
                // No network file: the old meters display
                gameOverDistanceText.text = Mathf.FloorToInt(game.Distance).ToString("N0") + " m";
                gameOverDetailText.text = PointsSummary(game).TrimStart(' ', '·');
                gameOverTripText.text = "";
                gameOverBestText.text = "";
                newBestBadge.SetActive(false);
                return;
            }

            TownData town = journey.LastReached;
            int km = Mathf.FloorToInt(journey.KmTravelled);
            gameOverDistanceText.text = town != null ? town.name.ToUpperInvariant() : km + " km";
            FitOneLine(gameOverDistanceText, 104, 36); // the big "YOU REACHED" name stays on one line
            string state = town != null && !string.IsNullOrEmpty(town.state) ? town.state + "  ·  " : "";
            gameOverDetailText.text = state + km.ToString("N0") + " km travelled" + PointsSummary(game);
            gameOverTripText.text = TripText(journey);
            gameOverBestText.text = BestLabel();
            FitOneLine(gameOverBestText, 34, 18);
            newBestBadge.SetActive(journey.IsNewBest);
        }

        // The big cities of the trip, e.g. "Ahmedabad → Mumbai → (Pune)"; the city still ahead is in brackets
        private static string TripText(JourneyManager journey)
        {
            List<string> names = new List<string>();
            foreach (CityData city in journey.CitiesVisited) names.Add(city.name);
            if (journey.CurrentLeg != null && names[names.Count - 1] != journey.CurrentLeg.to.name)
            {
                names.Add("(" + journey.CurrentLeg.to.name + ")");
            }
            return string.Join(" → ", names);
        }

        // ------------------------------------------------------------------
        // Building
        // ------------------------------------------------------------------

        // The starting city selector: "←  AHMEDABAD  →", and a line about the city's roads under it
        private void BuildCitySelector(RectTransform panel)
        {
            float halfName = CityNameWidth * 0.5f;
            float arrowCenter = halfName + CitySelectorGap + CityArrowSize * 0.5f;

            // The city name is a button: tapping it opens the dropdown list of cities
            Button nameButton = CreateButton("StartCity", panel, "", Warning, 46);
            Image nameBox = nameButton.GetComponent<Image>();
            SetAnchors(nameBox.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-halfName, CitySelectorBottom), new Vector2(halfName, CitySelectorBottom + CityArrowSize));
            nameButton.onClick.AddListener(OpenCityList);
            cityNameText = nameButton.GetComponentInChildren<Text>();
            cityNameText.color = Dark;
            SetAnchors(cityNameText.rectTransform, Vector2.zero, Vector2.one, new Vector2(CityNamePadding, 0f), new Vector2(-CityNamePadding, 0f));
            // Always one line: a long name is shrunk to fit (see FitCityName) instead of breaking onto a second line
            cityNameText.resizeTextForBestFit = false;
            cityNameText.horizontalOverflow = HorizontalWrapMode.Overflow;
            cityNameText.fontSize = CityNameMaxFont;
            Shadow shadow = cityNameText.GetComponent<Shadow>();
            if (shadow != null) shadow.enabled = false; // dark text on yellow needs no shadow

            foreach (int direction in new[] { -1, 1 })
            {
                int step = direction; // a copy for the click handler below
                Button arrow = CreateButton(direction < 0 ? "PreviousCity" : "NextCity", panel, direction < 0 ? "←" : "→",
                    new Color(Dark.r, Dark.g, Dark.b, 0.85f), 52);
                float x = direction * arrowCenter;
                SetAnchors((RectTransform)arrow.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(x - CityArrowSize * 0.5f, CitySelectorBottom), new Vector2(x + CityArrowSize * 0.5f, CitySelectorBottom + CityArrowSize));
                arrow.onClick.AddListener(() => StepStartCity(step));
            }

            cityDescriptionText = CreateText("CityDescription", panel, "", 27, FontStyle.Bold, TextAnchor.MiddleCenter, Warning);
            SetAnchors(cityDescriptionText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(40f, 338f), new Vector2(-40f, 386f));

            BuildCityListPanel(panel);
        }

        // The dropdown: a dim full-screen background (tap it to close) and a card for the city rows.
        // The rows themselves are added the first time the list opens (the map data is loaded by then).
        private void BuildCityListPanel(RectTransform panel)
        {
            cityListPanel = CreateRect("CityList", panel, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // Tapping anywhere outside the card closes the list (the background also stops the tap starting the run)
            Button background = CreateButton("Background", cityListPanel, "", new Color(0f, 0f, 0f, 0.6f), 10);
            SetAnchors((RectTransform)background.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            background.GetComponent<Image>().sprite = null; // square corners: covers the whole screen
            background.onClick.AddListener(CloseCityList);

            Image card = CreateImage("Card", cityListPanel, Surface, true);
            card.raycastTarget = true; // taps on the card itself must not close the list
            cityListCard = card.rectTransform;

            cityListPanel.gameObject.SetActive(false);
        }

        // Adds one row per starting city to the dropdown card, and sizes the card to fit them
        private void BuildCityRows(List<CityData> cities)
        {
            // A to Z, so a child can find their city (the list fills the left column first, then the right)
            cities = new List<CityData>(cities);
            cities.Sort((a, b) => string.Compare(a.name, b.name, System.StringComparison.OrdinalIgnoreCase));

            bool twoColumns = cities.Count > MaxSingleColumnCities;
            int columns = twoColumns ? 2 : 1;
            int rowsPerColumn = (cities.Count + columns - 1) / columns;
            float listWidth = twoColumns ? TwoColumnListWidth : CityListWidth;
            float rowWidth = (listWidth - CityListPadding * 2f - CityColumnGap * (columns - 1)) / columns;

            // Rows are as tall as usual, or shorter to fit the whole list on the card - but never too small to
            // tap: then the card stays at its tallest and the list scrolls
            float roomForRows = MaxCityListHeight - CityListTitleHeight - CityListPadding;
            float rowHeight = Mathf.Clamp((roomForRows + CityRowGap) / rowsPerColumn - CityRowGap, MinCityRowHeight, CityRowHeight);
            float rowsHeight = rowsPerColumn * rowHeight + (rowsPerColumn - 1) * CityRowGap;
            float cardHeight = Mathf.Min(CityListTitleHeight + rowsHeight + CityListPadding, MaxCityListHeight);
            float halfWidth = listWidth * 0.5f;
            SetAnchors(cityListCard, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(-halfWidth, -CityListTopGap - cardHeight), new Vector2(halfWidth, -CityListTopGap));

            // The rows live in a scrolling area under the title (it only moves when the list is longer than the card)
            RectTransform viewport = CreateRect("Rows", cityListCard, Vector2.zero, Vector2.one,
                new Vector2(0f, CityListPadding * 0.5f), new Vector2(0f, -CityListTitleHeight));
            cityListContent = BuildPageScroller(viewport);
            cityListContent.sizeDelta = new Vector2(0f, rowsHeight + CityListPadding * 0.5f);
            cityListRowStep = rowHeight + CityRowGap;
            cityListRowsPerColumn = rowsPerColumn;

            Text title = CreateText("Title", cityListCard, "WHERE DO YOU START?", 44, FontStyle.Bold, TextAnchor.MiddleCenter, Dark);
            SetAnchors(title.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -CityListTitleHeight), Vector2.zero);
            Shadow titleShadow = title.GetComponent<Shadow>();
            if (titleShadow != null) titleShadow.enabled = false; // dark text on a light card needs no shadow

            for (int i = 0; i < cities.Count; i++)
            {
                CityData city = cities[i]; // a copy for the click handler below
                int column = i / rowsPerColumn;      // the first half of the cities fills the left column
                int rowIndex = i % rowsPerColumn;
                float top = -rowIndex * (rowHeight + CityRowGap); // from the top of the scrolling rows
                float left = CityListPadding + column * (rowWidth + CityColumnGap);

                Button row = CreateButton("City " + city.name, cityListContent, "", Dark, 40);
                SetAnchors((RectTransform)row.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(left, top - rowHeight), new Vector2(left + rowWidth, top));
                row.onClick.AddListener(() => PickCityFromList(city));

                // One column: city name on the left, its state on the right.
                // Two columns: the name on the upper part of the row and the state under it, smaller.
                Text name = row.GetComponentInChildren<Text>();
                name.text = city.name.ToUpperInvariant();
                name.alignment = twoColumns ? TextAnchor.LowerLeft : TextAnchor.MiddleLeft;
                SetAnchors(name.rectTransform, twoColumns ? new Vector2(0f, 0.42f) : Vector2.zero, Vector2.one,
                    new Vector2(30f, 0f), new Vector2(-24f, twoColumns ? -8f : 0f));
                // Always one line: a long name ("CHHATRAPATI SAMBHAJINAGAR") gets a smaller font instead of
                // wrapping onto a second line over the state's name
                name.resizeTextForBestFit = false;
                name.horizontalOverflow = HorizontalWrapMode.Overflow;
                int largest = twoColumns ? 36 : 40;
                int fitting = Mathf.FloorToInt((rowWidth - CityNameSidePadding) / (CityNameCharWidthShare * Mathf.Max(1, name.text.Length)));
                name.fontSize = Mathf.Clamp(fitting, MinCityNameFontSize, largest);

                Text state = CreateText("State", row.transform, city.state, twoColumns ? 24 : 28, FontStyle.Normal,
                    twoColumns ? TextAnchor.UpperLeft : TextAnchor.MiddleRight, Muted);
                SetAnchors(state.rectTransform, Vector2.zero, twoColumns ? new Vector2(1f, 0.42f) : Vector2.one,
                    new Vector2(30f, twoColumns ? 6f : 0f), new Vector2(-24f, 0f));
                state.resizeTextForBestFit = true; // shorter rows: the state line shrinks to fit
                state.resizeTextMinSize = 16;
                state.resizeTextMaxSize = twoColumns ? 24 : 28;

                cityRowBoxes.Add(row.GetComponent<Image>());
                cityRowNames.Add(name);
                cityRowStates.Add(state);
                cityRowCities.Add(city);
            }
        }

        // Next town line, progress bar, split panel, mini-map and the banner
        private void BuildJourneyHud(RectTransform hud)
        {
            nextTownText = CreateText("NextTown", hud, "", 34, FontStyle.Bold, TextAnchor.MiddleCenter, Surface);
            SetAnchors(nextTownText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-480f, -225f), new Vector2(480f, -172f));
            // Long names like "PANDIT DEEN DAYAL UPADHYAYA NAGAR" shrink to fit instead of running off the screen
            nextTownText.resizeTextForBestFit = true;
            nextTownText.resizeTextMinSize = 20;
            nextTownText.resizeTextMaxSize = 34;

            // Progress bar: a dark track with a yellow fill that grows from one city to the next
            float half = ProgressBarWidth * 0.5f;
            Image track = CreateImage("ProgressTrack", hud, new Color(0f, 0f, 0f, 0.45f), true);
            SetAnchors(track.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-half, -252f), new Vector2(half, -236f));
            Image fill = CreateImage("ProgressFill", track.rectTransform, Warning, true);
            progressFill = fill.rectTransform;
            SetAnchors(progressFill, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, Vector2.zero);

            // The city the road started in under the left end, the city it goes to under the right end
            progressStartText = CreateText("ProgressStart", hud, "", 22, FontStyle.Bold, TextAnchor.UpperLeft, Muted);
            SetAnchors(progressStartText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-half, -292f), new Vector2(0f, -258f));
            progressEndText = CreateText("ProgressEnd", hud, "", 22, FontStyle.Bold, TextAnchor.UpperRight, Muted);
            SetAnchors(progressEndText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -292f), new Vector2(half, -258f));

            BuildForkPrompt(hud);
            BuildMiniMap(hud);
            BuildTownToast(hud);
            BuildCityCard(hud);
            BuildFamousCard(hud);
            RefreshProgressLabels();
        }

        // The "choose your road" panel: two halves, one per road, with a hint line above
        private void BuildForkPrompt(RectTransform hud)
        {
            RectTransform rect = CreateRect("ForkPrompt", hud, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(-ForkPromptHalfWidth, -ForkPromptTop - ForkPromptHeight), new Vector2(ForkPromptHalfWidth, -ForkPromptTop));
            forkPrompt = rect.gameObject;

            forkHintText = CreateText("Hint", rect, "CHOOSE YOUR ROAD", 34, FontStyle.Bold, TextAnchor.MiddleCenter, Surface);
            SetAnchors(forkHintText.rectTransform, new Vector2(0f, 0.62f), Vector2.one, Vector2.zero, Vector2.zero);

            const float gap = 8f; // space between the two halves (UI pixels)
            forkLeftBox = CreateImage("Left", rect, Dark, true);
            SetAnchors(forkLeftBox.rectTransform, Vector2.zero, new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(-gap, 0f));
            forkLeftText = CreateText("Label", forkLeftBox.rectTransform, "", 40, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            SetAnchors(forkLeftText.rectTransform, Vector2.zero, Vector2.one, new Vector2(10f, 0f), new Vector2(-10f, 0f));
            forkLeftText.resizeTextForBestFit = true;
            forkLeftText.resizeTextMinSize = 22;
            forkLeftText.resizeTextMaxSize = 40;

            forkRightBox = CreateImage("Right", rect, Dark, true);
            SetAnchors(forkRightBox.rectTransform, new Vector2(0.5f, 0f), new Vector2(1f, 0.62f), new Vector2(gap, 0f), Vector2.zero);
            forkRightText = CreateText("Label", forkRightBox.rectTransform, "", 40, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            SetAnchors(forkRightText.rectTransform, Vector2.zero, Vector2.one, new Vector2(10f, 0f), new Vector2(-10f, 0f));
            forkRightText.resizeTextForBestFit = true;

            // Tapping a road's name moves the runner to that side (as well as swiping)
            AddForkTap(forkLeftBox, 0);
            AddForkTap(forkRightBox, StreetLayout.LaneCount - 1);
            forkRightText.resizeTextMinSize = 22;
            forkRightText.resizeTextMaxSize = 40;

            forkPrompt.SetActive(false);
        }

        // The mini-map of India's highways in the bottom-left corner, with the heading above it
        private void BuildMiniMap(RectTransform hud)
        {
            // A see-through dark card behind the map so the lines are readable over the scenery
            Image card = CreateImage("MiniMapCard", hud, new Color(Dark.r, Dark.g, Dark.b, 0.72f), true);
            SetAnchors(card.rectTransform, Vector2.zero, Vector2.zero,
                new Vector2(MiniMapMargin, MiniMapBottom), new Vector2(MiniMapMargin + MiniMapSize, MiniMapBottom + MiniMapSize));
            card.gameObject.AddComponent<RectMask2D>(); // the zoomed map and its names never spill outside the card

            // Tapping the mini-map opens the big map of every road covered (taps on it never move the runner)
            card.raycastTarget = true;
            Button openMap = card.gameObject.AddComponent<Button>();
            openMap.transition = Selectable.Transition.None;
            openMap.onClick.AddListener(() =>
            {
                GameAudio.Play(Sfx.Click);
                OpenMapPopup();
            });

            RectTransform mapRect = CreateRect("RouteMap", card.rectTransform, Vector2.zero, Vector2.one, new Vector2(6f, 6f), new Vector2(-6f, -6f));
            // The renderer is added first on purpose: the clipping mask on the card talks to it straight away
            if (mapRect.GetComponent<CanvasRenderer>() == null) mapRect.gameObject.AddComponent<CanvasRenderer>();
            routeMap = mapRect.gameObject.AddComponent<RouteMapGraphic>();
            routeMap.raycastTarget = false; // never catch swipes meant for the runner
            routeMap.LabelFont = font;      // city names use the game's font

            // A small "N ↑" in the top-right corner of the card: north is up
            Text north = CreateText("North", card.rectTransform, "N ↑", 20, FontStyle.Bold, TextAnchor.UpperRight, Muted);
            SetAnchors(north.rectTransform, Vector2.zero, Vector2.one, new Vector2(8f, 8f), new Vector2(-10f, -6f));

            // A small hint that the map can be opened
            Text tapHint = CreateText("TapHint", card.rectTransform, "TAP TO OPEN", 18, FontStyle.Bold, TextAnchor.LowerRight, Muted);
            SetAnchors(tapHint.rectTransform, Vector2.zero, Vector2.one, new Vector2(8f, 6f), new Vector2(-10f, -8f));

            headingText = CreateText("Heading", hud, "", 24, FontStyle.Bold, TextAnchor.LowerLeft, Surface);
            SetAnchors(headingText.rectTransform, Vector2.zero, Vector2.zero,
                new Vector2(MiniMapMargin + 4f, MiniMapBottom + MiniMapSize + 6f),
                new Vector2(MiniMapMargin + MiniMapSize * 2f, MiniMapBottom + MiniMapSize + 6f + HeadingHeight));
            headingText.horizontalOverflow = HorizontalWrapMode.Overflow;

            routeMap.Show(JourneyManager.Instance);
        }

        // Editor preview only: the start screen with the city dropdown open
        public void PreviewCityList()
        {
            OpenCityList();
            Canvas.ForceUpdateCanvases();
        }

        // Editor preview only: the running HUD with the big city card (and its fact) fully shown, and a "SPEED RUSH!" pop
        public void PreviewCityCard()
        {
            CloseCityList();
            ShowOnly(null);
            hudRoot.SetActive(true);
            ShowCityCard(new TownData { name = "Jaipur", state = "Rajasthan", isCity = true }, false);
            cityCardGroup.gameObject.SetActive(true);
            cityCardGroup.alpha = 1f;
            cityCardRect.anchoredPosition = new Vector2(0f, -CityCardTop);
            ShowPop("SPEED RUSH!", Warning, RushPopSeconds);
            pointPopText.rectTransform.anchoredPosition = new Vector2(0f, PointPopStartY + PointPopRise * 0.3f);
            Canvas.ForceUpdateCanvases();
        }

        // The big city card: blue, white-edged, "WELCOME TO" over the city name and its state (hidden until needed)
        private void BuildCityCard(RectTransform hud)
        {
            Image background = CreateImage("CityCard", hud, WithAlpha(Primary, 0.94f), true);
            cityCardRect = background.rectTransform;
            cityCardRect.anchorMin = new Vector2(0.5f, 1f);
            cityCardRect.anchorMax = new Vector2(0.5f, 1f);
            cityCardRect.pivot = new Vector2(0.5f, 1f); // positioned by its top edge
            cityCardRect.sizeDelta = new Vector2(CityCardHalfWidth * 2f, CityCardHeight);
            cityCardRect.anchoredPosition = new Vector2(0f, -CityCardTop);

            Outline edge = background.gameObject.AddComponent<Outline>(); // white edge stands out over sky and buildings
            edge.effectColor = new Color(1f, 1f, 1f, 0.9f);
            edge.effectDistance = new Vector2(4f, -4f);

            cityCardGroup = background.gameObject.AddComponent<CanvasGroup>();
            cityCardGroup.blocksRaycasts = false; // never catch taps meant for the game

            Text welcome = CreateText("Welcome", cityCardRect, "WELCOME TO", 32, FontStyle.Bold, TextAnchor.MiddleCenter, Warning);
            SetAnchors(welcome.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(20f, -58f), new Vector2(-20f, -14f));

            cityCardName = CreateText("CityName", cityCardRect, "", 96, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            SetAnchors(cityCardName.rectTransform, new Vector2(0f, 0f), Vector2.one, new Vector2(24f, 194f), new Vector2(-24f, -56f));
            cityCardName.resizeTextForBestFit = true; // "VISAKHAPATNAM" is long
            cityCardName.resizeTextMinSize = 50;
            cityCardName.resizeTextMaxSize = 96;

            cityCardSubtitle = CreateText("State", cityCardRect, "", 34, FontStyle.Bold, TextAnchor.MiddleCenter, Surface);
            SetAnchors(cityCardSubtitle.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(20f, 146f), new Vector2(-20f, 194f));

            // The city's fact, on up to two lines
            cityCardFact = CreateText("Fact", cityCardRect, "", 30, FontStyle.Italic, TextAnchor.MiddleCenter, Color.white);
            SetAnchors(cityCardFact.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(34f, 62f), new Vector2(-34f, 146f));
            cityCardFact.resizeTextForBestFit = true;
            cityCardFact.resizeTextMinSize = 20;
            cityCardFact.resizeTextMaxSize = 30;

            // What the city is famous for, in yellow at the bottom of the card
            cityCardFamous = CreateText("Famous", cityCardRect, "", 28, FontStyle.Normal, TextAnchor.MiddleCenter, Warning);
            SetAnchors(cityCardFamous.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(30f, 16f), new Vector2(-30f, 60f));
            cityCardFamous.supportRichText = true;
            cityCardFamous.resizeTextForBestFit = true;
            cityCardFamous.resizeTextMinSize = 18;
            cityCardFamous.resizeTextMaxSize = 28;
            AddSwipeHandle(cityCardRect);

            cityCardGroup.gameObject.SetActive(false);
        }

        // The banner shown when a town is passed or a road is taken (hidden until then)
        private void BuildTownToast(RectTransform hud)
        {
            toastBackground = CreateImage("TownBanner", hud, Dark, true);
            RectTransform rect = toastBackground.rectTransform;
            SetAnchors(rect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(-440f, -ToastTop - ToastHeight), new Vector2(440f, -ToastTop));
            toastGroup = toastBackground.gameObject.AddComponent<CanvasGroup>();
            toastGroup.blocksRaycasts = false; // never catch taps meant for the game

            toastTitle = CreateText("Town", rect, "", 50, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            SetAnchors(toastTitle.rectTransform, new Vector2(0f, 0.38f), Vector2.one, new Vector2(20f, 0f), new Vector2(-20f, -6f));
            toastTitle.resizeTextForBestFit = true;
            toastTitle.resizeTextMinSize = 30;
            toastTitle.resizeTextMaxSize = 50;

            toastSubtitle = CreateText("Subtitle", rect, "", 28, FontStyle.Normal, TextAnchor.MiddleCenter, Surface);
            SetAnchors(toastSubtitle.rectTransform, Vector2.zero, new Vector2(1f, 0.42f), new Vector2(20f, 6f), new Vector2(-20f, 0f));

            toastGroup.gameObject.SetActive(false);
        }
    }
}
