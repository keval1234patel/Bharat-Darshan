using System.Collections.Generic;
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

            NetworkDatabase database = journey.Database;
            foreach (RoadData road in database.roads)
            {
                CityData from = database.City(road.from);
                if (from == null) continue; // a road to an unknown city (bad data): leave it out
                RouteGeometry geometry = new RouteGeometry(from.AsTown(0), road.towns ?? new TownData[0]);
                Vector2[] line = new Vector2[geometry.Points.Count];
                for (int i = 0; i < line.Length; i++) line[i] = geometry.Points[i].map;
                roadLines.Add(line);
            }

            BuildCityLabels(database);
            hasView = false; // jump straight to the new view (e.g. another start city was picked)
            Refresh();
        }

        // Called every frame: eases the view towards what should be on screen and redraws
        public void Refresh()
        {
            if (journey == null || journey.Database == null) return;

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
                Include(journey.LeftOption.to);
                Include(journey.RightOption.to);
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
            Rect box = GetPixelAdjustedRect();
            float scale = Mathf.Min(box.width / Mathf.Max(view.width, 1f), box.height / Mathf.Max(view.height, 1f));
            return box.center + (mapKm - view.center) * scale;
        }

        // Unity calls this whenever the graphic needs to be redrawn: build all the triangles here
        protected override void OnPopulateMesh(VertexHelper vertexHelper)
        {
            vertexHelper.Clear();
            if (journey == null || roadLines.Count == 0) return; // nothing to draw (no network file)

            // 1) The whole network, faint
            foreach (Vector2[] line in roadLines) AddPolyline(vertexHelper, line, NetworkColor, NetworkThickness);

            // 2) The two roads offered at the next split
            if (journey.ForkPending)
            {
                AddLeg(vertexHelper, journey.LeftOption, float.MaxValue, OptionColor, OptionThickness);
                AddLeg(vertexHelper, journey.RightOption, float.MaxValue, OptionColor, OptionThickness);
            }

            // 3) The roads travelled: a white outline first, then blue on top.
            //    Every finished leg in full, the current one up to the runner.
            IReadOnlyList<JourneyLeg> legs = journey.Legs;
            for (int pass = 0; pass < 2; pass++)
            {
                Color lineColor = pass == 0 ? Color.white : Travelled;
                float thickness = pass == 0 ? TravelledThickness + OutlineExtra : TravelledThickness;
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
                AddDot(vertexHelper, CityPoint(city), CityDotRadius, CityColor);
            }
            if (journey.ForkPending)
            {
                AddDot(vertexHelper, CityPoint(journey.LeftOption.to), SpecialDotRadius, OptionColor);
                AddDot(vertexHelper, CityPoint(journey.RightOption.to), SpecialDotRadius, OptionColor);
            }
            if (journey.StartCity != null) AddDot(vertexHelper, CityPoint(journey.StartCity), SpecialDotRadius, StartColor);
            if (journey.CurrentLeg != null) AddDot(vertexHelper, CityPoint(journey.CurrentLeg.to), SpecialDotRadius, TargetColor);

            // 5) The runner, drawn last so it is on top
            AddRunner(vertexHelper);
        }

        // Where a city is drawn
        private Vector2 CityPoint(CityData city)
        {
            return MapToLocal(RouteGeometry.ToMap(city.lat, city.lon));
        }

        // The runner: an arrow pointing the road's compass direction (a round dot before the first road starts)
        private void AddRunner(VertexHelper vertexHelper)
        {
            Vector2 center = MapToLocal(RunnerMapPosition());
            if (journey.CurrentLeg == null || journey.Geometry == null || !journey.Geometry.IsValid)
            {
                AddDot(vertexHelper, center, ArrowHalfWidth, Color.white);
                AddDot(vertexHelper, center, ArrowHalfWidth - ArrowEdge, Travelled);
                return;
            }

            // Compass heading: 0 = north (up), 90 = east (right)
            float radians = journey.Geometry.HeadingAtKm(journey.LegKm) * Mathf.Deg2Rad;
            Vector2 forward = new Vector2(Mathf.Sin(radians), Mathf.Cos(radians));
            Vector2 side = new Vector2(forward.y, -forward.x);

            // A white arrow, with a slightly smaller blue arrow on top of it
            AddArrow(vertexHelper, center, forward, side, 1f, Color.white);
            float inner = 1f - ArrowEdge / ArrowTipLength;
            AddArrow(vertexHelper, center, forward, side, inner, Travelled);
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

        // Moves every name next to its dot and colours the special ones
        private void PlaceCityLabels()
        {
            NetworkDatabase database = journey.Database;
            if (cityLabels.Count != database.cities.Length) return; // labels not built (no font)

            string startId = journey.StartCity != null ? journey.StartCity.id : "";
            string targetId = journey.CurrentLeg != null ? journey.CurrentLeg.to.id : "";
            string leftId = journey.ForkPending ? journey.LeftOption.to.id : "";
            string rightId = journey.ForkPending ? journey.RightOption.to.id : "";

            for (int i = 0; i < cityLabels.Count; i++)
            {
                CityData city = database.cities[i];
                Text label = cityLabels[i];
                label.rectTransform.anchoredPosition = CityPoint(city) + LabelOffset;

                // Colour: a city on offer is yellow, the city ahead white, the start city green, the rest grey
                bool option = city.id == leftId || city.id == rightId;
                bool target = city.id == targetId;
                bool start = city.id == startId;
                bool special = option || target || start;
                label.color = option ? OptionColor : target ? Color.white : start ? StartColor : CityLabelColor;
                label.fontSize = special ? SpecialLabelSize : CityLabelSize;
                label.fontStyle = special ? FontStyle.Bold : FontStyle.Normal;
            }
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
