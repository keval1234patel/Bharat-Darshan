using System.Collections.Generic;
using InfiniteRoad.Core;
using InfiniteRoad.Journey;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteRoad.UI
{
    // A small map of India's highway network, drawn in the corner of the screen while running (north is up).
    // It works like a car's navigation screen:
    //   - it follows the runner, zoomed in, and smoothly zooms out to fit the city ahead
    //     (and both cities on offer when a road split is coming up);
    //   - every highway of the game is a thin grey line, every big city a dot with its name;
    //   - the roads already travelled in this run are blue with a white outline;
    //   - the two roads offered at the next split are yellow, with their city names in yellow;
    //   - the starting city is green, the city ahead red, and the runner a blue arrow pointing the way it runs.
    // It is a UI Graphic, so it draws its own lines and dots without any images. City names are small
    // Text objects placed on top. The map's parent should have a RectMask2D so nothing spills outside the card.
    public class RouteMapGraphic : MaskableGraphic
    {
        // ---------- Look ----------

        // Line thickness (UI pixels): every road, a road offered at a split, the roads travelled and their outline
        private const float NetworkThickness = 3f;
        private const float OptionThickness = 6f;
        private const float TravelledThickness = 6f;
        private const float OutlineExtra = 3f;

        // Dot sizes (radius, UI pixels)
        private const float CityDotRadius = 5f;
        private const float SpecialDotRadius = 8f;

        // Size of the runner's arrow (UI pixels): from its centre to the tip, to the back corners, and its white edge
        private const float ArrowTipLength = 15f;
        private const float ArrowBackLength = 9f;
        private const float ArrowHalfWidth = 10f;
        private const float ArrowEdge = 3.5f;

        // Number of corners used to draw a round dot
        private const int DotSegments = 14;

        // ---------- Zoom ----------

        // The smallest stretch of country the map shows across (real km), so it never zooms in too far
        private const float MinViewKm = 420f;

        // Extra room kept around the runner and the cities the map must show (real km)
        private const float ViewMarginKm = 70f;

        // How quickly the map pans and zooms to a new view (bigger = faster)
        private const float ViewEaseSpeed = 2.5f;

        // ---------- City names ----------

        // Font sizes of the city names: other cities, and the special ones (start, ahead, on offer)
        private const int CityLabelSize = 17;
        private const int SpecialLabelSize = 20;

        // The name sits this far to the right of and above its dot (UI pixels)
        private static readonly Vector2 LabelOffset = new Vector2(9f, 7f);

        // Size of each name's box (UI pixels); names are left-aligned inside it
        private static readonly Vector2 LabelBoxSize = new Vector2(170f, 26f);

        // ---------- Colours (Google palette) ----------
        private static readonly Color NetworkColor = new Color(0.74f, 0.76f, 0.78f, 0.5f);   // faint grey
        private static readonly Color Travelled = new Color32(0x1A, 0x73, 0xE8, 0xFF);         // blue
        private static readonly Color OptionColor = new Color32(0xFB, 0xBC, 0x04, 0xFF);       // yellow
        private static readonly Color CityColor = new Color(0.85f, 0.87f, 0.89f, 0.9f);        // light grey
        private static readonly Color CityLabelColor = new Color(0.85f, 0.87f, 0.89f, 0.75f);  // light grey, softer
        private static readonly Color StartColor = new Color32(0x34, 0xA8, 0x53, 0xFF);        // green
        private static readonly Color TargetColor = new Color32(0xEA, 0x43, 0x35, 0xFF);       // red
        private static readonly Color PastRoutesColor = new Color32(0x8A, 0xB4, 0xF8, 0xFF);   // light blue: roads covered in earlier runs

        // The states (big map only): land, visited land, borders and names
        private static readonly Color LandColor = new Color(0.24f, 0.27f, 0.31f, 1f);          // slate grey, clearly lighter than the dark card (the sea)
        private static readonly Color VisitedLandColor = new Color(0.16f, 0.36f, 0.22f, 1f);   // green: a state the player has been to
        private static readonly Color StateBorderColor = new Color(0.78f, 0.8f, 0.84f, 0.85f); // thin, light grey line between states
        private static readonly Color CountryBorderColor = new Color32(0x8A, 0xB4, 0xF8, 0xE6); // light blue: India's coast and border
        private static readonly Color StateLabelColor = new Color(0.8f, 0.83f, 0.87f, 0.75f);   // soft grey names, quieter than the cities
        private static readonly Color VisitedLabelColor = new Color(0.55f, 0.85f, 0.62f, 0.8f); // soft green names of visited states

        // Border thickness (UI pixels, before LineScale): between states, and India's own border
        private const float StateBorderThickness = 1.3f;
        private const float CountryBorderThickness = 1.8f;
        // Radius of a tiny island's dot (UI pixels, before LineScale)
        private const float IslandDotRadius = 1.6f;
        // A state's name is written only when the state is at least this many pixels across on screen
        // (small ones like Delhi, Goa or Chandigarh get their names when the player zooms in)
        private const float StateLabelMinPixels = 60f;
        // State names are this share of a city name's size
        private const float StateLabelSizeShare = 0.75f; // small, so more of them fit between the city names
        // Priority of state names when names overlap: below every city
        private const int PriorityState = -1;

        // The big map: how far in and out the player may zoom (km across the smaller side of the view)
        private const float MinFreeViewKm = 150f;
        private const float MaxFreeViewShare = 1.6f;   // at most this much more than the whole network

        // City names are written to the right of their dots: the whole-India view keeps this much extra room (km) on the right
        private const float LabelRoomKm = 160f;

        // When the map is moved by the player (the big map) instead of following the runner
        public bool FreeView { get; set; }

        // Draw every road covered in earlier runs too (light blue), and colour the cities reached green
        public bool ShowHistory { get; set; }

        // Draw the land of India state by state (official boundary), with state borders and names (the big map)
        public bool ShowStates { get; set; }

        // Lines and dots, and city names, are drawn this much bigger (the big map)
        public float LineScale { get; set; } = 1f;
        public float LabelScale { get; set; } = 1f;

        // The shape of every road, in the same order as the database's roads (for drawing part of a road)
        private readonly List<RouteGeometry> roadGeometries = new List<RouteGeometry>();

        // ---------- State ----------

        // The journey being drawn (null until set)
        private JourneyManager journey;

        // The font for the city names (set by GameUI before Show)
        public Font LabelFont { get; set; }

        // Every road of the network as a line of map points (km east/north of Nagpur), worked out once
        private readonly List<Vector2[]> roadLines = new List<Vector2[]>();

        // The part of the country shown right now (map km)
        private Rect view;

        // True once "view" has been set at least once (the first view is used at once, without easing)
        private bool hasView;

        // One name label per big city (same order as the database's city list)
        private readonly List<Text> cityLabels = new List<Text>();

        // How important each city's name is right now (same order): important names win when names overlap
        private readonly List<int> labelPriority = new List<int>();

        // One name label per state (same order as IndiaStates.States; empty when ShowStates is off)
        private readonly List<Text> stateLabels = new List<Text>();

        // City and state names together, handed to the overlap check (reused every frame, nothing new is made)
        private readonly List<Text> allLabels = new List<Text>();
        private readonly List<int> allPriority = new List<int>();

        // Priorities of the names (bigger is placed first)
        private const int PriorityOption = 4, PriorityTarget = 3, PriorityStart = 2, PriorityReached = 1, PriorityOther = 0;

        // Shows a journey's network and redraws
        public void Show(JourneyManager journeyToShow)
        {
            journey = journeyToShow;
            roadLines.Clear();
            if (journey == null || journey.Database == null)
            {
                SetVerticesDirty();
                return;
            }

            roadGeometries.Clear();
            NetworkDatabase database = journey.Database;
            foreach (RoadData road in database.roads)
            {
                CityData from = database.City(road.from);
                if (from == null)
                {
                    roadGeometries.Add(null); // a road to an unknown city (bad data): leave it out, but keep the order
                    continue;
                }
                RouteGeometry geometry = new RouteGeometry(from.AsTown(0), road.towns ?? new TownData[0]);
                roadGeometries.Add(geometry);
                Vector2[] line = new Vector2[geometry.Points.Count];
                for (int i = 0; i < line.Length; i++) line[i] = geometry.Points[i].map;
                roadLines.Add(line);
            }

            BuildCityLabels(database);
            BuildStateLabels();
            hasView = false; // jump straight to the new view (e.g. another start city was picked)
            Refresh();
        }

        // Called every frame: eases the view towards what should be on screen and redraws
        public void Refresh()
        {
            if (journey == null || journey.Database == null) return;

            // The big map: the player moves the view; it starts showing all of India
            if (FreeView)
            {
                if (!hasView) FitWholeNetwork();
                PlaceCityLabels();
                SetVerticesDirty();
                return;
            }

            Rect wanted = WantedView();
            if (!hasView)
            {
                view = wanted;
                hasView = true;
            }
            else
            {
                // Ease (real time, so the map still moves smoothly during the crash slow motion)
                float blend = 1f - Mathf.Exp(-ViewEaseSpeed * Time.unscaledDeltaTime);
                Vector2 center = Vector2.Lerp(view.center, wanted.center, blend);
                Vector2 size = Vector2.Lerp(view.size, wanted.size, blend);
                view = new Rect(center - size * 0.5f, size);
            }

            PlaceCityLabels();
            SetVerticesDirty(); // the map is small, so redrawing it every frame is cheap
        }

        // The part of the country the map should show: the runner, the city ahead and,
        // when a split is coming, the two cities on offer, with some room around them
        private Rect WantedView()
        {
            Vector2 runner = RunnerMapPosition();
            Vector2 min = runner, max = runner;

            // Grows the box so it also holds a city
            void Include(CityData city)
            {
                if (city == null) return;
                Vector2 point = RouteGeometry.ToMap(city.lat, city.lon);
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }

            if (journey.CurrentLeg != null) Include(journey.CurrentLeg.to);
            if (journey.ForkPending)
            {
                foreach (JourneyLeg option in journey.LeftChoices) Include(option.to);
                foreach (JourneyLeg option in journey.RightChoices) Include(option.to);
            }

            // Grow the box to keep a margin and the minimum size, and to match the shape of the map box
            Rect box = GetPixelAdjustedRect();
            float aspect = box.height > 1f ? box.width / box.height : 1f;
            Vector2 size = (max - min) + Vector2.one * (ViewMarginKm * 2f);
            size = Vector2.Max(size, new Vector2(MinViewKm, MinViewKm));
            if (size.x / size.y < aspect) size.x = size.y * aspect;
            else size.y = size.x / aspect;
            Vector2 center = (min + max) * 0.5f;
            return new Rect(center - size * 0.5f, size);
        }

        // Where on the screen a map position is drawn (one scale for both directions, so India keeps its shape)
        private Vector2 MapToLocal(Vector2 mapKm)
        {
            return GetPixelAdjustedRect().center + (mapKm - view.center) * PixelsPerKm();
        }

        // The other way round: the map position (km) under a point on the map (local UI pixels)
        private Vector2 LocalToMap(Vector2 local)
        {
            return view.center + (local - GetPixelAdjustedRect().center) / Mathf.Max(PixelsPerKm(), 0.0001f);
        }

        // How many UI pixels one km of map takes right now
        private float PixelsPerKm()
        {
            Rect box = GetPixelAdjustedRect();
            return Mathf.Min(box.width / Mathf.Max(view.width, 1f), box.height / Mathf.Max(view.height, 1f));
        }

        // ------------------------------------------------------------------
        // Moving the big map (FreeView)
        // ------------------------------------------------------------------

        // The view that shows every city of the network, with a margin
        private Rect WholeNetworkView()
        {
            NetworkDatabase database = journey != null ? journey.Database : null;
            if (database == null || database.cities.Length == 0) return new Rect(-MinViewKm, -MinViewKm, MinViewKm * 2f, MinViewKm * 2f);
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            foreach (CityData city in database.cities)
            {
                Vector2 point = RouteGeometry.ToMap(city.lat, city.lon);
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }
            max.x += LabelRoomKm; // room for the names of the cities furthest east
            if (ShowStates && IndiaStates.Bounds.width > 0f)
            {
                // The big map shows all of India: Ladakh in the far north, the islands in the south and east
                min = Vector2.Min(min, IndiaStates.Bounds.min);
                max = Vector2.Max(max, IndiaStates.Bounds.max);
            }
            Vector2 size = (max - min) + Vector2.one * (ViewMarginKm * 2f);
            return new Rect((min + max) * 0.5f - size * 0.5f, size);
        }

        // Shows all of India's roads
        public void FitWholeNetwork()
        {
            view = WholeNetworkView();
            hasView = true;
        }

        // Moves the map with a finger: "screenDelta" is how far the finger moved (screen pixels)
        public void PanByScreenPixels(Vector2 screenDelta, Camera eventCamera)
        {
            if (!hasView) return;
            Vector2 localDelta = ScreenToLocal(screenDelta, eventCamera) - ScreenToLocal(Vector2.zero, eventCamera);
            view.center -= localDelta / Mathf.Max(PixelsPerKm(), 0.0001f); // the map follows the finger
            KeepViewOnIndia();
        }

        // Zooms in (factor above 1) or out (below 1), keeping the map point under "screenPoint" where it is
        public void ZoomAtScreenPoint(Vector2 screenPoint, float factor, Camera eventCamera)
        {
            ZoomAtLocal(ScreenToLocal(screenPoint, eventCamera), factor);
        }

        // Zooms in or out around the middle of the map (the + and - buttons)
        public void ZoomAtCenter(float factor)
        {
            ZoomAtLocal(GetPixelAdjustedRect().center, factor);
        }

        // Zooms around a point of the map (local UI pixels), within the allowed range
        private void ZoomAtLocal(Vector2 local, float factor)
        {
            if (!hasView || factor <= 0f) return;
            Vector2 anchor = LocalToMap(local);
            Rect whole = WholeNetworkView();
            float smallest = MinFreeViewKm;
            float largest = Mathf.Max(whole.width, whole.height) * MaxFreeViewShare;
            float currentSide = Mathf.Min(view.width, view.height);
            float newSide = Mathf.Clamp(currentSide / factor, smallest, largest);
            float applied = currentSide / newSide; // the zoom really done, after the limits
            Vector2 size = view.size / applied;
            Vector2 center = anchor + (view.center - anchor) / applied;
            view = new Rect(center - size * 0.5f, size);
            KeepViewOnIndia();
        }

        // Never lets the middle of the view leave the road network (the map can't get lost off-screen)
        private void KeepViewOnIndia()
        {
            Rect whole = WholeNetworkView();
            Vector2 center = new Vector2(Mathf.Clamp(view.center.x, whole.xMin, whole.xMax), Mathf.Clamp(view.center.y, whole.yMin, whole.yMax));
            view = new Rect(center - view.size * 0.5f, view.size);
        }

        // A screen point as a point of this map (local UI pixels)
        private Vector2 ScreenToLocal(Vector2 screenPoint, Camera eventCamera)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPoint, eventCamera, out Vector2 local);
            return local;
        }

        // Unity calls this whenever the graphic needs to be redrawn: build all the triangles here
        protected override void OnPopulateMesh(VertexHelper vertexHelper)
        {
            vertexHelper.Clear();
            if (journey == null || roadLines.Count == 0) return; // nothing to draw (no network file)

            float s = LineScale; // the big map draws everything bigger

            // 0) The big map: the land of India, state by state, under everything else
            if (ShowStates) AddStates(vertexHelper, s);

            // 1) The whole network, faint
            foreach (Vector2[] line in roadLines) AddPolyline(vertexHelper, line, NetworkColor, NetworkThickness * s);

            // 1b) The big map: every road covered in earlier runs, light blue with a white edge
            if (ShowHistory) AddRoadsCovered(vertexHelper, s);

            // 2) Every road offered at the next split (a side may lead to several roads)
            if (journey.ForkPending)
            {
                foreach (JourneyLeg option in journey.LeftChoices) AddLeg(vertexHelper, option, float.MaxValue, OptionColor, OptionThickness * s);
                foreach (JourneyLeg option in journey.RightChoices) AddLeg(vertexHelper, option, float.MaxValue, OptionColor, OptionThickness * s);
            }

            // 3) The roads travelled: a white outline first, then blue on top.
            //    Every finished leg in full, the current one up to the runner.
            IReadOnlyList<JourneyLeg> legs = journey.Legs;
            for (int pass = 0; pass < 2; pass++)
            {
                Color lineColor = pass == 0 ? Color.white : Travelled;
                float thickness = (pass == 0 ? TravelledThickness + OutlineExtra : TravelledThickness) * s;
                for (int i = 0; i < legs.Count; i++)
                {
                    float upToKm = i == legs.Count - 1 ? journey.LegKm : float.MaxValue;
                    AddLeg(vertexHelper, legs[i], upToKm, lineColor, thickness);
                }
            }

            // 4) Every big city, then the special ones on top
            NetworkDatabase database = journey.Database;
            foreach (CityData city in database.cities)
            {
                // On the big map, the cities already reached are green and a little bigger
                bool reached = ShowHistory && IndiaProgress.HasCity(city.id);
                AddDot(vertexHelper, CityPoint(city), (reached ? SpecialDotRadius : CityDotRadius) * s, reached ? StartColor : CityColor);
            }
            if (journey.ForkPending)
            {
                foreach (JourneyLeg option in journey.LeftChoices) AddDot(vertexHelper, CityPoint(option.to), SpecialDotRadius * s, OptionColor);
                foreach (JourneyLeg option in journey.RightChoices) AddDot(vertexHelper, CityPoint(option.to), SpecialDotRadius * s, OptionColor);
            }
            if (journey.StartCity != null) AddDot(vertexHelper, CityPoint(journey.StartCity), SpecialDotRadius * s, StartColor);
            if (journey.CurrentLeg != null) AddDot(vertexHelper, CityPoint(journey.CurrentLeg.to), SpecialDotRadius * s, TargetColor);

            // 5) The runner, drawn last so it is on top
            AddRunner(vertexHelper, s);
        }

        // The land of India: every state filled (visited ones green), tiny islands as dots,
        // thin lines between states and a stronger line along India's coast and border
        private void AddStates(VertexHelper vertexHelper, float s)
        {
            foreach (IndiaStates.State state in IndiaStates.States)
            {
                Color fill = ShowHistory && IndiaProgress.HasState(state.Name) ? VisitedLandColor : LandColor;
                Vector2[] corners = state.Triangles;
                for (int i = 0; i + 2 < corners.Length; i += 3)
                {
                    int first = vertexHelper.currentVertCount;
                    vertexHelper.AddVert(MapToLocal(corners[i]), fill, Vector2.zero);
                    vertexHelper.AddVert(MapToLocal(corners[i + 1]), fill, Vector2.zero);
                    vertexHelper.AddVert(MapToLocal(corners[i + 2]), fill, Vector2.zero);
                    vertexHelper.AddTriangle(first, first + 1, first + 2);
                }
                foreach (Vector2 dot in state.Dots) AddDot(vertexHelper, MapToLocal(dot), IslandDotRadius * s, CountryBorderColor);
            }
            foreach (Vector2[] line in IndiaStates.StateBorders) AddPolyline(vertexHelper, line, StateBorderColor, StateBorderThickness * s);
            foreach (Vector2[] line in IndiaStates.CountryBorder) AddPolyline(vertexHelper, line, CountryBorderColor, CountryBorderThickness * s);
        }

        // The big map: every road covered in any run, from whichever end it was driven, as far as the player got
        private void AddRoadsCovered(VertexHelper vertexHelper, float s)
        {
            NetworkDatabase database = journey.Database;
            for (int pass = 0; pass < 2; pass++)
            {
                // A white edge first, then the light blue line on top
                Color lineColor = pass == 0 ? Color.white : PastRoutesColor;
                float thickness = (pass == 0 ? TravelledThickness + OutlineExtra : TravelledThickness) * s;
                for (int i = 0; i < database.roads.Length && i < roadGeometries.Count; i++)
                {
                    RoadData road = database.roads[i];
                    RouteGeometry geometry = roadGeometries[i];
                    if (geometry == null || !geometry.IsValid) continue;

                    float total = road.totalKm;
                    float forward = IndiaProgress.RoadKm(road.id, road.from);  // driven from its first city
                    float backward = IndiaProgress.RoadKm(road.id, road.to);   // driven from its last city
                    if (forward + backward >= total)
                    {
                        AddGeometryPart(vertexHelper, geometry, 0f, total, lineColor, thickness); // the whole road
                        continue;
                    }
                    if (forward > 0f) AddGeometryPart(vertexHelper, geometry, 0f, forward, lineColor, thickness);
                    if (backward > 0f) AddGeometryPart(vertexHelper, geometry, total - backward, total, lineColor, thickness);
                }
            }
        }

        // Draws the part of a road's line between two km marks
        private void AddGeometryPart(VertexHelper vertexHelper, RouteGeometry geometry, float fromKm, float toKm, Color lineColor, float thickness)
        {
            Vector2 previous = MapToLocal(geometry.PositionAtKm(fromKm));
            AddDot(vertexHelper, previous, thickness * 0.5f, lineColor); // round start
            foreach (RouteGeometry.Point point in geometry.Points)
            {
                if (point.km <= fromKm) continue; // before the part
                if (point.km >= toKm) break;      // past the part
                Vector2 next = MapToLocal(point.map);
                AddLine(vertexHelper, previous, next, lineColor, thickness);
                AddDot(vertexHelper, next, thickness * 0.5f, lineColor); // round joint, no gaps at corners
                previous = next;
            }
            Vector2 end = MapToLocal(geometry.PositionAtKm(toKm));
            AddLine(vertexHelper, previous, end, lineColor, thickness);
            AddDot(vertexHelper, end, thickness * 0.5f, lineColor);
        }

        // Where a city is drawn
        private Vector2 CityPoint(CityData city)
        {
            return MapToLocal(RouteGeometry.ToMap(city.lat, city.lon));
        }

        // The runner: an arrow pointing the road's compass direction (a round dot before the first road starts)
        //   s - how much bigger than on the mini-map
        private void AddRunner(VertexHelper vertexHelper, float s)
        {
            Vector2 center = MapToLocal(RunnerMapPosition());
            if (journey.CurrentLeg == null || journey.Geometry == null || !journey.Geometry.IsValid)
            {
                AddDot(vertexHelper, center, ArrowHalfWidth * s, Color.white);
                AddDot(vertexHelper, center, (ArrowHalfWidth - ArrowEdge) * s, Travelled);
                return;
            }

            // Compass heading: 0 = north (up), 90 = east (right)
            float radians = journey.Geometry.HeadingAtKm(journey.LegKm) * Mathf.Deg2Rad;
            Vector2 forward = new Vector2(Mathf.Sin(radians), Mathf.Cos(radians));
            Vector2 side = new Vector2(forward.y, -forward.x);

            // A white arrow, with a slightly smaller blue arrow on top of it
            AddArrow(vertexHelper, center, forward, side, s, Color.white);
            float inner = 1f - ArrowEdge / ArrowTipLength;
            AddArrow(vertexHelper, center, forward, side, inner * s, Travelled);
        }

        // Adds an arrow head shape (tip, two back corners and a notch) at a given size (1 = full size)
        private static void AddArrow(VertexHelper vertexHelper, Vector2 center, Vector2 forward, Vector2 side, float size, Color arrowColor)
        {
            Vector2 tip = center + forward * (ArrowTipLength * size);
            Vector2 left = center - forward * (ArrowBackLength * size) - side * (ArrowHalfWidth * size);
            Vector2 right = center - forward * (ArrowBackLength * size) + side * (ArrowHalfWidth * size);
            Vector2 notch = center - forward * (ArrowBackLength * 0.35f * size);

            int first = vertexHelper.currentVertCount;
            vertexHelper.AddVert(tip, arrowColor, Vector2.zero);
            vertexHelper.AddVert(right, arrowColor, Vector2.zero);
            vertexHelper.AddVert(notch, arrowColor, Vector2.zero);
            vertexHelper.AddVert(left, arrowColor, Vector2.zero);
            vertexHelper.AddTriangle(first, first + 1, first + 2);
            vertexHelper.AddTriangle(first, first + 2, first + 3);
        }

        // Where the runner is on the map: along the current leg, or in the start city before the first split
        private Vector2 RunnerMapPosition()
        {
            if (journey.CurrentLeg != null) return journey.CurrentLeg.geometry.PositionAtKm(journey.LegKm);
            CityData start = journey.StartCity;
            return start != null ? RouteGeometry.ToMap(start.lat, start.lon) : Vector2.zero;
        }

        // ------------------------------------------------------------------
        // City names
        // ------------------------------------------------------------------

        // Makes one small name label per big city (once per network)
        private void BuildCityLabels(NetworkDatabase database)
        {
            foreach (Text label in cityLabels)
            {
                if (label != null) Destroy(label.gameObject);
            }
            cityLabels.Clear();
            if (LabelFont == null) return; // no font given: the map simply has no names

            Vector2 anchor = rectTransform.pivot; // labels are placed relative to the map's own centre point
            foreach (CityData city in database.cities)
            {
                GameObject labelObject = new GameObject("Label " + city.name, typeof(RectTransform));
                labelObject.transform.SetParent(transform, false);
                RectTransform rect = labelObject.GetComponent<RectTransform>();
                rect.anchorMin = anchor;
                rect.anchorMax = anchor;
                rect.pivot = Vector2.zero; // the bottom-left corner sits next to the dot
                rect.sizeDelta = LabelBoxSize;

                Text label = labelObject.AddComponent<Text>();
                label.font = LabelFont;
                label.text = city.name;
                label.alignment = TextAnchor.LowerLeft;
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                label.raycastTarget = false; // never catch swipes meant for the runner

                // A dark edge keeps the name readable over the lines
                Outline outline = labelObject.AddComponent<Outline>();
                outline.effectColor = new Color(0f, 0f, 0f, 0.8f);
                outline.effectDistance = new Vector2(1.5f, -1.5f);

                cityLabels.Add(label);
            }
        }

        // Makes one name label per state (once; only on the big map)
        private void BuildStateLabels()
        {
            foreach (Text label in stateLabels)
            {
                if (label != null) Destroy(label.gameObject);
            }
            stateLabels.Clear();
            if (!ShowStates || LabelFont == null) return;

            Vector2 anchor = rectTransform.pivot;
            foreach (IndiaStates.State state in IndiaStates.States)
            {
                GameObject labelObject = new GameObject("State " + state.Name, typeof(RectTransform));
                labelObject.transform.SetParent(transform, false);
                labelObject.transform.SetAsFirstSibling(); // under the city names
                RectTransform rect = labelObject.GetComponent<RectTransform>();
                rect.anchorMin = anchor;
                rect.anchorMax = anchor;
                rect.pivot = new Vector2(0.5f, 0.5f); // centred on the state's label point
                rect.sizeDelta = LabelBoxSize;

                Text label = labelObject.AddComponent<Text>();
                label.font = LabelFont;
                label.text = ShortStateName(state.Name);
                label.alignment = TextAnchor.MiddleCenter;
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                label.fontStyle = FontStyle.Italic;
                label.raycastTarget = false;
                stateLabels.Add(label);
            }
        }

        // A state's name, short enough for the map ("Jammu & Kashmir", "Daman, Diu & DNH")
        private static string ShortStateName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            if (name.StartsWith("Dadra", System.StringComparison.Ordinal)) return "Daman, Diu & DNH";
            if (name.StartsWith("Andaman", System.StringComparison.Ordinal)) return "Andaman & Nicobar";
            return name.Replace(" and ", " & ");
        }

        // Moves every state name to its place, writes it only where the state is big enough on screen,
        // and adds it to the overlap check (below every city name)
        private void PlaceStateLabels()
        {
            IReadOnlyList<IndiaStates.State> states = IndiaStates.States;
            if (stateLabels.Count != states.Count) return;
            float pixelsPerKm = PixelsPerKm();
            for (int i = 0; i < stateLabels.Count; i++)
            {
                IndiaStates.State state = states[i];
                Text label = stateLabels[i];
                bool island = state.Dots.Length > 0; // island groups are tiny but must always be named
                bool bigEnough = island || state.SizeKm * pixelsPerKm >= StateLabelMinPixels;
                if (!bigEnough)
                {
                    label.enabled = false;
                    continue;
                }
                bool visited = ShowHistory && IndiaProgress.HasState(state.Name);
                label.rectTransform.anchoredPosition = MapToLocal(state.Label);
                label.color = visited ? VisitedLabelColor : StateLabelColor;
                label.fontSize = Mathf.RoundToInt(CityLabelSize * StateLabelSizeShare * LabelScale);
                label.rectTransform.sizeDelta = LabelBoxSize * LabelScale;
                allLabels.Add(label);
                allPriority.Add(PriorityState);
            }
        }

        // The ids of the cities on offer at the next split (filled by PlaceCityLabels; kept to avoid garbage every frame)
        private readonly HashSet<string> optionIds = new HashSet<string>();

        // Moves every name next to its dot and colours the special ones
        private void PlaceCityLabels()
        {
            NetworkDatabase database = journey.Database;
            if (cityLabels.Count != database.cities.Length) return; // labels not built (no font)

            string startId = journey.StartCity != null ? journey.StartCity.id : "";
            string targetId = journey.CurrentLeg != null ? journey.CurrentLeg.to.id : "";
            // The cities on offer at the next split (all of them, on both sides)
            optionIds.Clear();
            if (journey.ForkPending)
            {
                foreach (JourneyLeg option in journey.LeftChoices) optionIds.Add(option.to.id);
                foreach (JourneyLeg option in journey.RightChoices) optionIds.Add(option.to.id);
            }

            labelPriority.Clear();
            for (int i = 0; i < cityLabels.Count; i++)
            {
                CityData city = database.cities[i];
                Text label = cityLabels[i];
                label.rectTransform.anchoredPosition = CityPoint(city) + LabelOffset;

                // Colour: a city on offer is yellow, the city ahead white, the start city green, the rest grey
                bool option = optionIds.Contains(city.id);
                bool target = city.id == targetId;
                bool start = city.id == startId;
                bool reached = ShowHistory && IndiaProgress.HasCity(city.id); // the big map: cities reached are green
                bool special = option || target || start || reached;
                label.color = option ? OptionColor : target ? Color.white : (start || reached) ? StartColor : CityLabelColor;
                label.fontSize = Mathf.RoundToInt((special ? SpecialLabelSize : CityLabelSize) * LabelScale);
                label.fontStyle = special ? FontStyle.Bold : FontStyle.Normal;
                label.rectTransform.sizeDelta = LabelBoxSize * LabelScale;
                labelPriority.Add(option ? PriorityOption : target ? PriorityTarget : start ? PriorityStart : reached ? PriorityReached : PriorityOther);
            }

            // City names and (on the big map) state names are checked together: where they crowd
            // (the northeast), only the most important names are written; state names give way to cities
            allLabels.Clear();
            allPriority.Clear();
            allLabels.AddRange(cityLabels);
            allPriority.AddRange(labelPriority);
            if (ShowStates) PlaceStateLabels();
            MapLabelLayout.Declutter(allLabels, allPriority);
        }

        // ------------------------------------------------------------------
        // Drawing helpers
        // ------------------------------------------------------------------

        // Draws one leg of the trip, from its start up to "upToKm"
        private void AddLeg(VertexHelper vertexHelper, JourneyLeg leg, float upToKm, Color lineColor, float thickness)
        {
            if (leg == null) return;
            List<RouteGeometry.Point> points = leg.geometry.Points;
            Vector2 previous = MapToLocal(points[0].map);
            AddDot(vertexHelper, previous, thickness * 0.5f, lineColor); // round start
            for (int i = 1; i < points.Count; i++)
            {
                bool last = points[i].km >= upToKm;
                Vector2 next = last ? MapToLocal(leg.geometry.PositionAtKm(upToKm)) : MapToLocal(points[i].map);
                AddLine(vertexHelper, previous, next, lineColor, thickness);
                AddDot(vertexHelper, next, thickness * 0.5f, lineColor); // round joint, no gaps at corners
                if (last) return;
                previous = next;
            }
        }

        // Draws a line through all the map points of one road
        private void AddPolyline(VertexHelper vertexHelper, Vector2[] mapPoints, Color lineColor, float thickness)
        {
            for (int i = 1; i < mapPoints.Length; i++)
            {
                AddLine(vertexHelper, MapToLocal(mapPoints[i - 1]), MapToLocal(mapPoints[i]), lineColor, thickness);
            }
        }

        // Adds a thick straight line as one rectangle (two triangles)
        private static void AddLine(VertexHelper vertexHelper, Vector2 from, Vector2 to, Color lineColor, float thickness)
        {
            Vector2 direction = to - from;
            if (direction.sqrMagnitude < 0.0001f) return; // zero length: nothing to draw
            Vector2 side = new Vector2(-direction.y, direction.x).normalized * (thickness * 0.5f);

            int first = vertexHelper.currentVertCount;
            vertexHelper.AddVert(from - side, lineColor, Vector2.zero);
            vertexHelper.AddVert(from + side, lineColor, Vector2.zero);
            vertexHelper.AddVert(to + side, lineColor, Vector2.zero);
            vertexHelper.AddVert(to - side, lineColor, Vector2.zero);
            vertexHelper.AddTriangle(first, first + 1, first + 2);
            vertexHelper.AddTriangle(first, first + 2, first + 3);
        }

        // Adds a filled round dot (a fan of triangles around the centre)
        private static void AddDot(VertexHelper vertexHelper, Vector2 center, float radius, Color dotColor)
        {
            int centerIndex = vertexHelper.currentVertCount;
            vertexHelper.AddVert(center, dotColor, Vector2.zero);
            for (int i = 0; i < DotSegments; i++)
            {
                float angle = i * Mathf.PI * 2f / DotSegments;
                vertexHelper.AddVert(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, dotColor, Vector2.zero);
            }
            for (int i = 0; i < DotSegments; i++)
            {
                int current = centerIndex + 1 + i;
                int next = centerIndex + 1 + (i + 1) % DotSegments;
                vertexHelper.AddTriangle(centerIndex, next, current);
            }
        }
    }
}
