using System.Collections.Generic;
using InfiniteRoad.Util;
using UnityEngine;

namespace InfiniteRoad.World
{
    // StreetLayout holds the real-world measurements of the road.
    // Every other script uses these numbers so the road, the lanes and the player always agree.
    public static class StreetLayout
    {
        // Width of one running lane in meters (close to a real highway lane)
        public const float LaneWidth = 3.0f;

        // Number of lanes the player can run in
        public const int LaneCount = 3;

        // Distance from the road's centre line to the edge of the asphalt
        public const float RoadHalfWidth = 5.25f;

        // Returns the sideways (X) position of the middle of a lane (lane 0 = left, 1 = middle, 2 = right)
        public static float LaneToX(int lane)
        {
            return (lane - (LaneCount - 1) * 0.5f) * LaneWidth;
        }
    }

    // HighwayBuilder creates everything you see around the road for one 30 m piece (chunk) of an
    // Indian national highway:
    //   - the asphalt with white lane markings and a red-soil (murram) shoulder
    //   - dry grass verges, crop fields divided by earthen ridges (bunds), distant tree lines and palms
    //   - roadside trees with their trunks painted white and red, as on real Indian highways
    //   - electricity poles with wires, and now and then a big roadside hoarding
    //   - towns and villages: painted houses, shops, dhabas and parked autos/bikes (see IndianBuildings).
    //     How many buildings appear depends on how close the chunk is to a real town on the route.
    // Every chunk is a little different (random plots, trees and houses), so the road never looks repeated.
    // The countryside also changes with the state (desert, palms, forest, boulders ...): see HighwayBuilder.Regions.cs.
    public static partial class HighwayBuilder
    {
        // ---------- Distances from the road centre (meters) ----------

        // Outer edge of the soil shoulder beside the asphalt
        private const float ShoulderOuter = 8f;

        // Outer edge of the grass verge (the fields start here)
        private const float VergeOuter = 13f;

        // Where building fronts start in towns (the space in front is a dusty forecourt)
        private const float BuildingFrontLine = 10.5f;

        // Where the fields start behind a row of buildings
        private const float FieldsBehindBuildings = 23f;

        // How far the fields reach to the sides (the haze hides the edge)
        private const float FieldsOuter = 150f;

        // ---------- Ground heights (tops of the ground pieces; the asphalt top is at 0) ----------
        private const float ShoulderTop = -0.03f;
        private const float VergeTop = -0.06f;
        private const float FieldTop = -0.12f;
        private const float GroundThickness = 0.2f;

        // Earthen ridge (bund) between fields
        private const float BundWidth = 0.45f;
        private const float BundHeight = 0.22f;

        // ---------- Road markings ----------

        // Length of a painted dash and the gap after it (dash + gap divides the chunk length evenly)
        private const float DashLength = 3.0f;
        private const float DashPeriod = 7.5f;

        // Width of painted lines
        private const float LineWidth = 0.15f;

        // ---------- Trees ----------

        // Spacing of the roadside tree avenue, and the chance a spot is left empty
        private const float AvenueSpacing = 7.5f;
        private const double AvenueGapChance = 0.2;

        // Number of trees in the distant tree lines on each side, and how many of them are palms
        private const int FarTreesPerSide = 6;
        private const double PalmChance = 0.3;

        // Number of round segments for tree crowns (low enough for phones)
        private const int CrownRings = 7;
        private const int CrownSegments = 12;

        // ---------- Roadside extras ----------

        // The electricity line runs along the left side of the road
        private const float PoleX = -8.7f;
        private const float PoleZ = 15f;          // one pole in the middle of every chunk
        private const float WireHeight = 8.55f;

        // Chance of a hoarding on a side with no buildings
        private const double BillboardChance = 0.12;

        // Chance of a lone house or dhaba on a side that is not part of a town
        private const double HamletChance = 0.1;

        // Chance of a parked auto/bike/tempo at each forecourt spot in towns
        private const double ParkedVehicleChance = 0.35;

        // ---------- Material slots ----------

        // Ground mesh slots
        private const int GroundShoulder = 0, GroundVerge = 1, GroundGreen = 2, GroundDry = 3, GroundPloughed = 4,
            GroundSand = 5, GroundMustard = 6;
        private const int GroundSlotCount = 7;

        // Trees mesh slots
        private const int TreeBark = 0, TreeLeavesDark = 1, TreeLeavesLight = 2, TreeTrunkWhite = 3, TreeTrunkRed = 4, TreeWire = 5;

        // Number of material slots of a tree mesh (see TreeMaterials)
        internal const int TreeSlotCount = 6;

        // The materials of a tree mesh, in slot order (also used by the road split scenery)
        internal static Material[] TreeMaterials(WorldTheme theme)
        {
            return new[] { theme.bark, theme.leavesDark, theme.leavesLight, theme.lanePaint, theme.trunkPaintRed, theme.darkMetal };
        }

        // The electricity pole mesh, shared by every chunk
        private static Mesh poleMesh;

        // Builds all the scenery for one chunk.
        //   parent      - the chunk object everything is placed under
        //   length      - chunk length in meters (along +Z)
        //   ownedMeshes - meshes made only for this chunk; the chunk destroys them when it is removed
        //   settlement  - 0 = open countryside, 1 = the middle of a busy town
        //   region      - the kind of countryside (desert, palms, forest ...), from the state the chunk is in
        //   clearSide   - -1 or +1: a famous monument stands on that side, so no big trees, dunes or hills there; 0 = none
        public static void Build(Transform parent, WorldTheme theme, float length, System.Random random, List<Mesh> ownedMeshes,
            float settlement, ScenicRegion region = ScenicRegion.Plains, float clearSide = 0f)
        {
            BuildRoad(parent, theme, length, random, ownedMeshes);

            MeshBuilder ground = new MeshBuilder(GroundSlotCount);
            MeshBuilder trees = new MeshBuilder(TreeSlotCount);
            MeshBuilder buildings = new MeshBuilder(IndianBuildings.SlotCount(theme));
            MeshBuilder props = new MeshBuilder(PropSlotCount); // boulders, dunes, hills, camels, cactus, banana plants

            foreach (float side in new[] { -1f, 1f })
            {
                // Busy places have buildings on both sides; quieter ones only sometimes
                bool town = random.NextDouble() < settlement * 1.15f;
                BuildSide(ground, trees, buildings, props, theme, random, side, length, town, settlement, parent, region, side == clearSide);
            }

            BuildWires(trees, length);
            BuildPole(parent, theme);

            CreateMeshObject("Ground", parent, ground.Build("Ground"), GroundMaterials(theme), ownedMeshes, false);
            CreateMeshObject("Trees", parent, trees.Build("Trees"), TreeMaterials(theme), ownedMeshes, true);
            if (buildings.VertexCount > 0)
            {
                CreateMeshObject("Buildings", parent, buildings.Build("Buildings"), IndianBuildings.Materials(theme), ownedMeshes, true);
            }
            if (props.VertexCount > 0)
            {
                CreateMeshObject("Countryside", parent, props.Build("Countryside"), PropMaterials(theme), ownedMeshes, true);
            }
        }

        // The materials of the ground mesh, in slot order (an older theme without the regional materials falls back to similar ones)
        private static Material[] GroundMaterials(WorldTheme theme)
        {
            return new[]
            {
                theme.shoulder, theme.grassVerge, theme.fieldGreen, theme.fieldDry, theme.fieldPloughed,
                theme.sand != null ? theme.sand : theme.fieldDry,
                theme.mustard != null ? theme.mustard : theme.fieldDry
            };
        }

        // ------------------------------------------------------------------
        // Road
        // ------------------------------------------------------------------

        // The road surface with its lane lines, on its own (bridges use it for the road on the deck)
        public static void BuildRoadSurface(Transform parent, WorldTheme theme, float length, System.Random random, List<Mesh> ownedMeshes)
        {
            BuildRoad(parent, theme, length, random, ownedMeshes);
        }

        // Asphalt surface, repair patches and painted lane lines
        private static void BuildRoad(Transform parent, WorldTheme theme, float length, System.Random random, List<Mesh> ownedMeshes)
        {
            // Slots: 0 = asphalt, 1 = patches, 2 = lane paint
            MeshBuilder builder = new MeshBuilder(3);

            // The road slab. Its top surface sits exactly at y = 0, where the runner's feet are.
            // Texture tiles every 5 m (the chunk length divides evenly, so there is no visible seam).
            builder.AddBox(new Vector3(0f, -0.1f, length * 0.5f), new Vector3(StreetLayout.RoadHalfWidth * 2f, 0.2f, length), 0, 5f, true);

            // Repaired asphalt patches make the road look used and real
            int patchCount = random.Next(0, 3);
            for (int i = 0; i < patchCount; i++)
            {
                float x = RandomRange(random, -4f, 4f);
                float z = RandomRange(random, 2f, length - 4f);
                Vector3 size = new Vector3(RandomRange(random, 0.8f, 2.2f), 0.004f, RandomRange(random, 1.0f, 3.5f));
                builder.AddBox(new Vector3(x, 0.002f, z), size, 1, 2f, true);
            }

            // Dashed lines between the lanes
            for (int lane = 0; lane < StreetLayout.LaneCount - 1; lane++)
            {
                float x = (StreetLayout.LaneToX(lane) + StreetLayout.LaneToX(lane + 1)) * 0.5f;
                for (float z = 0f; z < length - 0.01f; z += DashPeriod)
                {
                    builder.AddBox(new Vector3(x, 0.003f, z + DashLength * 0.5f), new Vector3(LineWidth, 0.006f, DashLength), 2, 1f, true);
                }
            }

            // Solid lines along both road edges
            float edgeX = StreetLayout.RoadHalfWidth - 0.4f;
            builder.AddBox(new Vector3(-edgeX, 0.003f, length * 0.5f), new Vector3(LineWidth, 0.006f, length), 2, 1f, true);
            builder.AddBox(new Vector3(edgeX, 0.003f, length * 0.5f), new Vector3(LineWidth, 0.006f, length), 2, 1f, true);

            CreateMeshObject("Road", parent, builder.Build("Road"),
                new[] { theme.asphalt, theme.roadPatch, theme.lanePaint }, ownedMeshes, true);
        }

        // ------------------------------------------------------------------
        // One side of the road
        // ------------------------------------------------------------------

        // Builds the ground, trees and buildings on one side of the road.
        //   town - true fills this side with a row of buildings
        //   region    - the kind of countryside
        //   clearFar  - a famous monument stands on this side: leave out the big far trees and the regional extras
        private static void BuildSide(MeshBuilder ground, MeshBuilder trees, MeshBuilder buildings, MeshBuilder props, WorldTheme theme,
            System.Random random, float side, float length, bool town, float settlement, Transform parent, ScenicRegion region, bool clearFar)
        {
            // Soil shoulder right beside the asphalt (a town's dusty forecourt reaches all the way to the houses)
            float soilOuter = town ? FieldsBehindBuildings : ShoulderOuter;
            AddGroundStrip(ground, side, StreetLayout.RoadHalfWidth, soilOuter, ShoulderTop, 0f, length, GroundShoulder, 3f);

            float fieldsStart = town ? FieldsBehindBuildings : VergeOuter;
            if (!town)
            {
                // In the desert the verge is sand instead of grass
                int vergeSlot = region == ScenicRegion.Desert ? GroundSand : GroundVerge;
                AddGroundStrip(ground, side, ShoulderOuter, VergeOuter, VergeTop, 0f, length, vergeSlot, 4f);
            }
            AddFields(ground, random, side, fieldsStart, length, region);

            if (town)
            {
                IndianBuildings.AddRow(buildings, theme, random, side, BuildingFrontLine, length, settlement);
                AddParkedVehicles(parent, theme, random, side, length);
            }
            else
            {
                // Now and then a lone house or dhaba stands by the road, even out in the country
                float hamletStart = -100f, hamletEnd = -100f;
                if (random.NextDouble() < HamletChance)
                {
                    float width = IndianBuildings.BayWidth * 2f;
                    hamletStart = RandomRange(random, 1f, length - width - 1f);
                    hamletEnd = hamletStart + width;
                    AddHamlet(buildings, theme, random, side, hamletStart, width);
                }
                AddRegionalAvenue(trees, random, side, length, hamletStart - 2f, hamletEnd + 2f, region);
                AddRegionalBushes(trees, props, random, side, length, region);

                if (random.NextDouble() < BillboardChance) AddBillboard(buildings, theme, random, side, length);
            }

            AddRegionalFarScenery(trees, props, random, side, length, fieldsStart + 15f, region, clearFar);
        }

        // Adds a flat strip of ground running the full length of the chunk.
        //   inner/outer - distance from the road centre where the strip starts and ends
        private static void AddGroundStrip(MeshBuilder builder, float side, float inner, float outer, float top,
            float zStart, float zEnd, int slot, float uvTile)
        {
            float width = outer - inner;
            float centerX = side * (inner + width * 0.5f);
            builder.AddBox(new Vector3(centerX, top - GroundThickness * 0.5f, (zStart + zEnd) * 0.5f),
                new Vector3(width, GroundThickness, zEnd - zStart), slot, uvTile, true);
        }

        // Divides the land into a few farm plots (green crops, golden crops or ploughed earth),
        // with earthen ridges (bunds) between them, like the fields seen from any Indian highway
        private static void AddFields(MeshBuilder builder, System.Random random, float side, float fieldsStart, float length, ScenicRegion region)
        {
            // Plot borders across the land (x) and along the road (z)
            float[] xBorders = { fieldsStart, RandomRange(random, 35f, 55f), RandomRange(random, 75f, 105f), FieldsOuter };
            float zSplit = random.NextDouble() < 0.5 ? RandomRange(random, 9f, length - 9f) : length;
            float[] zBorders = zSplit < length ? new[] { 0f, zSplit, length } : new[] { 0f, length };

            for (int xi = 0; xi < xBorders.Length - 1; xi++)
            {
                for (int zi = 0; zi < zBorders.Length - 1; zi++)
                {
                    AddGroundStrip(builder, side, xBorders[xi], xBorders[xi + 1], FieldTop, zBorders[zi], zBorders[zi + 1], PickFieldSlot(random, region), 6f);
                }

                // The desert has no farm ridges (bunds): just open sand
                if (region == ScenicRegion.Desert) continue;

                // Bund running along the road at the inner edge of each column of plots
                float bundX = side * xBorders[xi];
                builder.AddBox(new Vector3(bundX, FieldTop + BundHeight * 0.5f - 0.05f, length * 0.5f),
                    new Vector3(BundWidth, BundHeight, length), GroundVerge, 2f, true);
            }

            // Bunds across the land at the chunk start (this also hides the seam between chunks) and at the split
            if (region == ScenicRegion.Desert) return;
            foreach (float z in zBorders)
            {
                if (z >= length) continue; // the next chunk adds the bund at its own start
                float width = FieldsOuter - fieldsStart;
                builder.AddBox(new Vector3(side * (fieldsStart + width * 0.5f), FieldTop + BundHeight * 0.5f - 0.05f, z),
                    new Vector3(width, BundHeight, BundWidth), GroundVerge, 2f, true);
            }
        }

        // Picks what covers a plot, depending on the countryside
        private static int PickFieldSlot(System.Random random, ScenicRegion region)
        {
            double roll = random.NextDouble();
            switch (region)
            {
                case ScenicRegion.Desert:   // mostly open sand, a few dry fields
                    return roll < 0.75 ? GroundSand : roll < 0.9 ? GroundDry : GroundPloughed;
                case ScenicRegion.Tropical: // bright green paddy almost everywhere
                    return roll < 0.7 ? GroundGreen : roll < 0.8 ? GroundDry : GroundPloughed;
                case ScenicRegion.Forest:   // green clearings and dry grass between the trees
                    return roll < 0.55 ? GroundGreen : roll < 0.85 ? GroundDry : GroundPloughed;
                case ScenicRegion.Deccan:   // dry fields and dark ploughed soil
                    return roll < 0.2 ? GroundGreen : roll < 0.6 ? GroundDry : GroundPloughed;
                default:                    // the plains: green wheat, golden crops, yellow mustard, ploughed earth
                    return roll < 0.4 ? GroundGreen : roll < 0.6 ? GroundDry : roll < 0.8 ? GroundMustard : GroundPloughed;
            }
        }

        // ------------------------------------------------------------------
        // Trees and bushes
        // ------------------------------------------------------------------

        // The avenue of shady trees that lines Indian highways, trunks painted white and red.
        // Trees are left out between skipFrom and skipTo (where a lone house stands).
        private static void AddAvenueTrees(MeshBuilder builder, System.Random random, float side, float length, float skipFrom, float skipTo)
        {
            for (float z = AvenueSpacing * 0.5f; z < length; z += AvenueSpacing)
            {
                if (random.NextDouble() < AvenueGapChance) continue;
                float treeZ = z + RandomRange(random, -1.5f, 1.5f);
                if (treeZ > skipFrom && treeZ < skipTo) continue;

                Vector3 position = new Vector3(side * RandomRange(random, 9.6f, 11.2f), VergeTop, treeZ);
                AddTree(builder, random, position, RandomRange(random, 0.85f, 1.25f), true);
            }
        }

        // Small round bushes scattered along the verge
        private static void AddBushes(MeshBuilder builder, System.Random random, float side, float length)
        {
            int count = random.Next(1, 4);
            for (int i = 0; i < count; i++)
            {
                float size = RandomRange(random, 0.5f, 0.9f);
                Vector3 center = new Vector3(side * RandomRange(random, 11.5f, 13.5f), VergeTop + size * 0.45f, RandomRange(random, 1f, length - 1f));
                int slot = random.NextDouble() < 0.5 ? TreeLeavesDark : TreeLeavesLight;
                builder.AddEllipsoid(center, new Vector3(size * 1.3f, size * 0.8f, size * 1.2f), 4, 8, slot, 0.15f, random.Next(), 1.5f);
            }
        }

        // Big trees and toddy palms dotted across the fields, which give the horizon its tree line
        private static void AddFarTrees(MeshBuilder builder, System.Random random, float side, float length, float minX)
        {
            for (int i = 0; i < FarTreesPerSide; i++)
            {
                Vector3 position = new Vector3(side * RandomRange(random, minX, FieldsOuter - 10f), FieldTop, RandomRange(random, 0f, length));
                if (random.NextDouble() < PalmChance) AddPalm(builder, random, position, RandomRange(random, 0.9f, 1.2f));
                else AddTree(builder, random, position, RandomRange(random, 1.2f, 2.1f), false);
            }
        }

        // Adds a broad, shady tree (like a neem or mango tree): a trunk, two branches and a crown
        // made of several leafy blobs. "painted" adds the white lime paint and red band of highway trees.
        internal static void AddTree(MeshBuilder builder, System.Random random, Vector3 basePosition, float scale, bool painted)
        {
            float trunkHeight = 2.4f * scale;
            float trunkRadius = 0.2f * scale;

            // Trunk
            builder.AddCylinder(basePosition, trunkRadius, trunkHeight, 8, TreeBark, false, false, 1f);

            // White lime paint on the lower trunk with a red band above it
            if (painted)
            {
                const float whiteHeight = 1.1f;
                const float redHeight = 0.18f;
                builder.AddCylinder(basePosition, trunkRadius * 1.06f, whiteHeight, 8, TreeTrunkWhite, false, false);
                builder.AddCylinder(basePosition + Vector3.up * whiteHeight, trunkRadius * 1.06f, redHeight, 8, TreeTrunkRed, false, false);
            }

            // Two branches leaning out from the top of the trunk
            float yaw = RandomRange(random, 0f, 360f);
            Vector3 fork = basePosition + Vector3.up * (trunkHeight * 0.85f);
            foreach (float tilt in new[] { -30f, 32f })
            {
                builder.SetTransform(fork, Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(0f, 0f, tilt));
                builder.AddCylinder(Vector3.zero, trunkRadius * 0.55f, 1.6f * scale, 6, TreeBark, false, false);
                builder.ResetTransform();
            }

            // The crown: one big blob, three smaller ones around it and a sunlit one on top
            Vector3 crownCenter = basePosition + Vector3.up * (trunkHeight + 1.3f * scale);
            float spread = RandomRange(random, 0.85f, 1.15f);
            builder.AddEllipsoid(crownCenter, new Vector3(2.3f, 1.5f, 2.3f) * scale * spread, CrownRings, CrownSegments,
                TreeLeavesDark, 0.1f, random.Next(), 1.5f);
            for (int i = 0; i < 3; i++)
            {
                float angle = (yaw + i * 120f + RandomRange(random, -25f, 25f)) * Mathf.Deg2Rad;
                Vector3 offset = new Vector3(Mathf.Cos(angle), -0.35f, Mathf.Sin(angle)) * (1.6f * scale);
                int slot = random.NextDouble() < 0.5 ? TreeLeavesDark : TreeLeavesLight;
                builder.AddEllipsoid(crownCenter + offset, new Vector3(1.5f, 1.1f, 1.5f) * scale, CrownRings, CrownSegments,
                    slot, 0.11f, random.Next(), 1.5f);
            }
            builder.AddEllipsoid(crownCenter + Vector3.up * (0.95f * scale), new Vector3(1.4f, 0.9f, 1.4f) * scale, CrownRings, CrownSegments,
                TreeLeavesLight, 0.11f, random.Next(), 1.5f);
        }

        // Adds a tall toddy palm: a thin, slightly leaning trunk with a crown of drooping fronds
        internal static void AddPalm(MeshBuilder builder, System.Random random, Vector3 basePosition, float scale)
        {
            const int frondCount = 12;
            float height = RandomRange(random, 7f, 10f) * scale;
            Quaternion lean = Quaternion.Euler(RandomRange(random, -6f, 6f), 0f, RandomRange(random, -6f, 6f));

            builder.SetTransform(basePosition, lean);
            builder.AddCylinder(Vector3.zero, 0.17f * scale, height, 7, TreeBark, false, false);
            builder.ResetTransform();

            Vector3 top = basePosition + lean * (Vector3.up * height);
            builder.AddEllipsoid(top, new Vector3(0.5f, 0.45f, 0.5f) * scale, 4, 7, TreeLeavesDark);
            for (int i = 0; i < frondCount; i++)
            {
                float yaw = i * 360f / frondCount + RandomRange(random, -10f, 10f);
                float droop = RandomRange(random, 15f, 50f); // how far the frond hangs down
                float frondLength = RandomRange(random, 2.2f, 2.9f) * scale;
                builder.SetTransform(top, Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(droop, 0f, 0f));
                builder.AddBox(new Vector3(0f, 0f, frondLength * 0.5f), new Vector3(0.45f * scale, 0.03f, frondLength),
                    i % 3 == 0 ? TreeLeavesLight : TreeLeavesDark);
                builder.ResetTransform();
            }
        }

        // ------------------------------------------------------------------
        // Electricity line
        // ------------------------------------------------------------------

        // Three wires running the whole length of the chunk (they continue in the next chunk)
        private static void BuildWires(MeshBuilder builder, float length)
        {
            const float wireThickness = 0.025f;
            foreach (float offset in new[] { -0.7f, 0f, 0.7f })
            {
                float y = WireHeight + (offset == 0f ? 0.35f : 0f); // the middle wire sits on top of the pole
                builder.AddBox(new Vector3(PoleX + offset, y, length * 0.5f), new Vector3(wireThickness, wireThickness, length), TreeWire);
            }
        }

        // One concrete electricity pole with a steel cross-arm and white insulators
        private static void BuildPole(Transform parent, WorldTheme theme)
        {
            if (poleMesh == null) poleMesh = BuildPoleMesh();
            CreateSharedObject("ElectricPole", parent, poleMesh, new[] { theme.concrete, theme.galvanized, theme.plasticWhite },
                new Vector3(PoleX, ShoulderTop, PoleZ), Quaternion.identity);
        }

        // Builds the pole shape: a tall concrete post, a cross-arm and three insulators
        private static Mesh BuildPoleMesh()
        {
            // Slots: 0 = concrete, 1 = steel, 2 = insulators
            MeshBuilder builder = new MeshBuilder(3);
            const float poleHeight = 9f;
            builder.AddBox(new Vector3(0f, poleHeight * 0.5f, 0f), new Vector3(0.2f, poleHeight, 0.16f), 0, 1f, true);
            builder.AddBox(new Vector3(0f, WireHeight - 0.15f, 0f), new Vector3(1.7f, 0.1f, 0.1f), 1);
            foreach (float x in new[] { -0.7f, 0.7f })
            {
                builder.AddCylinder(new Vector3(x, WireHeight - 0.1f, 0f), 0.05f, 0.12f, 8, 2);
            }
            builder.AddCylinder(new Vector3(0f, poleHeight, 0f), 0.05f, 0.12f, 8, 2);
            return builder.Build("ElectricPole");
        }

        // ------------------------------------------------------------------
        // Buildings out in the country
        // ------------------------------------------------------------------

        // A single house or dhaba standing alone by the road
        private static void AddHamlet(MeshBuilder builder, WorldTheme theme, System.Random random, float side, float zStart, float width)
        {
            int wallSlot = IndianBuildings.WallSlot(theme, random.Next(theme.houseWalls.Length));
            int signSlot = IndianBuildings.SignSlot(theme, random.Next(theme.shopSigns.Length));
            float frontX = side * (BuildingFrontLine + RandomRange(random, 0.5f, 2f));
            if (random.NextDouble() < 0.5)
            {
                IndianBuildings.AddDhaba(builder, random, side, frontX, zStart, width, wallSlot, signSlot);
            }
            else
            {
                IndianBuildings.AddHouse(builder, random, side, frontX, zStart, width, random.Next(1, 3), wallSlot, signSlot, false);
            }
        }

        // A big advertising hoarding on steel legs, standing in a field and facing the road
        private static void AddBillboard(MeshBuilder builder, WorldTheme theme, System.Random random, float side, float length)
        {
            const float boardWidth = 9.6f;   // along the road
            const float boardHeight = 3.2f;
            const float legHeight = 5f;
            float x = side * RandomRange(random, 16f, 22f);
            float z = RandomRange(random, boardWidth * 0.5f, length - boardWidth * 0.5f);
            int signSlot = IndianBuildings.SignSlot(theme, random.Next(theme.shopSigns.Length));

            foreach (float end in new[] { -1f, 1f })
            {
                builder.AddCylinder(new Vector3(x, FieldTop, z + end * boardWidth * 0.3f), 0.1f, legHeight + boardHeight * 0.5f, 8, IndianBuildings.SlotMetal);
            }
            builder.AlignUVsToGround = false;
            builder.AddBox(new Vector3(x, legHeight + boardHeight * 0.5f, z), new Vector3(0.12f, boardHeight, boardWidth),
                signSlot, new Vector2(boardWidth, boardHeight));
            builder.AlignUVsToGround = true;
        }

        // Autos, bikes and tempos parked on the dusty forecourts in front of shops (decoration only)
        private static void AddParkedVehicles(Transform parent, WorldTheme theme, System.Random random, float side, float length)
        {
            for (float z = 2f; z < length - 3f; z += AvenueSpacing)
            {
                if (random.NextDouble() > ParkedVehicleChance) continue;

                double roll = random.NextDouble();
                ObstacleKind kind = roll < 0.45 ? ObstacleKind.AutoRickshaw : roll < 0.8 ? ObstacleKind.ParkedBikes : ObstacleKind.Tempo;
                Vector3 position = new Vector3(side * RandomRange(random, 8.4f, 9.2f), ShoulderTop, z + RandomRange(random, 0f, 2f));
                Quaternion rotation = Quaternion.Euler(0f, random.NextDouble() < 0.5 ? 0f : 180f, 0f);
                ObstacleFactory.CreateDecoration(kind, theme, position, rotation, parent, random);
            }
        }

        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------

        // Creates a GameObject for a mesh that belongs only to this chunk (it is destroyed with the chunk)
        internal static void CreateMeshObject(string objectName, Transform parent, Mesh mesh, Material[] materials,
            List<Mesh> ownedMeshes, bool castShadows)
        {
            ownedMeshes.Add(mesh); // the chunk will clean this mesh up
            GameObject go = new GameObject(objectName);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer meshRenderer = go.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterials = materials;
            meshRenderer.shadowCastingMode = castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // Creates a GameObject that uses a shared mesh (electricity poles)
        private static void CreateSharedObject(string objectName, Transform parent, Mesh mesh, Material[] materials,
            Vector3 localPosition, Quaternion localRotation)
        {
            GameObject go = new GameObject(objectName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = localRotation;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = materials;
        }

        // A random decimal number between min and max
        internal static float RandomRange(System.Random random, float min, float max)
        {
            return min + (float)random.NextDouble() * (max - min);
        }
    }
}
