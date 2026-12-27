using InfiniteRoad.Core;
using InfiniteRoad.Journey;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteRoad.UI
{
    // The big route map (the rest of GameUI is in GameUI.cs and the other GameUI.*.cs files).
    // Tapping the mini-map in the bottom-left corner opens it full screen and pauses the run:
    //   - every road the player has ever covered, in all runs, is drawn in light blue; today's trip in bright blue
    //   - cities reached are green, the runner is the arrow
    //   - drag with one finger to move around, pinch (or the + and - buttons) to zoom, FIT shows all of India
    //   - CLOSE goes back to the run
    // The roads covered are remembered on the phone (IndiaProgress), so the map grows run after run.
    public partial class GameUI
    {
        // ---------- Layout (UI pixels at the 1080 x 1920 reference size) ----------

        private const float MapPopupSide = 30f;            // gap at the left and right of the map
        private const float MapPopupMapTop = 250f;         // the map starts this far below the top (title and summary above it)
        private const float MapPopupMapBottom = 330f;      // and ends this far above the bottom (legend and CLOSE below it)
        private const float MapPopupButtonSize = 110f;     // the square + / - buttons
        private const float MapPopupButtonGap = 16f;
        private const float MapPopupFitWidth = 150f;       // the FIT button is a little wider
        private const float MapPopupCloseWidth = 520f;
        private const float MapPopupCloseHeight = 120f;
        private const float MapPopupCloseBottom = 60f;

        // Lines, dots and city names on the big map are this much bigger than on the mini-map
        private const float MapPopupLineScale = 2.2f;
        private const float MapPopupLabelScale = 1.6f;

        // One tap on + or - zooms by this much
        private const float MapPopupZoomStep = 1.6f;

        // The map's background
        private static readonly Color MapPopupCardColor = new Color(0.13f, 0.15f, 0.18f, 1f);

        private GameObject mapPopup;            // the whole pop-up (hidden until the mini-map is tapped)
        private RouteMapGraphic popupMap;       // the big map inside it
        private Text mapPopupSummary;           // "Roads covered: 1,240 km · Cities reached: 5 / 20"
        private bool mapPopupPausedGame;        // true when opening the map paused the run (closing resumes it)

        // True while the big map is on screen
        private bool MapPopupOpen => mapPopup != null && mapPopup.activeSelf;

        // Builds the pop-up (hidden) on top of everything else
        private void BuildMapPopup(RectTransform root)
        {
            // A nearly solid dark background that also stops taps from reaching the game behind it
            Image background = CreateImage("MapPopup", root, new Color(Dark.r, Dark.g, Dark.b, 0.97f), false);
            background.raycastTarget = true;
            mapPopup = background.gameObject;
            RectTransform popup = background.rectTransform;

            Text title = CreateText("Title", popup, "MY ROUTES", 64, FontStyle.Bold, TextAnchor.MiddleCenter, Surface);
            SetAnchors(title.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -150f), new Vector2(0f, -60f));

            mapPopupSummary = CreateText("Summary", popup, "", 32, FontStyle.Bold, TextAnchor.MiddleCenter, Warning);
            SetAnchors(mapPopupSummary.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(20f, -230f), new Vector2(-20f, -160f));

            // The map card: everything drawn on it is clipped to its edges
            Image card = CreateImage("MapCard", popup, MapPopupCardColor, true);
            SetAnchors(card.rectTransform, Vector2.zero, Vector2.one,
                new Vector2(MapPopupSide, MapPopupMapBottom), new Vector2(-MapPopupSide, -MapPopupMapTop));
            card.gameObject.AddComponent<RectMask2D>();

            RectTransform mapRect = CreateRect("BigRouteMap", card.rectTransform, Vector2.zero, Vector2.one, new Vector2(8f, 8f), new Vector2(-8f, -8f));
            if (mapRect.GetComponent<CanvasRenderer>() == null) mapRect.gameObject.AddComponent<CanvasRenderer>();
            popupMap = mapRect.gameObject.AddComponent<RouteMapGraphic>();
            popupMap.raycastTarget = false;
            popupMap.LabelFont = font;
            popupMap.FreeView = true;        // the player moves this map, not the run
            popupMap.ShowHistory = true;     // every road covered in earlier runs too
            popupMap.ShowStates = true;      // the real map of India: every state's shape, border and name
            popupMap.LineScale = MapPopupLineScale;
            popupMap.LabelScale = MapPopupLabelScale;

            // A see-through panel over the map that catches drags and pinches
            Image touchPanel = CreateImage("TouchPanel", card.rectTransform, new Color(0f, 0f, 0f, 0f), false);
            touchPanel.raycastTarget = true;
            touchPanel.gameObject.AddComponent<MapPanZoom>().Map = popupMap;

            // Zoom buttons in the top-right corner of the map: +, - and FIT (all of India)
            AddMapPopupButton(card.rectTransform, "ZoomIn", "+", 0, MapPopupButtonSize, () => popupMap.ZoomAtCenter(MapPopupZoomStep));
            AddMapPopupButton(card.rectTransform, "ZoomOut", "-", 1, MapPopupButtonSize, () => popupMap.ZoomAtCenter(1f / MapPopupZoomStep));
            AddMapPopupButton(card.rectTransform, "Fit", "FIT", 2, MapPopupFitWidth, () => popupMap.FitWholeNetwork());

            // What the colours mean
            Text legend = CreateText("Legend", popup,
                "<color=#8AB4F8>●</color> Roads you covered    <color=#1A73E8>●</color> Today's trip    <color=#34A853>●</color> Cities reached",
                28, FontStyle.Bold, TextAnchor.MiddleCenter, Surface);
            legend.supportRichText = true;
            SetAnchors(legend.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(20f, MapPopupMapBottom - 120f), new Vector2(-20f, MapPopupMapBottom - 20f));

            Button close = CreateButton("Close", popup, "CLOSE", Primary, 48);
            SetAnchors(close.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-MapPopupCloseWidth * 0.5f, MapPopupCloseBottom), new Vector2(MapPopupCloseWidth * 0.5f, MapPopupCloseBottom + MapPopupCloseHeight));
            close.onClick.AddListener(CloseMapPopup);

            mapPopup.SetActive(false);
        }

        // One zoom button in the top-right corner of the map, "row" places it under the ones before it
        private void AddMapPopupButton(RectTransform card, string objectName, string label, int row, float width,
            UnityEngine.Events.UnityAction onTap)
        {
            Button button = CreateButton(objectName, card, label, new Color(Dark.r, Dark.g, Dark.b, 0.85f), 52);
            float top = -MapPopupButtonGap - row * (MapPopupButtonSize + MapPopupButtonGap);
            SetAnchors(button.GetComponent<RectTransform>(), Vector2.one, Vector2.one,
                new Vector2(-MapPopupButtonGap - width, top - MapPopupButtonSize), new Vector2(-MapPopupButtonGap, top));
            button.onClick.AddListener(onTap);
        }

        // Opens the big map (the mini-map was tapped): pauses the run and shows all of India with every road covered
        private void OpenMapPopup()
        {
            if (mapPopup == null || MapPopupOpen) return;
            JourneyManager journey = JourneyManager.Instance;
            if (journey == null || journey.Database == null) return; // no road network: nothing to show

            RecordRoadProgress(null); // the road being run counts too, up to where the runner is now

            // Shown before pausing, so the pause screen knows to stay hidden behind the map
            mapPopup.SetActive(true);
            mapPopup.transform.SetAsLastSibling();
            GameManager game = GameManager.Instance;
            mapPopupPausedGame = false;
            if (game != null && game.State == GameState.Running)
            {
                game.Pause();
                mapPopupPausedGame = true;
            }

            popupMap.Show(journey);
            popupMap.FitWholeNetwork();
            mapPopupSummary.text = RoutesSummary(journey.Database);
        }

        // Closes the big map and goes back to the run (if opening it paused the run)
        private void CloseMapPopup()
        {
            if (!MapPopupOpen) return;
            mapPopup.SetActive(false);
            GameManager game = GameManager.Instance;
            if (mapPopupPausedGame && game != null && game.State == GameState.Paused) game.Resume();
            mapPopupPausedGame = false;
        }

        // Every frame while the big map is open: redraw it (it keeps up with pans and zooms)
        private void UpdateMapPopup()
        {
            if (MapPopupOpen) popupMap.Refresh();
        }

        // "Roads covered: 1,240 km · Cities reached: 5 / 20"
        private static string RoutesSummary(NetworkDatabase database)
        {
            float km = 0f;
            foreach (RoadData road in database.roads)
            {
                // Both directions of a road count, but never more than the whole road
                float covered = IndiaProgress.RoadKm(road.id, road.from) + IndiaProgress.RoadKm(road.id, road.to);
                km += Mathf.Min(covered, road.totalKm);
            }
            return "Roads covered: " + Mathf.RoundToInt(km).ToString("N0") + " km   ·   Cities reached: "
                   + IndiaProgress.CityCount + " / " + database.cities.Length;
        }

        // Saves how far along the current road the runner got (at each town, at the end of a run, when the map opens).
        //   town - the town just reached (its km is exact); null uses the runner's position now
        private static void RecordRoadProgress(TownData town)
        {
            JourneyManager journey = JourneyManager.Instance;
            JourneyLeg leg = journey != null ? journey.CurrentLeg : null;
            if (leg == null || leg.road == null || leg.from == null) return; // still in the start city: no road yet
            float km = town != null ? town.km : journey.LegKm;
            IndiaProgress.RecordRoadKm(leg.road.id, leg.from.id, Mathf.Min(km, leg.TotalKm));
        }

        // Editor preview only: the big map with a few roads covered
        public void PreviewMapPopup()
        {
            JourneyManager journey = JourneyManager.Instance;
            if (journey == null || journey.Database == null) return;
            const int fullRoads = 3;       // sample: three whole roads covered ...
            const float halfShare = 0.5f;  // ... and half of the next one
            RoadData[] roads = journey.Database.roads;
            for (int i = 0; i < roads.Length && i <= fullRoads; i++)
            {
                float km = i < fullRoads ? roads[i].totalKm : roads[i].totalKm * halfShare;
                IndiaProgress.RecordRoadKm(roads[i].id, roads[i].from, km);
            }
            ShowOnly(null);
            hudRoot.SetActive(true);
            OpenMapPopup();
            Canvas.ForceUpdateCanvases();
        }
    }
}
