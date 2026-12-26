using System;
using System.Collections.Generic;
using InfiniteRoad.Core;
using InfiniteRoad.Journey;
using InfiniteRoad.Player;
using InfiniteRoad.Util;
using UnityEngine;

namespace InfiniteRoad.World
{
    // A treasure floating over the road: a famous thing from the state the runner is in
    // (a kite in Gujarat, a blue pot in Rajasthan ...). It spins and bobs inside a gold halo so it is easy to spot.
    // The runner catches it by running through it, like a coin; the coin magnet pulls it in too.
    // Like coins, it checks the runner's position itself (no physics).
    public class Treasure : MonoBehaviour
    {
        // ---------- Look ----------

        // Height of the treasure's middle above the road (meters): chest height, caught by simply running
        public const float FloatHeight = 1.15f;

        // How far it bobs up and down (meters) and how fast (cycles per second)
        private const float BobHeight = 0.12f;
        private const float BobSpeed = 1.4f;

        // How fast it spins (degrees per second): slower than a coin, so the shape can be seen
        private const float SpinSpeed = 90f;

        // The gold halo ring around it (meters)
        private const float HaloInner = 0.5f;
        private const float HaloOuter = 0.58f;
        private const int HaloSegments = 32;

        // Round shapes use this many slices (more = smoother, but more work for the phone)
        private const int RoundSegments = 16;
        private const int RoundRings = 10;

        // Material slots of every treasure mesh
        private const int MainSlot = 0;    // painted in the treasure's main colour
        private const int AccentSlot = 1;  // painted in its second colour
        private const int GoldSlot = 2;    // shiny gold (halo, flames, bands)
        private const int SlotCount = 3;

        // ---------- Catching ----------

        // How close (sideways and along the road) the runner's middle must come (meters): a little more
        // generous than a coin, because missing a treasure is disappointing
        private const float PickupHalfWidth = 0.95f;
        private const float PickupHalfLength = 0.8f;

        // The magnet pulls it from this far, and it flies this fast (meters, m/s), like coins
        private const float MagnetReachAhead = 9f;
        private const float MagnetReachSideways = 4.5f;
        private const float MagnetFlySpeed = 26f;

        // Raised when the runner catches a treasure (the HUD shows it and saves it in the collection)
        public static event Action<TreasureInfo> Collected;

        // One mesh per shape, shared by every treasure of that shape (built the first time it is needed)
        private static readonly Dictionary<TreasureShape, Mesh> meshes = new Dictionary<TreasureShape, Mesh>();

        // Re-used colour settings for the renderer (the shared material is never changed)
        private static MaterialPropertyBlock paintBlock;

        private TreasureInfo info;      // what this treasure is
        private float baseHeight;       // its height before bobbing
        private bool flying;            // true once the magnet has caught it

        // The treasure this one is, for the spawner (null before Create)
        public TreasureInfo Info => info;

        // Makes a treasure at a world position, belonging to a road chunk (removed with the chunk)
        public static Treasure Create(TreasureInfo info, WorldTheme theme, Vector3 position, Transform parent)
        {
            GameObject treasureObject = new GameObject("Treasure " + info.id);
            treasureObject.transform.SetParent(parent, false);
            treasureObject.transform.position = position;

            treasureObject.AddComponent<MeshFilter>().sharedMesh = MeshFor(info.Shape);
            MeshRenderer meshRenderer = treasureObject.AddComponent<MeshRenderer>();
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // cheaper on phones
            Material paint = theme.vehiclePaint != null ? theme.vehiclePaint : theme.plasticWhite; // white base, coloured per slot
            Material gold = theme.coinGold != null ? theme.coinGold : theme.autoCanopy;
            meshRenderer.sharedMaterials = new[] { paint, paint, gold };
            Paint(meshRenderer, MainSlot, info.MainColor);
            Paint(meshRenderer, AccentSlot, info.AccentColor);

            Treasure treasure = treasureObject.AddComponent<Treasure>();
            treasure.info = info;
            treasure.baseHeight = position.y;
            return treasure;
        }

        // Colours one material slot of the renderer
        private static void Paint(MeshRenderer meshRenderer, int slot, Color color)
        {
            if (paintBlock == null) paintBlock = new MaterialPropertyBlock();
            paintBlock.Clear();
            paintBlock.SetColor("_BaseColor", color);
            meshRenderer.SetPropertyBlock(paintBlock, slot);
        }

        // Every frame: spin, bob, and check whether the runner caught it (or the magnet pulls it)
        private void Update()
        {
            transform.Rotate(0f, SpinSpeed * Time.deltaTime, 0f, Space.World);

            GameManager game = GameManager.Instance;
            PlayerController runner = PlayerController.Current;

            if (!flying)
            {
                Vector3 position = transform.position;
                position.y = baseHeight + Mathf.Sin(Time.time * BobSpeed * Mathf.PI * 2f) * BobHeight;
                transform.position = position;
            }
            if (game == null || runner == null || game.State != GameState.Running) return;

            Vector3 runnerPosition = runner.transform.position;
            Vector3 treasurePosition = transform.position;

            // Caught by the magnet: fly to the runner's chest
            if (flying)
            {
                Vector3 target = runnerPosition + Vector3.up * FloatHeight;
                transform.position = Vector3.MoveTowards(treasurePosition, target, (MagnetFlySpeed + game.CurrentSpeed) * Time.deltaTime);
                if ((transform.position - target).sqrMagnitude < PickupHalfLength * PickupHalfLength) Collect();
                return;
            }

            float ahead = treasurePosition.z - runnerPosition.z;
            if (game.MagnetActive && ahead > -1f && ahead < MagnetReachAhead && Mathf.Abs(treasurePosition.x - runnerPosition.x) < MagnetReachSideways)
            {
                flying = true;
                return;
            }

            // Touching: lined up sideways and passed (or about to be passed) this frame. It floats at chest height,
            // so running, jumping and sliding under it all count (a treasure is never a trick to reach).
            if (Mathf.Abs(treasurePosition.x - runnerPosition.x) > PickupHalfWidth) return;
            float frameMove = game.CurrentSpeed * Time.deltaTime; // at top speed the runner moves far in one frame
            if (ahead > PickupHalfLength || ahead < -PickupHalfLength - frameMove) return;
            Collect();
        }

        // Tells the game and removes the treasure
        private void Collect()
        {
            Collected?.Invoke(info);
            Destroy(gameObject);
        }

        // ------------------------------------------------------------------
        // Building the shapes (about 60 cm across, centred on the treasure's middle)
        // ------------------------------------------------------------------

        // The mesh for a shape, from the cache or built now
        private static Mesh MeshFor(TreasureShape shape)
        {
            // "mesh == null" also catches meshes Unity destroyed when a scene was unloaded
            if (meshes.TryGetValue(shape, out Mesh cached) && cached != null) return cached;

            MeshBuilder builder = new MeshBuilder(SlotCount);
            switch (shape)
            {
                case TreasureShape.Bowl: AddBowl(builder, false); break;
                case TreasureShape.Balls: AddBowl(builder, true); break;
                case TreasureShape.Cup: AddCup(builder); break;
                case TreasureShape.Kite: AddKite(builder); break;
                case TreasureShape.Drum: AddDrum(builder); break;
                case TreasureShape.Flower: AddFlower(builder); break;
                case TreasureShape.Sweet: AddSweet(builder); break;
                case TreasureShape.Wheel: AddWheel(builder); break;
                case TreasureShape.Pot: AddPot(builder); break;
                case TreasureShape.Diya: AddDiya(builder); break;
                case TreasureShape.Pearl: AddPearls(builder); break;
                case TreasureShape.Cube: AddCube(builder); break;
                default: AddFruit(builder); break;
            }
            AddHalo(builder);

            Mesh mesh = builder.Build("Treasure " + shape);
            meshes[shape] = mesh;
            return mesh;
        }

        // A thin gold ring standing up around the treasure (seen from the front and the back), so it shines from afar
        private static void AddHalo(MeshBuilder builder)
        {
            // A ring is made lying flat facing up; turn it to stand up facing the runner, once for each side
            builder.SetTransform(Vector3.zero, Quaternion.Euler(-90f, 0f, 0f));
            builder.AddRing(Vector3.zero, HaloInner, HaloOuter, HaloSegments, GoldSlot);
            builder.SetTransform(Vector3.zero, Quaternion.Euler(90f, 0f, 0f));
            builder.AddRing(Vector3.zero, HaloInner, HaloOuter, HaloSegments, GoldSlot);
            builder.ResetTransform();
        }

        // A round fruit with a short stem and a leaf (mango, litchi)
        private static void AddFruit(MeshBuilder builder)
        {
            builder.AddEllipsoid(new Vector3(0f, -0.04f, 0f), new Vector3(0.24f, 0.27f, 0.22f), RoundRings, RoundSegments, MainSlot);
            builder.AddBox(new Vector3(0f, 0.26f, 0f), new Vector3(0.03f, 0.08f, 0.03f), AccentSlot);
            builder.SetTransform(new Vector3(0.1f, 0.27f, 0f), Quaternion.Euler(0f, 0f, -35f));
            builder.AddEllipsoid(Vector3.zero, new Vector3(0.13f, 0.05f, 0.02f), 6, 10, AccentSlot);
            builder.ResetTransform();
        }

        // A bowl heaped with food; "balls" puts three round sweets in it instead of a heap
        private static void AddBowl(MeshBuilder builder, bool balls)
        {
            const float bowlRadius = 0.27f, bowlHeight = 0.16f, bowlBottom = -0.2f;
            builder.AddCylinder(new Vector3(0f, bowlBottom, 0f), bowlRadius, bowlHeight, RoundSegments, MainSlot);
            builder.AddCylinder(new Vector3(0f, bowlBottom + bowlHeight, 0f), bowlRadius + 0.02f, 0.03f, RoundSegments, GoldSlot); // a shiny rim
            float top = bowlBottom + bowlHeight + 0.03f;
            if (!balls)
            {
                builder.AddEllipsoid(new Vector3(0f, top, 0f), new Vector3(0.24f, 0.13f, 0.24f), RoundRings, RoundSegments, AccentSlot);
                return;
            }
            const float ball = 0.11f;
            builder.AddEllipsoid(new Vector3(-0.12f, top + 0.04f, 0f), Vector3.one * ball, 8, 12, AccentSlot);
            builder.AddEllipsoid(new Vector3(0.12f, top + 0.04f, 0f), Vector3.one * ball, 8, 12, AccentSlot);
            builder.AddEllipsoid(new Vector3(0f, top + 0.16f, 0f), Vector3.one * ball, 8, 12, AccentSlot);
        }

        // A cup with a drink at the top and a handle (a clay kulhad has none, but it reads better as "a cup")
        private static void AddCup(MeshBuilder builder)
        {
            const float radius = 0.17f, height = 0.4f, bottom = -0.22f;
            builder.AddCylinder(new Vector3(0f, bottom, 0f), radius, height, RoundSegments, MainSlot);
            builder.AddDisc(new Vector3(0f, bottom + height + 0.005f, 0f), radius - 0.02f, RoundSegments, Vector3.up, AccentSlot);
            builder.AddCylinder(new Vector3(0f, bottom + height * 0.45f, 0f), radius + 0.01f, 0.04f, RoundSegments, GoldSlot); // a painted band
        }

        // A diamond kite (seen from both sides) with a cross stick and a zig-zag tail
        private static void AddKite(MeshBuilder builder)
        {
            Vector3 top = new Vector3(0f, 0.36f, 0f), right = new Vector3(0.3f, 0.05f, 0f);
            Vector3 bottom = new Vector3(0f, -0.3f, 0f), left = new Vector3(-0.3f, 0.05f, 0f);
            Vector2 uv = Vector2.zero;
            builder.AddQuad(top, right, bottom, left, Vector3.back, uv, uv, uv, uv, MainSlot);
            builder.AddQuad(top, left, bottom, right, Vector3.forward, uv, uv, uv, uv, MainSlot);
            builder.AddBox(new Vector3(0f, 0.03f, 0f), new Vector3(0.02f, 0.66f, 0.03f), AccentSlot); // spine
            builder.AddBox(new Vector3(0f, 0.05f, 0f), new Vector3(0.6f, 0.02f, 0.03f), AccentSlot);  // cross stick
            // Tail: little bows going down, left and right in turn
            for (int i = 0; i < 4; i++)
            {
                float side = i % 2 == 0 ? 0.05f : -0.05f;
                builder.AddBox(new Vector3(side, -0.36f - i * 0.08f, 0f), new Vector3(0.07f, 0.04f, 0.02f), GoldSlot);
            }
        }

        // A drum lying on its side, with skins at both ends and gold bands
        private static void AddDrum(MeshBuilder builder)
        {
            const float radius = 0.19f, length = 0.5f;
            builder.SetTransform(new Vector3(-length * 0.5f, 0f, 0f), Quaternion.Euler(0f, 0f, -90f)); // lie along +X
            builder.AddCylinder(Vector3.zero, radius, length, RoundSegments, MainSlot);
            builder.AddCylinder(new Vector3(0f, -0.005f, 0f), radius + 0.01f, 0.03f, RoundSegments, AccentSlot);           // left skin
            builder.AddCylinder(new Vector3(0f, length - 0.025f, 0f), radius + 0.01f, 0.03f, RoundSegments, AccentSlot);   // right skin
            builder.AddCylinder(new Vector3(0f, length * 0.3f, 0f), radius + 0.015f, 0.03f, RoundSegments, GoldSlot);
            builder.AddCylinder(new Vector3(0f, length * 0.65f, 0f), radius + 0.015f, 0.03f, RoundSegments, GoldSlot);
            builder.ResetTransform();
        }

        // A flower facing the runner: six petals around a coloured middle
        private static void AddFlower(MeshBuilder builder)
        {
            const int petals = 6;
            const float petalReach = 0.17f;
            for (int i = 0; i < petals; i++)
            {
                float angle = i * 360f / petals;
                Quaternion turn = Quaternion.Euler(0f, 0f, angle);
                builder.SetTransform(turn * new Vector3(0f, petalReach, 0f), turn);
                builder.AddEllipsoid(Vector3.zero, new Vector3(0.09f, 0.15f, 0.04f), 6, 10, MainSlot);
            }
            builder.ResetTransform();
            builder.AddEllipsoid(Vector3.zero, new Vector3(0.09f, 0.09f, 0.07f), 8, 12, AccentSlot);
        }

        // A pointed dumpling (modak): a round bottom rising to a tip, with pleats
        private static void AddSweet(MeshBuilder builder)
        {
            builder.AddEllipsoid(new Vector3(0f, -0.08f, 0f), new Vector3(0.24f, 0.2f, 0.24f), RoundRings, RoundSegments, MainSlot);
            builder.AddEllipsoid(new Vector3(0f, 0.1f, 0f), new Vector3(0.12f, 0.2f, 0.12f), RoundRings, RoundSegments, MainSlot);
            const int pleats = 8;
            for (int i = 0; i < pleats; i++)
            {
                Quaternion turn = Quaternion.Euler(0f, i * 360f / pleats, 0f);
                builder.SetTransform(turn * new Vector3(0.15f, 0.02f, 0f), turn * Quaternion.Euler(0f, 0f, 35f));
                builder.AddBox(Vector3.zero, new Vector3(0.02f, 0.24f, 0.03f), AccentSlot);
            }
            builder.ResetTransform();
        }

        // A carved stone wheel facing the runner: a rim, spokes and a gold hub
        private static void AddWheel(MeshBuilder builder)
        {
            const int rimPieces = 16, spokes = 8;
            const float rimRadius = 0.3f, depth = 0.08f;
            float pieceLength = 2f * Mathf.PI * rimRadius / rimPieces + 0.01f;
            for (int i = 0; i < rimPieces; i++)
            {
                float angle = i * 360f / rimPieces;
                Quaternion turn = Quaternion.Euler(0f, 0f, angle);
                builder.SetTransform(turn * new Vector3(0f, rimRadius, 0f), turn);
                builder.AddBox(Vector3.zero, new Vector3(pieceLength, 0.07f, depth), MainSlot);
            }
            for (int i = 0; i < spokes; i++)
            {
                Quaternion turn = Quaternion.Euler(0f, 0f, i * 360f / spokes);
                builder.SetTransform(turn * new Vector3(0f, rimRadius * 0.5f, 0f), turn);
                builder.AddBox(Vector3.zero, new Vector3(0.035f, rimRadius, depth * 0.7f), AccentSlot);
            }
            builder.SetTransform(new Vector3(0f, 0f, -depth * 0.6f), Quaternion.Euler(90f, 0f, 0f)); // hub facing the runner
            builder.AddCylinder(Vector3.zero, 0.07f, depth * 1.2f, RoundSegments, GoldSlot);
            builder.ResetTransform();
        }

        // A round pot with a neck, a rim and a painted band
        private static void AddPot(MeshBuilder builder)
        {
            builder.AddEllipsoid(new Vector3(0f, -0.07f, 0f), new Vector3(0.25f, 0.22f, 0.25f), RoundRings, RoundSegments, MainSlot);
            builder.AddCylinder(new Vector3(0f, 0.1f, 0f), 0.1f, 0.14f, RoundSegments, MainSlot);
            builder.AddCylinder(new Vector3(0f, 0.23f, 0f), 0.14f, 0.04f, RoundSegments, AccentSlot);
            builder.AddCylinder(new Vector3(0f, -0.1f, 0f), 0.255f, 0.06f, RoundSegments, AccentSlot); // white flower band
        }

        // A little clay lamp (diya) with a pointed spout and a gold flame
        private static void AddDiya(MeshBuilder builder)
        {
            builder.AddEllipsoid(new Vector3(0f, -0.1f, 0f), new Vector3(0.26f, 0.11f, 0.22f), RoundRings, RoundSegments, MainSlot);
            builder.AddEllipsoid(new Vector3(0.22f, -0.04f, 0f), new Vector3(0.1f, 0.05f, 0.06f), 6, 10, MainSlot); // spout
            builder.AddEllipsoid(new Vector3(0.24f, 0.1f, 0f), new Vector3(0.06f, 0.14f, 0.06f), 8, 10, GoldSlot);   // flame
            builder.AddEllipsoid(new Vector3(0.24f, 0.06f, 0f), new Vector3(0.035f, 0.07f, 0.035f), 6, 8, AccentSlot); // its bright core
        }

        // Three shining pearls on a gold string
        private static void AddPearls(MeshBuilder builder)
        {
            const float pearl = 0.13f;
            builder.AddEllipsoid(new Vector3(-0.15f, -0.08f, 0f), Vector3.one * pearl, RoundRings, RoundSegments, MainSlot);
            builder.AddEllipsoid(new Vector3(0.15f, -0.08f, 0f), Vector3.one * pearl, RoundRings, RoundSegments, MainSlot);
            builder.AddEllipsoid(new Vector3(0f, 0.14f, 0f), Vector3.one * pearl, RoundRings, RoundSegments, MainSlot);
            builder.AddBox(new Vector3(0f, -0.08f, 0f), new Vector3(0.3f, 0.02f, 0.02f), GoldSlot);
            builder.SetTransform(new Vector3(-0.075f, 0.03f, 0f), Quaternion.Euler(0f, 0f, 55f));
            builder.AddBox(Vector3.zero, new Vector3(0.27f, 0.02f, 0.02f), GoldSlot);
            builder.SetTransform(new Vector3(0.075f, 0.03f, 0f), Quaternion.Euler(0f, 0f, -55f));
            builder.AddBox(Vector3.zero, new Vector3(0.27f, 0.02f, 0.02f), GoldSlot);
            builder.ResetTransform();
        }

        // Two soft sweet cubes (petha) stacked on a little gold plate, dusted with sugar
        private static void AddCube(MeshBuilder builder)
        {
            builder.AddCylinder(new Vector3(0f, -0.24f, 0f), 0.28f, 0.03f, RoundSegments, GoldSlot);
            builder.SetTransform(new Vector3(-0.08f, -0.11f, 0f), Quaternion.Euler(0f, 15f, 0f));
            builder.AddBox(Vector3.zero, new Vector3(0.22f, 0.22f, 0.22f), MainSlot);
            builder.AddBox(new Vector3(0f, 0.115f, 0f), new Vector3(0.2f, 0.01f, 0.2f), AccentSlot);
            builder.SetTransform(new Vector3(0.1f, 0.06f, 0.02f), Quaternion.Euler(0f, -20f, 8f));
            builder.AddBox(Vector3.zero, new Vector3(0.2f, 0.2f, 0.2f), MainSlot);
            builder.AddBox(new Vector3(0f, 0.105f, 0f), new Vector3(0.18f, 0.01f, 0.18f), AccentSlot);
            builder.ResetTransform();
        }
    }
}
