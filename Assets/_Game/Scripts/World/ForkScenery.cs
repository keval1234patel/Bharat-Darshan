using System.Collections.Generic;
using InfiniteRoad.Util;
using UnityEngine;

namespace InfiniteRoad.World
{
    // ForkScenery builds the things the runner sees where the highway splits in two at a city:
    //   1) an overhead gantry sign across the road, well before the split:
    //        "← JAIPUR  NH48 · 280 km"  |  "MUMBAI →  NH48 · 530 km"
    //   2) a striped crash cushion in the middle lane right at the split - a real obstacle, so the runner
    //      must be in the left or the right lane, which picks the road;
    //   3) the split itself: two highways going off at an angle to the left and the right, with fields
    //      and trees, fading into the haze. Once a road is chosen the world turns until that branch lies
    //      straight ahead (see TrackManager), and the normal road carries on from the end of the branch.
    public static class ForkScenery
    {
        // ---------- Gantry (meters) ----------

        // Steel posts stand just outside the road edges
        private const float GantryPostX = 6.6f;
        private const float GantryPostRadius = 0.16f;

        // Height of the top of the posts and of the beam that carries the boards
        private const float GantryHeight = 7.4f;
        private const float BeamHeight = 6.9f;
        private const float BeamThickness = 0.35f;

        // Size of each of the two boards, and how far from the road centre each board's middle is
        private static readonly Vector2 GantryBoardSize = new Vector2(5.9f, 2.5f);
        private const float GantryBoardX = 3.15f;

        // Height of the middle of the boards (their bottom edge is well above a jumping runner)
        private const float GantryBoardY = 5.55f;

        // ---------- Divider (crash cushion) ----------

        // Size of the cushion: wide enough to block the middle lane only, too tall to jump over
        private const float DividerWidth = 1.9f;
        private const float DividerHeight = 1.15f;
        private const float DividerLength = 2.6f;

        // The obstacle's collision box is taller than the cushion, so it can never be jumped
        private const float DividerColliderHeight = 3.2f;

        // A tall striped chevron board stands on the cushion, pointing both ways
        private static readonly Vector2 ChevronBoardSize = new Vector2(1.6f, 1.1f);

        // ---------- The split ----------

        // How far the two new roads turn away from straight ahead (degrees). Public: the track manager
        // turns the world by this much to straighten the chosen road.
        public const float BranchAngle = 20f;

        // Length of each new road. The chosen one is run on after the split, and the normal road joins
        // its far end, which lies in the haze (fog ends at 235 m). A multiple of 7.5 m so lane dashes line up.
        public const float BranchLength = 210f;

        // Each branch starts straight ahead (in line with the road the runner is on) and bends smoothly
        // to BranchAngle over this many metres, like a real road split. The runner's turn follows this
        // exact curve, so the runner always stays in their lane.
        public const float CurveLength = 40f;

        // Sample spacing (metres) for drawing the curved part of a branch, and for measuring along it
        private const float CurveSampleSpacing = 1f;
        private const float MeasureStep = 0.25f;

        // Trees on the inner side of a branch (between the two roads) only start once the roads are far apart
        private const float InnerTreesFromZ = 70f;

        // Bollards stand between the two roads where their inner edges have separated
        private const float BollardsFromZ = 36f;

        // The fields around the split reach this far sideways, this far back behind the split point
        // (so turning never opens a gap at the sides) and this far ahead
        private const float GroundHalfWidth = 210f;
        private const float GroundBehind = 70f;
        private const float GroundAhead = 290f;

        // Height and thickness of the field ground (the road top is at 0). A little lower than the
        // normal road's fields (-0.12), so where the two overlap the normal road's ground is the one seen.
        private const float FieldTop = -0.16f;
        private const float GroundThickness = 0.2f;

        // The right road lies this much higher than the left one, so where they overlap at the start
        // one cleanly covers the other instead of both flickering
        private const float RightRoadLift = 0.004f;

        // Road markings
        private const float LineWidth = 0.15f;
        private const float DashLength = 3f;
        private const float DashPeriod = 7.5f;
        private const float EdgeLineInset = 0.4f;

        // Soil shoulder width beside each new road
        private const float ShoulderWidth = 2.75f;

        // Trees along both sides of each new road: spacing, first one, and distance from the road edge
        private const float TreeSpacing = 13f;
        private const float FirstTreeZ = 26f;
        private const float TreeSideGap = 4.5f;

        // Short striped posts along the middle where the two roads separate
        private const float BollardSpacing = 3.5f;
        private const float BollardRadius = 0.12f;
        private const float BollardHeight = 0.9f;
        private const float BollardsUntilZ = 22f;

        // Material slots of the split mesh
        private const int SlotField = 0, SlotShoulder = 1, SlotAsphalt = 2, SlotPaint = 3, SlotStripes = 4;
        private const int SplitSlotCount = 5;

        // Names of the split's parts that can be removed once a road is chosen: each new road (asphalt, shoulders,
        // lane lines) and the striped posts between the two roads
        private const string LeftBranchName = "Road split branch left";
        private const string RightBranchName = "Road split branch right";
        private const string BollardsName = "Road split bollards";

        // Builds the overhead gantry sign inside a chunk at localZ, with the two choices written on it
        public static void CreateGantry(Transform chunk, WorldTheme theme, float localZ,
            string leftTitle, string leftSubtitle, string rightTitle, string rightSubtitle, List<Mesh> ownedMeshes)
        {
            GameObject gantry = new GameObject("Road split gantry");
            gantry.transform.SetParent(chunk, false);
            gantry.transform.localPosition = new Vector3(0f, 0f, localZ);

            // Two posts and a beam across the road
            MeshBuilder frame = new MeshBuilder(1);
            foreach (float side in new[] { -1f, 1f })
            {
                frame.AddCylinder(new Vector3(side * GantryPostX, 0f, 0f), GantryPostRadius, GantryHeight, 10, 0);
            }
            frame.AddBox(new Vector3(0f, BeamHeight, 0f), new Vector3(GantryPostX * 2f + 0.4f, BeamThickness, BeamThickness), 0);
            Mesh frameMesh = frame.Build("GantryFrame");
            ownedMeshes.Add(frameMesh);
            gantry.AddComponent<MeshFilter>().sharedMesh = frameMesh;
            gantry.AddComponent<MeshRenderer>().sharedMaterial = theme.galvanized;

            // The two boards hang in front of the beam, one over each side of the road
            float boardZ = -BeamThickness * 0.5f - 0.1f;
            RoadsideSigns.CreatePanel(gantry.transform, theme, new Vector3(-GantryBoardX, GantryBoardY, boardZ), GantryBoardSize,
                leftTitle, leftSubtitle, ownedMeshes);
            RoadsideSigns.CreatePanel(gantry.transform, theme, new Vector3(GantryBoardX, GantryBoardY, boardZ), GantryBoardSize,
                rightTitle, rightSubtitle, ownedMeshes);
        }

        // Builds the crash cushion in the middle lane at localZ: a real obstacle (the runner must pick a side)
        public static Obstacle CreateDivider(Transform chunk, WorldTheme theme, float localZ, List<Mesh> ownedMeshes)
        {
            GameObject divider = new GameObject("Road split divider");
            divider.transform.SetParent(chunk, false);
            divider.transform.localPosition = new Vector3(StreetLayout.LaneToX(1), 0f, localZ);

            // Slots: 0 = yellow/black stripes, 1 = red/white stripes, 2 = steel
            MeshBuilder builder = new MeshBuilder(3);
            builder.AddBox(new Vector3(0f, DividerHeight * 0.5f, 0f), new Vector3(DividerWidth, DividerHeight, DividerLength), 0, 0.6f);

            // A striped board on two posts above the cushion, like the "keep left / keep right" boards at real splits
            float boardBottom = DividerHeight + 0.35f;
            foreach (float x in new[] { -0.55f, 0.55f })
            {
                builder.AddCylinder(new Vector3(x, DividerHeight, 0f), 0.05f, boardBottom + ChevronBoardSize.y - DividerHeight, 8, 2);
            }
            builder.AddBox(new Vector3(0f, boardBottom + ChevronBoardSize.y * 0.5f, -0.06f),
                new Vector3(ChevronBoardSize.x, ChevronBoardSize.y, 0.06f), 1, 0.5f);

            Mesh mesh = builder.Build("ForkDivider");
            ownedMeshes.Add(mesh);
            divider.AddComponent<MeshFilter>().sharedMesh = mesh;
            divider.AddComponent<MeshRenderer>().sharedMaterials = new[] { theme.hazardStripes, theme.stripesRedWhite, theme.galvanized };

            // The obstacle: blocks the middle lane completely (no jumping or sliding past it)
            Obstacle obstacle = divider.AddComponent<Obstacle>();
            obstacle.Setup(ObstacleKind.ForkDivider, ObstacleAction.Dodge, DividerLength);
            BoxCollider box = divider.AddComponent<BoxCollider>();
            box.isTrigger = true; // the runner checks overlaps itself (see PlayerController)
            box.center = new Vector3(0f, DividerColliderHeight * 0.5f, 0f);
            box.size = new Vector3(DividerWidth, DividerColliderHeight, DividerLength);
            return obstacle;
        }

        // Builds the split: two new roads turning away to the left and right, starting at the chunk's origin.
        // The chunk is removed again as soon as the runner has picked a road.
        public static void BuildSplit(TrackChunk chunk, WorldTheme theme, System.Random random)
        {
            chunk.Prepare(BranchLength); // the chunk "ends" where its branch ends
            List<Mesh> owned = chunk.OwnedMeshes;

            MeshBuilder builder = new MeshBuilder(SplitSlotCount);
            MeshBuilder trees = new MeshBuilder(HighwayBuilder.TreeSlotCount);
            Material[] splitMaterials = { theme.fieldGreen, theme.shoulder, theme.asphalt, theme.lanePaint, theme.hazardStripes };

            // Fields all around (under the roads too)
            float groundLength = GroundBehind + GroundAhead;
            builder.AddBox(new Vector3(0f, FieldTop - GroundThickness * 0.5f, GroundAhead - groundLength * 0.5f),
                new Vector3(GroundHalfWidth * 2f, GroundThickness, groundLength), SlotField, 8f, true);

            foreach (float side in new[] { -1f, 1f })
            {
                // Each new road is its own object, so the road NOT chosen can be removed (see RemoveUnusedBranch)
                float lift = side > 0f ? RightRoadLift : 0f;
                MeshBuilder road = new MeshBuilder(SplitSlotCount);
                AddBranchRoad(road, side, lift);
                HighwayBuilder.CreateMeshObject(side < 0f ? LeftBranchName : RightBranchName, chunk.transform,
                    road.Build("RoadSplitBranch"), splitMaterials, owned, false);

                // Trees along both sides of the branch (the inner side only once the two roads are apart)
                for (float s = FirstTreeZ; s < BranchLength; s += TreeSpacing)
                {
                    foreach (float treeSide in new[] { -1f, 1f })
                    {
                        bool innerSide = treeSide != side;
                        if (innerSide && s < InnerTreesFromZ) continue;
                        float x = treeSide * (StreetLayout.RoadHalfWidth + ShoulderWidth + TreeSideGap);
                        float scale = 0.9f + (float)random.NextDouble() * 0.4f;
                        HighwayBuilder.AddTree(trees, random, BranchPointAt(side, s, x, FieldTop), scale, true);
                    }
                }
            }
            builder.ResetTransform();
            trees.ResetTransform();

            // Striped bollards in the middle, where the two roads have separated (halfway between them)
            MeshBuilder bollards = new MeshBuilder(SplitSlotCount);
            for (float s = BollardsFromZ; s < BollardsFromZ + BollardsUntilZ; s += BollardSpacing)
            {
                BranchFrame(1f, s, out Vector3 point, out float heading);
                bollards.AddCylinder(new Vector3(0f, 0f, point.z), BollardRadius, BollardHeight, 8, SlotStripes);
            }
            HighwayBuilder.CreateMeshObject(BollardsName, chunk.transform, bollards.Build("RoadSplitBollards"), splitMaterials, owned, false);

            HighwayBuilder.CreateMeshObject("Road split", chunk.transform, builder.Build("RoadSplit"), splitMaterials, owned, false);
            HighwayBuilder.CreateMeshObject("Road split trees", chunk.transform, trees.Build("RoadSplitTrees"),
                HighwayBuilder.TreeMaterials(theme), owned, true);
        }

        // Once a road is chosen, removes the other one (and the posts between them). Right after the split the
        // two roads still overlap, and as the world turns onto the chosen road the other road's white edge line
        // and lane dashes would cut across it and run off over the fields - it looked like the road's border
        // was going off the road. The fields and trees stay.
        //   chosenSide - -1 the left road was chosen, +1 the right road
        public static void RemoveUnusedBranch(TrackChunk split, int chosenSide)
        {
            if (split == null) return;
            string unusedName = chosenSide < 0 ? RightBranchName : LeftBranchName;
            foreach (string partName in new[] { unusedName, BollardsName })
            {
                Transform part = split.transform.Find(partName);
                if (part != null) Object.Destroy(part.gameObject); // its mesh is freed with the chunk (OwnedMeshes)
            }
        }

        // The direction of a branch (degrees around the up axis, + = right) at distance s along it:
        // 0 at the split (straight ahead), easing smoothly to side * BranchAngle at CurveLength
        public static float BranchHeading(float side, float s)
        {
            float t = Mathf.Clamp01(s / CurveLength);
            float eased = t * t * (3f - 2f * t); // smooth start and smooth end of the bend
            return side * BranchAngle * eased;
        }

        // The centre line of a branch at distance s along it (relative to the split point), and its direction there.
        // The bend is measured in small steps; after the bend the road is straight.
        public static void BranchFrame(float side, float s, out Vector3 point, out float headingDegrees)
        {
            float bent = Mathf.Clamp(s, 0f, CurveLength);
            int steps = Mathf.CeilToInt(bent / MeasureStep);
            float step = steps > 0 ? bent / steps : 0f;

            point = Vector3.zero;
            for (int i = 0; i < steps; i++)
            {
                // Move one small step in the direction the road has halfway through that step
                float heading = BranchHeading(side, (i + 0.5f) * step) * Mathf.Deg2Rad;
                point += new Vector3(Mathf.Sin(heading), 0f, Mathf.Cos(heading)) * step;
            }

            headingDegrees = BranchHeading(side, s);
            if (s > CurveLength)
            {
                float straight = headingDegrees * Mathf.Deg2Rad;
                point += new Vector3(Mathf.Sin(straight), 0f, Mathf.Cos(straight)) * (s - CurveLength);
            }
        }

        // A point beside a branch: distance s along it, "across" metres to the right of its centre line, at height y
        private static Vector3 BranchPointAt(float side, float s, float across, float y)
        {
            BranchFrame(side, s, out Vector3 point, out float heading);
            float radians = heading * Mathf.Deg2Rad;
            Vector3 right = new Vector3(Mathf.Cos(radians), 0f, -Mathf.Sin(radians));
            return point + right * across + Vector3.up * y;
        }

        // The distances along a branch where its surfaces are sampled: every metre through the bend, then its end
        private static List<float> BranchSamples()
        {
            List<float> samples = new List<float>();
            for (float s = 0f; s < CurveLength; s += CurveSampleSpacing) samples.Add(s);
            samples.Add(CurveLength);
            samples.Add(BranchLength);
            return samples;
        }

        // Adds a flat strip that follows the branch, from "fromX" to "toX" across it (metres from the centre line),
        // at height y. Textures keep their real size (uvTile metres per tile), so nothing looks stretched.
        private static void AddBranchStrip(MeshBuilder builder, float side, List<float> samples, float fromX, float toX,
            float y, int slot, float uvTile)
        {
            for (int i = 0; i < samples.Count - 1; i++)
            {
                float s0 = samples[i], s1 = samples[i + 1];
                builder.AddQuad(
                    BranchPointAt(side, s0, fromX, y), BranchPointAt(side, s0, toX, y),
                    BranchPointAt(side, s1, toX, y), BranchPointAt(side, s1, fromX, y),
                    Vector3.up,
                    new Vector2(fromX / uvTile, s0 / uvTile), new Vector2(toX / uvTile, s0 / uvTile),
                    new Vector2(toX / uvTile, s1 / uvTile), new Vector2(fromX / uvTile, s1 / uvTile), slot);
            }
        }

        // Adds one new road (asphalt, soil shoulders, lane markings) that starts straight ahead and bends
        // away to its side (side -1 = left, +1 = right)
        private static void AddBranchRoad(MeshBuilder builder, float side, float lift)
        {
            float half = StreetLayout.RoadHalfWidth;
            List<float> samples = BranchSamples();
            builder.ResetTransform();

            // Asphalt, with soil shoulders on both sides (a little lower, like the normal road)
            AddBranchStrip(builder, side, samples, -half, half, lift, SlotAsphalt, 5f);
            AddBranchStrip(builder, side, samples, -half - ShoulderWidth, -half, -0.03f, SlotShoulder, 4f);
            AddBranchStrip(builder, side, samples, half, half + ShoulderWidth, -0.03f, SlotShoulder, 4f);

            // Solid edge lines
            float edgeX = half - EdgeLineInset;
            foreach (float edge in new[] { -1f, 1f })
            {
                float x = edge * edgeX;
                AddBranchStrip(builder, side, samples, x - LineWidth * 0.5f, x + LineWidth * 0.5f, lift + 0.006f, SlotPaint, 1f);
            }

            // Dashed lane lines: each dash is a short straight piece turned to follow the bend
            for (int lane = 0; lane < StreetLayout.LaneCount - 1; lane++)
            {
                float x = (StreetLayout.LaneToX(lane) + StreetLayout.LaneToX(lane + 1)) * 0.5f;
                for (float s = 0f; s < BranchLength; s += DashPeriod)
                {
                    float middle = s + DashLength * 0.5f;
                    BranchFrame(side, middle, out Vector3 point, out float heading);
                    builder.SetTransform(BranchPointAt(side, middle, x, 0f), Quaternion.Euler(0f, heading, 0f));
                    builder.AddBox(new Vector3(0f, lift + 0.003f, 0f), new Vector3(LineWidth, 0.006f, DashLength), SlotPaint, 1f, true);
                }
            }
            builder.ResetTransform();
        }
    }
}
