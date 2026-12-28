using InfiniteRoad.Util;
using UnityEngine;

namespace InfiniteRoad.World
{
    // The hill and mountain countryside (the rest of HighwayBuilder is in the other HighwayBuilder.*.cs files).
    //   - Mountain   : the Himalayan and northeast hill roads (Himachal, Kashmir, Sikkim, Darjeeling, Meghalaya ...):
    //                  deodar and pine forest, bamboo clumps, terraced green fields climbing the slope,
    //                  forested ridges and snowy peaks on the horizon, yellow-and-black stone parapets
    //                  along the road edge, and now and then a string of prayer flags
    //   - ColdDesert : Ladakh, the high, dry land behind the Himalaya: bare brown and grey mountains with
    //                  snow on top, gravel instead of grass, rows of tall poplars, small green barley plots,
    //                  white chortens (stupas) and many strings of prayer flags
    // Everything is made of the same simple rounded shapes as the rest of the countryside.
    public static partial class HighwayBuilder
    {
        // ---------- Extra countryside slot (0-6 are in HighwayBuilder.Regions.cs) ----------

        // White snow on the peaks (also the whitewash of the chortens)
        private const int PropSnow = 7;
        private static readonly Color SnowColor = new Color(0.93f, 0.95f, 0.98f);

        // ---------- Extra ground slot (0-8 are in HighwayBuilder.cs and HighwayBuilder.Fields.cs) ----------

        // Grey-brown gravel and dust: the bare ground of Ladakh
        private const int GroundBarren = 9;
        private static readonly Color BarrenGroundTint = new Color(0.8f, 0.82f, 1.05f);

        // ---------- Extra tree slot (0-12 are in HighwayBuilder.cs and HighwayBuilder.Trees.cs) ----------

        // The blue of prayer flags (the other four flag colours reuse the flower, white paint and leaf slots)
        private const int TreeFlagBlue = 13;
        private static readonly Color FlagBlueColor = new Color(0.13f, 0.32f, 0.72f);

        // ---------- Terraced fields ----------

        // Each column of plots away from the road is this much higher than the one before (meters),
        // so the fields climb the hillside in steps
        private const float TerraceStep = 1.3f;

        // ---------- Mountains on the horizon ----------

        // Chance per side of a chunk of a forested ridge, and of a snowy peak behind it
        private const double MountainRidgeChance = 0.55;
        private const double SnowPeakChance = 0.45;
        private const double ColdDesertPeakChance = 0.55;

        // Where they stand (meters from the road centre): ridges nearer, peaks further away
        private const float RidgeMinX = 70f, RidgeMaxX = 140f;
        private const float PeakMinX = 100f, PeakMaxX = 150f;

        // Snow covers the top part of a peak: this share of its height
        private const float SnowLineShare = 0.32f;
        // In snowy land (Jammu and Kashmir, Ladakh) the snow comes much further down the peaks
        private const float SnowySnowLineShare = 0.55f;

        // ---------- Snowy land (Jammu and Kashmir, Ladakh) ----------

        // Set by TrackManager before each piece of road is built: true in Jammu and Kashmir and Ladakh
        public static bool SnowyLand;
        // Snow banks along the road: pushed-aside snow just outside the parapet (meters from the road centre)
        private const float SnowBankMinX = 8.4f, SnowBankMaxX = 10.5f;
        private const double SnowBankChance = 0.75;     // chance a side has snow banks
        private const float SnowBankSpacing = 2.6f;     // one heap every few meters
        // Snowfields and frozen ponds out in the fields (each side of a piece of road)
        private const int SnowPatchesMin = 2, SnowPatchesMax = 5;
        private const float SnowPatchMinX = 16f, SnowPatchMaxX = 60f;
        private const double FrozenPondChance = 0.3;    // chance of a frozen pond on a side
        // Snow on the tops of the nearer ridges and bare mountains: how much of each hump's height it covers
        private const float RidgeSnowShare = 0.3f;

        // ---------- Valley slopes (all hills) ----------

        // A forested (or, in Ladakh, rocky) slope rising close to the road, so it feels like a valley
        private const double ValleySlopeChance = 0.55;
        private const float ValleySlopeMinX = 42f, ValleySlopeMaxX = 62f;

        // ---------- Trees in the hills ----------

        private const int MountainFarTrees = 10;      // conifers on the slopes, per side
        private const int MountainEdgeTrees = 4;      // trees just behind the verge
        private const double BambooChance = 0.3;      // chance of a bamboo clump on the verge, per side
        private const double PoplarRowChance = 0.35;  // Ladakh: chance a side has a row of poplars
        private const float PoplarSpacing = 4.5f;     // poplars stand close together in their rows (meters)

        // ---------- Roadside parapet ----------

        // Hill roads are lined with low stone blocks painted yellow and black, so drivers see the edge
        private const double ParapetChance = 0.6;
        private const float ParapetSpacing = 2f;
        private static readonly Vector3 ParapetSize = new Vector3(0.3f, 0.3f, 0.5f);
        private const float ParapetX = 7.7f;          // at the outer edge of the soil shoulder (meters from the road centre)

        // ---------- Prayer flags and chortens ----------

        private const double MountainFlagChance = 0.12;
        private const double ColdDesertFlagChance = 0.35;
        private const double ChortenChance = 0.2;
        private const int FlagsPerMeter = 3;          // flags along one string
        private static readonly Vector2 FlagSize = new Vector2(0.24f, 0.3f);

        // The five flag colours in their real order: blue (sky), white (air), red (fire), green (water), yellow (earth)
        private static readonly int[] FlagSlots = { TreeFlagBlue, TreeTrunkWhite, TreeFlowerRed, TreeLeavesFresh, TreeFlowerYellow };

        // ------------------------------------------------------------------
        // Mountain trees
        // ------------------------------------------------------------------

        // Deodar (Himalayan cedar): a tall straight trunk and tiers of dark, drooping branches,
        // wide at the bottom and narrowing to a soft point at the top
        private static void AddDeodar(MeshBuilder builder, System.Random random, Vector3 basePosition, float scale, bool far)
        {
            float height = RandomRange(random, 7f, 10f) * scale;
            float radius = 0.22f * scale;
            AddTreeTrunk(builder, random, basePosition, height * 0.9f, radius, radius * 0.3f, TreeBark, false, far, 1.5f);

            int tiers = far ? 4 : 6;
            int segments = far ? 7 : 9;
            int firstVertex = builder.VertexCount; // the leafy tiers start here (to soften their light at the end)
            float firstTier = RandomRange(random, 1.4f, 2f) * scale;   // the lowest branches start this high
            float widest = RandomRange(random, 2.2f, 2.8f) * scale;    // radius of the lowest tier
            float tierHeight = (height - firstTier) / tiers * 1.35f;    // tiers overlap, so no trunk shows between them
            for (int tier = 0; tier < tiers; tier++)
            {
                float share = tier / (float)tiers;                      // 0 at the bottom, near 1 at the top
                float y = firstTier + share * (height - firstTier - tierHeight * 0.5f);
                float tierRadius = widest * (1f - 0.8f * share) * RandomRange(random, 0.92f, 1.08f);
                // The lowest tiers are in shade (darker); the top catches the sun
                int slot = share < 0.3f ? TreeLeavesDeep : (share < 0.75f ? TreeLeavesDark : TreeLeavesLight);
                Vector3 tierBase = basePosition + new Vector3(RandomRange(random, -0.1f, 0.1f), y, RandomRange(random, -0.1f, 0.1f)); // tiers sit a little off-centre, as on a real tree
                builder.AddTaperedCylinder(tierBase, tierRadius, tierRadius * 0.12f, tierHeight, segments, slot, false, LeafUvTile);
                // A slightly lumpy, flat underside closes the tier, so it looks solid from below
                builder.AddEllipsoid(tierBase + Vector3.up * 0.05f, new Vector3(tierRadius * 0.98f, tierHeight * 0.18f, tierRadius * 0.98f),
                    3, segments, TreeLeavesDeep, ClumpLumpiness, random.Next(), LeafUvTile);

                // Leafy cards around the tier's drooping edge, so it is ragged like real branches, not a smooth cone
                Vector3 rimCenter = tierBase + Vector3.up * (tierHeight * 0.25f);
                Vector3 rimRadii = new Vector3(tierRadius * 0.8f, tierHeight * 0.3f, tierRadius * 0.8f);
                AddLeafCards(builder, random, rimCenter, rimRadii, far ? 2 : 7, tierRadius * 0.35f, TreeLeafCardsDeep);
            }
            // The soft leading shoot at the very top, bending a little as on real deodars
            AddClump(builder, random, basePosition + Vector3.up * (height + 0.1f * scale), new Vector3(0.25f, 0.6f, 0.25f) * scale, TreeLeavesLight, far);

            // Light the whole tree as one soft cone instead of hard-edged rings
            builder.SoftenNormals(firstVertex, basePosition + Vector3.up * (height * 0.5f), CrownSoftness * 0.8f, height * 0.5f / widest);
        }

        // Pine (chir and blue pine): a tall, bare, reddish trunk with whorls of short branches,
        // each holding a ragged clump of needles, so the crown is open and uneven
        private static void AddPine(MeshBuilder builder, System.Random random, Vector3 basePosition, float scale, bool far)
        {
            float height = RandomRange(random, 7.5f, 10.5f) * scale;
            float radius = 0.2f * scale;
            Vector3 top = AddTreeTrunk(builder, random, basePosition, height, radius, radius * 0.35f, TreeBark, false, far, 3f);

            int whorls = far ? 3 : random.Next(4, 6);
            for (int whorl = 0; whorl < whorls; whorl++)
            {
                float share = (whorl + 1f) / (whorls + 1f);
                Vector3 start = Vector3.Lerp(basePosition + Vector3.up * (height * 0.45f), top, share);
                int limbs = random.Next(2, 4);
                float yaw = RandomRange(random, 0f, 360f);
                float reach = (1.9f - 1.1f * share) * scale;            // lower branches reach further out
                for (int i = 0; i < limbs; i++)
                {
                    Quaternion direction = Quaternion.Euler(0f, yaw + i * 360f / limbs + RandomRange(random, -25f, 25f), 0f) *
                                           Quaternion.Euler(0f, 0f, RandomRange(random, 65f, 82f)); // almost level
                    Vector3 tip = AddLimb(builder, start, direction, reach, radius * 0.3f, TreeBark, BranchSegments);
                    float clump = RandomRange(random, 1.0f, 1.35f) * scale;
                    int slot = random.NextDouble() < 0.5 ? TreeLeavesDark : TreeLeavesDeep;
                    int padVertex = builder.VertexCount;
                    Vector3 padCenter = tip + Vector3.up * (0.1f * scale);
                    Vector3 padRadii = new Vector3(clump, clump * 0.38f, clump * 0.85f);
                    AddClump(builder, random, padCenter, padRadii, slot, far);
                    // The pad lights as one soft cushion of needles, with ragged, leafy edges
                    builder.SoftenNormals(padVertex, padCenter - Vector3.up * (clump * 0.2f), CrownSoftness);
                    AddLeafCards(builder, random, padCenter, padRadii, far ? 1 : 4, clump * 0.5f, TreeLeafCardsDeep);
                    // A second, smaller clump half-way along the branch fills the gap to the trunk
                    Vector3 middle = Vector3.Lerp(start, tip, 0.5f) + Vector3.up * (0.15f * scale);
                    AddClump(builder, random, middle, new Vector3(clump * 0.7f, clump * 0.3f, clump * 0.7f), TreeLeavesDark, far);
                }
            }
            // A rounded tuft on top
            AddClump(builder, random, top + Vector3.up * (0.3f * scale), new Vector3(0.9f, 0.75f, 0.9f) * scale, TreeLeavesLight, far);
        }

        // Poplar: the tall, slim tree planted in rows along the fields and streams of Ladakh and Kashmir
        private static void AddPoplar(MeshBuilder builder, System.Random random, Vector3 basePosition, float scale, bool far)
        {
            float height = RandomRange(random, 8f, 11f) * scale;
            float radius = 0.15f * scale;
            AddTreeTrunk(builder, random, basePosition, height * 0.8f, radius, radius * 0.4f, TreeBarkPale, false, far, 1.5f);

            // A narrow column of small clumps, thickest a third of the way up, pointed at the top
            int firstVertex = builder.VertexCount;
            int levels = far ? 5 : 8;
            for (int level = 0; level < levels; level++)
            {
                float share = level / (levels - 1f);
                float y = Mathf.Lerp(2.4f * scale, height - 0.8f * scale, share);
                float width = (0.75f + 0.35f * Mathf.Sin(Mathf.PI * (0.25f + 0.75f * share)) - 0.45f * share) * scale;
                int slot = share > 0.7f ? TreeLeavesFresh : (share < 0.3f ? TreeLeavesDark : TreeLeavesLight);
                Vector3 offset = new Vector3(RandomRange(random, -0.12f, 0.12f), 0f, RandomRange(random, -0.12f, 0.12f)) * scale;
                AddClump(builder, random, basePosition + Vector3.up * y + offset, new Vector3(width, 1.7f * scale, width), slot, far);
            }

            // One soft column of light, with leafy edges
            float columnBottom = 2.4f * scale - 1.7f * scale;
            Vector3 columnMiddle = basePosition + Vector3.up * ((columnBottom + height) * 0.5f);
            Vector3 columnRadii = new Vector3(0.9f * scale, (height - columnBottom) * 0.5f, 0.9f * scale);
            builder.SoftenNormals(firstVertex, columnMiddle, CrownSoftness, columnRadii.y / columnRadii.x);
            AddLeafCards(builder, random, columnMiddle, columnRadii, far ? 5 : 16, 0.55f * scale, TreeLeafCards);
        }

        // A clump of bamboo, as on the hillsides of the northeast: many thin green canes leaning out
        // and arching over at the top, with feathery leaves along their upper part
        private static void AddBamboo(MeshBuilder builder, System.Random random, Vector3 basePosition, float scale, bool far)
        {
            const int canePieces = 3;          // each cane bends a little more at each joint
            int canes = far ? random.Next(5, 8) : random.Next(8, 13);
            for (int i = 0; i < canes; i++)
            {
                float yaw = RandomRange(random, 0f, 360f);
                Vector3 foot = basePosition + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * RandomRange(random, 0f, 0.45f) * scale;
                float caneHeight = RandomRange(random, 5f, 8.5f) * scale;
                float caneRadius = RandomRange(random, 0.04f, 0.065f) * scale;
                float tilt = RandomRange(random, 6f, 18f);                // leaning outwards ...
                float bend = RandomRange(random, 8f, 16f);                // ... and arching more towards the top
                Vector3 start = foot;
                for (int piece = 0; piece < canePieces; piece++)
                {
                    Quaternion direction = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(tilt + piece * bend, 0f, 0f);
                    Vector3 end = AddLimb(builder, start, direction, caneHeight / canePieces, caneRadius * (1f - 0.25f * piece),
                        piece == 0 ? TreeLeavesOlive : TreeLeavesLight, BranchSegments);
                    // Leaves on the upper pieces: soft, narrow clumps hanging off the cane
                    if (piece > 0)
                    {
                        int slot = random.NextDouble() < 0.5 ? TreeLeavesFresh : TreeLeavesLight;
                        Vector3 middle = Vector3.Lerp(start, end, 0.6f);
                        AddClump(builder, random, middle, new Vector3(0.55f, 0.32f, 0.55f) * scale, slot, far);
                    }
                    start = end;
                }
                AddClump(builder, random, start, new Vector3(0.45f, 0.28f, 0.45f) * scale, TreeLeavesFresh, far);
            }
        }

        // ------------------------------------------------------------------
        // Mountains
        // ------------------------------------------------------------------

        // A forested ridge: big overlapping humps, darker and taller than the plains' hills
        private static void AddMountainRidge(MeshBuilder builder, System.Random random, Vector3 basePosition)
        {
            int humps = random.Next(2, 4);
            float z = basePosition.z;
            for (int i = 0; i < humps; i++)
            {
                Vector3 radii = new Vector3(RandomRange(random, 28f, 45f), RandomRange(random, 22f, 40f), RandomRange(random, 24f, 38f));
                Vector3 center = new Vector3(basePosition.x + RandomRange(random, -10f, 10f), basePosition.y - radii.y * 0.25f, z);
                builder.AddEllipsoid(center, radii, 6, 12, random.NextDouble() < 0.7 ? PropLeavesDark : PropLeavesLight, 0.1f, random.Next(), 8f);
                if (SnowyLand) AddSnowTop(builder, random, center, radii);
                if (random.NextDouble() < 0.4)
                {
                    // A grey cliff of bare rock on the slope
                    Vector3 cliff = center + new Vector3(-Mathf.Sign(basePosition.x) * radii.x * 0.5f, radii.y * 0.45f, RandomRange(random, -0.3f, 0.3f) * radii.z);
                    AddRock(builder, random, cliff, RandomRange(random, 5f, 9f), PropRockDark);
                }
                z += radii.z * RandomRange(random, 0.9f, 1.3f);
            }
        }

        // A high peak far away with snow on top.
        //   bare - true: brown and grey rock all the way up (Ladakh); false: forest on its lower slopes
        private static void AddSnowPeak(MeshBuilder builder, System.Random random, Vector3 basePosition, bool bare)
        {
            float height = RandomRange(random, 55f, 85f);
            Vector3 radii = new Vector3(RandomRange(random, 32f, 48f), height, RandomRange(random, 28f, 42f));
            Vector3 center = basePosition + Vector3.down * (height * 0.15f);
            int rockSlot = bare ? (random.NextDouble() < 0.5 ? PropRockWarm : PropRock) : PropRockDark;
            builder.AddEllipsoid(center, radii, 7, 12, rockSlot, 0.12f, random.Next(), 10f);

            // A forested foot on green mountains
            if (!bare)
            {
                builder.AddEllipsoid(center + Vector3.down * (height * 0.35f), new Vector3(radii.x * 1.08f, height * 0.55f, radii.z * 1.08f),
                    5, 12, PropLeavesDark, 0.1f, random.Next(), 8f);
            }

            // The snowcap: a slightly bigger, lumpy cap on the top part, so the snow edge is ragged like real snow
            float snowLine = SnowyLand ? SnowySnowLineShare : SnowLineShare;
            float capHeight = height * snowLine;
            float capShare = Mathf.Sqrt(1f - Mathf.Pow(1f - snowLine, 2f)); // the peak's width at the snow line
            Vector3 capRadii = new Vector3(radii.x * capShare * 0.9f, capHeight * 1.05f, radii.z * capShare * 0.9f);
            builder.AddEllipsoid(center + Vector3.up * (height - capHeight * 0.95f), capRadii, 5, 12, PropSnow, 0.18f, random.Next(), 6f);
        }

        // ------------------------------------------------------------------
        // Things people put up in the hills
        // ------------------------------------------------------------------

        // Low stone blocks along the road edge, painted yellow and black in turn (the hill roads' parapet)
        private static void AddParapet(MeshBuilder trees, System.Random random, float side, float length)
        {
            int index = 0;
            for (float z = ParapetSpacing * 0.5f; z < length; z += ParapetSpacing, index++)
            {
                if (random.NextDouble() < 0.06) continue; // one broken off here and there
                Vector3 center = new Vector3(side * ParapetX, ShoulderTop + ParapetSize.y * 0.5f - 0.04f, z);
                int slot = index % 2 == 0 ? TreeFlowerYellow : TreeWire;
                trees.AddBox(center, ParapetSize, slot, 1f, true);
            }
        }

        // A string of prayer flags tied between two thin poles beside the road: small squares of cloth in
        // blue, white, red, green and yellow, hanging down from a sagging string
        private static void AddPrayerFlags(MeshBuilder trees, System.Random random, float side, float length)
        {
            float startZ = RandomRange(random, 2f, length * 0.4f);
            float spanZ = RandomRange(random, 8f, 14f);
            float endZ = Mathf.Min(startZ + spanZ, length - 1f);
            Vector3 a = new Vector3(side * RandomRange(random, 11f, 13f), VergeTop, startZ);
            Vector3 b = new Vector3(side * RandomRange(random, 14f, 20f), VergeTop, endZ);
            float poleHeight = RandomRange(random, 3.2f, 4.2f);
            trees.AddCylinder(a, 0.05f, poleHeight, 5, TreeBark, true, false);
            trees.AddCylinder(b, 0.05f, poleHeight, 5, TreeBark, true, false);

            Vector3 top = a + Vector3.up * poleHeight, end = b + Vector3.up * poleHeight;
            float span = Vector3.Distance(top, end);
            int flags = Mathf.Max(4, Mathf.RoundToInt(span * FlagsPerMeter));
            const float sag = 0.7f;            // the string hangs this much lower in the middle (meters)
            Vector3 along = (end - top).normalized;
            for (int i = 1; i < flags; i++)
            {
                float t = i / (float)flags;
                Vector3 point = Vector3.Lerp(top, end, t) + Vector3.down * (sag * 4f * t * (1f - t));
                // A flag is a thin square hanging just below the string, a little turned by the wind
                Vector3 center = point + Vector3.down * (FlagSize.y * 0.5f);
                trees.SetTransform(center, Quaternion.LookRotation(Vector3.Cross(along, Vector3.up)) * Quaternion.Euler(0f, RandomRange(random, -20f, 20f), 0f));
                trees.AddBox(Vector3.zero, new Vector3(FlagSize.x, FlagSize.y, 0.01f), FlagSlots[i % FlagSlots.Length], 1f);
                trees.ResetTransform();
            }
        }

        // A small white chorten (Buddhist stupa) as seen beside every Ladakhi road: square steps,
        // a round dome, and a tall pointed spire with a golden top
        private static void AddChorten(MeshBuilder props, System.Random random, Vector3 ground)
        {
            float size = RandomRange(random, 0.9f, 1.3f);
            props.SetTransform(ground, Quaternion.Euler(0f, RandomRange(random, -10f, 10f), 0f));
            props.AddBox(new Vector3(0f, 0.3f * size, 0f), new Vector3(2.4f, 0.6f, 2.4f) * size, PropSnow, 1f, true);   // base
            props.AddBox(new Vector3(0f, 0.85f * size, 0f), new Vector3(1.9f, 0.5f, 1.9f) * size, PropSnow, 1f, true);  // step
            props.AddBox(new Vector3(0f, 1.25f * size, 0f), new Vector3(1.5f, 0.3f, 1.5f) * size, PropSnow, 1f, true);  // step
            props.AddEllipsoid(new Vector3(0f, 1.8f * size, 0f), new Vector3(0.85f, 0.75f, 0.85f) * size, LowRings, LowSegments, PropSnow); // dome
            props.AddTaperedCylinder(new Vector3(0f, 2.4f * size, 0f), 0.28f * size, 0.08f * size, 1.4f * size, 8, PropSnow);              // spire
            props.AddEllipsoid(new Vector3(0f, 3.9f * size, 0f), new Vector3(0.12f, 0.18f, 0.12f) * size, 3, 6, PropRockWarm);             // golden top
            props.ResetTransform();
        }

        // ------------------------------------------------------------------
        // The regions
        // ------------------------------------------------------------------

        // True for the two hill regions
        private static bool IsHillRegion(ScenicRegion region)
        {
            return region == ScenicRegion.Mountain || region == ScenicRegion.ColdDesert;
        }

        // Roadside extras of the hills, on a side without houses: the parapet, flags and chortens
        private static void AddHillRoadside(MeshBuilder trees, MeshBuilder props, System.Random random, float side, float length, ScenicRegion region)
        {
            if (!IsHillRegion(region)) return;
            if (random.NextDouble() < ParapetChance) AddParapet(trees, random, side, length);
            if (SnowyLand)
            {
                if (random.NextDouble() < SnowBankChance) AddSnowBanks(props, random, side, length);
                AddSnowPatches(props, random, side, length);
            }
            double flagChance = region == ScenicRegion.ColdDesert ? ColdDesertFlagChance : MountainFlagChance;
            if (random.NextDouble() < flagChance) AddPrayerFlags(trees, random, side, length);
            if (region == ScenicRegion.ColdDesert && random.NextDouble() < ChortenChance)
            {
                AddChorten(props, random, new Vector3(side * RandomRange(random, 15f, 26f), FieldTop, RandomRange(random, 3f, length - 3f)));
            }
        }

        // The avenue of the hills: unpainted trees (Mountain) or, in Ladakh, now and then a row of poplars
        private static void AddHillAvenue(MeshBuilder trees, System.Random random, float side, float length, float skipFrom, float skipTo, ScenicRegion region)
        {
            if (region == ScenicRegion.ColdDesert)
            {
                if (random.NextDouble() >= PoplarRowChance) return; // mostly bare, open land
                float x = side * RandomRange(random, 11f, 14f);
                for (float z = PoplarSpacing * 0.5f; z < length; z += PoplarSpacing)
                {
                    float treeZ = z + RandomRange(random, -0.6f, 0.6f);
                    if ((treeZ > skipFrom && treeZ < skipTo) || HidesSign(side, treeZ)) continue;
                    AddPoplar(trees, random, new Vector3(x + side * RandomRange(random, -0.4f, 0.4f), VergeTop, treeZ), RandomRange(random, 0.85f, 1.15f), false);
                }
                return;
            }
            AddAvenueTrees(trees, random, side, length, skipFrom, skipTo, region);
        }

        // Verge plants of the hills: bushes and bamboo (Mountain); only stones in Ladakh
        private static void AddHillBushes(MeshBuilder trees, System.Random random, float side, float length, ScenicRegion region)
        {
            if (region == ScenicRegion.ColdDesert) return; // gravel, a few dry tufts (AddGrass) and stones only
            AddBushes(trees, random, side, length);
            if (random.NextDouble() < BambooChance)
            {
                AddBamboo(trees, random, new Vector3(side * RandomRange(random, 12.5f, 14.5f), VergeTop, RandomRange(random, 2f, length - 2f)),
                    RandomRange(random, 0.85f, 1.15f), false);
            }
        }

        // Everything far away in the hills: conifer forest on the slopes, ridges and snowy peaks
        private static void AddHillFarScenery(MeshBuilder trees, MeshBuilder props, System.Random random, float side, float length, float minX,
            ScenicRegion region)
        {
            if (region == ScenicRegion.ColdDesert)
            {
                // Bare land, a few poplars near the fields, and big bare mountains with snow on top
                AddFarTreeLine(trees, random, side, length, minX, minX + 30f, 2, 0, 0.9f, 1.2f, false, ScenicRegion.ColdDesert);
                AddMountainBare(props, random, new Vector3(side * RandomRange(random, RidgeMinX, RidgeMaxX), FieldTop, RandomRange(random, 0f, length)));
                if (random.NextDouble() < ValleySlopeChance)
                {
                    AddValleySlope(props, random, new Vector3(side * RandomRange(random, ValleySlopeMinX, ValleySlopeMaxX), FieldTop, RandomRange(random, 0f, length)), true);
                }
                if (SnowyLand || random.NextDouble() < ColdDesertPeakChance)
                {
                    AddSnowPeak(props, random, new Vector3(side * RandomRange(random, PeakMinX, PeakMaxX), FieldTop, RandomRange(random, 0f, length)), true);
                }
                return;
            }

            // Conifers right behind the verge and up the slopes
            AddFarTreeLine(trees, random, side, length, VergeOuter + 4f, VergeOuter + 22f, MountainEdgeTrees, 0, 1f, 1.3f, false, ScenicRegion.Mountain);
            AddFarTreeLine(trees, random, side, length, minX, FieldsOuter - 10f, MountainFarTrees, 0, 1.1f, 1.6f, false, ScenicRegion.Mountain);
            if (random.NextDouble() < MountainRidgeChance)
            {
                AddMountainRidge(props, random, new Vector3(side * RandomRange(random, RidgeMinX, RidgeMaxX), FieldTop, RandomRange(random, 0f, length)));
            }
            if (random.NextDouble() < ValleySlopeChance)
            {
                AddValleySlope(props, random, new Vector3(side * RandomRange(random, ValleySlopeMinX, ValleySlopeMaxX), FieldTop, RandomRange(random, 0f, length)), false);
            }
            if (SnowyLand || random.NextDouble() < SnowPeakChance)
            {
                AddSnowPeak(props, random, new Vector3(side * RandomRange(random, PeakMinX, PeakMaxX), FieldTop, RandomRange(random, 0f, length)), false);
            }
        }

        // A slope rising close to the road (a valley wall): forest in the green hills, rock and scree in Ladakh,
        // with snow on top in snowy land
        private static void AddValleySlope(MeshBuilder builder, System.Random random, Vector3 basePosition, bool bare)
        {
            Vector3 radii = new Vector3(RandomRange(random, 18f, 28f), RandomRange(random, 14f, 24f), RandomRange(random, 22f, 34f));
            Vector3 center = basePosition + Vector3.down * (radii.y * 0.3f);
            int slot = bare ? (random.NextDouble() < 0.5 ? PropRockWarm : PropRock) : (random.NextDouble() < 0.7 ? PropLeavesDark : PropLeavesLight);
            builder.AddEllipsoid(center, radii, 6, 12, slot, 0.14f, random.Next(), 7f);
            if (!bare && random.NextDouble() < 0.5)
            {
                // A grey rock face showing through the forest
                Vector3 cliff = center + new Vector3(-Mathf.Sign(basePosition.x) * radii.x * 0.45f, radii.y * 0.5f, RandomRange(random, -0.3f, 0.3f) * radii.z);
                AddRock(builder, random, cliff, RandomRange(random, 3f, 6f), PropRockDark);
            }
            if (SnowyLand) AddSnowTop(builder, random, center, radii);
        }

        // A lumpy cap of snow on the top part of a hump (ridges, slopes, bare mountains in snowy land)
        private static void AddSnowTop(MeshBuilder builder, System.Random random, Vector3 center, Vector3 radii)
        {
            float capHeight = radii.y * RidgeSnowShare;
            float capShare = Mathf.Sqrt(1f - Mathf.Pow(1f - RidgeSnowShare, 2f)); // the hump's width where the snow starts
            Vector3 capRadii = new Vector3(radii.x * capShare * 0.95f, capHeight * 1.1f, radii.z * capShare * 0.95f);
            builder.AddEllipsoid(center + Vector3.up * (radii.y - capHeight * 0.9f), capRadii, 5, 12, PropSnow, 0.2f, random.Next(), 5f);
        }

        // Heaps of snow pushed to the side of the road, just outside the parapet, in a long uneven bank
        private static void AddSnowBanks(MeshBuilder props, System.Random random, float side, float length)
        {
            for (float z = SnowBankSpacing * 0.5f; z < length; z += SnowBankSpacing * RandomRange(random, 0.7f, 1.3f))
            {
                if (HidesSign(side, z)) continue; // never in front of a road sign
                Vector3 heap = new Vector3(side * RandomRange(random, SnowBankMinX, SnowBankMaxX), VergeTop, z);
                Vector3 radii = new Vector3(RandomRange(random, 0.7f, 1.3f), RandomRange(random, 0.35f, 0.7f), RandomRange(random, 1.2f, 2f));
                props.AddEllipsoid(heap, radii, 4, 10, PropSnow, 0.25f, random.Next(), 3f);
            }
        }

        // Snowfields lying in the fields, and now and then a frozen pond (flat, smooth and shiny-white)
        private static void AddSnowPatches(MeshBuilder props, System.Random random, float side, float length)
        {
            int patches = random.Next(SnowPatchesMin, SnowPatchesMax + 1);
            for (int i = 0; i < patches; i++)
            {
                Vector3 spot = new Vector3(side * RandomRange(random, SnowPatchMinX, SnowPatchMaxX), FieldTop, RandomRange(random, 0f, length));
                Vector3 radii = new Vector3(RandomRange(random, 3f, 8f), RandomRange(random, 0.25f, 0.6f), RandomRange(random, 3f, 9f));
                props.AddEllipsoid(spot, radii, 4, 12, PropSnow, 0.3f, random.Next(), 4f); // lumpy, like drifted snow
            }
            if (random.NextDouble() < FrozenPondChance)
            {
                // A frozen pond: flat and perfectly round-edged (no lumps), lying just on the ground
                Vector3 pond = new Vector3(side * RandomRange(random, SnowPatchMinX + 6f, SnowPatchMaxX), FieldTop + 0.02f, RandomRange(random, 4f, length - 4f));
                props.AddEllipsoid(pond, new Vector3(RandomRange(random, 4f, 7f), 0.08f, RandomRange(random, 5f, 9f)), 3, 16, PropSnow);
            }
        }

        // A bare brown mountain (Ladakh): huge, crumpled humps of warm and grey rock, with scree at the foot
        private static void AddMountainBare(MeshBuilder builder, System.Random random, Vector3 basePosition)
        {
            int humps = random.Next(2, 4);
            float z = basePosition.z;
            for (int i = 0; i < humps; i++)
            {
                Vector3 radii = new Vector3(RandomRange(random, 26f, 42f), RandomRange(random, 18f, 34f), RandomRange(random, 22f, 36f));
                Vector3 center = new Vector3(basePosition.x + RandomRange(random, -10f, 10f), basePosition.y - radii.y * 0.25f, z);
                double roll = random.NextDouble();
                int slot = roll < 0.45 ? PropRockWarm : (roll < 0.8 ? PropSand : PropRock);
                builder.AddEllipsoid(center, radii, 6, 12, slot, 0.16f, random.Next(), 8f);
                if (SnowyLand) AddSnowTop(builder, random, center, radii);
                z += radii.z * RandomRange(random, 0.9f, 1.3f);
            }
        }

        // What covers a plot in the hills
        private static int PickHillFieldSlot(System.Random random, ScenicRegion region)
        {
            double roll = random.NextDouble();
            if (region == ScenicRegion.ColdDesert)
            {
                // Mostly bare gravel; a few small green barley fields and dry stubble
                return roll < 0.72 ? GroundBarren : roll < 0.9 ? GroundGreen : GroundDry;
            }
            // Green terraces of rice and maize, some freshly ploughed, now and then yellow mustard
            return roll < 0.62 ? GroundGreen : roll < 0.8 ? GroundPloughed : roll < 0.9 ? GroundMustard : GroundDry;
        }
    }
}
