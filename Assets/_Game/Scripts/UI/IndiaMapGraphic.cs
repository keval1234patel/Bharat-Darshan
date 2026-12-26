using System.Collections.Generic;
using InfiniteRoad.Core;
using InfiniteRoad.Journey;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteRoad.UI
{
    // IndiaMapGraphic draws the "My India" map: a simple outline of the country, the game's highways,
    // and a dot with a name for every big city. Cities the player has reached are green; the others grey.
    // It is a UI graphic made of triangles (no picture files), like the mini-map.
    [RequireComponent(typeof(CanvasRenderer))]
    public class IndiaMapGraphic : MaskableGraphic
    {
        // A simplified outline of India's mainland (longitude, latitude), going round clockwise from Kutch.
        // It is only a sketch for children, good enough to recognise the shape of the country.
        private static readonly Vector2[] Outline =
        {
            new Vector2(68.4f, 23.6f), new Vector2(69.5f, 24.3f), new Vector2(70.6f, 25.7f), new Vector2(70.1f, 26.6f),
            new Vector2(69.6f, 27.2f), new Vector2(70.4f, 28.0f), new Vector2(71.9f, 27.9f), new Vector2(73.4f, 29.9f),
            new Vector2(74.5f, 30.9f), new Vector2(74.6f, 31.9f), new Vector2(75.3f, 32.3f), new Vector2(74.6f, 33.0f),
            new Vector2(73.9f, 34.6f), new Vector2(74.6f, 35.4f), new Vector2(77.8f, 35.5f), new Vector2(78.4f, 34.0f),
            new Vector2(78.9f, 32.5f), new Vector2(78.8f, 31.3f), new Vector2(80.2f, 30.4f), new Vector2(81.1f, 30.0f),
            new Vector2(80.1f, 28.8f), new Vector2(82.0f, 27.6f), new Vector2(84.1f, 27.4f), new Vector2(85.9f, 26.6f),
            new Vector2(88.1f, 26.4f), new Vector2(88.2f, 27.9f), new Vector2(88.9f, 27.3f), new Vector2(89.8f, 26.7f),
            new Vector2(92.1f, 26.9f), new Vector2(94.0f, 27.6f), new Vector2(95.5f, 28.3f), new Vector2(96.2f, 29.4f),
            new Vector2(97.4f, 28.2f), new Vector2(97.0f, 27.1f), new Vector2(95.2f, 26.0f), new Vector2(94.6f, 24.7f),
            new Vector2(94.1f, 23.2f), new Vector2(93.3f, 22.0f), new Vector2(92.6f, 22.0f), new Vector2(92.3f, 23.7f),
            new Vector2(91.9f, 24.2f), new Vector2(91.2f, 25.1f), new Vector2(89.9f, 25.3f), new Vector2(88.6f, 24.3f),
            new Vector2(88.8f, 23.2f), new Vector2(89.1f, 21.9f), new Vector2(88.0f, 21.6f), new Vector2(87.0f, 21.5f),
            new Vector2(86.8f, 20.8f), new Vector2(86.4f, 19.9f), new Vector2(85.2f, 19.5f), new Vector2(84.1f, 18.3f),
            new Vector2(82.3f, 17.0f), new Vector2(81.3f, 16.3f), new Vector2(80.3f, 15.6f), new Vector2(80.1f, 13.4f),
            new Vector2(79.9f, 11.5f), new Vector2(79.8f, 10.3f), new Vector2(78.9f, 9.2f), new Vector2(77.5f, 8.1f),
            new Vector2(76.6f, 8.9f), new Vector2(76.2f, 10.0f), new Vector2(75.8f, 11.6f), new Vector2(74.9f, 12.8f),
            new Vector2(74.4f, 14.5f), new Vector2(73.8f, 15.6f), new Vector2(73.3f, 17.0f), new Vector2(72.8f, 19.0f),
            new Vector2(72.8f, 20.5f), new Vector2(72.6f, 21.4f), new Vector2(72.5f, 22.3f), new Vector2(72.1f, 21.5f),
            new Vector2(70.8f, 20.7f), new Vector2(69.1f, 22.2f), new Vector2(69.7f, 22.8f),
        };

        // Line and dot sizes (UI pixels)
        private const float OutlineThickness = 5f;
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

        // Colours (Google palette)
        private static readonly Color OutlineColor = new Color32(0x1A, 0x73, 0xE8, 0xFF);   // blue
        private static readonly Color LandColor = new Color(0.1f, 0.45f, 0.9f, 0.08f);     // very light blue wash
        private static readonly Color RoadColor = new Color(0.37f, 0.39f, 0.41f, 0.6f);    // grey
        private static readonly Color VisitedColor = new Color32(0x34, 0xA8, 0x53, 0xFF);  // green
        private static readonly Color UnvisitedColor = new Color(0.6f, 0.62f, 0.64f, 1f);  // light grey
        private static readonly Color LabelVisited = new Color32(0x20, 0x21, 0x24, 0xFF);  // near black
        private static readonly Color LabelUnvisited = new Color32(0x80, 0x86, 0x8B, 0xFF);

        // The font for the city labels (set by GameUI)
        public Font LabelFont { get; set; }

        private NetworkDatabase database;                          // cities and roads to draw
        private readonly List<Vector2[]> roadLines = new List<Vector2[]>(); // every road as map points (km)
        private readonly List<Text> labels = new List<Text>();    // one name label per city
        private Vector2[] outlineMap;                              // the outline in map km
        private Rect mapBounds;                                    // the area to fit in the box (map km)

        // Shows a road network (call again to refresh the visited colours)
        public void Show(NetworkDatabase network)
        {
            database = network;
            if (outlineMap == null) BuildOutline();
            BuildRoads();
            BuildLabels();
            SetVerticesDirty();
        }

        // Turns the outline into map km and finds the area to show
        private void BuildOutline()
        {
            outlineMap = new Vector2[Outline.Length];
            Vector2 min = Vector2.one * float.MaxValue, max = Vector2.one * float.MinValue;
            for (int i = 0; i < Outline.Length; i++)
            {
                outlineMap[i] = RouteGeometry.ToMap(Outline[i].y, Outline[i].x);
                min = Vector2.Min(min, outlineMap[i]);
                max = Vector2.Max(max, outlineMap[i]);
            }
            mapBounds = new Rect(min, max - min);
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
            PlaceLabels();
        }

        // Puts each label beside its city's dot
        private void PlaceLabels()
        {
            if (database == null) return;
            Rect box = rectTransform.rect;
            for (int i = 0; i < labels.Count && i < database.cities.Length; i++)
            {
                CityData city = database.cities[i];
                Vector2 point = MapToLocal(RouteGeometry.ToMap(city.lat, city.lon)) - box.center;
                labels[i].rectTransform.anchoredPosition = point + LabelOffset;
            }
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

        // Builds all the triangles: the land wash, the outline, the roads and the city dots
        protected override void OnPopulateMesh(VertexHelper vertexHelper)
        {
            vertexHelper.Clear();
            if (outlineMap == null) return;

            // A soft wash of colour over the land (a fan from the middle works for this rounded shape)
            Vector2 middle = MapToLocal(mapBounds.center);
            for (int i = 0; i < outlineMap.Length; i++)
            {
                Vector2 a = MapToLocal(outlineMap[i]);
                Vector2 b = MapToLocal(outlineMap[(i + 1) % outlineMap.Length]);
                AddTriangle(vertexHelper, middle, a, b, LandColor);
            }

            // The country's outline
            for (int i = 0; i < outlineMap.Length; i++)
            {
                AddLine(vertexHelper, MapToLocal(outlineMap[i]), MapToLocal(outlineMap[(i + 1) % outlineMap.Length]), OutlineColor, OutlineThickness);
            }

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
