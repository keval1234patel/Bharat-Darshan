using System.Collections.Generic;
using InfiniteRoad.Audio;
using InfiniteRoad.Util;
using UnityEngine;

namespace InfiniteRoad.World
{
    // ObstacleFactory builds the 3D model, the collision box and the Obstacle component
    // for every kind of obstacle.
    //
    // Measurements follow real-world objects (a concrete road barrier really is about 0.81 m tall)
    // so everything looks right next to the 1.8 m tall runner.
    //
    // Every obstacle is built with its FRONT edge (the side facing the runner) at z = 0,
    // centred on its lane (x = 0), standing on the ground (y = 0), and reaching forward to z = length.
    //
    // Each kind's mesh is built only once and then shared by all copies, which keeps memory use low.
    public static class ObstacleFactory
    {
        // A built mesh together with the list of materials its parts use
        private class ObstacleModel
        {
            public Mesh mesh;                 // the shared 3D shape
            public Material[] materials;      // one material per part (submesh)
            public ObstacleAction action;     // jump, slide or dodge
            public float length;              // depth along the road (meters)
            public Vector3 colliderCenter;    // middle of the "danger" box
            public Vector3 colliderSize;      // size of the "danger" box
            public int paintSlot = -1;        // which material slot gets a random paint colour (-1 = none)
            public Color[] paints;            // the colours to pick from for paintSlot
        }

        // Models that have already been built, so they can be reused
        private static readonly Dictionary<ObstacleKind, ObstacleModel> cache = new Dictionary<ObstacleKind, ObstacleModel>();

        // Auto-rickshaw body colours: mostly CNG green (like Delhi), often black (like Mumbai), sometimes yellow.
        // A colour listed twice is picked twice as often.
        private static readonly Color[] autoPaints =
        {
            new Color(0.09f, 0.42f, 0.18f), new Color(0.09f, 0.42f, 0.18f), new Color(0.12f, 0.5f, 0.22f), // green
            new Color(0.05f, 0.05f, 0.05f), new Color(0.05f, 0.05f, 0.05f),                                 // black
            new Color(0.95f, 0.72f, 0.06f)                                                                    // yellow
        };

        // Tempo cab colours seen on Indian roads
        private static readonly Color[] tempoPaints =
        {
            new Color(0.12f, 0.33f, 0.62f), // blue
            new Color(0.9f, 0.9f, 0.88f),   // white
            new Color(0.86f, 0.4f, 0.08f),  // orange
            new Color(0.62f, 0.09f, 0.08f), // red
            new Color(0.1f, 0.45f, 0.42f)   // teal
        };

        // Banner cloth colours: saffron, yellow, green, red, blue and pink, like real festival banners
        private static readonly Color[] bannerPaints =
        {
            new Color(1f, 0.6f, 0.15f), new Color(1f, 0.85f, 0.25f), new Color(0.35f, 0.75f, 0.35f),
            new Color(0.92f, 0.25f, 0.2f), new Color(0.35f, 0.55f, 0.95f), new Color(0.95f, 0.45f, 0.7f)
        };

        // Motorbike tank colours
        private static readonly Color[] bikePaints =
        {
            new Color(0.04f, 0.04f, 0.05f), // black
            new Color(0.1f, 0.2f, 0.55f),   // blue
            new Color(0.7f, 0.72f, 0.75f),  // silver
            new Color(0.75f, 0.1f, 0.08f)   // red
        };

        // Re-used to set each vehicle's paint colour without creating new materials
        private static MaterialPropertyBlock paintBlock;

        // Which kinds belong to each action, so the spawner can ask for "any jump obstacle"
        public static readonly ObstacleKind[] JumpKinds = { ObstacleKind.ConcreteBarrier, ObstacleKind.PlasticBarrier, ObstacleKind.RoadBarricade };
        public static readonly ObstacleKind[] SlideKinds = { ObstacleKind.Scaffold, ObstacleKind.BannerArch };
        public static readonly ObstacleKind[] DodgeKinds = { ObstacleKind.AutoRickshaw, ObstacleKind.AutoRickshaw, ObstacleKind.Tempo, ObstacleKind.RidingBike };
        // (the auto-rickshaw is listed twice so it shows up most often, just like on real Indian roads)

        // Returns how long an obstacle kind is along the road, without creating it
        public static float GetLength(ObstacleKind kind, WorldTheme theme)
        {
            return GetModel(kind, theme).length;
        }

        // Creates a ready-to-use obstacle in the world (position is in world space)
        public static Obstacle Create(ObstacleKind kind, WorldTheme theme, Vector3 position, Transform parent, System.Random random)
        {
            ObstacleModel model = GetModel(kind, theme);

            // The root object carries the Obstacle data, the collision box and the visible model
            GameObject root = CreateVisual(kind, model, parent, random);
            root.transform.position = position;

            Obstacle obstacle = root.AddComponent<Obstacle>();
            obstacle.Setup(kind, model.action, model.length);

            // The collision box is a "trigger": it detects touching but does not push anything.
            // The player checks for overlaps itself, which is more reliable at high speed.
            BoxCollider box = root.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = model.colliderCenter;
            box.size = model.colliderSize;

            AttachEngineSound(kind, root);
            return obstacle;
        }

        // Vehicles on the road get their own engine sound (an auto putt-putts, a bike buzzes), heard as the runner passes
        private static void AttachEngineSound(ObstacleKind kind, GameObject root)
        {
            switch (kind)
            {
                case ObstacleKind.AutoRickshaw: VehicleSound.Attach(root, VehicleVoice.Auto, true); break;
                case ObstacleKind.Tempo: VehicleSound.Attach(root, VehicleVoice.Tempo, true); break;
                case ObstacleKind.RidingBike: VehicleSound.Attach(root, VehicleVoice.Bike, true); break;
            }
        }

        // Creates the same model as scenery only: no collision box and no Obstacle data, so the
        // runner can never hit it. Used for vehicles parked off the road in towns.
        // localPosition/localRotation are relative to the parent (the road chunk).
        public static GameObject CreateDecoration(ObstacleKind kind, WorldTheme theme, Vector3 localPosition, Quaternion localRotation,
            Transform parent, System.Random random)
        {
            GameObject root = CreateVisual(kind, GetModel(kind, theme), parent, random);
            root.name = kind + " (parked)";
            root.transform.localPosition = localPosition;
            root.transform.localRotation = localRotation;
            return root;
        }

        // Road dust settles on every vehicle, and paint fades in the sun: up to this share of the colour is dust
        private const float MaxDustShare = 0.25f;
        private static readonly Color RoadDust = new Color(0.62f, 0.55f, 0.45f);

        // A paint colour as it really looks after a while on Indian roads: a little faded and dusty
        private static Color Weathered(Color paint, System.Random random)
        {
            if (random == null) return paint; // no random numbers given: the paint as it is
            return Color.Lerp(paint, RoadDust, (float)random.NextDouble() * MaxDustShare);
        }

        // Creates an object that shows a model's mesh and materials, with a random paint colour for vehicles
        private static GameObject CreateVisual(ObstacleKind kind, ObstacleModel model, Transform parent, System.Random random)
        {
            GameObject root = new GameObject(kind.ToString());
            root.transform.SetParent(parent, false);

            // The visible model
            MeshFilter filter = root.AddComponent<MeshFilter>();
            filter.sharedMesh = model.mesh;
            MeshRenderer meshRenderer = root.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterials = model.materials;

            // Give vehicles a random paint colour
            if (model.paintSlot >= 0 && model.paints != null && model.paints.Length > 0)
            {
                if (paintBlock == null) paintBlock = new MaterialPropertyBlock();
                paintBlock.Clear();
                paintBlock.SetColor("_BaseColor", Weathered(model.paints[random.Next(model.paints.Length)], random));
                meshRenderer.SetPropertyBlock(paintBlock, model.paintSlot);
            }
            return root;
        }

        // Gets a model from the cache, building it the first time it is needed
        private static ObstacleModel GetModel(ObstacleKind kind, WorldTheme theme)
        {
            // "mesh == null" also catches meshes Unity destroyed when a scene was unloaded
            if (cache.TryGetValue(kind, out ObstacleModel cached) && cached.mesh != null)
            {
                return cached;
            }

            ObstacleModel model;
            switch (kind)
            {
                case ObstacleKind.ConcreteBarrier: model = BuildConcreteBarrier(theme); break;
                case ObstacleKind.PlasticBarrier: model = BuildPlasticBarrier(theme); break;
                case ObstacleKind.RoadBarricade: model = BuildRoadBarricade(theme); break;
                case ObstacleKind.Scaffold: model = BuildScaffold(theme); break;
                case ObstacleKind.BannerArch: model = BuildBannerArch(theme); break;
                case ObstacleKind.AutoRickshaw: model = BuildAutoRickshaw(theme); break;
                case ObstacleKind.Tempo: model = BuildTempo(theme); break;
                case ObstacleKind.RidingBike: model = BuildRidingBike(theme); break;
                default: model = BuildParkedBikes(theme); break;
            }
            cache[kind] = model;
            return model;
        }

        // ------------------------------------------------------------------
        // JUMP obstacles
        // ------------------------------------------------------------------

        // A grey concrete road barrier with the classic sloped profile.
        // Two 1.33 m sections side by side, with small orange reflectors.
        private static ObstacleModel BuildConcreteBarrier(WorldTheme theme)
        {
            // Material slots: 0 = concrete, 1 = reflectors
            MeshBuilder builder = new MeshBuilder(2);

            // Real barrier cross-section (depth, height) in meters: wide foot, steep upper face, narrow top
            Vector2[] profile =
            {
                new Vector2(-0.305f, 0f), new Vector2(0.305f, 0f), new Vector2(0.305f, 0.075f),
                new Vector2(0.127f, 0.33f), new Vector2(0.077f, 0.81f), new Vector2(-0.077f, 0.81f),
                new Vector2(-0.127f, 0.33f), new Vector2(-0.305f, 0.075f)
            };
            const float halfDepth = 0.305f;

            // Turn the extrusion sideways so it runs across the lane
            builder.SetTransform(new Vector3(0f, 0f, halfDepth), Quaternion.Euler(0f, 90f, 0f));
            builder.AddExtrusion(profile, -1.35f, -0.02f, 0, 1.5f); // left section
            builder.AddExtrusion(profile, 0.02f, 1.35f, 0, 1.5f);   // right section (small gap like real joints)
            builder.ResetTransform();

            // Orange reflectors on the face that looks at the runner
            for (int i = -1; i <= 1; i++)
            {
                builder.AddBox(new Vector3(i * 0.9f, 0.62f, halfDepth - 0.105f), new Vector3(0.14f, 0.05f, 0.02f), 1);
            }

            return new ObstacleModel
            {
                mesh = builder.Build("ConcreteBarrier"),
                materials = new[] { theme.concrete, theme.reflector },
                action = ObstacleAction.Jump,
                length = halfDepth * 2f,
                colliderCenter = new Vector3(0f, 0.41f, halfDepth),
                colliderSize = new Vector3(2.7f, 0.82f, halfDepth * 2f)
            };
        }

        // Plastic water-filled barriers in alternating red and white, as used at road works
        private static ObstacleModel BuildPlasticBarrier(WorldTheme theme)
        {
            // Material slots: 0 = red plastic, 1 = white plastic
            MeshBuilder builder = new MeshBuilder(2);

            // Rounded plastic profile (depth, height)
            Vector2[] profile =
            {
                new Vector2(-0.25f, 0f), new Vector2(0.25f, 0f), new Vector2(0.25f, 0.1f),
                new Vector2(0.17f, 0.42f), new Vector2(0.13f, 0.76f), new Vector2(0.08f, 0.82f),
                new Vector2(-0.08f, 0.82f), new Vector2(-0.13f, 0.76f), new Vector2(-0.17f, 0.42f),
                new Vector2(-0.25f, 0.1f)
            };
            const float halfDepth = 0.25f;

            builder.SetTransform(new Vector3(0f, 0f, halfDepth), Quaternion.Euler(0f, 90f, 0f));
            builder.AddExtrusion(profile, -1.35f, -0.01f, 0, 1f); // red section
            builder.AddExtrusion(profile, 0.01f, 1.35f, 1, 1f);   // white section
            builder.ResetTransform();

            return new ObstacleModel
            {
                mesh = builder.Build("PlasticBarrier"),
                materials = new[] { theme.plasticRed, theme.plasticWhite },
                action = ObstacleAction.Jump,
                length = halfDepth * 2f,
                colliderCenter = new Vector3(0f, 0.41f, halfDepth),
                colliderSize = new Vector3(2.7f, 0.82f, halfDepth * 2f)
            };
        }

        // A road-works A-frame barricade: metal legs with two red/white striped boards and a warning lamp
        private static ObstacleModel BuildRoadBarricade(WorldTheme theme)
        {
            // Material slots: 0 = galvanised metal, 1 = striped boards, 2 = rubber feet, 3 = warning lamp
            MeshBuilder builder = new MeshBuilder(4);

            const float frameCenterZ = 0.3f;  // middle of the A-frame along the road
            const float legLean = 13f;        // how far each leg leans, in degrees
            const float legHeight = 1.0f;     // height of the frame
            const float footSpread = 0.25f;   // how far each foot sits from the middle, so the legs meet at the top

            // Two A-frames, one at each end of the barricade
            foreach (float x in new[] { -1.2f, 1.2f })
            {
                // Front leg leans backwards, back leg leans forwards: together they form an "A"
                builder.SetTransform(new Vector3(x, 0f, frameCenterZ - footSpread), Quaternion.Euler(legLean, 0f, 0f));
                builder.AddBox(new Vector3(0f, legHeight * 0.5f, 0f), new Vector3(0.05f, legHeight, 0.04f), 0);
                builder.SetTransform(new Vector3(x, 0f, frameCenterZ + footSpread), Quaternion.Euler(-legLean, 0f, 0f));
                builder.AddBox(new Vector3(0f, legHeight * 0.5f, 0f), new Vector3(0.05f, legHeight, 0.04f), 0);
                builder.ResetTransform();

                // Rubber feet stop the frame from sliding
                builder.AddBox(new Vector3(x, 0.03f, frameCenterZ - footSpread), new Vector3(0.12f, 0.06f, 0.16f), 2);
                builder.AddBox(new Vector3(x, 0.03f, frameCenterZ + footSpread), new Vector3(0.12f, 0.06f, 0.16f), 2);
            }

            // Striped boards fixed to the front legs (they lean with the legs)
            float tan = Mathf.Tan(legLean * Mathf.Deg2Rad);
            foreach (float boardHeight in new[] { 0.48f, 0.86f })
            {
                // The front leg moves backwards as it rises, so the board does too
                float z = frameCenterZ - footSpread + boardHeight * tan - 0.04f;
                builder.SetTransform(new Vector3(0f, boardHeight, z), Quaternion.Euler(legLean, 0f, 0f));
                builder.AddBox(Vector3.zero, new Vector3(2.7f, 0.2f, 0.03f), 1, 0.6f);
            }
            builder.ResetTransform();

            // Small amber warning lamp on top of the right-hand frame
            builder.AddCylinder(new Vector3(1.2f, legHeight - 0.02f, frameCenterZ), 0.07f, 0.12f, 14, 3);

            return new ObstacleModel
            {
                mesh = builder.Build("RoadBarricade"),
                materials = new[] { theme.galvanized, theme.stripesRedWhite, theme.rubber, theme.reflector },
                action = ObstacleAction.Jump,
                length = 0.6f,
                colliderCenter = new Vector3(0f, 0.47f, frameCenterZ),
                colliderSize = new Vector3(2.7f, 0.94f, 0.6f)
            };
        }

        // ------------------------------------------------------------------
        // SLIDE obstacles
        // ------------------------------------------------------------------

        // A scaffolding bridge over the lane with a yellow/black warning beam at chest height
        private static ObstacleModel BuildScaffold(WorldTheme theme)
        {
            // Material slots: 0 = galvanised poles, 1 = hazard stripes, 2 = wooden deck
            MeshBuilder builder = new MeshBuilder(3);

            const float poleRadius = 0.045f;
            const float topHeight = 2.7f;
            const float halfWidth = 1.42f;
            const float frontZ = 0.15f;
            const float backZ = 0.95f;

            // Four upright poles
            foreach (float x in new[] { -halfWidth, halfWidth })
            {
                foreach (float z in new[] { frontZ, backZ })
                {
                    builder.AddCylinder(new Vector3(x, 0f, z), poleRadius, topHeight, 10, 0);
                    // Base plates the poles stand on
                    builder.AddBox(new Vector3(x, 0.01f, z), new Vector3(0.16f, 0.02f, 0.16f), 0);
                }
            }

            // Horizontal tubes across the lane (laid on their side) at the top
            foreach (float z in new[] { frontZ, backZ })
            {
                builder.SetTransform(new Vector3(-halfWidth - 0.05f, topHeight - 0.08f, z), Quaternion.Euler(0f, 0f, -90f));
                builder.AddCylinder(Vector3.zero, poleRadius, halfWidth * 2f + 0.1f, 10, 0);
            }
            builder.ResetTransform();

            // Wooden walkway deck on top
            builder.AddBox(new Vector3(0f, topHeight - 0.02f, (frontZ + backZ) * 0.5f), new Vector3(halfWidth * 2f + 0.1f, 0.05f, backZ - frontZ + 0.2f), 2, 1.2f);

            // The warning beam: the thing the runner must slide under
            builder.AddBox(new Vector3(0f, 1.44f, frontZ - 0.02f), new Vector3(halfWidth * 2f + 0.1f, 0.3f, 0.12f), 1, 0.6f);

            return new ObstacleModel
            {
                mesh = builder.Build("Scaffold"),
                materials = new[] { theme.galvanized, theme.hazardStripes, theme.wood },
                action = ObstacleAction.Slide,
                length = 1.0f,
                // The danger zone starts at the beam's bottom edge (1.29 m) and goes up to the deck,
                // so it cannot be jumped over, only slid under
                colliderCenter = new Vector3(0f, 1.97f, 0.55f),
                colliderSize = new Vector3(2.9f, 1.36f, 1.0f)
            };
        }

        // A cloth banner tied between two bamboo poles across the lane, the kind put up for festivals,
        // weddings and shop openings all over India. It hangs at chest height, so the runner must slide under.
        private static ObstacleModel BuildBannerArch(WorldTheme theme)
        {
            // Material slots: 0 = bamboo, 1 = banner cloth (printed with Hindi-style lettering), 2 = rope
            MeshBuilder builder = new MeshBuilder(3);

            const float halfWidth = 1.42f;     // the poles stand at the edges of the lane
            const float poleHeight = 2.9f;
            const float poleRadius = 0.055f;
            const float bannerBottom = 1.3f;   // the runner's head is higher than this, so a slide is needed
            const float bannerHeight = 1.0f;
            const float bannerZ = 0.2f;

            // Two bamboo poles with a little knot ring every 0.7 m, like real bamboo
            foreach (float x in new[] { -halfWidth, halfWidth })
            {
                builder.AddCylinder(new Vector3(x, 0f, bannerZ), poleRadius, poleHeight, 10, 0);
                for (float y = 0.5f; y < poleHeight; y += 0.7f)
                {
                    builder.AddCylinder(new Vector3(x, y, bannerZ), poleRadius * 1.25f, 0.04f, 10, 0);
                }
            }

            // The banner: the sign texture is mapped exactly once across the cloth
            float clothWidth = halfWidth * 2f - 0.12f;
            builder.AlignUVsToGround = false;
            builder.AddBox(new Vector3(0f, bannerBottom + bannerHeight * 0.5f, bannerZ), new Vector3(clothWidth, bannerHeight, 0.02f), 1,
                new Vector2(clothWidth, bannerHeight));
            builder.AlignUVsToGround = true;

            // Ropes tying the top corners to the poles
            builder.AddBox(new Vector3(0f, bannerBottom + bannerHeight + 0.04f, bannerZ), new Vector3(halfWidth * 2f, 0.025f, 0.025f), 2);

            return new ObstacleModel
            {
                mesh = builder.Build("BannerArch"),
                materials = new[] { theme.bamboo, theme.bannerCloth, theme.rope },
                action = ObstacleAction.Slide,
                length = 0.6f,
                colliderCenter = new Vector3(0f, 1.95f, bannerZ),
                colliderSize = new Vector3(2.9f, 1.3f, 0.45f),
                paintSlot = 1,
                paints = bannerPaints
            };
        }

        // ------------------------------------------------------------------
        // DODGE obstacles (Indian vehicles parked in the lane)
        // ------------------------------------------------------------------

        // A parked auto-rickshaw, seen from behind
        private static ObstacleModel BuildAutoRickshaw(WorldTheme theme)
        {
            const float length = IndianVehicles.AutoLength;
            return new ObstacleModel
            {
                mesh = IndianVehicles.BuildAutoRickshaw(),
                // Slot order must match IndianVehicles.AutoSlot...; a parked auto's headlight is off (plain white plastic)
                materials = new[] { theme.vehiclePaint, theme.autoCanopy, theme.darkMetal, theme.glass, theme.rubber,
                                    theme.tailLight, theme.plasticWhite, theme.galvanized, theme.numberPlate },
                action = ObstacleAction.Dodge,
                length = length,
                colliderCenter = new Vector3(0f, 0.9f, length * 0.5f),
                colliderSize = new Vector3(1.45f, 1.8f, length),
                paintSlot = IndianVehicles.AutoSlotPaint,
                paints = autoPaints
            };
        }

        // A parked tempo (small goods carrier) with a load under a blue tarpaulin
        private static ObstacleModel BuildTempo(WorldTheme theme)
        {
            const float length = IndianVehicles.TempoLength;
            return new ObstacleModel
            {
                mesh = IndianVehicles.BuildTempo(),
                // Slot order must match IndianVehicles.TempoSlot...
                materials = new[] { theme.vehiclePaint, theme.wood, theme.darkMetal, theme.glass, theme.rubber, theme.tailLight,
                                    theme.tarpaulin, theme.galvanized, theme.numberPlate, theme.autoCanopy, theme.stripesRedWhite },
                action = ObstacleAction.Dodge,
                length = length,
                colliderCenter = new Vector3(0f, 0.97f, length * 0.5f),
                colliderSize = new Vector3(1.6f, 1.94f, length),
                paintSlot = IndianVehicles.TempoSlotPaint,
                paints = tempoPaints
            };
        }

        // One motorbike with its rider. It rides forward (see RidingBike), so the runner catches up with it.
        private static ObstacleModel BuildRidingBike(WorldTheme theme)
        {
            const float length = IndianVehicles.RidingBikeLength;
            return new ObstacleModel
            {
                mesh = IndianVehicles.BuildRidingBike(),
                // Slot order must match IndianVehicles.BikeSlot... and RiderSlot...
                materials = new[] { theme.vehiclePaint, theme.plasticRed, theme.darkMetal, theme.rubber,
                                    theme.galvanized, theme.tailLight, theme.numberPlate,
                                    theme.skin, theme.riderShirt != null ? theme.riderShirt : theme.plasticWhite,
                                    theme.rubber, theme.plasticRed },
                action = ObstacleAction.Dodge,
                length = length,
                // Taller than a jump can clear and as wide as the rider's elbows plus a little: change lane!
                colliderCenter = new Vector3(0f, 0.95f, length * 0.5f),
                colliderSize = new Vector3(1.2f, 1.9f, length),
                paintSlot = IndianVehicles.BikeSlotPaintA,
                paints = bikePaints
            };
        }

        // Two motorbikes parked side by side across the lane
        private static ObstacleModel BuildParkedBikes(WorldTheme theme)
        {
            const float length = IndianVehicles.BikesLength;
            return new ObstacleModel
            {
                mesh = IndianVehicles.BuildParkedBikes(),
                // Slot order must match IndianVehicles.BikeSlot...
                materials = new[] { theme.vehiclePaint, theme.plasticRed, theme.darkMetal, theme.rubber,
                                    theme.galvanized, theme.tailLight, theme.numberPlate },
                action = ObstacleAction.Dodge,
                length = length,
                // Taller than a jump can clear, so the bikes must be passed by changing lane
                colliderCenter = new Vector3(0f, 0.75f, length * 0.5f),
                colliderSize = new Vector3(1.6f, 1.5f, length),
                paintSlot = IndianVehicles.BikeSlotPaintA,
                paints = bikePaints
            };
        }
    }
}
