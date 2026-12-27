using InfiniteRoad.Util;
using UnityEngine;

namespace InfiniteRoad.World
{
    // IndianVehicles builds the 3D shapes of the vehicles you see on Indian roads:
    // the three-wheeler auto-rickshaw, the small "tempo" goods carrier with a tarpaulin load,
    // and motorbikes parked side by side.
    //
    // Every vehicle is built with its REAR at z = 0 (the side a runner coming from behind sees)
    // and its front pointing towards +z, centred at x = 0 and standing on the ground (y = 0).
    // Sizes follow the real vehicles (an auto-rickshaw is about 2.6 m long and 1.3 m wide).
    public static class IndianVehicles
    {
        // ---------- Auto-rickshaw ----------

        // Total length of the auto-rickshaw, rear bumper to front nose (meters)
        public const float AutoLength = 2.65f;

        // Material slots of the auto-rickshaw mesh
        public const int AutoSlotPaint = 0;     // lower body (green or black, picked at random)
        public const int AutoSlotCanopy = 1;    // the yellow fabric/metal roof
        public const int AutoSlotDark = 2;      // trim, seats, handlebar
        public const int AutoSlotGlass = 3;     // windscreen and rear window
        public const int AutoSlotTyre = 4;      // tyres
        public const int AutoSlotTail = 5;      // red tail lights
        public const int AutoSlotHeadlight = 6; // the single round headlight (flashes on the oncoming one)
        public const int AutoSlotChrome = 7;    // wheel hubs, mirror, grab rail
        public const int AutoSlotPlate = 8;     // number plate
        public const int AutoSlotCount = 9;

        // ---------- Tempo (small goods carrier) ----------

        // Total length of the tempo (meters)
        public const float TempoLength = 3.55f;

        // Material slots of the tempo mesh
        public const int TempoSlotPaint = 0;     // cab and side boards (random colour)
        public const int TempoSlotWood = 1;      // wooden cargo floor
        public const int TempoSlotDark = 2;      // chassis, bumper, mud flaps
        public const int TempoSlotGlass = 3;     // windows
        public const int TempoSlotTyre = 4;      // tyres
        public const int TempoSlotTail = 5;      // tail lights
        public const int TempoSlotTarp = 6;      // blue tarpaulin over the load
        public const int TempoSlotChrome = 7;    // wheel hubs
        public const int TempoSlotPlate = 8;     // number plate
        public const int TempoSlotTailgate = 9;  // the yellow painted tailgate
        public const int TempoSlotStripes = 10;  // red/white reflective strip on the tailgate
        public const int TempoSlotCount = 11;

        // ---------- Parked motorbikes ----------

        // Length of the parked-bikes group (meters)
        public const float BikesLength = 2.3f;

        // Material slots of the parked-bikes mesh
        public const int BikeSlotPaintA = 0;  // first bike's tank and mudguard (random colour)
        public const int BikeSlotPaintB = 1;  // second bike's tank and mudguard (red)
        public const int BikeSlotDark = 2;    // engine, frame, handlebars
        public const int BikeSlotSeat = 3;    // black seats and tyres
        public const int BikeSlotChrome = 4;  // exhaust, forks, mirrors, headlight rim
        public const int BikeSlotTail = 5;    // tail lights
        public const int BikeSlotPlate = 6;   // number plates
        public const int BikeSlotCount = 7;

        // ---------- Riding motorbike (a moving obstacle) ----------

        // Length of a single motorbike with its rider (meters)
        public const float RidingBikeLength = 2.05f;

        // Material slots of the riding-bike mesh: the bike uses the parked-bike slots 0-6, then the rider
        public const int RiderSlotSkin = 7;      // face, neck and hands
        public const int RiderSlotShirt = 8;     // shirt
        public const int RiderSlotTrousers = 9;  // dark trousers and shoes
        public const int RiderSlotHelmet = 10;   // helmet
        public const int RidingBikeSlotCount = 11;

        // Number of sides on round parts (enough to look round, few enough for phones)
        private const int WheelSegments = 16;
        private const int HubSegments = 12;

        // ------------------------------------------------------------------
        // Auto-rickshaw
        // ------------------------------------------------------------------

        // Builds the auto-rickshaw: a tub-shaped body, a yellow canopy roof, one front wheel
        // and two rear wheels, exactly like the autos on every Indian street.
        public static Mesh BuildAutoRickshaw()
        {
            MeshBuilder builder = new MeshBuilder(AutoSlotCount);

            const float bodyHalfWidth = 0.65f;  // half the width of the passenger tub
            const float roofHeight = 1.72f;     // height of the canopy roof
            const float rearWheelRadius = 0.24f;
            const float rearWheelWidth = 0.14f;
            const float frontWheelRadius = 0.23f;

            // ---------- Body ----------
            // Rear tub: holds the passenger bench and the engine underneath
            builder.AddBox(new Vector3(0f, 0.55f, 0.75f), new Vector3(bodyHalfWidth * 2f, 0.6f, 1.4f), AutoSlotPaint, 1f);
            // Low floor between the passenger tub and the driver's cowl
            builder.AddBox(new Vector3(0f, 0.42f, 1.75f), new Vector3(1.2f, 0.3f, 0.9f), AutoSlotPaint, 1f);
            // Black rubbing strip running around the top of the tub
            builder.AddBox(new Vector3(0f, 0.86f, 0.75f), new Vector3(bodyHalfWidth * 2f + 0.03f, 0.05f, 1.42f), AutoSlotDark);

            // Front cowl: the curved nose in front of the driver (side profile: along the road, height)
            Vector2[] cowlProfile =
            {
                new Vector2(2.15f, 0.3f), new Vector2(2.6f, 0.3f), new Vector2(2.65f, 0.55f),
                new Vector2(2.55f, 1.05f), new Vector2(2.3f, 1.12f), new Vector2(2.15f, 1.12f)
            };
            builder.SetTransform(Vector3.zero, Quaternion.Euler(0f, -90f, 0f)); // the profile's X runs along the road
            builder.AddExtrusion(cowlProfile, -0.55f, 0.55f, AutoSlotPaint, 1f);
            builder.ResetTransform();

            // ---------- Seats ----------
            builder.AddBox(new Vector3(0f, 0.95f, 0.65f), new Vector3(1.15f, 0.18f, 0.5f), AutoSlotDark);   // passenger bench
            builder.AddBox(new Vector3(0f, 1.22f, 0.4f), new Vector3(1.15f, 0.42f, 0.1f), AutoSlotDark);    // bench back rest
            builder.AddBox(new Vector3(0f, 0.95f, 1.62f), new Vector3(0.45f, 0.14f, 0.38f), AutoSlotDark);  // driver's seat

            // ---------- Canopy ----------
            builder.AddBox(new Vector3(0f, roofHeight, 1.2f), new Vector3(1.38f, 0.07f, 2.05f), AutoSlotCanopy, 1f);
            builder.AddEllipsoid(new Vector3(0f, roofHeight + 0.02f, 1.2f), new Vector3(0.69f, 0.1f, 1.02f), 5, 14, AutoSlotCanopy, 0f, 0, 1f); // rounded hood
            // Rear panel of the canopy with its small back window
            builder.AddBox(new Vector3(0f, 1.28f, 0.2f), new Vector3(1.32f, 0.82f, 0.04f), AutoSlotCanopy, 1f);
            builder.AddBox(new Vector3(0f, 1.38f, 0.175f), new Vector3(0.7f, 0.28f, 0.02f), AutoSlotGlass);
            // Side panels behind the passenger opening
            foreach (float side in new[] { -1f, 1f })
            {
                builder.AddBox(new Vector3(side * 0.665f, 1.28f, 0.5f), new Vector3(0.03f, 0.82f, 0.62f), AutoSlotCanopy, 1f);
                // Thin steel pillar holding the front of the roof
                builder.AddBox(new Vector3(side * 0.56f, 1.42f, 2.18f), new Vector3(0.04f, 0.6f, 0.04f), AutoSlotDark);
            }

            // ---------- Front ----------
            // Windscreen, leaning back towards the driver
            builder.SetTransform(new Vector3(0f, 1.42f, 2.2f), Quaternion.Euler(-14f, 0f, 0f));
            builder.AddBox(Vector3.zero, new Vector3(1.08f, 0.56f, 0.03f), AutoSlotGlass);
            builder.ResetTransform();

            // Handlebar across the cabin (laid on its side)
            builder.SetTransform(new Vector3(-0.38f, 1.02f, 2.02f), Quaternion.Euler(0f, 0f, -90f));
            builder.AddCylinder(Vector3.zero, 0.018f, 0.76f, 8, AutoSlotDark);
            builder.ResetTransform();

            // Single round headlight on the nose and a small mirror on the right
            builder.SetTransform(new Vector3(0f, 0.9f, 2.6f), Quaternion.Euler(90f, 0f, 0f));
            builder.AddCylinder(Vector3.zero, 0.085f, 0.05f, 14, AutoSlotHeadlight);
            builder.ResetTransform();
            builder.AddBox(new Vector3(0.62f, 1.35f, 2.15f), new Vector3(0.1f, 0.07f, 0.02f), AutoSlotChrome);

            // Front mudguard over the single front wheel
            builder.AddBox(new Vector3(0f, 0.52f, 2.38f), new Vector3(0.24f, 0.05f, 0.5f), AutoSlotPaint);

            // ---------- Rear ----------
            foreach (float side in new[] { -1f, 1f })
            {
                builder.AddBox(new Vector3(side * 0.5f, 0.66f, -0.01f), new Vector3(0.14f, 0.1f, 0.04f), AutoSlotTail);
            }
            builder.AddBox(new Vector3(0f, 0.45f, -0.01f), new Vector3(0.36f, 0.12f, 0.02f), AutoSlotPlate);
            builder.AddBox(new Vector3(0f, 0.3f, 0.02f), new Vector3(1.2f, 0.08f, 0.06f), AutoSlotDark); // rear bumper

            // ---------- Wheels ----------
            AddCenteredWheel(builder, new Vector3(-0.58f, rearWheelRadius, 0.55f), rearWheelRadius, rearWheelWidth, AutoSlotTyre, AutoSlotChrome);
            AddCenteredWheel(builder, new Vector3(0.58f, rearWheelRadius, 0.55f), rearWheelRadius, rearWheelWidth, AutoSlotTyre, AutoSlotChrome);
            AddCenteredWheel(builder, new Vector3(0f, frontWheelRadius, 2.38f), frontWheelRadius, 0.13f, AutoSlotTyre, AutoSlotChrome);

            return builder.Build("AutoRickshaw");
        }

        // ------------------------------------------------------------------
        // Tempo
        // ------------------------------------------------------------------

        // Builds a small Indian goods carrier: a short cab at the front and an open cargo bed
        // with a load tied down under a blue tarpaulin. The painted tailgate faces the runner.
        public static Mesh BuildTempo()
        {
            MeshBuilder builder = new MeshBuilder(TempoSlotCount);

            const float bedLength = 2.3f;     // length of the cargo bed
            const float bedHalfWidth = 0.75f; // half the width of the cargo bed
            const float bedFloorY = 0.62f;    // height of the cargo floor
            const float boardHeight = 0.5f;   // height of the side boards and tailgate
            const float cabFrontZ = 3.55f;    // the front of the cab
            const float wheelRadius = 0.3f;
            const float wheelWidth = 0.18f;

            // Chassis frame underneath
            builder.AddBox(new Vector3(0f, 0.45f, 1.8f), new Vector3(1.2f, 0.18f, 3.5f), TempoSlotDark);

            // Wooden cargo floor
            builder.AddBox(new Vector3(0f, bedFloorY, bedLength * 0.5f), new Vector3(bedHalfWidth * 2f, 0.08f, bedLength), TempoSlotWood, 1f);

            // Side boards (painted like the cab) and the yellow tailgate
            float boardY = bedFloorY + boardHeight * 0.5f;
            foreach (float side in new[] { -1f, 1f })
            {
                builder.AddBox(new Vector3(side * (bedHalfWidth - 0.02f), boardY, bedLength * 0.5f), new Vector3(0.04f, boardHeight, bedLength), TempoSlotPaint, 1f);
            }
            builder.AlignUVsToGround = false;
            builder.AddBox(new Vector3(0f, boardY, 0.02f), new Vector3(bedHalfWidth * 2f, boardHeight, 0.04f), TempoSlotTailgate, 1f);
            builder.AlignUVsToGround = true;
            // Red/white reflective strip along the bottom of the tailgate
            builder.AddBox(new Vector3(0f, bedFloorY + 0.07f, -0.005f), new Vector3(bedHalfWidth * 2f - 0.1f, 0.08f, 0.01f), TempoSlotStripes, 0.6f);

            // The load under a blue tarpaulin, with a rounded top and ropes tied across it
            builder.AddBox(new Vector3(0f, 1.0f, 1.15f), new Vector3(1.38f, 0.6f, 2.1f), TempoSlotTarp, 1f, true);
            builder.AddEllipsoid(new Vector3(0f, 1.28f, 1.15f), new Vector3(0.7f, 0.4f, 1.06f), 6, 12, TempoSlotTarp, 0.1f, 7, 1f); // lumpy top of the load
            foreach (float z in new[] { 0.45f, 1.15f, 1.85f })
            {
                builder.AddBox(new Vector3(0f, 1.42f, z), new Vector3(1.42f, 0.5f, 0.025f), TempoSlotDark);
            }

            // ---------- Cab ----------
            const float cabLength = 1.1f;
            float cabCenterZ = cabFrontZ - cabLength * 0.5f;
            builder.AddBox(new Vector3(0f, 1.15f, cabCenterZ), new Vector3(1.45f, 1.3f, cabLength), TempoSlotPaint, 1f);
            builder.AddBox(new Vector3(0f, 1.83f, cabCenterZ), new Vector3(1.5f, 0.06f, cabLength + 0.05f), TempoSlotPaint, 1f); // roof lip
            builder.AddBox(new Vector3(0f, 1.45f, cabFrontZ - cabLength - 0.01f), new Vector3(0.9f, 0.35f, 0.02f), TempoSlotGlass); // rear window
            builder.AddBox(new Vector3(0f, 1.45f, cabFrontZ + 0.01f), new Vector3(1.25f, 0.5f, 0.02f), TempoSlotGlass);            // windscreen
            foreach (float side in new[] { -1f, 1f })
            {
                builder.AddBox(new Vector3(side * 0.735f, 1.45f, cabCenterZ + 0.1f), new Vector3(0.02f, 0.45f, 0.6f), TempoSlotGlass); // side windows
                builder.AddBox(new Vector3(side * 0.85f, 1.45f, cabFrontZ - 0.05f), new Vector3(0.06f, 0.18f, 0.1f), TempoSlotDark);   // mirrors
            }

            // ---------- Rear details ----------
            foreach (float side in new[] { -1f, 1f })
            {
                builder.AddBox(new Vector3(side * 0.62f, 0.52f, -0.02f), new Vector3(0.14f, 0.12f, 0.04f), TempoSlotTail);
                builder.AddBox(new Vector3(side * 0.62f, 0.3f, 0.55f), new Vector3(0.3f, 0.34f, 0.02f), TempoSlotDark); // mud flaps
            }
            builder.AddBox(new Vector3(0f, 0.48f, -0.02f), new Vector3(0.4f, 0.13f, 0.02f), TempoSlotPlate);

            // ---------- Wheels ----------
            foreach (float side in new[] { -1f, 1f })
            {
                AddCenteredWheel(builder, new Vector3(side * 0.62f, wheelRadius, 0.85f), wheelRadius, wheelWidth, TempoSlotTyre, TempoSlotChrome);
                AddCenteredWheel(builder, new Vector3(side * 0.62f, wheelRadius, 3.0f), wheelRadius, wheelWidth, TempoSlotTyre, TempoSlotChrome);
            }

            return builder.Build("Tempo");
        }

        // ------------------------------------------------------------------
        // Parked motorbikes
        // ------------------------------------------------------------------

        // Builds two motorbikes parked next to each other on their side stands, the way bikes
        // are parked along every Indian road. Together they fill the lane.
        public static Mesh BuildParkedBikes()
        {
            MeshBuilder builder = new MeshBuilder(BikeSlotCount);

            // Lean angle on the side stand (degrees) - the bikes tilt slightly to their left
            const float standLean = 7f;

            AddBike(builder, new Vector3(-0.42f, 0f, 0.05f), standLean, BikeSlotPaintA);
            AddBike(builder, new Vector3(0.48f, 0f, 0.3f), standLean, BikeSlotPaintB);

            return builder.Build("ParkedBikes");
        }

        // Builds one motorbike with a rider on it, riding away from the camera (+Z is forward).
        // The runner sees the rider's back, helmet, the tail light and the number plate.
        public static Mesh BuildRidingBike()
        {
            MeshBuilder builder = new MeshBuilder(RidingBikeSlotCount);
            AddBike(builder, Vector3.zero, 0f, BikeSlotPaintA);

            // Legs: thighs forward along the tank, shins down to the foot pegs, shoes on the pegs
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 hip = new Vector3(side * 0.14f, 0.95f, 0.72f);
                Vector3 knee = new Vector3(side * 0.2f, 0.92f, 1.18f);
                Vector3 ankle = new Vector3(side * 0.2f, 0.42f, 1.02f);
                AddLimb(builder, hip, knee, 0.15f, RiderSlotTrousers);
                AddLimb(builder, knee, ankle, 0.12f, RiderSlotTrousers);
                builder.AddBox(ankle + new Vector3(0f, -0.05f, 0.08f), new Vector3(0.1f, 0.09f, 0.24f), RiderSlotTrousers);
            }

            // Body leaning a little forward towards the handlebar
            builder.SetTransform(new Vector3(0f, 1.22f, 0.86f), Quaternion.Euler(18f, 0f, 0f));
            builder.AddBox(Vector3.zero, new Vector3(0.4f, 0.62f, 0.24f), RiderSlotShirt);
            builder.ResetTransform();

            // Arms from the shoulders down to the handlebar grips, with the hands holding on
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 shoulder = new Vector3(side * 0.22f, 1.46f, 0.96f);
                Vector3 elbow = new Vector3(side * 0.3f, 1.25f, 1.25f);
                Vector3 grip = new Vector3(side * 0.32f, 1.1f, 1.52f);
                AddLimb(builder, shoulder, elbow, 0.1f, RiderSlotShirt);
                AddLimb(builder, elbow, grip, 0.08f, RiderSlotSkin);
                builder.AddEllipsoid(grip, new Vector3(0.05f, 0.05f, 0.06f), 3, 8, RiderSlotSkin);
            }

            // Neck, face and a round helmet
            builder.AddCylinder(new Vector3(0f, 1.52f, 1.0f), 0.06f, 0.1f, 8, RiderSlotSkin);
            builder.AddEllipsoid(new Vector3(0f, 1.7f, 1.04f), new Vector3(0.1f, 0.12f, 0.11f), 4, 10, RiderSlotSkin);
            builder.AddEllipsoid(new Vector3(0f, 1.74f, 1.01f), new Vector3(0.14f, 0.13f, 0.15f), 4, 12, RiderSlotHelmet);

            return builder.Build("RidingBike");
        }

        // Adds a straight limb (a long box) from one joint to the next
        private static void AddLimb(MeshBuilder builder, Vector3 from, Vector3 to, float thickness, int slot)
        {
            Vector3 along = to - from;
            builder.SetTransform((from + to) * 0.5f, Quaternion.LookRotation(along.normalized, Vector3.up));
            builder.AddBox(Vector3.zero, new Vector3(thickness, thickness, along.magnitude + thickness * 0.5f), slot);
            builder.ResetTransform();
        }

        // Adds one motorbike. origin = where its rear tyre touches the ground; leanDegrees tilts it sideways.
        private static void AddBike(MeshBuilder builder, Vector3 origin, float leanDegrees, int paintSlot)
        {
            const float wheelRadius = 0.3f;
            const float wheelWidth = 0.1f;
            const float rearWheelZ = 0.35f;
            const float frontWheelZ = 1.7f;

            // The whole bike leans around its tyre contact line
            Quaternion lean = Quaternion.Euler(0f, 0f, leanDegrees);

            // Wheels
            BikePart(builder, origin, lean, new Vector3(0f, wheelRadius, rearWheelZ), Quaternion.Euler(0f, 0f, 90f),
                b => b.AddCylinder(new Vector3(0f, -wheelWidth * 0.5f, 0f), wheelRadius, wheelWidth, WheelSegments, BikeSlotSeat));
            BikePart(builder, origin, lean, new Vector3(0f, wheelRadius, frontWheelZ), Quaternion.Euler(0f, 0f, 90f),
                b => b.AddCylinder(new Vector3(0f, -wheelWidth * 0.5f, 0f), wheelRadius, wheelWidth, WheelSegments, BikeSlotSeat));

            // Engine block, frame spine, fuel tank and seat
            BikeBox(builder, origin, lean, new Vector3(0f, 0.45f, 1.0f), new Vector3(0.26f, 0.3f, 0.55f), BikeSlotDark);
            BikeBox(builder, origin, lean, new Vector3(0f, 0.72f, 1.05f), new Vector3(0.08f, 0.08f, 0.9f), BikeSlotDark);
            BikeBox(builder, origin, lean, new Vector3(0f, 0.86f, 1.25f), new Vector3(0.3f, 0.2f, 0.45f), paintSlot);
            BikeBox(builder, origin, lean, new Vector3(0f, 0.82f, 0.68f), new Vector3(0.26f, 0.09f, 0.6f), BikeSlotSeat);

            // Rear mudguard with tail light and number plate (the part the runner sees)
            BikeBox(builder, origin, lean, new Vector3(0f, 0.68f, 0.3f), new Vector3(0.17f, 0.07f, 0.42f), paintSlot);
            BikeBox(builder, origin, lean, new Vector3(0f, 0.7f, 0.08f), new Vector3(0.1f, 0.05f, 0.03f), BikeSlotTail);
            BikeBox(builder, origin, lean, new Vector3(0f, 0.58f, 0.09f), new Vector3(0.18f, 0.1f, 0.01f), BikeSlotPlate);

            // Shiny exhaust pipe along the right side
            BikePart(builder, origin, lean, new Vector3(0.17f, 0.36f, 0.35f), Quaternion.Euler(90f, 0f, 0f),
                b => b.AddCylinder(Vector3.zero, 0.045f, 0.8f, 10, BikeSlotChrome));

            // Front fork, handlebar, mirrors and headlight
            BikeBox(builder, origin, lean, new Vector3(0f, 0.72f, 1.65f), new Vector3(0.14f, 0.75f, 0.05f), BikeSlotChrome);
            BikeBox(builder, origin, lean, new Vector3(0f, 1.08f, 1.55f), new Vector3(0.72f, 0.03f, 0.03f), BikeSlotDark);
            BikeBox(builder, origin, lean, new Vector3(-0.28f, 1.22f, 1.55f), new Vector3(0.07f, 0.09f, 0.02f), BikeSlotChrome);
            BikeBox(builder, origin, lean, new Vector3(0.28f, 1.22f, 1.55f), new Vector3(0.07f, 0.09f, 0.02f), BikeSlotChrome);
            BikeBox(builder, origin, lean, new Vector3(0f, 0.98f, 1.76f), new Vector3(0.16f, 0.15f, 0.1f), BikeSlotChrome);
        }

        // Adds a box that belongs to a leaning bike
        private static void BikeBox(MeshBuilder builder, Vector3 origin, Quaternion lean, Vector3 center, Vector3 size, int slot)
        {
            BikePart(builder, origin, lean, center, Quaternion.identity, b => b.AddBox(Vector3.zero, size, slot));
        }

        // Places one bike part: first its own rotation, then the bike's lean, then the bike's position
        private static void BikePart(MeshBuilder builder, Vector3 origin, Quaternion lean, Vector3 localCenter, Quaternion localRotation,
            System.Action<MeshBuilder> addShape)
        {
            builder.SetTransform(origin + lean * localCenter, lean * localRotation);
            addShape(builder);
            builder.ResetTransform();
        }

        // ------------------------------------------------------------------
        // Shared helpers
        // ------------------------------------------------------------------

        // Adds one tyre centred exactly on "center", with its axle pointing left-right, plus a hub cap on each side
        public static void AddCenteredWheel(MeshBuilder builder, Vector3 center, float radius, float width, int tyreSlot, int hubSlot)
        {
            // A cylinder stands along +Y; turning it -90 degrees around Z lays it along +X.
            // Starting half a width to the left centres it on the wanted point.
            builder.SetTransform(center - Vector3.right * (width * 0.5f), Quaternion.Euler(0f, 0f, -90f));
            builder.AddCylinder(Vector3.zero, radius, width, WheelSegments, tyreSlot);
            builder.AddCylinder(new Vector3(0f, -0.01f, 0f), radius * 0.45f, width + 0.02f, HubSegments, hubSlot);
            builder.ResetTransform();
        }
    }
}
