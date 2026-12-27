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
        // PropRockWarm / PropRockDark: pinkish granite and dark weathered stone, so rock piles are not all one grey
        private const int PropRock = 0, PropSand = 1, PropBark = 2, PropLeavesDark = 3, PropLeavesLight = 4,
            PropRockWarm = 5, PropRockDark = 6;
        private const int PropSlotCount = 8; // slot 7 is the snow (HighwayBuilder.Mountains.cs)

        // Colours of the two extra rock shades (multiplied with the rock texture)
        private static readonly Color WarmRockTint = new Color(1.08f, 0.9f, 0.78f);
        private static readonly Color DarkRockTint = new Color(0.62f, 0.6f, 0.56f);

        // The countryside materials made for a theme (made once, then shared by every chunk)
        private static WorldTheme propPaletteTheme;
        private static Material[] propPalette;

        // The materials of the countryside mesh, in slot order (fallbacks for an older theme)
        private static Material[] PropMaterials(WorldTheme theme)
        {
            if (propPalette != null && propPaletteTheme == theme) return propPalette; // already made
            Material rock = theme.rock != null ? theme.rock : theme.concrete;
            propPalette = new[]
            {
                rock,
                theme.sand != null ? theme.sand : theme.fieldDry,
                theme.bark, theme.leavesDark, theme.leavesLight,
                TintedCopy(rock, WarmRockTint, "RockWarm", false),
                TintedCopy(rock, DarkRockTint, "RockDark", false),
                TintedCopy(rock, SnowColor, "Snow", true)
            };
            propPaletteTheme = theme;
            return propPalette;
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
                        if (HidesSign(side, treeZ)) continue; // keep the roadside board in view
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
                        if (HidesSign(side, treeZ)) continue; // keep the roadside board in view
                        Vector3 position = new Vector3(side * RandomRange(random, 9.8f, 11.5f), VergeTop, treeZ);
                        if (random.NextDouble() < TropicalAvenuePalmChance) AddCoconutPalm(trees, random, position, RandomRange(random, 0.9f, 1.15f));
                        else AddTree(trees, random, position, RandomRange(random, 0.85f, 1.2f), true, ScenicRegion.Tropical);
                    }
                    break;
                case ScenicRegion.Mountain:
                case ScenicRegion.ColdDesert:
                    AddHillAvenue(trees, random, side, length, skipFrom, skipTo, region);
                    break;
                default:
                    AddAvenueTrees(trees, random, side, length, skipFrom, skipTo, region);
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
                        AddBanana(trees, random, new Vector3(side * RandomRange(random, 12.5f, 14.5f), VergeTop, RandomRange(random, 2f, length - 2f)));
                    }
                    break;
                case ScenicRegion.Mountain:
                case ScenicRegion.ColdDesert:
                    AddHillBushes(trees, random, side, length, region);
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
                AddFarTreeLine(trees, random, side, length, minX, minX + 10f, 2, PalmChance, 0.9f, 1.3f, false, region);
                return;
            }

            switch (region)
            {
                case ScenicRegion.Desert:
                    for (int i = 0; i < DesertFarTrees; i++)
                    {
                        AddKhejri(trees, random, new Vector3(side * RandomRange(random, minX, FieldsOuter - 10f), FieldTop, RandomRange(random, 0f, length)),
                            RandomRange(random, 1f, 1.5f), true);
                    }
                    AddDune(props, random, new Vector3(side * RandomRange(random, DuneMinX, FieldsOuter - 20f), FieldTop, RandomRange(random, 0f, length)));
                    if (random.NextDouble() < CamelChance)
                    {
                        AddCamel(props, random, new Vector3(side * RandomRange(random, 18f, 35f), FieldTop, RandomRange(random, 3f, length - 3f)));
                    }
                    break;

                case ScenicRegion.Tropical:
                    AddFarTreeLine(trees, random, side, length, minX, FieldsOuter - 10f, TropicalFarTrees, TropicalPalmChance, 1.1f, 1.8f, true, ScenicRegion.Tropical);
                    break;

                case ScenicRegion.Forest:
                    // The forest starts right behind the verge, then big trees all the way to the hills
                    AddFarTreeLine(trees, random, side, length, VergeOuter + 4f, VergeOuter + 25f, ForestEdgeTrees, 0, 1.1f, 1.6f, false, ScenicRegion.Forest);
                    AddFarTreeLine(trees, random, side, length, minX, FieldsOuter - 10f, ForestFarTrees, 0, 1.4f, 2.3f, false, ScenicRegion.Forest);
                    if (random.NextDouble() < HillChance)
                    {
                        AddHill(props, random, new Vector3(side * RandomRange(random, HillMinX, FieldsOuter + 10f), FieldTop, RandomRange(random, 0f, length)));
                    }
                    break;

                case ScenicRegion.Deccan:
                    AddFarTreeLine(trees, random, side, length, minX, FieldsOuter - 10f, DeccanFarTrees, DeccanPalmChance, 1.1f, 1.7f, false, ScenicRegion.Deccan);
                    int piles = random.Next(1, 3);
                    for (int i = 0; i < piles; i++)
                    {
                        AddBoulders(props, random, new Vector3(side * RandomRange(random, BoulderMinX, FieldsOuter - 30f), FieldTop, RandomRange(random, 0f, length)));
                    }
                    break;

                case ScenicRegion.Mountain:
                case ScenicRegion.ColdDesert:
                    AddHillFarScenery(trees, props, random, side, length, minX, region);
                    break;

                default:
                    AddFarTreeLine(trees, random, side, length, minX, FieldsOuter - 10f, FarTreesPerSide, PalmChance, 1.2f, 2.1f);
                    break;
            }
        }

        // ------------------------------------------------------------------
        // Desert plants
        // ------------------------------------------------------------------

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
        // A hill is a ridge of a few overlapping humps of different sizes, mostly green, with bare rock showing here and there
        private static void AddHill(MeshBuilder builder, System.Random random, Vector3 basePosition)
        {
            int humps = random.Next(2, 5);
            float z = basePosition.z;
            for (int i = 0; i < humps; i++)
            {
                Vector3 radii = new Vector3(RandomRange(random, 22f, 40f), RandomRange(random, 10f, 24f), RandomRange(random, 18f, 32f));
                Vector3 center = new Vector3(basePosition.x + RandomRange(random, -12f, 12f), basePosition.y - radii.y * 0.3f, z);
                int slot = random.NextDouble() < 0.35 ? PropLeavesLight : PropLeavesDark;
                builder.AddEllipsoid(center, radii, 6, 12, slot, 0.09f, random.Next(), 8f);

                // A patch of bare rock near the top of some humps
                if (random.NextDouble() < 0.5)
                {
                    Vector3 rockSpot = center + new Vector3(RandomRange(random, -0.4f, 0.4f) * radii.x, radii.y * 0.8f, RandomRange(random, -0.3f, 0.3f) * radii.z);
                    AddRock(builder, random, rockSpot, RandomRange(random, 3f, 6f), PropRockDark);
                }
                z += radii.z * RandomRange(random, 0.9f, 1.3f); // the next hump along the ridge
            }
        }

        // One natural rock: a rough, lumpy stone, turned at random and partly sunk into the ground
        //   ground - the point on the ground where it lies; size - its rough radius (meters)
        private static void AddRock(MeshBuilder builder, System.Random random, Vector3 ground, float size, int slot)
        {
            const float sinkShare = 0.35f;     // this share of the rock is buried
            const float roughness = 0.22f;     // how lumpy and broken the surface is
            Vector3 radii = new Vector3(RandomRange(random, 1f, 1.3f), RandomRange(random, 0.6f, 0.9f), RandomRange(random, 0.8f, 1.1f)) * size;
            Quaternion turn = Quaternion.Euler(RandomRange(random, -15f, 15f), RandomRange(random, 0f, 360f), RandomRange(random, -15f, 15f));
            builder.SetTransform(ground + Vector3.up * (radii.y * (1f - sinkShare * 2f)), turn);
            builder.AddEllipsoid(Vector3.zero, radii, 4, 7, slot, roughness, random.Next(), 2f);
            builder.ResetTransform();
        }

        // A random rock shade: mostly the plain stone, some warm granite, some dark weathered stone
        private static int RandomRockSlot(System.Random random)
        {
            double roll = random.NextDouble();
            return roll < 0.5 ? PropRock : (roll < 0.78 ? PropRockWarm : PropRockDark);
        }

        // A few small stones lying on the verge (more on the rocky Deccan, some in the desert)
        private static void AddVergeStones(MeshBuilder builder, System.Random random, float side, float length, ScenicRegion region)
        {
            bool rocky = region == ScenicRegion.Deccan || region == ScenicRegion.ColdDesert; // stony ground
            int count = rocky ? random.Next(4, 9) : (region == ScenicRegion.Desert || region == ScenicRegion.Mountain ? random.Next(2, 6) : random.Next(0, 4));
            for (int i = 0; i < count; i++)
            {
                Vector3 ground = new Vector3(side * RandomRange(random, ShoulderOuter + 0.5f, VergeOuter + 1f), VergeTop, RandomRange(random, 0.5f, length - 0.5f));
                AddRock(builder, random, ground, RandomRange(random, 0.12f, 0.35f), RandomRockSlot(random));
            }
        }

        // A pile of huge, round granite boulders, the kind balanced on each other across the Deccan
        // Rough boulders of different sizes and shades lean on each other, one sometimes balanced on top,
        // with smaller stones and pebbles scattered around the foot of the pile
        private static void AddBoulders(MeshBuilder builder, System.Random random, Vector3 basePosition)
        {
            int count = random.Next(2, 6);
            float biggest = 0f;
            for (int i = 0; i < count; i++)
            {
                float size = RandomRange(random, 1.2f, 3.4f) * (i == 0 ? 1.35f : 1f);
                biggest = Mathf.Max(biggest, size);
                Vector3 offset = i == 0 ? Vector3.zero : new Vector3(RandomRange(random, -2.8f, 2.8f), 0f, RandomRange(random, -2.8f, 2.8f));
                AddRock(builder, random, basePosition + offset, size, RandomRockSlot(random));
            }

            // Now and then a rounded boulder balanced on top of the pile, as seen across the Deccan
            if (random.NextDouble() < 0.4)
            {
                float size = RandomRange(random, 0.9f, 1.6f);
                builder.AddEllipsoid(basePosition + Vector3.up * (biggest * 1.2f + size * 0.6f), new Vector3(1.1f, 0.85f, 1f) * size,
                    LowRings, LowSegments, RandomRockSlot(random), 0.12f, random.Next(), 2f);
            }

            // Smaller stones and pebbles around the foot of the pile
            int pebbles = random.Next(4, 9);
            for (int i = 0; i < pebbles; i++)
            {
                float angle = RandomRange(random, 0f, Mathf.PI * 2f);
                float distance = RandomRange(random, biggest * 0.9f, biggest * 2f + 2f);
                Vector3 spot = basePosition + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
                AddRock(builder, random, spot, RandomRange(random, 0.15f, 0.6f), RandomRockSlot(random));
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
