using System.Collections.Generic;
using InfiniteRoad.Core;
using InfiniteRoad.Journey;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteRoad.UI
{
    // IndiaMapGraphic draws the "My India" map: the outline of the country (India's official boundary, with the
    // Andaman and Nicobar Islands and Lakshadweep), the game's highways, and a dot with a name for every big city.
    // Cities the player has reached are green; the others grey.
    // It is a UI graphic made of triangles (no picture files), like the mini-map. The outline comes from
    // Resources/Data/india_outline.json (see IndiaOutline).
    [RequireComponent(typeof(CanvasRenderer))]
    public class IndiaMapGraphic : MaskableGraphic
    {
        // Line and dot sizes (UI pixels)
        private const float OutlineThickness = 3f;   // thin: the real outline has many small bends
        private const float IslandDotRadius = 4f;    // a tiny island (too small to draw its shape)
        private const float RoadThickness = 3f;
        private const float CityDotRadius = 9f;
        private const float VisitedDotRadius = 13f;
        private const int DotSegments = 16;

        // Space kept around the country inside the box (UI pixels)
        private const float Padding = 20f;

        // City name labels: size, and where they sit next to the dot (UI pixels)
        private const int LabelFontSize = 22;
        private static readonly Vector2 LabelBoxSize = new Vector2(190f, 30f);
        private static readonly Vector2 LabelOffset = new Vector2(12f, 4f);

        // Island group names ("Lakshadweep"...): a little smaller, and how far from the islands they sit (UI pixels)
        private const int IslandLabelFontSize = 18;
        private static readonly Vector2 IslandLabelBoxSize = new Vector2(240f, 50f);
        private const float IslandLabelGap = 16f;

        // Colours (Google palette)
        private static readonly Color OutlineColor = new Color32(0x1A, 0x73, 0xE8, 0xFF);   // blue
        private static readonly Color LandColor = new Color(0.1f, 0.45f, 0.9f, 0.08f);     // very light blue wash
        private static readonly Color RoadColor = new Color(0.37f, 0.39f, 0.41f, 0.6f);    // grey
        private static readonly Color VisitedColor = new Color32(0x34, 0xA8, 0x53, 0xFF);  // green
        private static readonly Color UnvisitedColor = new Color(0.6f, 0.62f, 0.64f, 1f);  // light grey
        private static readonly Color LabelVisited = new Color32(0x20, 0x21, 0x24, 0xFF);  // near black
        private static readonly Color LabelUnvisited = new Color32(0x80, 0x86, 0x8B, 0xFF);
        private static readonly Color VisitedStateColor = new Color(0.2f, 0.66f, 0.33f, 0.22f); // soft green over a visited state
        private static readonly Color StateBorderColor = new Color(0.37f, 0.39f, 0.41f, 0.85f); // thin grey line between states, clear on the light card

        // Thickness of the lines between states (UI pixels): thinner than the country's outline
        private const float StateBorderThickness = 1.5f;

        // The font for the city labels (set by GameUI)
        public Font LabelFont { get; set; }

        private NetworkDatabase database;                          // cities and roads to draw
        private readonly List<Vector2[]> roadLines = new List<Vector2[]>(); // every road as map points (km)
        private readonly List<Text> labels = new List<Text>();    // one name label per city
        private readonly List<Text> islandLabels = new List<Text>(); // one name label per island group

        // One shape of the outline (the mainland or an island) in map km, with its fill triangles
        private class MapShape
        {
            public Vector2[] points;   // the corners, going round the shape
            public int[] triangles;    // three corner numbers per filled triangle
        }

        private List<MapShape> shapes;                             // the outline in map km (null until built)
        private readonly List<Vector2> islandDots = new List<Vector2>(); // tiny islands (map km)
        private readonly List<Vector2> groupCenters = new List<Vector2>(); // middle of each island group (map km)
        private readonly List<Vector2> groupLowest = new List<Vector2>();  // lowest point of each group (map km)
        private Rect mapBounds;                                    // the area to fit in the box (map km)

        // Shows a road network (call again to refresh the visited colours)
        public void Show(NetworkDatabase network)
        {
            database = network;
            if (shapes == null) BuildOutline();
            BuildRoads();
            BuildLabels();
            SetVerticesDirty();
        }

        // Turns the outline file into map km and finds the area to show (all of India and its islands)
        private void BuildOutline()
        {
            shapes = new List<MapShape>();
            islandDots.Clear();
            Vector2 min = Vector2.one * float.MaxValue, max = Vector2.one * float.MinValue;
            IndiaOutline.OutlineFile outline = IndiaOutline.Load();

            foreach (IndiaOutline.Shape shape in outline.shapes)
            {
                // A broken shape (missing or uneven lists) is left out
                if (shape == null || shape.lon == null || shape.lat == null || shape.lon.Length != shape.lat.Length || shape.lon.Length < 3) continue;
                MapShape mapShape = new MapShape { points = new Vector2[shape.lon.Length], triangles = shape.triangles ?? new int[0] };
                for (int i = 0; i < mapShape.points.Length; i++)
                {
                    mapShape.points[i] = RouteGeometry.ToMap(shape.lat[i], shape.lon[i]);
                    min = Vector2.Min(min, mapShape.points[i]);
                    max = Vector2.Max(max, mapShape.points[i]);
                }
                shapes.Add(mapShape);
            }
            foreach (IndiaOutline.Dot dot in outline.dots)
            {
                if (dot == null) continue;
                Vector2 point = RouteGeometry.ToMap(dot.lat, dot.lon);
                islandDots.Add(point);
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }

            // Without an outline file, fit the cities instead (so the roads still show)
            if (shapes.Count == 0 && database != null && database.cities != null)
            {
                foreach (CityData city in database.cities)
                {
                    Vector2 point = RouteGeometry.ToMap(city.lat, city.lon);
                    min = Vector2.Min(min, point);
                    max = Vector2.Max(max, point);
                }
            }
            mapBounds = min.x <= max.x ? new Rect(min, max - min) : new Rect(Vector2.zero, Vector2.one);
            BuildIslandGroups(outline);
        }

        // Finds where each island group is (its middle and its lowest point), for its name label
        private void BuildIslandGroups(IndiaOutline.OutlineFile outline)
        {
            groupCenters.Clear();
            groupLowest.Clear();
            foreach (IndiaOutline.Group group in outline.groups)
            {
                if (group == null) continue;
                Vector2 center = RouteGeometry.ToMap(group.lat, group.lon);
                groupCenters.Add(center);

                // The lowest island of the group: its label goes just below it
                // (the first shape is the mainland, so the island shapes start at 1)
                Vector2 lowest = center;
                for (int s = 1; s < shapes.Count; s++)
                {
                    foreach (Vector2 point in shapes[s].points)
                    {
                        if (IsNear(point, center) && point.y < lowest.y) lowest = point;
                    }
                }
                foreach (Vector2 point in islandDots)
                {
                    if (IsNear(point, center) && point.y < lowest.y) lowest = point;
                }
                groupLowest.Add(lowest);
            }
        }

        // True when an island is close enough to a group's middle to belong to that group
        // (the two groups, Andaman and Nicobar and Lakshadweep, are over 2,000 km apart)
        private static bool IsNear(Vector2 point, Vector2 groupCenter)
        {
            const float GroupRadiusKm = 700f;
            return (point - groupCenter).sqrMagnitude <= GroupRadiusKm * GroupRadiusKm;
        }

        // Every road of the network as a line of map points
        private void BuildRoads()
        {
            roadLines.Clear();
            if (database == null || database.roads == null) return;
            foreach (RoadData road in database.roads)
            {
                CityData from = database.City(road.from);
                if (from == null) continue; // a road to an unknown city (bad data): leave it out
                RouteGeometry geometry = new RouteGeometry(from.AsTown(0), road.towns ?? new TownData[0]);
                Vector2[] line = new Vector2[geometry.Points.Count];
                for (int i = 0; i < line.Length; i++) line[i] = geometry.Points[i].map;
                roadLines.Add(line);
            }
        }

        // A name label next to every city (dark if reached, grey if not)
        private void BuildLabels()
        {
            foreach (Text label in labels)
            {
                if (label == null) continue;
                // Outside play mode (editor screenshots) objects must be destroyed immediately
                if (Application.isPlaying) Destroy(label.gameObject);
                else DestroyImmediate(label.gameObject);
            }
            labels.Clear();
            if (database == null || database.cities == null) return;

            foreach (CityData city in database.cities)
            {
                GameObject labelObject = new GameObject("Label " + city.name, typeof(RectTransform));
                labelObject.transform.SetParent(transform, false);
                Text label = labelObject.AddComponent<Text>();
                label.font = LabelFont;
                label.fontSize = LabelFontSize;
                label.fontStyle = FontStyle.Bold;
                bool visited = IndiaProgress.HasCity(city.id);
                label.color = visited ? LabelVisited : LabelUnvisited;
                label.text = city.name;
                label.alignment = TextAnchor.MiddleLeft;
                label.raycastTarget = false;
                label.horizontalOverflow = HorizontalWrapMode.Overflow;

                RectTransform rect = label.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0f, 0.5f);
                rect.sizeDelta = LabelBoxSize;
                labels.Add(label);
            }
            BuildIslandLabels();
            PlaceLabels();
        }

        // A name label for every island group ("Lakshadweep", "Andaman and Nicobar Islands")
        private void BuildIslandLabels()
        {
            foreach (Text label in islandLabels)
            {
                if (label == null) continue;
                if (Application.isPlaying) Destroy(label.gameObject);
                else DestroyImmediate(label.gameObject);
            }
            islandLabels.Clear();

            foreach (IndiaOutline.Group group in IndiaOutline.Load().groups)
            {
                if (group == null) continue;
                GameObject labelObject = new GameObject("Label " + group.name, typeof(RectTransform));
                labelObject.transform.SetParent(transform, false);
                Text label = labelObject.AddComponent<Text>();
                label.font = LabelFont;
                label.fontSize = IslandLabelFontSize;
                label.fontStyle = FontStyle.Italic;
                label.color = OutlineColor; // blue, like the islands themselves
                label.text = group.name;
                label.alignment = TextAnchor.UpperCenter;
                label.raycastTarget = false;
                label.horizontalOverflow = HorizontalWrapMode.Wrap; // a long name goes on two lines

                RectTransform rect = label.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = IslandLabelBoxSize;
                islandLabels.Add(label);
            }
        }

        // Puts each island group's name just below its islands, or to their left when there is no room below
        private void PlaceIslandLabels()
        {
            Rect box = rectTransform.rect;
            for (int i = 0; i < islandLabels.Count && i < groupCenters.Count; i++)
            {
                RectTransform rect = islandLabels[i].rectTransform;
                Vector2 below = MapToLocal(groupLowest[i]) - box.center;
                float roomBelow = below.y - IslandLabelGap - IslandLabelBoxSize.y - (box.yMin - box.center.y);
                if (roomBelow >= 0f)
                {
                    // Centred under the lowest island
                    rect.pivot = new Vector2(0.5f, 1f);
                    islandLabels[i].alignment = TextAnchor.UpperCenter;
                    rect.anchoredPosition = below + new Vector2(0f, -IslandLabelGap);
                }
                else
                {
                    // To the left of the group (out in the sea, away from the mainland's city names)
                    Vector2 middle = MapToLocal(groupCenters[i]) - box.center;
                    rect.pivot = new Vector2(1f, 0.5f);
                    islandLabels[i].alignment = TextAnchor.MiddleRight;
                    rect.anchoredPosition = middle + new Vector2(-IslandLabelGap * 2f, 0f);
                }
            }
        }

        // How important each name is (same order as the labels): reached cities first, then the starting cities
        private readonly List<int> labelPriority = new List<int>();
        private const int PriorityReached = 2, PriorityStart = 1, PriorityOther = 0;

        // Puts each label beside its city's dot; where cities crowd together, only the most important names show
        private void PlaceLabels()
        {
            if (database == null) return;
            Rect box = rectTransform.rect;
            labelPriority.Clear();
            for (int i = 0; i < labels.Count && i < database.cities.Length; i++)
            {
                CityData city = database.cities[i];
                Vector2 point = MapToLocal(RouteGeometry.ToMap(city.lat, city.lon)) - box.center;
                labels[i].rectTransform.anchoredPosition = point + LabelOffset;
                labelPriority.Add(IndiaProgress.HasCity(city.id) ? PriorityReached : city.start ? PriorityStart : PriorityOther);
            }
            if (labelPriority.Count == labels.Count) MapLabelLayout.Declutter(labels, labelPriority);
            PlaceIslandLabels();
        }

        // Where a map position is drawn inside the box (one scale both ways, so India keeps its shape)
        private Vector2 MapToLocal(Vector2 mapKm)
        {
            Rect box = rectTransform.rect;
            float usableWidth = Mathf.Max(1f, box.width - Padding * 2f);
            float usableHeight = Mathf.Max(1f, box.height - Padding * 2f);
            float scale = Mathf.Min(usableWidth / Mathf.Max(mapBounds.width, 1f), usableHeight / Mathf.Max(mapBounds.height, 1f));
            return box.center + (mapKm - mapBounds.center) * scale;
        }

        // The box changed size: labels move with the map
        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            PlaceLabels();
        }

        // Builds all the triangles: the land wash, the outline, the islands, the roads and the city dots
        protected override void OnPopulateMesh(VertexHelper vertexHelper)
        {
            vertexHelper.Clear();
            if (shapes == null) return;

            foreach (MapShape shape in shapes)
            {
                // A soft wash of colour over the land (the triangles come ready-made in the outline file)
                Vector2[] local = new Vector2[shape.points.Length];
                for (int i = 0; i < local.Length; i++) local[i] = MapToLocal(shape.points[i]);
                for (int t = 0; t + 2 < shape.triangles.Length; t += 3)
                {
                    int a = shape.triangles[t], b = shape.triangles[t + 1], c = shape.triangles[t + 2];
                    if (a < 0 || b < 0 || c < 0 || a >= local.Length || b >= local.Length || c >= local.Length) continue; // bad data
                    AddTriangle(vertexHelper, local[a], local[b], local[c], LandColor);
                }

                // The coast and border
                for (int i = 0; i < local.Length; i++)
                {
                    AddLine(vertexHelper, local[i], local[(i + 1) % local.Length], OutlineColor, OutlineThickness);
                }
            }

            // The states: visited ones washed green, and a thin line between every two states
            // (official boundaries, from IndiaStates), so the map looks like the real map of India
            foreach (IndiaStates.State state in IndiaStates.States)
            {
                if (!IndiaProgress.HasState(state.Name)) continue;
                Vector2[] corners = state.Triangles;
                for (int i = 0; i + 2 < corners.Length; i += 3)
                {
                    AddTriangle(vertexHelper, MapToLocal(corners[i]), MapToLocal(corners[i + 1]), MapToLocal(corners[i + 2]), VisitedStateColor);
                }
            }
            foreach (Vector2[] border in IndiaStates.StateBorders)
            {
                for (int i = 1; i < border.Length; i++) AddLine(vertexHelper, MapToLocal(border[i - 1]), MapToLocal(border[i]), StateBorderColor, StateBorderThickness);
            }

            // Tiny islands (Lakshadweep and the smallest Andaman and Nicobar islands)
            foreach (Vector2 dot in islandDots) AddDot(vertexHelper, MapToLocal(dot), IslandDotRadius, OutlineColor);

            // The highways
            foreach (Vector2[] line in roadLines)
            {
                for (int i = 1; i < line.Length; i++) AddLine(vertexHelper, MapToLocal(line[i - 1]), MapToLocal(line[i]), RoadColor, RoadThickness);
            }

            // The cities: reached ones bigger and green, with a white ring
            if (database != null && database.cities != null)
            {
                foreach (CityData city in database.cities)
                {
                    Vector2 point = MapToLocal(RouteGeometry.ToMap(city.lat, city.lon));
                    if (IndiaProgress.HasCity(city.id))
                    {
                        AddDot(vertexHelper, point, VisitedDotRadius + 3f, Color.white);
                        AddDot(vertexHelper, point, VisitedDotRadius, VisitedColor);
                    }
                    else
                    {
                        AddDot(vertexHelper, point, CityDotRadius, UnvisitedColor);
                    }
                }
            }
        }

        // One flat triangle
        private static void AddTriangle(VertexHelper vertexHelper, Vector2 a, Vector2 b, Vector2 c, Color fill)
        {
            int first = vertexHelper.currentVertCount;
            vertexHelper.AddVert(a, fill, Vector2.zero);
            vertexHelper.AddVert(b, fill, Vector2.zero);
            vertexHelper.AddVert(c, fill, Vector2.zero);
            vertexHelper.AddTriangle(first, first + 1, first + 2);
        }

        // A thick straight line (one rectangle)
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

        // A filled round dot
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
                vertexHelper.AddTriangle(centerIndex, centerIndex + 1 + (i + 1) % DotSegments, centerIndex + 1 + i);
            }
        }
    }
}
