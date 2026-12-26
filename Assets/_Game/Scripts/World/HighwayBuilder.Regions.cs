using InfiniteRoad.Util;
using UnityEngine;

namespace InfiniteRoad.World
{
    // The regional countryside (the rest of HighwayBuilder is in HighwayBuilder.cs).
    // As the runner crosses India, the land beside the road changes with the state:
    //   - Plains   : today's look - shady avenues, green wheat, yellow mustard, a few toddy palms
    //   - Desert   : sand and rolling dunes, thorny khejri trees, cactus, and now and then a camel
    //   - Tropical : coconut palms everywhere, banana plants by the road, bright green paddy
    //   - Forest   : thick forest close to the road, big trees and green hills on the horizon
    //   - Deccan   : dry fields, dark soil and piles of huge round granite boulders
    public static partial class HighwayBuilder
    {
        // ---------- "Countryside" mesh slots (boulders, dunes, hills, camels, cactus, banana plants) ----------
        private const int PropRock = 0, PropSand = 1, PropBark = 2, PropLeavesDark = 3, PropLeavesLight = 4;
        private const int PropSlotCount = 5;

        // The materials of the countryside mesh, in slot order (fallbacks for an older theme)
        private static Material[] PropMaterials(WorldTheme theme)
        {
            return new[]
            {
                theme.rock != null ? theme.rock : theme.concrete,
                theme.sand != null ? theme.sand : theme.fieldDry,
                theme.bark, theme.leavesDark, theme.leavesLight
            };
        }

        // ---------- Amounts per region ----------

        // Far trees on each side, and how many of them are palms
        private const int DesertFarTrees = 3;
        private const int TropicalFarTrees = 8;
        private const double TropicalPalmChance = 0.75;
        private const int ForestFarTrees = 12;
        private const int ForestEdgeTrees = 5;       // extra trees close to the road: the forest begins right behind the verge
        private const int DeccanFarTrees = 3;
        private const double DeccanPalmChance = 0.4;

        // Chances, per side of a chunk
        private const double DesertAvenueGapChance = 0.65;  // the desert road has only a few trees
        private const double TropicalAvenuePalmChance = 0.5;
        private const double CamelChance = 0.12;
        private const double HillChance = 0.4;
        private const double BananaChance = 0.6;

        // Where the far scenery stands (meters from the road centre)
        private const float DuneMinX = 45f;
        private const float HillMinX = 115f;
        private const float BoulderMinX = 18f;

        // Round shapes are kept low-detail: there are many of them
        private const int LowRings = 5;
        private const int LowSegments = 9;

        // ------------------------------------------------------------------
        // Choosing by region
        // ------------------------------------------------------------------

        // The roadside avenue of trees, region by region
        private static void AddRegionalAvenue(MeshBuilder trees, System.Random random, float side, float length,
            float skipFrom, float skipTo, ScenicRegion region)
        {
            switch (region)
            {
                case ScenicRegion.Desert:
                    // A few thorny khejri trees, far apart
                    for (float z = AvenueSpacing * 0.5f; z < length; z += AvenueSpacing)
                    {
                        if (random.NextDouble() < DesertAvenueGapChance) continue;
                        float treeZ = z + RandomRange(random, -1.5f, 1.5f);
                        if (treeZ > skipFrom && treeZ < skipTo) continue;
                        AddKhejri(trees, random, new Vector3(side * RandomRange(random, 10f, 12.5f), VergeTop, treeZ), RandomRange(random, 0.8f, 1.1f));
                    }
                    break;
                case ScenicRegion.Tropical:
                    // Coconut palms between the shady trees
                    for (float z = AvenueSpacing * 0.5f; z < length; z += AvenueSpacing)
                    {
                        if (random.NextDouble() < AvenueGapChance) continue;
                        float treeZ = z + RandomRange(random, -1.5f, 1.5f);
                        if (treeZ > skipFrom && treeZ < skipTo) continue;
                        Vector3 position = new Vector3(side * RandomRange(random, 9.8f, 11.5f), VergeTop, treeZ);
                        if (random.NextDouble() < TropicalAvenuePalmChance) AddCoconutPalm(trees, random, position, RandomRange(random, 0.9f, 1.15f));
                        else AddTree(trees, random, position, RandomRange(random, 0.85f, 1.2f), true);
                    }
                    break;
                default:
                    AddAvenueTrees(trees, random, side, length, skipFrom, skipTo);
                    break;
            }
        }

        // Small plants along the verge, region by region
        private static void AddRegionalBushes(MeshBuilder trees, MeshBuilder props, System.Random random, float side, float length, ScenicRegion region)
        {
            switch (region)
            {
                case ScenicRegion.Desert:
                    // Cactus clumps instead of green bushes
                    int cactusCount = random.Next(1, 4);
                    for (int i = 0; i < cactusCount; i++)
                    {
                        AddCactus(props, random, new Vector3(side * RandomRange(random, 11.5f, 14f), VergeTop, RandomRange(random, 1f, length - 1f)));
                    }
                    break;
                case ScenicRegion.Tropical:
                    AddBushes(trees, random, side, length);
                    if (random.NextDouble() < BananaChance)
                    {
                        AddBanana(props, random, new Vector3(side * RandomRange(random, 12.5f, 14.5f), VergeTop, RandomRange(random, 2f, length - 2f)));
                    }
                    break;
                default:
                    AddBushes(trees, random, side, length);
                    break;
            }
        }

        // Everything further away: tree lines, dunes, hills, boulders and camels.
        //   clearFar - a famous monument stands on this side: keep the land open so it can be seen
        private static void AddRegionalFarScenery(MeshBuilder trees, MeshBuilder props, System.Random random, float side, float length,
            float minX, ScenicRegion region, bool clearFar)
        {
            if (clearFar)
            {
                // Only a couple of small trees close to the road; the view of the monument stays open
                AddFarTreeLine(trees, random, side, length, minX, minX + 10f, 2, PalmChance, 0.9f, 1.3f);
                return;
            }

            switch (region)
            {
                case ScenicRegion.Desert:
                    for (int i = 0; i < DesertFarTrees; i++)
                    {
                        AddKhejri(trees, random, new Vector3(side * RandomRange(random, minX, FieldsOuter - 10f), FieldTop, RandomRange(random, 0f, length)),
                            RandomRange(random, 1f, 1.5f));
                    }
                    AddDune(props, random, new Vector3(side * RandomRange(random, DuneMinX, FieldsOuter - 20f), FieldTop, RandomRange(random, 0f, length)));
                    if (random.NextDouble() < CamelChance)
                    {
                        AddCamel(props, random, new Vector3(side * RandomRange(random, 18f, 35f), FieldTop, RandomRange(random, 3f, length - 3f)));
                    }
                    break;

                case ScenicRegion.Tropical:
                    AddFarTreeLine(trees, random, side, length, minX, FieldsOuter - 10f, TropicalFarTrees, TropicalPalmChance, 1.1f, 1.8f, true);
                    break;

                case ScenicRegion.Forest:
                    // The forest starts right behind the verge, then big trees all the way to the hills
                    AddFarTreeLine(trees, random, side, length, VergeOuter + 4f, VergeOuter + 25f, ForestEdgeTrees, 0, 1.1f, 1.6f);
                    AddFarTreeLine(trees, random, side, length, minX, FieldsOuter - 10f, ForestFarTrees, 0, 1.4f, 2.3f);
                    if (random.NextDouble() < HillChance)
                    {
                        AddHill(props, random, new Vector3(side * RandomRange(random, HillMinX, FieldsOuter + 10f), FieldTop, RandomRange(random, 0f, length)));
                    }
                    break;

                case ScenicRegion.Deccan:
                    AddFarTreeLine(trees, random, side, length, minX, FieldsOuter - 10f, DeccanFarTrees, DeccanPalmChance, 1.1f, 1.7f);
                    int piles = random.Next(1, 3);
                    for (int i = 0; i < piles; i++)
                    {
                        AddBoulders(props, random, new Vector3(side * RandomRange(random, BoulderMinX, FieldsOuter - 30f), FieldTop, RandomRange(random, 0f, length)));
                    }
                    break;

                default:
                    AddFarTrees(trees, random, side, length, minX);
                    break;
            }
        }

        // A line of trees (and palms) scattered between two distances from the road.
        //   coconut - the palms are coconut palms (the south) instead of toddy palms
        private static void AddFarTreeLine(MeshBuilder trees, System.Random random, float side, float length, float minX, float maxX,
            int count, double palmChance, float minScale, float maxScale, bool coconut = false)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 position = new Vector3(side * RandomRange(random, minX, maxX), FieldTop, RandomRange(random, 0f, length));
                if (random.NextDouble() < palmChance)
                {
                    if (coconut) AddCoconutPalm(trees, random, position, RandomRange(random, 1f, 1.3f));
                    else AddPalm(trees, random, position, RandomRange(random, 0.9f, 1.2f));
                }
                else
                {
                    AddTree(trees, random, position, RandomRange(random, minScale, maxScale), false);
                }
            }
        }

        // ------------------------------------------------------------------
        // Trees and plants
        // ------------------------------------------------------------------

        // A coconut palm: a tall trunk that curves as it rises, a crown of long arching fronds and a bunch of coconuts
        private static void AddCoconutPalm(MeshBuilder builder, System.Random random, Vector3 basePosition, float scale)
        {
            const int trunkPieces = 5;
            const int frondCount = 14;
            float height = RandomRange(random, 8f, 11f) * scale;
            float pieceHeight = height / trunkPieces;
            float yaw = RandomRange(random, 0f, 360f);
            float bendPerPiece = RandomRange(random, 3f, 6f); // each piece leans a little more: a graceful curve

            // The trunk, piece by piece, each leaning further
            Vector3 point = basePosition;
            for (int i = 0; i < trunkPieces; i++)
            {
                Quaternion lean = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(bendPerPiece * (i + 1), 0f, 0f);
                builder.SetTransform(point, lean);
                builder.AddCylinder(Vector3.zero, 0.2f * scale * (1f - i * 0.08f), pieceHeight + 0.05f, 7, TreeBark, false, false);
                point += lean * (Vector3.up * pieceHeight);
            }
            builder.ResetTransform();

            // Coconuts under the crown
            for (int i = 0; i < 4; i++)
            {
                float angle = i * 90f * Mathf.Deg2Rad;
                builder.AddEllipsoid(point + new Vector3(Mathf.Cos(angle), -0.3f, Mathf.Sin(angle)) * (0.28f * scale),
                    Vector3.one * (0.17f * scale), 4, 6, TreeBark);
            }

            // Long fronds arching out and down; each frond is two pieces, the outer one hanging lower
            for (int i = 0; i < frondCount; i++)
            {
                float frondYaw = i * 360f / frondCount + RandomRange(random, -8f, 8f);
                float rise = RandomRange(random, -20f, 5f);
                float frondLength = RandomRange(random, 2f, 2.6f) * scale;
                int slot = i % 3 == 0 ? TreeLeavesLight : TreeLeavesDark;
                Quaternion inner = Quaternion.Euler(0f, frondYaw, 0f) * Quaternion.Euler(rise, 0f, 0f);
                builder.SetTransform(point, inner);
                builder.AddBox(new Vector3(0f, 0f, frondLength * 0.5f), new Vector3(0.55f * scale, 0.03f, frondLength), slot);
                Vector3 elbow = point + inner * (Vector3.forward * frondLength);
                Quaternion outer = Quaternion.Euler(0f, frondYaw, 0f) * Quaternion.Euler(rise + 35f, 0f, 0f);
                builder.SetTransform(elbow, outer);
                builder.AddBox(new Vector3(0f, 0f, frondLength * 0.45f), new Vector3(0.45f * scale, 0.03f, frondLength * 0.9f), slot);
            }
            builder.ResetTransform();
        }

        // A khejri tree of the Thar desert: a short, crooked trunk and a flat, thin, umbrella-shaped crown
        private static void AddKhejri(MeshBuilder builder, System.Random random, Vector3 basePosition, float scale)
        {
            float trunkHeight = 2.6f * scale;
            Quaternion lean = Quaternion.Euler(RandomRange(random, -8f, 8f), 0f, RandomRange(random, -8f, 8f));
            builder.SetTransform(basePosition, lean);
            builder.AddCylinder(Vector3.zero, 0.16f * scale, trunkHeight, 7, TreeBark, false, false);
            builder.ResetTransform();

            Vector3 top = basePosition + lean * (Vector3.up * trunkHeight);
            builder.AddEllipsoid(top + Vector3.up * (0.3f * scale), new Vector3(2.4f, 0.55f, 2.2f) * scale, LowRings, CrownSegments,
                TreeLeavesLight, 0.12f, random.Next(), 1.5f);
            builder.AddEllipsoid(top + new Vector3(0.7f, 0.65f, -0.4f) * scale, new Vector3(1.4f, 0.45f, 1.3f) * scale, LowRings, LowSegments,
                TreeLeavesDark, 0.12f, random.Next(), 1.5f);
        }

        // A banana plant: a green stem with big, wide leaves arching out of the top
        private static void AddBanana(MeshBuilder builder, System.Random random, Vector3 basePosition)
        {
            const int leafCount = 6;
            float height = RandomRange(random, 1.8f, 2.6f);
            builder.AddCylinder(basePosition, 0.14f, height, 7, PropLeavesLight, false, false);
            Vector3 top = basePosition + Vector3.up * height;
            for (int i = 0; i < leafCount; i++)
            {
                float yaw = i * 360f / leafCount + RandomRange(random, -15f, 15f);
                builder.SetTransform(top, Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(RandomRange(random, -35f, -10f), 0f, 0f));
                builder.AddBox(new Vector3(0f, 0f, 0.85f), new Vector3(0.55f, 0.03f, 1.7f), i % 2 == 0 ? PropLeavesLight : PropLeavesDark);
            }
            builder.ResetTransform();
        }

        // A clump of desert cactus (euphorbia): a few ribbed green columns of different heights
        private static void AddCactus(MeshBuilder builder, System.Random random, Vector3 basePosition)
        {
            int columns = random.Next(3, 6);
            for (int i = 0; i < columns; i++)
            {
                Vector3 offset = new Vector3(RandomRange(random, -0.5f, 0.5f), 0f, RandomRange(random, -0.5f, 0.5f));
                float height = RandomRange(random, 0.8f, 2f);
                builder.AddCylinder(basePosition + offset, 0.13f, height, 6, PropLeavesDark, true, false);
            }
        }

        // ------------------------------------------------------------------
        // Land shapes
        // ------------------------------------------------------------------

        // A big, soft sand dune, half sunk into the ground
        private static void AddDune(MeshBuilder builder, System.Random random, Vector3 basePosition)
        {
            Vector3 radii = new Vector3(RandomRange(random, 18f, 32f), RandomRange(random, 4f, 8f), RandomRange(random, 14f, 24f));
            builder.AddEllipsoid(basePosition + Vector3.down * (radii.y * 0.35f), radii, LowRings, 12, PropSand, 0.04f, random.Next(), 6f);
        }

        // A wooded hill on the horizon
        private static void AddHill(MeshBuilder builder, System.Random random, Vector3 basePosition)
        {
            Vector3 radii = new Vector3(RandomRange(random, 30f, 45f), RandomRange(random, 14f, 24f), RandomRange(random, 25f, 40f));
            builder.AddEllipsoid(basePosition + Vector3.down * (radii.y * 0.25f), radii, 6, 12, PropLeavesDark, 0.07f, random.Next(), 8f);
        }

        // A pile of huge, round granite boulders, the kind balanced on each other across the Deccan
        private static void AddBoulders(MeshBuilder builder, System.Random random, Vector3 basePosition)
        {
            int count = random.Next(2, 5);
            float bottom = basePosition.y;
            for (int i = 0; i < count; i++)
            {
                float size = RandomRange(random, 1.4f, 3.6f) * (i == 0 ? 1.3f : 1f);
                Vector3 offset = i == 0 ? Vector3.zero : new Vector3(RandomRange(random, -2.5f, 2.5f), 0f, RandomRange(random, -2.5f, 2.5f));
                // Every third rock sits on top of the pile
                float y = i > 0 && i % 3 == 0 ? bottom + size * 1.4f : bottom + size * 0.55f;
                builder.AddEllipsoid(new Vector3(basePosition.x + offset.x, y, basePosition.z + offset.z),
                    new Vector3(size * 1.15f, size * 0.85f, size), LowRings, LowSegments, PropRock, 0.12f, random.Next(), 2f);
            }
        }

        // ------------------------------------------------------------------
        // Animals
        // ------------------------------------------------------------------

        // A camel standing in the desert: long legs, a humped body, a curved neck and a small head
        private static void AddCamel(MeshBuilder builder, System.Random random, Vector3 basePosition)
        {
            Quaternion turn = Quaternion.Euler(0f, RandomRange(random, 0f, 360f), 0f);
            const float legHeight = 1.3f;

            // Legs (four thin columns)
            foreach (Vector2 leg in new[] { new Vector2(-0.6f, -0.25f), new Vector2(-0.6f, 0.25f), new Vector2(0.6f, -0.25f), new Vector2(0.6f, 0.25f) })
            {
                builder.AddCylinder(basePosition + turn * new Vector3(leg.x, 0f, leg.y), 0.08f, legHeight + 0.2f, 6, PropBark, false, false);
            }

            // Body and hump
            Vector3 body = basePosition + turn * new Vector3(0f, legHeight + 0.35f, 0f);
            builder.SetTransform(body, turn);
            builder.AddEllipsoid(Vector3.zero, new Vector3(0.95f, 0.45f, 0.4f), LowRings, LowSegments, PropBark);
            builder.AddEllipsoid(new Vector3(-0.05f, 0.42f, 0f), new Vector3(0.42f, 0.35f, 0.3f), LowRings, LowSegments, PropBark);

            // Neck: rises forward from the chest, then the head points ahead
            builder.SetTransform(body + turn * new Vector3(0.8f, 0.1f, 0f), turn * Quaternion.Euler(0f, 0f, -35f));
            builder.AddCylinder(Vector3.zero, 0.13f, 1f, 6, PropBark, false, false);
            Vector3 head = body + turn * new Vector3(1.4f, 0.95f, 0f);
            builder.SetTransform(head, turn);
            builder.AddEllipsoid(Vector3.zero, new Vector3(0.3f, 0.15f, 0.14f), 4, 7, PropBark);
            builder.ResetTransform();
        }
    }
}
