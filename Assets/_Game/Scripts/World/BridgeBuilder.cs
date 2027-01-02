using System.Collections.Generic;
using InfiniteRoad.Util;
using UnityEngine;

namespace InfiniteRoad.World
{
    // Which part of a bridge a road chunk is
    public enum BridgePart
    {
        Start,   // the river bank going down to the water, the start of the bridge
        Middle,  // over open water
        End      // the far bank coming back up
    }

    // BridgeBuilder builds the road chunks where a highway crosses a real river (from the map data):
    // the road runs on a concrete bridge deck with railings and lamp posts, held up by round piers,
    // high above a wide river with sloping mud banks and a few wooden country boats.
    // The road surface stays at the same height as everywhere else, so the runner simply runs across.
    public static class BridgeBuilder
    {
        // Heights (metres). The road top is at 0, like every other chunk.
        private const float WaterY = -5.5f;           // the river's surface
        private const float RiverBedY = -7f;          // where the banks end, under the water
        private const float FieldY = -0.12f;          // the fields beside a normal road (where the banks begin)
        private const float DeckDepth = 1.4f;         // the thickness of the concrete deck under the road
        private const float BankLength = 9f;          // how far the bank slopes down into the river (along the road)

        // Share of the river's water (along the road) that is kept as grassy land at the two ends of the bridge.
        // 0.25 makes the water 25 % shorter than the bridge allows (players saw too much river).
        private const float LandShare = 0.25f;

        // Widths (metres from the road centre)
        private const float RiverHalfWidth = 170f;    // water and banks reach this far to both sides
        private const float FootpathWidth = 0.9f;     // raised footpath on both edges of the deck
        private const float FootpathHeight = 0.22f;
        private const float RailingInset = 0.15f;     // the railing stands this far in from the deck's outer edge

        // Railings and lamps
        private const float RailingHeight = 1.05f;
        private const float RailPostSpacing = 2.5f;
        private const float RailPostSize = 0.14f;
        private const float RailThickness = 0.1f;
        private const float LampSpacing = 15f;
        private const float LampHeight = 7f;

        // Piers: one pair of round columns in the middle of each chunk over water
        private const float PierRadius = 0.75f;
        private const float PierX = 3.6f;
        private const int PierSides = 12;

        // Boats on the river
        private const float BoatChance = 0.7f;        // chance of boats in a middle chunk
        private const float BoatMinX = 18f;           // never right under the bridge
        private const float BoatMaxX = 70f;

        // The river board at the start of the bridge
        private static readonly Vector2 RiverBoardSize = new Vector2(4.6f, 1.25f);

        // Material slots of the bridge mesh
        private const int SlotConcrete = 0;
        private const int SlotRailing = 1;
        private const int SlotWater = 2;
        private const int SlotBank = 3;
        private const int SlotWood = 4;
        private const int SlotStripes = 5;
        private const int SlotGrass = 6;   // the grassy land at the ends of the bridge
        private const int SlotCount = 7;

        // Builds one bridge chunk.
        //   part       - start bank, open water or far bank
        //   riverName  - written on the board at the start of the bridge (e.g. "NARMADA RIVER")
        //   bridgeChunks - how many chunks the whole bridge has (sets how much land is kept at each end)
        public static void Build(Transform parent, WorldTheme theme, float length, System.Random random, List<Mesh> ownedMeshes,
            BridgePart part, string riverName, int bridgeChunks = 4)
        {
            float land = LandLength(length, bridgeChunks); // grassy land before the bank, on the first and last chunk

            // The road surface and its lane markings: exactly like a normal road
            HighwayBuilder.BuildRoadSurface(parent, theme, length, random, ownedMeshes);

            MeshBuilder builder = new MeshBuilder(SlotCount);
            float deckHalf = StreetLayout.RoadHalfWidth + FootpathWidth;

            AddDeck(builder, length, deckHalf);
            AddRailings(builder, length, deckHalf);
            AddRiver(builder, length, part, land);
            if (part == BridgePart.Middle)
            {
                AddPiers(builder, length * 0.5f);
                if (random.NextDouble() < BoatChance) AddBoats(builder, random, length);
            }
            else
            {
                // An abutment (end wall) where the bridge meets the bank
                float wallZ = part == BridgePart.Start ? land + 0.5f : length - land - 0.5f;
                const float deckBottom = -0.2f; // the underside of the road slab
                builder.AddBox(new Vector3(0f, (RiverBedY + deckBottom) * 0.5f, wallZ), new Vector3(deckHalf * 2f, deckBottom - RiverBedY, 1f), SlotConcrete, 2f, true);
                float waterFrom = land + BankLength; // where the water starts, counted from the chunk's land end
                AddPiers(builder, part == BridgePart.Start ? (waterFrom + length) * 0.5f : (length - waterFrom) * 0.5f);
            }

            HighwayBuilder.CreateMeshObject("Bridge", parent, builder.Build("Bridge"),
                new[] { theme.concrete, theme.plasticWhite, theme.water != null ? theme.water : theme.glass,
                        theme.shoulder, theme.wood, theme.hazardStripes,
                        theme.grassVerge != null ? theme.grassVerge : theme.fieldGreen }, ownedMeshes, true);

            // The river's name on a board at the start of the bridge, on the left like Indian road signs
            if (part == BridgePart.Start && !string.IsNullOrEmpty(riverName))
            {
                Vector3 boardCenter = new Vector3(-(deckHalf + 0.9f), 2.4f, 2f);
                RoadsideSigns.CreatePanel(parent, theme, boardCenter, RiverBoardSize, riverName.ToUpperInvariant(), "BRIDGE", ownedMeshes);
            }
        }

        // The concrete deck under the road, and the raised footpaths along its edges (with striped kerbs)
        private static void AddDeck(MeshBuilder builder, float length, float deckHalf)
        {
            builder.AddBox(new Vector3(0f, -0.2f - DeckDepth * 0.5f, length * 0.5f), new Vector3(deckHalf * 2f, DeckDepth, length), SlotConcrete, 2f);
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * (StreetLayout.RoadHalfWidth + FootpathWidth * 0.5f);
                builder.AddBox(new Vector3(x, FootpathHeight * 0.5f - 0.1f, length * 0.5f), new Vector3(FootpathWidth, FootpathHeight + 0.2f, length), SlotConcrete, 2f, true);

                // Black-and-yellow painted kerb stones, like on Indian bridges
                float kerbX = side * (StreetLayout.RoadHalfWidth + 0.06f);
                for (float z = 0f; z < length - 0.01f; z += 1f)
                {
                    builder.AddBox(new Vector3(kerbX, FootpathHeight * 0.5f, z + 0.5f), new Vector3(0.12f, FootpathHeight, 1f), SlotStripes, 1f, true);
                }
            }
        }

        // White railings (posts and two rails) on both edges, and a lamp post every 15 m
        private static void AddRailings(MeshBuilder builder, float length, float deckHalf)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * (deckHalf - RailingInset);
                for (float z = 0f; z < length - 0.01f; z += RailPostSpacing)
                {
                    builder.AddBox(new Vector3(x, FootpathHeight + RailingHeight * 0.5f, z), new Vector3(RailPostSize, RailingHeight, RailPostSize), SlotRailing, 1f, true);
                }
                foreach (float railHeight in new[] { RailingHeight, RailingHeight * 0.5f })
                {
                    builder.AddBox(new Vector3(x, FootpathHeight + railHeight, length * 0.5f), new Vector3(RailThickness, RailThickness, length), SlotRailing, 1f);
                }

                // Lamp posts: a pole, an arm over the road and a lamp head
                for (float z = LampSpacing * 0.5f; z < length; z += LampSpacing)
                {
                    builder.AddCylinder(new Vector3(x, FootpathHeight, z), 0.09f, LampHeight, 8, SlotConcrete);
                    builder.AddBox(new Vector3(x - side * 0.8f, FootpathHeight + LampHeight, z), new Vector3(1.6f, 0.1f, 0.1f), SlotConcrete, 1f);
                    builder.AddBox(new Vector3(x - side * 1.5f, FootpathHeight + LampHeight - 0.12f, z), new Vector3(0.5f, 0.16f, 0.25f), SlotRailing, 1f);
                }
            }
        }

        // How much grassy land (metres along the road) the first and last chunk keep before the bank:
        // LandShare of the water the bridge would otherwise show, split between its two ends.
        //   length       - one chunk's length
        //   bridgeChunks - how many chunks the whole bridge has
        private static float LandLength(float length, int bridgeChunks)
        {
            float fullWater = Mathf.Max(0f, bridgeChunks * length - 2f * BankLength); // water with no land kept
            float land = fullWater * LandShare * 0.5f;
            return Mathf.Clamp(land, 0f, length - BankLength - 2f); // always leave some water in the end chunks
        }

        // The water, and on the first and last chunk the grassy land and the sloping mud bank down to the water
        //   land - metres of grassy land at the chunk's outer edge before the bank starts (first and last chunk)
        private static void AddRiver(MeshBuilder builder, float length, BridgePart part, float land)
        {
            // The water surface across the whole width (under the land it is hidden)
            AddFlat(builder, -RiverHalfWidth, RiverHalfWidth, 0f, length, WaterY, SlotWater, 6f);

            if (part == BridgePart.Middle) return;

            bool start = part == BridgePart.Start;
            // The land: flat grass at field level from the chunk's outer edge
            if (land > 0f)
            {
                float landFrom = start ? 0f : length - land;
                AddFlat(builder, -RiverHalfWidth, RiverHalfWidth, landFrom, landFrom + land, FieldY, SlotGrass, 4f);
            }

            // The bank: from field level where the land ends down below the water
            float topZ = start ? land : length - land;
            float bottomZ = start ? land + BankLength : length - land - BankLength;
            Vector3 normal = new Vector3(0f, 1f, start ? 0.6f : -0.6f).normalized;
            builder.AddQuad(
                new Vector3(-RiverHalfWidth, FieldY, topZ), new Vector3(RiverHalfWidth, FieldY, topZ),
                new Vector3(RiverHalfWidth, RiverBedY, bottomZ), new Vector3(-RiverHalfWidth, RiverBedY, bottomZ),
                normal,
                new Vector2(-RiverHalfWidth / 4f, 0f), new Vector2(RiverHalfWidth / 4f, 0f),
                new Vector2(RiverHalfWidth / 4f, BankLength / 4f), new Vector2(-RiverHalfWidth / 4f, BankLength / 4f), SlotBank);
        }

        // A flat, upward-facing rectangle (used for the water)
        private static void AddFlat(MeshBuilder builder, float fromX, float toX, float fromZ, float toZ, float y, int slot, float uvTile)
        {
            builder.AddQuad(
                new Vector3(fromX, y, fromZ), new Vector3(toX, y, fromZ), new Vector3(toX, y, toZ), new Vector3(fromX, y, toZ),
                Vector3.up,
                new Vector2(fromX / uvTile, fromZ / uvTile), new Vector2(toX / uvTile, fromZ / uvTile),
                new Vector2(toX / uvTile, toZ / uvTile), new Vector2(fromX / uvTile, toZ / uvTile), slot);
        }

        // A pair of round piers from the river bed up to the deck, with a cross beam (pier cap) on top
        private static void AddPiers(MeshBuilder builder, float z)
        {
            float pierHeight = -0.2f - DeckDepth - RiverBedY;
            foreach (float side in new[] { -1f, 1f })
            {
                builder.AddCylinder(new Vector3(side * PierX, RiverBedY, z), PierRadius, pierHeight, PierSides, SlotConcrete);
            }
            builder.AddBox(new Vector3(0f, -0.2f - DeckDepth - 0.4f, z), new Vector3(PierX * 2f + 2.4f, 0.8f, 2f), SlotConcrete, 2f);
        }

        // One or two wooden country boats out on the river, away from the bridge
        private static void AddBoats(MeshBuilder builder, System.Random random, float length)
        {
            int count = 1 + random.Next(2);
            for (int i = 0; i < count; i++)
            {
                float side = random.NextDouble() < 0.5 ? -1f : 1f;
                float x = side * Mathf.Lerp(BoatMinX, BoatMaxX, (float)random.NextDouble());
                float z = Mathf.Lerp(4f, length - 4f, (float)random.NextDouble());
                float angle = (float)random.NextDouble() * 360f;
                AddBoat(builder, new Vector3(x, WaterY, z), angle);
            }
        }

        // A simple wooden boat: a long hull, raised pointed ends, and a curved canopy of woven mats in the middle
        private static void AddBoat(MeshBuilder builder, Vector3 position, float angle)
        {
            const float hullLength = 6f;
            const float hullWidth = 1.5f;
            const float hullHeight = 0.55f;

            builder.SetTransform(position, Quaternion.Euler(0f, angle, 0f));
            builder.AddBox(new Vector3(0f, hullHeight * 0.3f, 0f), new Vector3(hullWidth, hullHeight, hullLength * 0.7f), SlotWood, 1f, true);
            foreach (float end in new[] { -1f, 1f })
            {
                // The narrower, higher bow and stern
                builder.AddBox(new Vector3(0f, hullHeight * 0.5f, end * hullLength * 0.42f), new Vector3(hullWidth * 0.55f, hullHeight * 1.2f, hullLength * 0.2f), SlotWood, 1f, true);
            }
            builder.AddBox(new Vector3(0f, hullHeight + 0.45f, 0f), new Vector3(hullWidth * 0.9f, 0.9f, hullLength * 0.3f), SlotBank, 1f, true);
            builder.ResetTransform();
        }
    }
}
