using System.Collections.Generic;
using InfiniteRoad.Util;
using UnityEngine;

namespace InfiniteRoad.World
{
    // SuddenObstacleFactory builds the three sudden obstacles: the 3D models, the collision box,
    // the Obstacle data (so the player knows it hit something) and the behaviour script that
    // animates it. Like the normal obstacles, each one stands in its lane at x = 0, with its
    // front edge (facing the runner) at z = 0. Meshes are built once and shared.
    public static class SuddenObstacleFactory
    {
        // Shared meshes, built the first time they are needed
        private static readonly Dictionary<string, Mesh> meshCache = new Dictionary<string, Mesh>();

        // Body colours of the oncoming auto-rickshaw (green like Delhi, black like Mumbai)
        private static readonly Color[] autoPaints =
        {
            new Color(0.09f, 0.42f, 0.18f), new Color(0.09f, 0.42f, 0.18f), new Color(0.05f, 0.05f, 0.05f)
        };

        // How far the barrier gate's post stands from the lane centre (same as the scaffold poles)
        private const float GatePostX = 1.42f;

        // Re-used to give each auto-rickshaw its own paint colour
        private static MaterialPropertyBlock paintBlock;

        // All sudden kinds, so the spawner can pick one at random
        public static readonly ObstacleKind[] AllKinds =
        {
            ObstacleKind.OncomingVehicle, ObstacleKind.PopUpBlocker, ObstacleKind.SwingGate
        };

        // Builds one sudden obstacle in the world
        public static Obstacle Create(ObstacleKind kind, WorldTheme theme, Vector3 position, Transform parent,
            int lane, SuddenTimings timings, System.Random random)
        {
            GameObject root = new GameObject(kind.ToString());
            root.transform.SetParent(parent, false);
            root.transform.position = position;

            // The collision box starts switched off; the behaviour turns it on when the obstacle becomes dangerous
            BoxCollider hitBox = root.AddComponent<BoxCollider>();
            hitBox.isTrigger = true;
            hitBox.enabled = false;

            Obstacle obstacle = root.AddComponent<Obstacle>();
            SuddenObstacle behaviour;

            switch (kind)
            {
                case ObstacleKind.OncomingVehicle:
                    behaviour = BuildOncomingAuto(root, theme, hitBox, random);
                    obstacle.Setup(kind, ObstacleAction.Dodge, IndianVehicles.AutoLength);
                    break;
                case ObstacleKind.PopUpBlocker:
                    behaviour = BuildPopUp(root, theme, hitBox);
                    obstacle.Setup(kind, ObstacleAction.Jump, 1.1f);
                    break;
                default:
                    behaviour = BuildGate(root, theme, hitBox);
                    obstacle.Setup(kind, ObstacleAction.Slide, 0.5f);
                    break;
            }

            behaviour.Initialize(lane, timings);
            return obstacle;
        }

        // ------------------------------------------------------------------
        // Oncoming auto-rickshaw
        // ------------------------------------------------------------------

        // An auto-rickshaw whose FRONT faces the runner (front at z = 0, back at z = AutoLength)
        private static SuddenObstacle BuildOncomingAuto(GameObject root, WorldTheme theme, BoxCollider hitBox, System.Random random)
        {
            const float length = IndianVehicles.AutoLength;

            // "Body" is an empty object that the behaviour slides along the lane
            Transform body = new GameObject("OncomingAuto").transform;
            body.SetParent(root.transform, false);

            // The shared auto mesh is built with its front towards +z, so the model is turned around
            // (180 degrees) and moved back by its length: now its nose is at z = 0, facing the runner
            GameObject model = CreateChild("AutoModel", body, GetMesh("AutoRickshaw", IndianVehicles.BuildAutoRickshaw),
                new[] { theme.vehiclePaint, theme.autoCanopy, theme.darkMetal, theme.glass, theme.rubber,
                        theme.tailLight, theme.headlight, theme.galvanized, theme.numberPlate });
            model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            model.transform.localPosition = new Vector3(0f, 0f, length);

            // Random paint colour for this auto
            MeshRenderer modelRenderer = model.GetComponent<MeshRenderer>();
            if (paintBlock == null) paintBlock = new MaterialPropertyBlock();
            paintBlock.Clear();
            paintBlock.SetColor("_BaseColor", autoPaints[random.Next(autoPaints.Length)]);
            modelRenderer.SetPropertyBlock(paintBlock, IndianVehicles.AutoSlotPaint);

            hitBox.size = new Vector3(1.45f, 1.8f, length);
            hitBox.center = new Vector3(0f, 0.9f, length * 0.5f);

            // Its engine is heard as it comes closer (its "paa-paa" horn is the lane warning sound)
            InfiniteRoad.Audio.VehicleSound.Attach(body.gameObject, InfiniteRoad.Audio.VehicleVoice.Auto, false);

            OncomingVehicle vehicle = root.AddComponent<OncomingVehicle>();
            vehicle.SetParts(body, modelRenderer, IndianVehicles.AutoSlotHeadlight, hitBox, length);
            return vehicle;
        }

        // ------------------------------------------------------------------
        // Pop-up blocker
        // ------------------------------------------------------------------

        // A steel plate in the road with amber lamps, hiding a striped wedge blocker underneath
        private static SuddenObstacle BuildPopUp(GameObject root, WorldTheme theme, BoxCollider hitBox)
        {
            const float height = 0.8f;
            const float depth = 1.0f;

            CreateChild("RoadPlate", root.transform, GetMesh("RoadPlate", BuildPlateMesh), new[] { theme.darkMetal });
            GameObject lamps = CreateChild("WarningLamps", root.transform, GetMesh("PlateLamps", BuildPlateLampsMesh), new[] { theme.warningAmber });
            GameObject blocker = CreateChild("Blocker", root.transform, GetMesh("Blocker", BuildBlockerMesh), new[] { theme.hazardStripes, theme.galvanized });

            hitBox.size = new Vector3(2.6f, height, depth);
            hitBox.center = new Vector3(0f, height * 0.5f, depth * 0.5f);

            PopUpBlocker behaviour = root.AddComponent<PopUpBlocker>();
            behaviour.SetParts(blocker.transform, lamps.GetComponent<MeshRenderer>(), hitBox, height);
            return behaviour;
        }

        // The steel plate set into the road
        private static Mesh BuildPlateMesh()
        {
            MeshBuilder builder = new MeshBuilder(1);
            builder.AddBox(new Vector3(0f, 0.004f, 0.5f), new Vector3(2.75f, 0.008f, 1.15f), 0, 1f, true);
            return builder.Build("RoadPlate");
        }

        // Small round amber lamps along the front edge of the plate
        private static Mesh BuildPlateLampsMesh()
        {
            MeshBuilder builder = new MeshBuilder(1);
            foreach (float x in new[] { -1.2f, -0.4f, 0.4f, 1.2f })
            {
                builder.AddCylinder(new Vector3(x, 0f, -0.04f), 0.07f, 0.035f, 14, 0, true, false);
            }
            return builder.Build("PlateLamps");
        }

        // The striped wedge: a tall front face towards the runner, sloping down at the back
        private static Mesh BuildBlockerMesh()
        {
            // Slots: 0 hazard stripes, 1 steel frame
            MeshBuilder builder = new MeshBuilder(2);
            Vector2[] profile =
            {
                new Vector2(0f, 0f), new Vector2(1.0f, 0f), new Vector2(1.0f, 0.2f),
                new Vector2(0.3f, 0.8f), new Vector2(0f, 0.8f)
            };
            builder.SetTransform(Vector3.zero, Quaternion.Euler(0f, -90f, 0f)); // profile X runs along the road
            builder.AddExtrusion(profile, -1.28f, 1.28f, 0, 0.6f);
            builder.ResetTransform();

            // Steel edge along the top
            builder.AddBox(new Vector3(0f, 0.8f, 0.15f), new Vector3(2.6f, 0.04f, 0.32f), 1);
            return builder.Build("Blocker");
        }

        // ------------------------------------------------------------------
        // Barrier gate
        // ------------------------------------------------------------------

        // A post at the side of the lane with a hinged striped arm and two red lamps
        private static SuddenObstacle BuildGate(GameObject root, WorldTheme theme, BoxCollider hitBox)
        {
            const float postX = GatePostX; // the post stands at the lane's right edge
            const float hingeHeight = 1.5f;
            const float lampZ = 0.09f;     // the front face of the lamp board

            CreateChild("GatePost", root.transform, GetMesh("GatePost", BuildGatePostMesh), new[] { theme.darkMetal, theme.stripesRedWhite });

            // Two lamps facing the runner, one above the other, mounted on the lamp board
            Mesh lampMesh = GetMesh("GateLamp", BuildGateLampMesh);
            GameObject lampTop = CreateChild("LampTop", root.transform, lampMesh, new[] { theme.warningRed });
            lampTop.transform.localPosition = new Vector3(postX, 1.97f, lampZ);
            GameObject lampBottom = CreateChild("LampBottom", root.transform, lampMesh, new[] { theme.warningRed });
            lampBottom.transform.localPosition = new Vector3(postX, 1.73f, lampZ);

            // The arm swings around a hinge at the top of the post
            Transform pivot = new GameObject("ArmHinge").transform;
            pivot.SetParent(root.transform, false);
            pivot.localPosition = new Vector3(postX, hingeHeight, 0.2f);
            CreateChild("Arm", pivot, GetMesh("GateArm", BuildGateArmMesh), new[] { theme.stripesRedWhite });

            // The danger zone runs from just under the arm up to above head height, so it must be slid under
            hitBox.size = new Vector3(2.9f, 1.3f, 0.45f);
            hitBox.center = new Vector3(0f, 1.95f, 0.2f);

            SwingGate behaviour = root.AddComponent<SwingGate>();
            behaviour.SetParts(pivot, lampTop.GetComponent<MeshRenderer>(), lampBottom.GetComponent<MeshRenderer>(), hitBox);
            return behaviour;
        }

        // The post with a striped base and a counterweight box at the top
        private static Mesh BuildGatePostMesh()
        {
            // Slots: 0 dark metal, 1 stripes
            MeshBuilder builder = new MeshBuilder(2);
            const float postX = GatePostX;
            builder.AddBox(new Vector3(postX, 0.25f, 0.2f), new Vector3(0.34f, 0.5f, 0.34f), 1, 0.6f);  // striped base
            builder.AddBox(new Vector3(postX, 1.15f, 0.2f), new Vector3(0.18f, 1.3f, 0.18f), 0);        // post
            builder.AddBox(new Vector3(postX + 0.12f, 1.5f, 0.2f), new Vector3(0.42f, 0.3f, 0.3f), 0);  // motor housing
            builder.AddBox(new Vector3(postX, 1.85f, 0.12f), new Vector3(0.16f, 0.55f, 0.06f), 0);      // lamp board
            return builder.Build("GatePost");
        }

        // One round lamp facing the runner (towards -Z)
        private static Mesh BuildGateLampMesh()
        {
            MeshBuilder builder = new MeshBuilder(1);
            builder.SetTransform(Vector3.zero, Quaternion.Euler(-90f, 0f, 0f));
            builder.AddCylinder(Vector3.zero, 0.075f, 0.04f, 16, 0);
            builder.ResetTransform();
            return builder.Build("GateLamp");
        }

        // The striped arm reaching across the lane (towards -X from the hinge), with a hanging fringe
        private static Mesh BuildGateArmMesh()
        {
            MeshBuilder builder = new MeshBuilder(1);
            const float armLength = 3.05f;

            // The arm itself: a round pole laid along -X
            builder.SetTransform(Vector3.zero, Quaternion.Euler(0f, 0f, 90f));
            builder.AddCylinder(Vector3.zero, 0.065f, armLength, 14, 0, true, true, 0.6f);
            builder.ResetTransform();

            // Hanging fringe makes it obvious the runner must duck under
            for (float x = -0.25f; x > -armLength + 0.1f; x -= 0.3f)
            {
                builder.AddBox(new Vector3(x, -0.18f, 0f), new Vector3(0.05f, 0.24f, 0.015f), 0, 0.6f);
            }
            return builder.Build("GateArm");
        }

        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------

        // Gets a shared mesh, building it the first time
        private static Mesh GetMesh(string key, System.Func<Mesh> build)
        {
            if (!meshCache.TryGetValue(key, out Mesh mesh) || mesh == null)
            {
                mesh = build();
                meshCache[key] = mesh;
            }
            return mesh;
        }

        // Creates a child object that shows a mesh
        private static GameObject CreateChild(string objectName, Transform parent, Mesh mesh, Material[] materials)
        {
            GameObject child = new GameObject(objectName);
            child.transform.SetParent(parent, false);
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            child.AddComponent<MeshRenderer>().sharedMaterials = materials;
            return child;
        }
    }
}
