using System.Collections.Generic;
using InfiniteRoad.Util;
using UnityEngine;

namespace InfiniteRoad.World
{
    // IndianBuildings adds the roadside buildings you see when a highway passes through an Indian town
    // or village:
    //   - plastered houses painted in bright colours, with concrete sunshades (chajja) over the windows,
    //     a parapet around the flat roof, a black water tank on top and sometimes a saffron flag
    //   - shop-houses: rolling steel shutters (some open, showing shelves of goods), a painted sign
    //     board, a tin or tarpaulin canopy, and the family home on the floors above
    //   - half-built houses: bare red brick between concrete columns, with steel rods sticking out
    //     of the roof, waiting for the next floor
    //   - dhabas: roadside eateries with a tin roof on poles and charpai cots outside
    //   - everyday life that makes a street look lived-in: mud-splashed wall bottoms, raised shop steps,
    //     goods stacked outside open shops (fruit crates, sacks, stools, hanging snack strips), air
    //     conditioner boxes under windows, stair rooms, dish antennas, washing lines and potted plants on roofs
    // Everything for one chunk is added to ONE combined mesh, which keeps it fast on phones.
    public static class IndianBuildings
    {
        // ---------- Material slots of the combined buildings mesh ----------
        public const int SlotTrim = 0;        // concrete sunshades, bands, columns, parapet caps
        public const int SlotRoof = 1;        // flat roof tops
        public const int SlotShutter = 2;     // closed rolling shutters
        public const int SlotShopOpen = 3;    // open shop fronts with goods inside
        public const int SlotRawBrick = 4;    // bare brick walls
        public const int SlotWaterTank = 5;   // black plastic water tanks
        public const int SlotTin = 6;         // corrugated tin sheets
        public const int SlotMetal = 7;       // dark metal: poles, railings, rods
        public const int SlotGlass = 8;       // dark window openings
        public const int SlotFlag = 9;        // saffron flags
        public const int SlotRope = 10;       // charpai rope
        public const int SlotWood = 11;       // charpai frames
        public const int SlotTarp = 12;       // blue tarpaulin canopies
        public const int SlotGrime = 13;      // dark, mud-splashed plaster at the bottom of walls
        public const int SlotWhite = 14;      // white plastic: air conditioner boxes, clothes
        public const int SlotRed = 15;        // red plastic: stools, tomatoes, clothes
        public const int SlotYellow = 16;     // yellow: bananas, mangoes, snack packets
        public const int SlotLeaves = 17;     // green leaves: potted plants, vegetables
        public const int SlotCloth = 18;      // printed cloth: clothes on the washing line, snack strips
        public const int SlotSteel = 19;      // galvanised steel: dish antennas
        private const int FixedSlotCount = 20;
        // After the fixed slots come one slot per house wall colour, then one per shop sign colour.

        // ---------- Measurements (meters) ----------

        // Width of one window bay; the wall texture has exactly one window per bay and per floor
        public const float BayWidth = 3f;

        // Height of one floor
        private const float FloorHeight = 3.2f;

        // How deep a house is, from the front wall to the back wall
        private const float HouseDepth = 9f;

        // Height of the rolling shutter of a shop
        private const float ShutterHeight = 2.7f;

        // Height of the sign board above a shop
        private const float SignHeight = 0.65f;

        // Width of the sign texture's repeat (the texture is 4 times wider than tall)
        private const float SignTileWidth = SignHeight * 4f;

        // How far a concrete sunshade (chajja) sticks out over the windows
        private const float ChajjaDepth = 0.55f;

        // Height of the low wall (parapet) around a flat roof
        private const float ParapetHeight = 0.9f;

        // Height of the window tops above each floor's base (where the sunshade goes)
        private const float ChajjaHeightAboveFloor = 2.55f;

        // Dhaba measurements
        private const float DhabaDepth = 4f;          // depth of the kitchen/back room
        private const float DhabaRoofReach = 4.5f;     // how far the tin roof reaches out in front
        private const float DhabaRoofHeight = 2.9f;

        // Chances of the small details
        private const double WaterTankChance = 0.75;
        private const double FlagChance = 0.18;
        private const double BalconyChance = 0.3;
        private const double OpenShopChance = 0.45;
        private const double CanopyChance = 0.55;
        private const double AcUnitChance = 0.14;        // per window, upper floors only
        private const double StairRoomChance = 0.4;      // houses with 2+ floors
        private const double DishChance = 0.3;
        private const double WashingLineChance = 0.3;
        private const double PlantsChance = 0.3;
        private const double GoodsOutsideChance = 0.65;  // per open shop
        private const double SnackStripsChance = 0.5;    // per open shop

        // Dark rain streaks run down from roof edges and sunshades on real Indian houses
        private const int MinRoofStreaks = 2, MaxRoofStreaks = 6;   // per house, under the roof edge
        private const double SunshadeStreakChance = 0.5;            // per upper floor, under its sunshade
        private const float StreakOut = 0.02f;                      // how far a streak stands off the wall (no flicker)

        // Chance that a house's side walls are left as bare brick or grey plaster (only the front is painted)
        private const double BareSidesChance = 0.5;
        private const float PaintedWrap = 0.4f; // the paint goes this far round the corner before the bare wall starts

        // The mud-splashed band at the bottom of walls, and the raised step in front of shops (meters)
        private const float GrimeHeight = 0.55f;
        private const float ShopStepHeight = 0.32f;
        private const float ShopStepDepth = 0.8f;

        // Returns the materials in slot order, ready for a MeshRenderer
        public static Material[] Materials(WorldTheme theme)
        {
            List<Material> materials = new List<Material>
            {
                theme.trim, theme.roof, theme.shutter, theme.shopOpen, theme.rawBrick, theme.waterTank,
                theme.corrugatedSheet, theme.darkMetal, theme.glass, theme.saffronFlag, theme.rope, theme.wood, theme.tarpaulin,
                theme.grime != null ? theme.grime : theme.roof, theme.plasticWhite, theme.plasticRed, theme.autoCanopy,
                theme.leavesDark, theme.bannerCloth, theme.galvanized
            };
            materials.AddRange(theme.houseWalls);
            materials.AddRange(theme.shopSigns);
            return materials.ToArray();
        }

        // The material slot of house wall colour number "index"
        public static int WallSlot(WorldTheme theme, int index)
        {
            return FixedSlotCount + index;
        }

        // The material slot of shop sign colour number "index"
        public static int SignSlot(WorldTheme theme, int index)
        {
            return FixedSlotCount + theme.houseWalls.Length + index;
        }

        // How many material slots the combined mesh needs for this theme
        public static int SlotCount(WorldTheme theme)
        {
            return FixedSlotCount + theme.houseWalls.Length + theme.shopSigns.Length;
        }

        // ------------------------------------------------------------------
        // A row of buildings along one side of the road
        // ------------------------------------------------------------------

        // Fills one side of a chunk with buildings.
        //   side       - -1 = left of the road, +1 = right
        //   frontLine  - distance from the road centre to the building fronts
        //   settlement - 0..1; busier places get taller buildings, more shops and fewer gaps
        public static void AddRow(MeshBuilder builder, WorldTheme theme, System.Random random, float side,
            float frontLine, float length, float settlement)
        {
            int wallCount = theme.houseWalls.Length;
            int signCount = theme.shopSigns.Length;
            bool busy = settlement > 0.6f;

            float z = RandomRange(random, 0f, busy ? 0.5f : 4f);
            while (z < length - BayWidth * 2f + 0.01f)
            {
                // Width: 2 to 4 window bays, but never past the end of the chunk
                int bays = random.Next(2, 5);
                int baysLeft = Mathf.FloorToInt((length - z) / BayWidth);
                bays = Mathf.Min(bays, baysLeft);
                if (bays < 2) break;
                float width = bays * BayWidth;

                // Each building steps forward or back a little, as real houses do
                float frontX = side * (frontLine + RandomRange(random, 0f, busy ? 0.4f : 1.5f));
                int floors = busy ? random.Next(2, 5) : random.Next(1, 3);
                int wallSlot = WallSlot(theme, random.Next(wallCount));
                int signSlot = SignSlot(theme, random.Next(signCount));

                double roll = random.NextDouble();
                if (busy)
                {
                    if (roll < 0.6) AddHouse(builder, random, side, frontX, z, width, floors, wallSlot, signSlot, true);
                    else if (roll < 0.85) AddHouse(builder, random, side, frontX, z, width, floors, wallSlot, signSlot, false);
                    else AddUnfinishedHouse(builder, random, side, frontX, z, width, Mathf.Max(1, floors - 1));
                }
                else
                {
                    if (roll < 0.4) AddHouse(builder, random, side, frontX, z, width, floors, wallSlot, signSlot, false);
                    else if (roll < 0.62) AddHouse(builder, random, side, frontX, z, width, floors, wallSlot, signSlot, true);
                    else if (roll < 0.8) AddUnfinishedHouse(builder, random, side, frontX, z, width, floors);
                    else AddDhaba(builder, random, side, frontX, z, width, wallSlot, signSlot);
                }

                // Busy bazaars are wall-to-wall; villages have gaps between houses
                z += width + (busy ? 0f : RandomRange(random, 1f, 6f));
            }
        }

        // ------------------------------------------------------------------
        // Painted house (optionally with a shop on the ground floor)
        // ------------------------------------------------------------------

        // Adds one plastered, painted house.
        //   frontX  - x of the front wall (already includes the side)
        //   zStart  - where the house starts along the road
        //   hasShop - true puts a shop (shutter, sign, canopy) on the ground floor
        public static void AddHouse(MeshBuilder builder, System.Random random, float side, float frontX, float zStart,
            float width, int floors, int wallSlot, int signSlot, bool hasShop)
        {
            float height = floors * FloorHeight;
            float centerX = frontX + side * HouseDepth * 0.5f;
            float centerZ = zStart + width * 0.5f;

            // The walls: the texture repeats once per bay and per floor, so every bay gets a window on every floor
            builder.AddBox(new Vector3(centerX, height * 0.5f, centerZ), new Vector3(HouseDepth, height, width),
                wallSlot, new Vector2(BayWidth, FloorHeight), true);

            // Concrete sunshade over the windows of every floor, and a thin band at each floor slab
            for (int floor = 0; floor < floors; floor++)
            {
                float floorBase = floor * FloorHeight;
                if (floor > 0 || !hasShop)
                {
                    AddFrontSlab(builder, side, frontX, centerZ, width + 0.2f, floorBase + ChajjaHeightAboveFloor, ChajjaDepth, 0.08f, SlotTrim);
                }
                if (floor > 0)
                {
                    AddFrontSlab(builder, side, frontX, centerZ, width, floorBase, 0.12f, 0.2f, SlotTrim);
                }
            }

            // A balcony with a railing on the first floor of some taller houses
            if (floors >= 2 && random.NextDouble() < BalconyChance)
            {
                AddBalcony(builder, side, frontX, centerZ, width * 0.6f, FloorHeight);
            }

            // Air conditioner boxes under a few upper-floor windows
            AddAcUnits(builder, random, side, frontX, zStart, width, floors);

            // Ground floor shop, or a plain house front with a mud-splashed bottom band
            if (hasShop) AddShopFront(builder, random, side, frontX, zStart, width, signSlot);
            else AddFrontSlab(builder, side, frontX, centerZ, width + 0.02f, GrimeHeight * 0.5f, 0.03f, GrimeHeight, SlotGrime);

            AddFlatRoof(builder, random, side, frontX, centerX, centerZ, width, height, wallSlot);
            AddRoofLife(builder, random, side, frontX, centerZ, width, height, floors, wallSlot);
            AddRainStreaks(builder, random, side, frontX, zStart, width, floors, height);
            if (random.NextDouble() < BareSidesChance) AddBareSideWalls(builder, random, side, frontX, zStart, width, height);
        }

        // Dark streaks left by years of monsoon rain: running down the front from the roof edge,
        // and from the ends of some sunshades
        private static void AddRainStreaks(MeshBuilder builder, System.Random random, float side, float frontX, float zStart,
            float width, int floors, float height)
        {
            int roofStreaks = random.Next(MinRoofStreaks, MaxRoofStreaks + 1);
            for (int i = 0; i < roofStreaks; i++)
            {
                float streakWidth = RandomRange(random, 0.12f, 0.5f);
                float streakLength = RandomRange(random, 0.5f, Mathf.Min(2.4f, height * 0.6f));
                float z = RandomRange(random, zStart + streakWidth, zStart + width - streakWidth);
                AddFrontSlab(builder, side, frontX, z, streakWidth, height - streakLength * 0.5f, StreakOut, streakLength, SlotGrime);
            }

            // Under the sunshades of the upper floors (the rain drips off their ends)
            for (int floor = 1; floor < floors; floor++)
            {
                if (random.NextDouble() > SunshadeStreakChance) continue;
                float shadeY = floor * FloorHeight + ChajjaHeightAboveFloor;
                float streakLength = RandomRange(random, 0.3f, 0.9f);
                float z = random.NextDouble() < 0.5 ? zStart + RandomRange(random, 0.2f, 0.6f) : zStart + width - RandomRange(random, 0.2f, 0.6f);
                AddFrontSlab(builder, side, frontX, z, RandomRange(random, 0.12f, 0.3f), shadeY - streakLength * 0.5f - 0.05f,
                    StreakOut, streakLength, SlotGrime);
            }
        }

        // Many Indian houses are painted only at the front: the side walls stay bare brick or grey plaster
        private static void AddBareSideWalls(MeshBuilder builder, System.Random random, float side, float frontX, float zStart,
            float width, float height)
        {
            const float coverThickness = 0.03f;
            int slot = random.NextDouble() < 0.55 ? SlotRawBrick : SlotTrim;
            float depth = HouseDepth - PaintedWrap;
            float centerX = frontX + side * (PaintedWrap + depth * 0.5f);
            foreach (float z in new[] { zStart - coverThickness * 0.5f, zStart + width + coverThickness * 0.5f })
            {
                builder.AddBox(new Vector3(centerX, height * 0.5f, z), new Vector3(depth, height - 0.02f, coverThickness), slot, 1.5f, true);
            }
        }

        // Adds white air conditioner boxes on brackets under some upper-floor windows
        private static void AddAcUnits(MeshBuilder builder, System.Random random, float side, float frontX, float zStart,
            float width, int floors)
        {
            Vector3 boxSize = new Vector3(0.42f, 0.55f, 0.8f); // depth (out from the wall), height, width
            int bays = Mathf.RoundToInt(width / BayWidth);
            for (int floor = 1; floor < floors; floor++)
            {
                for (int bay = 0; bay < bays; bay++)
                {
                    if (random.NextDouble() > AcUnitChance) continue;
                    float z = zStart + bay * BayWidth + BayWidth * 0.5f + RandomRange(random, -0.5f, 0.5f);
                    float y = floor * FloorHeight + 0.55f; // under the window sill
                    float x = frontX - side * (boxSize.x * 0.5f + 0.05f);
                    builder.AddBox(new Vector3(x, y, z), boxSize, SlotWhite);
                    // The dark fan grille on the front, and the bracket underneath
                    builder.AddBox(new Vector3(x - side * (boxSize.x * 0.5f + 0.005f), y, z), new Vector3(0.01f, 0.38f, 0.38f), SlotMetal);
                    builder.AddBox(new Vector3(x, y - boxSize.y * 0.5f - 0.03f, z), new Vector3(boxSize.x + 0.05f, 0.04f, boxSize.z * 0.8f), SlotMetal);
                }
            }
        }

        // Life on the roof: a stair room (mumty), a dish antenna, a washing line or potted plants on the parapet
        private static void AddRoofLife(MeshBuilder builder, System.Random random, float side, float frontX, float centerZ,
            float width, float height, int floors, int wallSlot)
        {
            float roofY = height + 0.1f;

            // The small room that covers the staircase, at the back corner of the roof
            if (floors >= 2 && random.NextDouble() < StairRoomChance)
            {
                const float roomSize = 2.4f, roomHeight = 2.6f;
                float x = frontX + side * (HouseDepth - roomSize * 0.5f - 0.3f);
                float z = centerZ + (random.NextDouble() < 0.5 ? -1f : 1f) * (width * 0.5f - roomSize * 0.5f - 0.3f);
                builder.AddBox(new Vector3(x, roofY + roomHeight * 0.5f, z), new Vector3(roomSize, roomHeight, roomSize),
                    wallSlot, new Vector2(BayWidth, FloorHeight), true);
                builder.AddBox(new Vector3(x, roofY + roomHeight + 0.06f, z), new Vector3(roomSize + 0.2f, 0.12f, roomSize + 0.2f), SlotTrim);
                // A dark door facing the road
                builder.AddBox(new Vector3(x - side * (roomSize * 0.5f + 0.01f), roofY + 1.0f, z), new Vector3(0.02f, 2.0f, 0.9f), SlotGlass);
            }

            // A dish antenna on a short pole, pointing up at the sky
            if (random.NextDouble() < DishChance)
            {
                Vector3 poleBase = new Vector3(frontX + side * RandomRange(random, 1.5f, 3f), roofY, centerZ + RandomRange(random, -width * 0.35f, width * 0.35f));
                builder.AddCylinder(poleBase, 0.03f, 1.1f, 6, SlotMetal);
                builder.SetTransform(poleBase + Vector3.up * 1.15f, Quaternion.Euler(0f, 0f, -side * 50f));
                builder.AddCylinder(Vector3.zero, 0.36f, 0.04f, 14, SlotSteel);
                builder.ResetTransform();
            }

            // A washing line between two thin poles, with colourful clothes drying in the sun
            if (random.NextDouble() < WashingLineChance && width >= BayWidth * 2f)
            {
                float x = frontX + side * RandomRange(random, 2.5f, 5f);
                float lineLength = width - 1.6f;
                const float lineHeight = 1.8f;
                foreach (float end in new[] { -0.5f, 0.5f })
                {
                    builder.AddCylinder(new Vector3(x, roofY, centerZ + end * lineLength), 0.025f, lineHeight, 5, SlotMetal);
                }
                builder.AddBox(new Vector3(x, roofY + lineHeight - 0.03f, centerZ), new Vector3(0.015f, 0.015f, lineLength), SlotMetal);
                int[] clothSlots = { SlotCloth, SlotRed, SlotWhite, SlotYellow, SlotTarp };
                int clothes = random.Next(3, 7);
                for (int i = 0; i < clothes; i++)
                {
                    float z = centerZ - lineLength * 0.5f + lineLength * (i + 0.5f) / clothes;
                    float clothHeight = RandomRange(random, 0.5f, 0.9f);
                    builder.AddBox(new Vector3(x, roofY + lineHeight - 0.04f - clothHeight * 0.5f, z),
                        new Vector3(0.02f, clothHeight, RandomRange(random, 0.4f, 0.7f)), clothSlots[random.Next(clothSlots.Length)]);
                }
            }

            // Clay pots with green plants along the front parapet
            if (random.NextDouble() < PlantsChance)
            {
                int pots = random.Next(2, 5);
                float x = frontX + side * 0.08f;
                for (int i = 0; i < pots; i++)
                {
                    float z = centerZ - width * 0.4f + width * 0.8f * (i + 0.5f) / pots;
                    Vector3 potBase = new Vector3(x, roofY + ParapetHeight - 0.05f, z);
                    builder.AddCylinder(potBase, 0.16f, 0.3f, 8, SlotRawBrick);
                    builder.AddEllipsoid(potBase + Vector3.up * 0.45f, new Vector3(0.28f, 0.25f, 0.28f), 3, 8, SlotLeaves);
                }
            }
        }

        // Adds the flat roof: parapet walls, roof slab, water tank and maybe a saffron flag
        private static void AddFlatRoof(MeshBuilder builder, System.Random random, float side, float frontX, float centerX,
            float centerZ, float width, float height, int wallSlot)
        {
            // Roof slab
            builder.AddBox(new Vector3(centerX, height + 0.05f, centerZ), new Vector3(HouseDepth, 0.1f, width), SlotRoof, 3f, true);

            // Parapet: front wall, two side walls and a back wall, painted like the house, with a concrete cap
            const float wallThickness = 0.15f;
            float parapetY = height + ParapetHeight * 0.5f;
            float frontWallX = frontX + side * wallThickness * 0.5f;
            float backWallX = frontX + side * (HouseDepth - wallThickness * 0.5f);
            builder.AddBox(new Vector3(frontWallX, parapetY, centerZ), new Vector3(wallThickness, ParapetHeight, width), wallSlot, 1f, true);
            builder.AddBox(new Vector3(backWallX, parapetY, centerZ), new Vector3(wallThickness, ParapetHeight, width), wallSlot, 1f, true);
            foreach (float end in new[] { -1f, 1f })
            {
                float z = centerZ + end * (width * 0.5f - wallThickness * 0.5f);
                builder.AddBox(new Vector3(centerX, parapetY, z), new Vector3(HouseDepth, ParapetHeight, wallThickness), wallSlot, 1f, true);
            }
            builder.AddBox(new Vector3(frontWallX, height + ParapetHeight + 0.03f, centerZ), new Vector3(wallThickness + 0.08f, 0.06f, width + 0.05f), SlotTrim);

            // The black plastic water tank that sits on almost every Indian roof
            if (random.NextDouble() < WaterTankChance)
            {
                float tankX = frontX + side * RandomRange(random, HouseDepth * 0.45f, HouseDepth * 0.8f);
                float tankZ = centerZ + RandomRange(random, -width * 0.3f, width * 0.3f);
                AddWaterTank(builder, new Vector3(tankX, height + 0.1f, tankZ), RandomRange(random, 0.5f, 0.65f));
            }

            // A saffron flag flying on a thin pole at a corner of the roof
            if (random.NextDouble() < FlagChance)
            {
                Vector3 poleBase = new Vector3(frontX + side * 0.4f, height + 0.1f, centerZ + width * 0.5f - 0.4f);
                AddFlag(builder, poleBase);
            }
        }

        // Adds the ground-floor shop: shutter (closed or open), sign board and sometimes a canopy
        private static void AddShopFront(MeshBuilder builder, System.Random random, float side, float frontX, float zStart,
            float width, int signSlot)
        {
            float centerZ = zStart + width * 0.5f;
            const float shutterDepth = 0.06f;
            float shutterX = frontX - side * shutterDepth * 0.5f;

            // Each bay is its own shop: some shutters are rolled down, some are open showing goods
            int bays = Mathf.RoundToInt(width / BayWidth);
            bool[] open = new bool[bays];
            builder.AlignUVsToGround = false;
            for (int bay = 0; bay < bays; bay++)
            {
                float bayZ = zStart + bay * BayWidth + BayWidth * 0.5f;
                open[bay] = random.NextDouble() < OpenShopChance;
                int slot = open[bay] ? SlotShopOpen : SlotShutter;
                builder.AddBox(new Vector3(shutterX, ShutterHeight * 0.5f, bayZ), new Vector3(shutterDepth, ShutterHeight, BayWidth - 0.3f),
                    slot, new Vector2(BayWidth - 0.3f, ShutterHeight), true);
            }
            builder.AlignUVsToGround = true;

            // The raised concrete step (otla) in front of the shops, with a dusty, worn front edge
            AddFrontSlab(builder, side, frontX, centerZ, width, ShopStepHeight * 0.5f, ShopStepDepth, ShopStepHeight, SlotTrim);
            AddFrontSlab(builder, side, frontX - side * (ShopStepDepth - 0.02f), centerZ, width, ShopStepHeight * 0.35f, 0.03f, ShopStepHeight * 0.7f, SlotGrime);

            // Open shops show their goods outside on the step, and hang strings of snack packets at the door
            for (int bay = 0; bay < bays; bay++)
            {
                if (!open[bay]) continue;
                float bayZ = zStart + bay * BayWidth + BayWidth * 0.5f;
                if (random.NextDouble() < GoodsOutsideChance) AddGoodsOutside(builder, random, side, frontX, bayZ);
                if (random.NextDouble() < SnackStripsChance) AddSnackStrips(builder, random, side, frontX, bayZ);
            }
            builder.AlignUVsToGround = false;

            // The painted sign board above the shops, sticking out a little from the wall
            float signY = ShutterHeight + 0.1f + SignHeight * 0.5f;
            builder.AddBox(new Vector3(frontX - side * 0.1f, signY, centerZ), new Vector3(0.08f, SignHeight, width - 0.2f),
                signSlot, new Vector2(SignTileWidth, SignHeight));
            builder.AlignUVsToGround = true;

            // A sloping canopy of tin or blue tarpaulin to keep the sun off the goods
            if (random.NextDouble() < CanopyChance)
            {
                int canopySlot = random.NextDouble() < 0.5 ? SlotTin : SlotTarp;
                const float reach = 1.6f;      // how far the canopy sticks out
                const float slopeDegrees = 14f; // tilted down towards the road
                Vector3 middle = new Vector3(frontX - side * reach * 0.5f, ShutterHeight + 0.05f, centerZ);
                builder.SetTransform(middle, Quaternion.Euler(0f, 0f, side * slopeDegrees));
                builder.AddBox(Vector3.zero, new Vector3(reach, 0.03f, width - 0.1f), canopySlot, 1f);
                builder.ResetTransform();

                // Two thin poles hold up the outer edge
                float poleX = frontX - side * (reach - 0.1f);
                float poleHeight = ShutterHeight - Mathf.Tan(slopeDegrees * Mathf.Deg2Rad) * reach * 0.5f;
                foreach (float end in new[] { -1f, 1f })
                {
                    builder.AddCylinder(new Vector3(poleX, 0f, centerZ + end * (width * 0.5f - 0.3f)), 0.03f, poleHeight, 6, SlotMetal);
                }
            }
        }

        // Adds goods set out on the shop step: fruit and vegetable crates, grain sacks or a red plastic stool
        private static void AddGoodsOutside(MeshBuilder builder, System.Random random, float side, float frontX, float bayZ)
        {
            float stepTop = ShopStepHeight;
            float x = frontX - side * 0.45f; // on the step, close to the shop
            double roll = random.NextDouble();
            if (roll < 0.5)
            {
                // Two or three wooden crates heaped with tomatoes, bananas or green vegetables
                int[] produce = { SlotRed, SlotYellow, SlotLeaves };
                int crates = random.Next(2, 4);
                for (int i = 0; i < crates; i++)
                {
                    float z = bayZ - 0.8f + i * 0.62f;
                    builder.AddBox(new Vector3(x, stepTop + 0.16f, z), new Vector3(0.45f, 0.32f, 0.55f), SlotWood, 0.5f, true);
                    builder.AddEllipsoid(new Vector3(x, stepTop + 0.34f, z), new Vector3(0.2f, 0.09f, 0.25f), 3, 8, produce[random.Next(produce.Length)]);
                }
            }
            else if (roll < 0.8)
            {
                // Plump jute sacks of rice, flour or onions, their tops rolled down
                int sacks = random.Next(2, 4);
                for (int i = 0; i < sacks; i++)
                {
                    float z = bayZ - 0.7f + i * 0.6f;
                    builder.AddEllipsoid(new Vector3(x, stepTop + 0.3f, z), new Vector3(0.24f, 0.3f, 0.24f), 4, 10, SlotRope);
                }
            }
            else
            {
                // A red plastic stool for the shopkeeper, with a steel tumbler of chai on it
                Vector3 stool = new Vector3(x, stepTop, bayZ + RandomRange(random, -0.6f, 0.6f));
                builder.AddCylinder(stool, 0.2f, 0.42f, 10, SlotRed);
                builder.AddCylinder(stool + Vector3.up * 0.42f, 0.04f, 0.1f, 8, SlotSteel);
            }
        }

        // Adds the long strings of shiny snack and shampoo packets that hang at both sides of a shop door
        private static void AddSnackStrips(MeshBuilder builder, System.Random random, float side, float frontX, float bayZ)
        {
            int[] colours = { SlotYellow, SlotRed, SlotCloth, SlotTarp };
            float x = frontX - side * 0.12f;
            foreach (float end in new[] { -1f, 1f })
            {
                int strips = random.Next(2, 4);
                for (int i = 0; i < strips; i++)
                {
                    float z = bayZ + end * (BayWidth * 0.5f - 0.35f - i * 0.16f);
                    float length = RandomRange(random, 1.1f, 1.6f);
                    builder.AddBox(new Vector3(x, ShutterHeight - length * 0.5f, z), new Vector3(0.02f, length, 0.12f), colours[random.Next(colours.Length)]);
                }
            }
        }

        // Adds a balcony slab with a simple metal railing in front of the first floor
        private static void AddBalcony(MeshBuilder builder, float side, float frontX, float centerZ, float width, float floorBase)
        {
            const float reach = 0.9f;      // how far the balcony sticks out
            const float railHeight = 0.95f;
            const int barCount = 10;       // vertical bars in the railing

            AddFrontSlab(builder, side, frontX, centerZ, width, floorBase + 0.08f, reach, 0.16f, SlotTrim);
            float railX = frontX - side * (reach - 0.05f);
            builder.AddBox(new Vector3(railX, floorBase + railHeight, centerZ), new Vector3(0.05f, 0.05f, width), SlotMetal);
            for (int i = 0; i <= barCount; i++)
            {
                float z = centerZ - width * 0.5f + width * i / barCount;
                builder.AddBox(new Vector3(railX, floorBase + railHeight * 0.5f + 0.08f, z), new Vector3(0.03f, railHeight - 0.1f, 0.03f), SlotMetal);
            }
        }

        // ------------------------------------------------------------------
        // Unfinished brick house
        // ------------------------------------------------------------------

        // Adds a house that is still being built: brick walls between concrete columns, dark empty
        // window openings, and bundles of steel rods sticking out of the roof for the next floor
        public static void AddUnfinishedHouse(MeshBuilder builder, System.Random random, float side, float frontX, float zStart,
            float width, int floors)
        {
            float height = floors * FloorHeight;
            float centerX = frontX + side * HouseDepth * 0.5f;
            float centerZ = zStart + width * 0.5f;
            const float columnSize = 0.3f;
            const float rodHeight = 1.1f;
            const float rodRadius = 0.014f;

            // Brick walls (one brick texture repeat every 1.5 m)
            builder.AddBox(new Vector3(centerX, height * 0.5f, centerZ), new Vector3(HouseDepth - 0.1f, height, width - 0.1f), SlotRawBrick, 1.5f, true);

            // Concrete columns at every bay line on the front, and a slab band at every floor
            int bays = Mathf.RoundToInt(width / BayWidth);
            for (int i = 0; i <= bays; i++)
            {
                float z = zStart + i * BayWidth;
                z = Mathf.Clamp(z, zStart + columnSize * 0.5f, zStart + width - columnSize * 0.5f);
                Vector3 columnTop = new Vector3(frontX, height, z);
                builder.AddBox(new Vector3(frontX, height * 0.5f, z), new Vector3(columnSize, height, columnSize), SlotTrim);

                // Four steel rods sticking up out of each column
                for (int rod = 0; rod < 4; rod++)
                {
                    Vector3 offset = new Vector3((rod % 2 - 0.5f) * 0.16f, 0f, (rod / 2 - 0.5f) * 0.16f);
                    builder.AddCylinder(columnTop + offset, rodRadius, rodHeight + RandomRange(random, -0.15f, 0.15f), 5, SlotMetal, true, false);
                }
            }
            for (int floor = 1; floor <= floors; floor++)
            {
                AddFrontSlab(builder, side, frontX, centerZ, width, floor * FloorHeight - 0.15f, 0.05f, 0.3f, SlotTrim);
            }

            // Dark empty openings where windows will go (none yet on the ground floor's door bay)
            for (int floor = 0; floor < floors; floor++)
            {
                for (int bay = 0; bay < bays; bay++)
                {
                    float z = zStart + bay * BayWidth + BayWidth * 0.5f;
                    bool isDoor = floor == 0 && bay == 0;
                    float openingHeight = isDoor ? 2.1f : 1.2f;
                    float openingY = floor * FloorHeight + (isDoor ? openingHeight * 0.5f : 1.55f);
                    builder.AddBox(new Vector3(frontX - side * 0.02f, openingY, z), new Vector3(0.04f, openingHeight, isDoor ? 1.0f : 1.2f), SlotGlass);
                }
            }

            // Flat roof slab
            builder.AddBox(new Vector3(centerX, height + 0.05f, centerZ), new Vector3(HouseDepth, 0.1f, width), SlotRoof, 3f, true);
        }

        // ------------------------------------------------------------------
        // Dhaba
        // ------------------------------------------------------------------

        // Adds a roadside dhaba: a painted back room, a tin roof on poles reaching towards the road,
        // a big sign on the roof edge, and charpai cots outside for travellers to sit on
        public static void AddDhaba(MeshBuilder builder, System.Random random, float side, float frontX, float zStart,
            float width, int wallSlot, int signSlot)
        {
            float centerZ = zStart + width * 0.5f;

            // The kitchen / back room, set back so the roofed sitting area is in front of it
            float roomFrontX = frontX + side * DhabaRoofReach * 0.5f;
            float roomCenterX = roomFrontX + side * DhabaDepth * 0.5f;
            const float roomHeight = 3.2f;
            builder.AddBox(new Vector3(roomCenterX, roomHeight * 0.5f, centerZ), new Vector3(DhabaDepth, roomHeight, width),
                wallSlot, new Vector2(BayWidth, FloorHeight), true);
            builder.AddBox(new Vector3(roomCenterX, roomHeight + 0.05f, centerZ), new Vector3(DhabaDepth, 0.1f, width), SlotRoof, 3f, true);

            // Concrete floor of the sitting area
            float floorCenterX = frontX + side * DhabaRoofReach * 0.25f;
            builder.AddBox(new Vector3(floorCenterX, 0.05f, centerZ), new Vector3(DhabaRoofReach * 0.5f + 0.6f, 0.1f, width), SlotTrim, 2f, true);

            // Tin roof on poles, sloping gently towards the road
            float roofOuterX = frontX - side * DhabaRoofReach * 0.5f;
            float roofCenterX = (roofOuterX + roomFrontX) * 0.5f;
            float roofSpan = Mathf.Abs(roomFrontX - roofOuterX);
            builder.SetTransform(new Vector3(roofCenterX, DhabaRoofHeight, centerZ), Quaternion.Euler(0f, 0f, side * 5f));
            builder.AddBox(Vector3.zero, new Vector3(roofSpan + 0.3f, 0.04f, width), SlotTin, 1f);
            builder.ResetTransform();
            int poles = Mathf.Max(2, Mathf.RoundToInt(width / BayWidth) + 1);
            for (int i = 0; i < poles; i++)
            {
                float z = zStart + 0.2f + (width - 0.4f) * i / (poles - 1);
                builder.AddCylinder(new Vector3(roofOuterX + side * 0.15f, 0f, z), 0.045f, DhabaRoofHeight - 0.15f, 6, SlotMetal);
            }

            // Big sign board standing on the roof edge, facing the road
            builder.AlignUVsToGround = false;
            builder.AddBox(new Vector3(roofOuterX + side * 0.3f, DhabaRoofHeight + 0.55f, centerZ), new Vector3(0.08f, 0.9f, width - 0.4f),
                signSlot, new Vector2(0.9f * 4f, 0.9f));
            builder.AlignUVsToGround = true;

            // Charpai cots outside, some along the road, some turned across
            int cots = random.Next(2, 4);
            for (int i = 0; i < cots; i++)
            {
                float x = roofOuterX - side * RandomRange(random, 0.2f, 1.6f);
                float z = zStart + width * (i + 0.5f) / cots;
                bool turned = random.NextDouble() < 0.4;
                AddCharpai(builder, new Vector3(x, 0f, z), turned);
            }
        }

        // Adds a charpai: a wooden frame on four legs with a woven rope top (1.9 m x 0.9 m)
        private static void AddCharpai(MeshBuilder builder, Vector3 position, bool turned)
        {
            const float length = 1.9f;
            const float width = 0.9f;
            const float height = 0.45f;
            const float legSize = 0.07f;

            // Long side along the road (z), or turned across it (x)
            Vector3 alongLength = turned ? Vector3.right : Vector3.forward;
            Vector3 alongWidth = turned ? Vector3.forward : Vector3.right;
            Vector3 size = alongLength * length + alongWidth * width;

            // Woven top and the wooden side rails
            builder.AddBox(position + Vector3.up * height, new Vector3(size.x, 0.05f, size.z), SlotRope, 0.5f);
            foreach (float s in new[] { -0.5f, 0.5f })
            {
                Vector3 railCenter = position + Vector3.up * height + alongWidth * (width * s);
                Vector3 railSize = alongLength * length + alongWidth * 0.06f + Vector3.up * 0.07f;
                builder.AddBox(railCenter, railSize, SlotWood);
            }

            // Four legs
            foreach (float a in new[] { -0.5f, 0.5f })
            {
                foreach (float b in new[] { -0.5f, 0.5f })
                {
                    Vector3 legCenter = position + alongLength * (length * a * 0.95f) + alongWidth * (width * b * 0.9f) + Vector3.up * (height * 0.5f);
                    builder.AddBox(legCenter, new Vector3(legSize, height, legSize), SlotWood, 1f, true);
                }
            }
        }

        // ------------------------------------------------------------------
        // Small parts
        // ------------------------------------------------------------------

        // Adds a black plastic water tank on a small concrete stand
        private static void AddWaterTank(MeshBuilder builder, Vector3 roofPoint, float radius)
        {
            const float standHeight = 0.35f;
            float tankHeight = radius * 2f;
            builder.AddBox(roofPoint + Vector3.up * (standHeight * 0.5f), new Vector3(radius * 2.2f, standHeight, radius * 2.2f), SlotTrim, 1f, true);
            Vector3 tankBase = roofPoint + Vector3.up * standHeight;
            builder.AddCylinder(tankBase, radius, tankHeight, 14, SlotWaterTank, false, false);
            // Domed top and the round lid
            builder.AddEllipsoid(tankBase + Vector3.up * tankHeight, new Vector3(radius, radius * 0.25f, radius), 3, 14, SlotWaterTank);
            builder.AddCylinder(tankBase + Vector3.up * (tankHeight + radius * 0.2f), radius * 0.3f, 0.08f, 10, SlotWaterTank);
        }

        // Adds a thin pole with a triangular saffron flag at the top
        private static void AddFlag(MeshBuilder builder, Vector3 poleBase)
        {
            const float poleHeight = 3f;
            builder.AddCylinder(poleBase, 0.025f, poleHeight, 6, SlotMetal);

            // A flat triangle (pointing along the road) near the top of the pole
            Vector2[] triangle = { new Vector2(0f, 0f), new Vector2(0.95f, 0.32f), new Vector2(0f, 0.64f) };
            builder.SetTransform(poleBase + Vector3.up * (poleHeight - 0.7f), Quaternion.Euler(0f, -90f, 0f));
            builder.AddExtrusion(triangle, -0.01f, 0.01f, SlotFlag, 1f);
            builder.ResetTransform();
        }

        // Adds a flat slab sticking out of a front wall (sunshades, floor bands, balconies).
        //   y     - height of the slab's middle
        //   reach - how far it sticks out towards the road
        private static void AddFrontSlab(MeshBuilder builder, float side, float frontX, float centerZ, float width, float y,
            float reach, float thickness, int slot)
        {
            builder.AddBox(new Vector3(frontX - side * reach * 0.5f, y, centerZ), new Vector3(reach, thickness, width), slot, 1f);
        }

        // A random decimal number between min and max
        private static float RandomRange(System.Random random, float min, float max)
        {
            return min + (float)random.NextDouble() * (max - min);
        }
    }
}
