using InfiniteRoad.Audio;
using InfiniteRoad.Core;
using InfiniteRoad.Input;
using InfiniteRoad.Journey;
using InfiniteRoad.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace InfiniteRoad.UI
{
    // GameUI builds and runs the whole user interface in code:
    //  - HUD: distance counter, best distance and a pause button
    //  - Start screen: game title, Easy / Normal / Hard selector, how to play, "tap to run"
    //  - Pause screen
    //  - Crash screen: place reached, best, "new best!" badge, CONTINUE (watch an ad) and START AGAIN
    // Building the UI in code keeps the scene simple and makes every screen look consistent.
    // It works for both portrait phones and landscape PCs.
    // (This is a "partial" class: the journey parts - starting city, next town, road splits, mini-map,
    //  town pop-ups - live in GameUI.Journey.cs, and the continue/ad parts in GameUI.Continue.cs,
    //  to keep each file a readable size.)
    public partial class GameUI : MonoBehaviour
    {
        [Tooltip("Reads taps and keys (tap to start, Esc to pause...).")]
        [SerializeField] private PlayerInputReader input;

        [Tooltip("Seconds to wait after a crash before showing the game over screen.")]
        [SerializeField] private float gameOverDelay = 1.1f;

        // ---------- Colours (Material Design palette) ----------
        private static readonly Color Primary = Hex(0x1A73E8);   // Google Blue: main buttons
        private static readonly Color Success = Hex(0x34A853);   // Google Green: new best badge
        private static readonly Color Warning = Hex(0xFBBC04);   // Google Yellow: highlights
        private static readonly Color Danger = Hex(0xEA4335);    // Google Red: crash title
        private static readonly Color Dark = Hex(0x202124);      // near black: panels
        private static readonly Color Surface = Hex(0xF8F9FA);   // off-white: text
        private static readonly Color Muted = Hex(0xBDC1C6);     // light grey: secondary text

        // Size of the design canvas. UI scales to fit any real screen.
        private static readonly Vector2 ReferenceResolution = new Vector2(1080f, 1920f);

        // ---------- UI pieces we update while playing ----------
        private Font font;                       // the font used for all text
        private Sprite roundedSprite;            // a rounded-rectangle image used for panels and buttons
        private GameObject hudRoot;              // the in-game counters
        private GameObject startPanel;           // the start screen
        private GameObject pausePanel;           // the pause screen
        private GameObject gameOverPanel;        // the game over screen
        private Text distanceText;               // big distance counter
        private Text bestText;                   // best distance in the HUD
        private Text tapToRunText;               // the label of the TAP TO RUN button
        private RectTransform tapToRunButton;    // the TAP TO RUN button (the only way to start a run by touch)
        private Text gameOverDistanceText;       // distance on the game over screen
        private Text gameOverBestText;           // best on the game over screen
        private GameObject newBestBadge;         // "NEW BEST!" badge
        private CanvasGroup gameOverGroup;       // used to fade the game over screen in

        // Time when the game over screen may appear (real time, unaffected by slow motion)
        private float gameOverShowTime = -1f;

        // ---------- Lane alerts for sudden obstacles ----------
        // Horizontal distance between the three alert badges (UI pixels), so each sits above its lane
        private const float LaneAlertSpacing = 240f;

        // Size of one alert badge (UI pixels)
        private const float LaneAlertSize = 130f;

        // How far down from the top of the screen the badges sit (UI pixels, below the distance counter)
        private const float LaneAlertTop = 430f; // below the town banner, so both can show at once

        // How fast the badges pulse (pulses per second) and how much they grow
        private const float LaneAlertPulseSpeed = 5f;
        private const float LaneAlertPulseScale = 0.12f;

        // One badge per lane (left, middle, right)
        private readonly RectTransform[] laneAlerts = new RectTransform[3];

        // Seconds each lane's badge stays visible (0 = hidden)
        private readonly float[] laneAlertTimers = new float[3];

        // Explorer mode's colour: a warm orange (Google Yellow, darker, so white text stays readable)
        private static readonly Color ExplorerColor = Hex(0xE37400);

        // The line on the start screen that says what the game is about (there is only one way to play now)
        // The TAP TO RUN button: size (UI pixels) and how much it gently grows and shrinks to invite a tap
        private const float TapToRunWidth = 640f;
        private const float TapToRunHeight = 130f;
        private const float TapToRunPulse = 0.04f;

        private Canvas canvas;                                                 // the canvas everything is drawn on
        private Text startBestText;                                            // best distance on the start screen
        private RectTransform startContent;                                    // box holding all start screen items
        private RectTransform startShade;                                      // dark shade behind the start screen items
        private int startLayoutLandscape = -1;                                 // layout in use: 1 wide, 0 tall, -1 not set yet

        // Height of the shade at the bottom of a tall screen (UI pixels)
        private const float PortraitShadeHeight = 850f;

        // Start runs once; build the UI and hook up events
        private void Start()
        {
            EnsureEventSystem();
            BuildEverything();
            BuildSplash(); // the app opens on its own icon and name, which then fade away

            if (input != null)
            {
                input.Confirmed += OnConfirm;
                input.PauseRequested += OnPauseRequested;
                input.CommandIssued += OnCommand;
            }

            GameManager game = GameManager.Instance;
            if (game != null)
            {
                game.StateChanged += OnStateChanged;
                game.RushStarted += OnRushStarted;
            }

            // An upward swipe that starts on a notification card closes the card instead of jumping
            PlayerInputReader.SwipeUpCatcher = TryCloseNotificationAt;

            // Sudden obstacles tell us when to flash a lane alert
            SuddenObstacle.WarningRaised += OnSuddenWarning;

            // Towns passed and route changes
            SubscribeJourney();

            // Points for jumping over and sliding under obstacles
            if (game != null) game.PointScored += OnPointScored;

            // Coins, shields and the shop (also dresses the runner in the look chosen in the shop)
            SubscribeShop();
            SubscribeSound(); // the SOUND / VOICE switches refresh when changed
            SubscribeExplore(); // river bridges show their name
            SubscribeMissions(); // mission progress and "MISSION COMPLETE!" banners
            SubscribeTreasures(); // treasures caught on the road
            SubscribeBadges(); // animals spotted, nights reached, badges earned

            Speech.Prepare(); // the phone's voice takes a moment to wake up: start it now, before the first card

            ShowOnly(startPanel);
            hudRoot.SetActive(false);
        }

        // OnDestroy: stop listening to events
        private void OnDestroy()
        {
            if (input != null)
            {
                input.Confirmed -= OnConfirm;
                input.PauseRequested -= OnPauseRequested;
                input.CommandIssued -= OnCommand;
            }
            GameManager game = GameManager.Instance;
            if (game != null)
            {
                game.StateChanged -= OnStateChanged;
                game.RushStarted -= OnRushStarted;
            }
            if (PlayerInputReader.SwipeUpCatcher == (System.Func<Vector2, bool>)TryCloseNotificationAt) PlayerInputReader.SwipeUpCatcher = null;
            SuddenObstacle.WarningRaised -= OnSuddenWarning;
            UnsubscribeJourney();
            if (game != null) game.PointScored -= OnPointScored;
            UnsubscribeShop();
            UnsubscribeSound();
            UnsubscribeExplore();
            UnsubscribeMissions();
            UnsubscribeTreasures();
            UnsubscribeBadges();
            Speech.Stop();
        }

        // Update runs every frame: refresh counters and small animations
        private void Update()
        {
            UpdateSplash();
            UpdateMapPopup();
            GameManager game = GameManager.Instance;
            if (game == null) return;

            // Distance, next town, route progress, lane alerts and town pop-ups
            if (hudRoot.activeSelf)
            {
                UpdateJourneyHud(game);
                UpdateLaneAlerts(game.State == GameState.Running);
            }
            UpdateTownToast();
            UpdateCityCard();
            UpdateFamousPlaces(game);
            UpdateCityHighlights(game);
            UpdateExplore(game, JourneyManager.Instance);
            UpdatePointPop();
            UpdateShopHud(game);
            UpdateAd();
            UpdateBadgeCounters(game);

            // Make "tap to run" gently pulse
            if (startPanel.activeSelf)
            {
                // Re-arrange if the window or phone was turned between wide and tall
                ApplyStartLayout(Screen.width > Screen.height);

                float pulse = 1f + TapToRunPulse * Mathf.Sin(Time.unscaledTime * 3.2f);
                tapToRunButton.localScale = new Vector3(pulse, pulse, 1f);
            }

            // Show the game over screen after a short delay, then fade it in
            // (not while the ad for a continue is playing)
            if (game.State == GameState.GameOver && !AdShowing && gameOverShowTime > 0f && Time.unscaledTime >= gameOverShowTime)
            {
                if (!gameOverPanel.activeSelf) ShowGameOver(game);
                gameOverGroup.alpha = Mathf.MoveTowards(gameOverGroup.alpha, 1f, Time.unscaledDeltaTime * 4f);
            }
        }

        // ------------------------------------------------------------------
        // Reacting to the game
        // ------------------------------------------------------------------

        // Called when the game state changes
        private void OnStateChanged(GameState oldState, GameState newState)
        {
            switch (newState)
            {
                case GameState.Running:
                    ShowOnly(null);
                    hudRoot.SetActive(true);
                    if (oldState == GameState.Ready)
                    {
                        OnExploreRunStarted(); // a new run (not a continue or resume)
                        OnBadgeRunStarted();
                    }
                    gameOverShowTime = -1f; // a continued run: no crash screen pending
                    break;
                case GameState.Paused:
                    if (!MapPopupOpen) ShowOnly(pausePanel); // the big route map paused the run: it stays on top instead
                    Speech.Stop(); // quiet while paused
                    break;
                case GameState.GameOver:
                    RecordRoadProgress(null); // remember how far along the road this run got
                    Speech.Stop();
                    ClearLaneAlerts();
                    HideTownToast();
                    hudRoot.SetActive(false);
                    gameOverShowTime = Time.unscaledTime + gameOverDelay;
                    break;
            }
        }

        // A tap or Space/Enter: start, resume, or restart depending on the screen
        private void OnConfirm()
        {
            GameManager game = GameManager.Instance;
            if (game == null) return;

            switch (game.State)
            {
                // On the start screen only the keyboard starts a run here; on a touch screen it is the TAP TO RUN button
                case GameState.Ready: if (input == null || input.ConfirmFromKeyboard) game.StartRun(); break;
                case GameState.Paused: game.Resume(); break;
                case GameState.GameOver:
                    // Only once the crash screen is visible, so a panicked tap does not skip it,
                    // and never while CONTINUE is offered (the player must pick a button)
                    // (and never while the trip quiz is open: its answers are being chosen)
                    if (gameOverPanel.activeSelf && gameOverGroup.alpha > 0.6f && !game.CanContinue && !AdShowing && !TripQuizOpen) game.Restart();
                    break;
            }
        }

        // Arrow keys / swipes. On the start screen left and right step through the starting cities.
        // During a run the runner uses them to change lanes, jump and slide instead.
        private void OnCommand(RunnerCommand command)
        {
            GameManager game = GameManager.Instance;
            if (game == null || game.State != GameState.Ready) return;
            SelectCityByCommand(command);
        }

        // Updates every "best" text (they depend on the route)
        private void RefreshBestLabels()
        {
            startBestText.text = BestLabel();
            FitOneLine(startBestText, 34, 20); // "BEST TRIP: AHMEDABAD → VISAKHAPATNAM · 1,520 km" can be long
            bestText.text = BestLabel(true);
        }

        // Seconds after one Back / Esc press during which another is ignored. On some Android phones the Back
        // button is reported twice, once when pressed and again when released, which used to resume and then
        // pause again straight away.
        private const float BackPressCooldown = 0.6f;

        // When the last Back / Esc press was acted on (real seconds; far in the past at the start)
        private float lastBackPressTime = -10f;

        // Phone Back button, Esc or P. Like Back in any app, it first closes whatever pop-up is open on top
        // (the big map, India pages, missions, shop, city list); only when none is open does it pause or resume.
        private void OnPauseRequested()
        {
            if (Time.unscaledTime - lastBackPressTime < BackPressCooldown) return; // the same press reported twice
            lastBackPressTime = Time.unscaledTime;

            if (CloseTopPopup()) return;

            GameManager game = GameManager.Instance;
            if (game == null) return;
            if (game.State == GameState.Running) game.Pause();
            else if (game.State == GameState.Paused) game.Resume();
        }

        // Closes the pop-up that is on top, if any. Returns true when one was closed.
        private bool CloseTopPopup()
        {
            if (DetailsOpen)
            {
                CloseDetails(); // the details card sits on top of the "My India" book
                return true;
            }
            if (MapPopupOpen)
            {
                CloseMapPopup(); // also resumes the run if opening the map paused it
                return true;
            }
            if (cityListPanel != null && cityListPanel.gameObject.activeSelf)
            {
                CloseCityList();
                return true;
            }
            if (indiaPanel != null && indiaPanel.gameObject.activeSelf)
            {
                CloseIndia();
                return true;
            }
            if (missionsPanel != null && missionsPanel.gameObject.activeSelf)
            {
                CloseMissions();
                return true;
            }
            if (shopPanel != null && shopPanel.gameObject.activeSelf)
            {
                CloseShop();
                return true;
            }
            return false;
        }

        // A sudden obstacle started warning: show the alert above its lane until the runner gets there
        private void OnSuddenWarning(int lane, float secondsUntilArrival)
        {
            if (lane < 0 || lane >= laneAlerts.Length) return; // ignore bad lane numbers instead of crashing
            laneAlertTimers[lane] = Mathf.Max(laneAlertTimers[lane], secondsUntilArrival);
        }

        // Counts down the lane alerts and makes the visible ones pulse.
        // running is false while paused, so the alerts freeze instead of disappearing.
        private void UpdateLaneAlerts(bool running)
        {
            for (int lane = 0; lane < laneAlerts.Length; lane++)
            {
                if (running) laneAlertTimers[lane] = Mathf.Max(0f, laneAlertTimers[lane] - Time.deltaTime);

                bool visible = laneAlertTimers[lane] > 0f;
                if (laneAlerts[lane].gameObject.activeSelf != visible) laneAlerts[lane].gameObject.SetActive(visible);
                if (!visible) continue;

                // A quick heartbeat-style pulse makes the badge hard to miss
                float pulse = 1f + LaneAlertPulseScale * Mathf.Abs(Mathf.Sin(Time.unscaledTime * LaneAlertPulseSpeed));
                laneAlerts[lane].localScale = new Vector3(pulse, pulse, 1f);
            }
        }

        // Hides all lane alerts (a new run or a crash)
        private void ClearLaneAlerts()
        {
            for (int lane = 0; lane < laneAlerts.Length; lane++)
            {
                laneAlertTimers[lane] = 0f;
                laneAlerts[lane].gameObject.SetActive(false);
            }
        }

        // Fills in and shows the game over screen
        private void ShowGameOver(GameManager game)
        {
            FillGameOverTexts(game);
            gameOverGroup.alpha = 0f;
            ShowOnly(gameOverPanel);
        }

        // Shows one panel and hides the others (null hides all of them)
        private void ShowOnly(GameObject panel)
        {
            startPanel.SetActive(panel == startPanel);
            pausePanel.SetActive(panel == pausePanel);
            gameOverPanel.SetActive(panel == gameOverPanel);
            if (adPanel != null && panel != null) adPanel.SetActive(false);
        }

        // ------------------------------------------------------------------
        // Building the UI
        // ------------------------------------------------------------------

        // Loads the font and sprite, builds every screen and shows the saved mode
        private void BuildEverything()
        {
            font = LoadFont();
            roundedSprite = CreateRoundedSprite();
            BuildUI();
            ApplyStartLayout(Screen.width > Screen.height); // arrange for this screen shape straight away
            RefreshBestLabels();
            RefreshCitySelector();
        }

        // Editor preview only: builds the UI showing the start screen, drawn by the given camera
        // (an overlay canvas is not included in camera screenshots, a camera canvas is)
        public void BuildPreview(Camera previewCamera)
        {
            BuildEverything();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = previewCamera;
            canvas.planeDistance = 1f; // just in front of the camera, before any 3D object
            ShowOnly(startPanel);
            hudRoot.SetActive(false);
        }

        // Editor preview only: picks the wide or tall start screen layout before a screenshot
        public void PreviewLayout(bool landscape)
        {
            ApplyStartLayout(landscape);
            Canvas.ForceUpdateCanvases();
        }

        // Wide screens: the start screen becomes a side panel on the left, so the runner is not hidden.
        // Tall screens: it fills the bottom of the screen, below the runner.
        private void ApplyStartLayout(bool landscape)
        {
            int wanted = landscape ? 1 : 0;
            if (wanted == startLayoutLandscape) return; // already arranged this way
            startLayoutLandscape = wanted;

            if (landscape)
            {
                SetAnchors(startContent, Vector2.zero, new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
                SetAnchors(startShade, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); // full-height side panel
            }
            else
            {
                SetAnchors(startContent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                SetAnchors(startShade, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, PortraitShadeHeight));
            }
        }

        // Creates the canvas and every screen
        private void BuildUI()
        {
            // The canvas draws the UI on top of the game and scales it to the screen
            GameObject canvasObject = new GameObject("UI Canvas");
            canvasObject.transform.SetParent(transform, false);
            canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution;
            scaler.matchWidthOrHeight = 0.5f; // balance between width and height for any screen shape
            canvasObject.AddComponent<GraphicRaycaster>(); // lets buttons receive clicks/taps

            RectTransform root = canvasObject.GetComponent<RectTransform>();
            BuildHud(root);
            BuildStartPanel(root);
            BuildPausePanel(root);
            BuildGameOverPanel(root);
            BuildAdPanel(root);
            BuildMapPopup(root); // last, so it covers everything when open
        }

        // In-game counters along the top of the screen
        private void BuildHud(RectTransform root)
        {
            hudRoot = CreateRect("HUD", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;
            RectTransform hud = hudRoot.GetComponent<RectTransform>();

            // Soft dark gradient strip at the top so white text is readable over a bright sky
            Image topShade = CreateImage("TopShade", hud, new Color(0f, 0f, 0f, 0.28f), false);
            SetAnchors(topShade.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -310f), Vector2.zero);

            // Distance counter, top centre ("138 km" on a journey)
            distanceText = CreateText("Distance", hud, "0 km", 84, FontStyle.Bold, TextAnchor.MiddleCenter, Surface);
            SetAnchors(distanceText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-300f, -170f), new Vector2(300f, -55f));

            // Next town and the route progress bar, under the distance
            BuildJourneyHud(hud);

            // Best distance, top right
            bestText = CreateText("Best", hud, BestLabel(true), 36, FontStyle.Bold, TextAnchor.MiddleRight, Warning);
            SetAnchors(bestText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-400f, -175f), new Vector2(-50f, -65f));

            // Pause button, top left
            Button pauseButton = CreateButton("PauseButton", hud, "II", new Color(0f, 0f, 0f, 0.45f), 46);
            SetAnchors((RectTransform)pauseButton.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -170f), new Vector2(150f, -60f));
            pauseButton.onClick.AddListener(() => GameManager.Instance?.Pause());

            BuildLaneAlerts(hud);
            BuildPointsHud(hud);
            BuildCoinsHud(hud);
            BuildStateCard(hud);
            BuildQuizBox(hud);
        }

        // Three red "!" badges, one above each lane, shown when a sudden obstacle is coming in that lane
        private void BuildLaneAlerts(RectTransform hud)
        {
            for (int lane = 0; lane < laneAlerts.Length; lane++)
            {
                // Lane 0 is left, 1 middle, 2 right
                float centerX = (lane - 1) * LaneAlertSpacing;
                float half = LaneAlertSize * 0.5f;

                Image badge = CreateImage("LaneAlert" + lane, hud, Danger, true);
                SetAnchors(badge.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(centerX - half, -LaneAlertTop - LaneAlertSize), new Vector2(centerX + half, -LaneAlertTop));

                // White outline makes the badge stand out over the red van, red lamps or bright sky
                Outline outline = badge.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(1f, 1f, 1f, 0.85f);
                outline.effectDistance = new Vector2(4f, -4f);

                Text mark = CreateText("Mark", badge.rectTransform, "!", 96, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
                SetAnchors(mark.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

                laneAlerts[lane] = badge.rectTransform;
                badge.gameObject.SetActive(false);
            }
        }

        // The start screen
        private void BuildStartPanel(RectTransform root)
        {
            startPanel = CreateRect("StartPanel", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;

            // Everything sits in a "content" box: the full width on tall (phone) screens,
            // the left half on wide (PC) screens so the runner stays visible (see ApplyStartLayout)
            startContent = CreateRect("Content", startPanel.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            RectTransform panel = startContent;

            // Dark shade behind the text so it is readable over the 3D street
            Image shade = CreateImage("Shade", panel, new Color(0f, 0f, 0f, 0.45f), false);
            startShade = shade.rectTransform;

            // Only what matters, from top to bottom: title, tagline, "START FROM" + city picker + its roads,
            // best trip, the TAP TO RUN button, map credit. (Numbers are distances from the bottom of the screen, in UI pixels.)
            Text title = CreateText("Title", panel, "BHARAT DARSHAN", 100, FontStyle.Bold, TextAnchor.MiddleCenter, Surface);
            SetAnchors(title.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(40f, 640f), new Vector2(-40f, 760f));

            Text tagline = CreateText("Tagline", panel, "A journey across India", 34, FontStyle.Normal, TextAnchor.MiddleCenter, Muted);
            SetAnchors(tagline.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(40f, 588f), new Vector2(-40f, 638f));

            Text startFrom = CreateText("StartFrom", panel, "START FROM", 28, FontStyle.Bold, TextAnchor.MiddleCenter, Surface);
            SetAnchors(startFrom.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(40f, 495f), new Vector2(-40f, 540f));

            BuildCitySelector(panel);
            BuildShopButton(startPanel.GetComponent<RectTransform>()); // top-right corner, above the shade
            // SOUND and VOICE switches, top-left corner, one under the other (SOUND level with the SHOP button)
            BuildSoundSwitches(startPanel.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(40f, -170f), true);
            BuildIndiaButton(startPanel.GetComponent<RectTransform>()); // "MY INDIA", under the SHOP button
            BuildMissionsButton(startPanel.GetComponent<RectTransform>()); // "MISSIONS", under MY INDIA

            startBestText = CreateText("StartBest", panel, BestLabel(), 34, FontStyle.Bold, TextAnchor.MiddleCenter, Warning);
            SetAnchors(startBestText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(40f, 255f), new Vector2(-40f, 320f));

            // The big green button: the only way to start a run by touch (taps elsewhere do nothing)
            Button tapToRun = CreateButton("TapToRun", panel, Application.isMobilePlatform ? "TAP TO RUN" : "TAP TO RUN  (OR SPACE)", Success, 52);
            tapToRunButton = (RectTransform)tapToRun.transform;
            SetAnchors(tapToRunButton, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-TapToRunWidth * 0.5f, 95f), new Vector2(TapToRunWidth * 0.5f, 95f + TapToRunHeight));
            tapToRun.onClick.AddListener(() => GameManager.Instance?.StartRun());
            tapToRunText = tapToRun.GetComponentInChildren<Text>();
            tapToRunText.resizeTextForBestFit = true;
            tapToRunText.resizeTextMinSize = 30;
            tapToRunText.resizeTextMaxSize = 52;

            // The map data licence asks for this credit wherever the data is shown
            Text credit = CreateText("MapCredit", panel, MapCreditText(), 22, FontStyle.Normal, TextAnchor.MiddleCenter, Muted);
            SetAnchors(credit.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(40f, 26f), new Vector2(-40f, 62f));
        }

        // The pause screen
        private void BuildPausePanel(RectTransform root)
        {
            pausePanel = CreateRect("PausePanel", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;
            RectTransform panel = pausePanel.GetComponent<RectTransform>();

            Image dim = CreateImage("Dim", panel, new Color(0f, 0f, 0f, 0.55f), false);
            SetAnchors(dim.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            Text title = CreateText("Paused", panel, "PAUSED", 110, FontStyle.Bold, TextAnchor.MiddleCenter, Surface);
            SetAnchors(title.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 60f), new Vector2(0f, 220f));

            Button resume = CreateButton("Resume", panel, "RESUME", Primary, 52);
            SetAnchors((RectTransform)resume.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-260f, -140f), new Vector2(260f, -10f));
            resume.onClick.AddListener(() => GameManager.Instance?.Resume());

            // SOUND and VOICE switches under the resume button
            BuildSoundSwitches(panel, new Vector2(0.5f, 0.5f), new Vector2(-SoundSwitchesRowWidth * 0.5f, -290f), false);

            // END TRIP: with no obstacles a run never ends by itself, so the player finishes it here.
            // It shows the trip summary (how far, which cities) and saves the best distance.
            Button endTrip = CreateButton("EndTrip", panel, "END TRIP", Danger, 44);
            SetAnchors((RectTransform)endTrip.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-220f, -500f), new Vector2(220f, -390f));
            endTrip.onClick.AddListener(() => GameManager.Instance?.EndTrip());
        }

        // The game over screen
        private void BuildGameOverPanel(RectTransform root)
        {
            gameOverPanel = CreateRect("GameOverPanel", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;
            RectTransform panel = gameOverPanel.GetComponent<RectTransform>();
            gameOverGroup = gameOverPanel.AddComponent<CanvasGroup>();

            Image dim = CreateImage("Dim", panel, new Color(0f, 0f, 0f, 0.5f), false);
            SetAnchors(dim.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // Central card
            Image card = CreateImage("Card", panel, new Color(Dark.r, Dark.g, Dark.b, 0.92f), true);
            SetAnchors(card.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-420f, -480f), new Vector2(420f, 480f));
            RectTransform cardRect = card.rectTransform;

            // "CRASHED!" in red
            gameOverTitleText = CreateText("Title", cardRect, "CRASHED!", 84, FontStyle.Bold, TextAnchor.MiddleCenter, Danger);
            SetAnchors(gameOverTitleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -175f), new Vector2(-20f, -50f));
            gameOverTitleText.resizeTextForBestFit = true;
            gameOverTitleText.resizeTextMinSize = 40;
            gameOverTitleText.resizeTextMaxSize = 84;

            Text label = CreateText("YouReached", cardRect, "YOU REACHED", 38, FontStyle.Bold, TextAnchor.MiddleCenter, Muted);
            SetAnchors(label.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -245f), new Vector2(-20f, -185f));

            // The town reached, big (some names are long, so it shrinks to fit)
            gameOverDistanceText = CreateText("Town", cardRect, "NAGPUR", 104, FontStyle.Bold, TextAnchor.MiddleCenter, Surface);
            SetAnchors(gameOverDistanceText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(30f, -380f), new Vector2(-30f, -245f));
            gameOverDistanceText.resizeTextForBestFit = true;
            gameOverDistanceText.resizeTextMinSize = 48;
            gameOverDistanceText.resizeTextMaxSize = 104;

            // State and km, e.g. "Uttar Pradesh  ·  619 km travelled"
            gameOverDetailText = CreateText("Detail", cardRect, "", 34, FontStyle.Normal, TextAnchor.MiddleCenter, Surface);
            SetAnchors(gameOverDetailText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -435f), new Vector2(-20f, -385f));
            // "Uttar Pradesh  ·  619 km travelled  ·  ★ 12 points" can be long: shrink it to fit the card
            gameOverDetailText.resizeTextForBestFit = true;
            gameOverDetailText.resizeTextMinSize = 22;
            gameOverDetailText.resizeTextMaxSize = 34;

            // The big cities of the trip, e.g. "Ahmedabad → Mumbai → (Pune)"
            gameOverTripText = CreateText("Trip", cardRect, "", 28, FontStyle.Normal, TextAnchor.MiddleCenter, Muted);
            SetAnchors(gameOverTripText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -485f), new Vector2(-20f, -437f));
            gameOverTripText.resizeTextForBestFit = true; // a long trip shrinks to fit
            gameOverTripText.resizeTextMinSize = 18;
            gameOverTripText.resizeTextMaxSize = 28;

            gameOverBestText = CreateText("Best", cardRect, BestLabel(), 34, FontStyle.Bold, TextAnchor.MiddleCenter, Warning);
            SetAnchors(gameOverBestText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -545f), new Vector2(-20f, -490f));

            // "NEW BEST!" badge (only shown when the record was beaten)
            Image badge = CreateImage("NewBestBadge", cardRect, Success, true);
            SetAnchors(badge.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-190f, -635f), new Vector2(190f, -560f));
            Text badgeText = CreateText("Label", badge.rectTransform, "NEW BEST!", 44, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            SetAnchors(badgeText.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            newBestBadge = badge.gameObject;

            // CONTINUE (watch an ad) and START AGAIN
            BuildContinueButtons(cardRect);

            // TRIP QUIZ under the card, and its quiz card (hidden until opened)
            BuildTripQuiz(panel);

            gameOverPanel.SetActive(false);
        }

        // Text for the best label, e.g. "BEST: GWALIOR, 730 km"
        //   twoLines - the narrow HUD corner: "BEST TRIP" over "730 km"
        private static string BestLabel(bool twoLines = false)
        {
            return twoLines ? "BEST TRIP\n" + JourneyBestText(true) : JourneyBestText(false);
        }

        // ------------------------------------------------------------------
        // Small UI helpers
        // ------------------------------------------------------------------

        // Creates an empty UI rectangle
        private static RectTransform CreateRect(string objectName, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            GameObject go = new GameObject(objectName, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            SetAnchors(rect, anchorMin, anchorMax, offsetMin, offsetMax);
            return rect;
        }

        // Keeps a label on ONE line: full size for a short text, smaller (never below minSize) for a long one like
        // "PANDIT DEEN DAYAL UPADHYAYA NAGAR", so it never wraps onto a second line over the text below it.
        // Call it right after changing the label's text.
        private static void FitOneLine(Text text, int maxSize, int minSize)
        {
            if (text == null) return;
            text.resizeTextForBestFit = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.fontSize = maxSize;
            float available = text.rectTransform.rect.width;
            float needed = text.preferredWidth; // the text's width on one line at full size
            if (available <= 0f || needed <= available) return;
            text.fontSize = Mathf.Clamp(Mathf.FloorToInt(maxSize * available / needed), minSize, maxSize);
            // Still too wide even at the smallest size (very rare): let it wrap rather than run off the screen
            if (text.preferredWidth > available) text.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        // Positions a rectangle using anchors (relative to the parent) and offsets (in UI pixels)
        private static void SetAnchors(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        // Creates a coloured image (rounded corners optional)
        private Image CreateImage(string objectName, Transform parent, Color color, bool rounded)
        {
            RectTransform rect = CreateRect(objectName, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false; // decorative: let taps go through
            if (rounded)
            {
                image.sprite = roundedSprite;
                image.type = Image.Type.Sliced; // keeps corners round at any size
            }
            return image;
        }

        // Creates a text label with a soft shadow for readability over the 3D scene
        private Text CreateText(string objectName, Transform parent, string content, int size, FontStyle style, TextAnchor alignment, Color color)
        {
            RectTransform rect = CreateRect(objectName, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Text text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.text = content;
            text.fontSize = size;
            text.fontStyle = style;
            text.alignment = alignment;
            text.color = color;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;

            Shadow shadow = rect.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.5f);
            shadow.effectDistance = new Vector2(2f, -3f);
            return text;
        }

        // Creates a rounded button with a label
        private Button CreateButton(string objectName, Transform parent, string label, Color color, int fontSize)
        {
            Image background = CreateImage(objectName, parent, color, true);
            background.raycastTarget = true; // buttons must receive taps

            Button button = background.gameObject.AddComponent<Button>();
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(1f, 1f, 1f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;

            Text text = CreateText("Label", background.rectTransform, label, fontSize, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            SetAnchors(text.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // Every button gives a tiny click when tapped
            button.onClick.AddListener(() => GameAudio.Play(Sfx.Click));
            return button;
        }

        // Makes a small white rounded-rectangle picture used by panels and buttons
        private static Sprite CreateRoundedSprite()
        {
            const int size = 64;        // texture size in pixels
            const float radius = 28f;   // corner radius in pixels

            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Distance from this pixel to the nearest inner corner point decides its transparency
                    float dx = Mathf.Max(0f, Mathf.Abs(x + 0.5f - size * 0.5f) - (size * 0.5f - radius));
                    float dy = Mathf.Max(0f, Mathf.Abs(y + 0.5f - size * 0.5f) - (size * 0.5f - radius));
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(radius - distance + 0.5f); // soft anti-aliased edge
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            texture.Apply();

            // The border tells Unity which part stretches (the middle) and which stays fixed (corners)
            Vector4 border = new Vector4(radius, radius, radius, radius);
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }

        // The game's shared font (see GameFont)
        private static Font LoadFont()
        {
            return InfiniteRoad.Util.GameFont.Get();
        }

        // Buttons need an EventSystem in the scene; create one if it is missing
        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null || FindFirstObjectByType<EventSystem>() != null) return;
            GameObject eventSystem = new GameObject("EventSystem");
            eventSystem.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            eventSystem.AddComponent<InputSystemUIInputModule>(); // works with the new Input System
#else
            eventSystem.AddComponent<StandaloneInputModule>();     // old input system
#endif
        }

        // Turns a hex colour like 0x1A73E8 into a Unity Color
        private static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
        }
    }
}
