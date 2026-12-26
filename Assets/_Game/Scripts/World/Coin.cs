using InfiniteRoad.Core;
using InfiniteRoad.Player;
using InfiniteRoad.Util;
using UnityEngine;

namespace InfiniteRoad.World
{
    // A spinning gold coin on the road. The runner collects it by running (or jumping, or sliding) through it.
    // With the coin magnet from the shop, coins from every lane fly to the runner.
    // Coins check the runner's position themselves (no physics), which is cheap and works at any speed.
    public class Coin : MonoBehaviour
    {
        // ---------- Look (meters) ----------
        private const float CoinRadius = 0.3f;
        private const float CoinThickness = 0.07f;
        private const float RimWidth = 0.05f;      // width of the flat edge around the raised middle
        private const float RaisedMiddleScale = 1.5f; // the raised middle is this much thicker than the edge
        private const int CoinSegments = 20;

        // How fast the coin spins (degrees per second)
        private const float SpinSpeed = 200f;

        // ---------- Collecting ----------

        // How close (sideways and along the road) the coin must be to the runner's middle to be collected
        private const float PickupHalfWidth = 0.75f;
        private const float PickupHalfLength = 0.6f;

        // Extra height above the runner's head and below its feet that still counts as touching
        private const float PickupHeightMargin = 0.25f;

        // Body heights (meters): standing and sliding (match the PlayerController's collision capsule)
        private const float StandingHeight = 1.75f;
        private const float SlidingHeight = 0.85f;

        // ---------- Magnet ----------

        // The magnet pulls coins this far ahead of the runner and this far to the sides (all three lanes)
        private const float MagnetReachAhead = 9f;
        private const float MagnetReachSideways = 4.5f;

        // How fast a pulled coin flies to the runner (m/s), and where on the body it flies to (height)
        private const float MagnetFlySpeed = 26f;
        private const float MagnetTargetHeight = 1f;

        // The coin mesh, shared by every coin (built the first time a coin is made)
        private static Mesh sharedMesh;

        // True once the magnet has caught this coin
        private bool flying;

        // Makes a coin at a world position, belonging to a road chunk (it is removed with the chunk)
        public static Coin Create(WorldTheme theme, Vector3 position, Transform parent)
        {
            if (sharedMesh == null) sharedMesh = BuildMesh();

            GameObject coinObject = new GameObject("Coin");
            coinObject.transform.SetParent(parent, false);
            coinObject.transform.position = position;
            // Start each coin at a different angle, so a line of coins spins like a wave
            coinObject.transform.rotation = Quaternion.Euler(0f, position.z * 25f, 0f);

            coinObject.AddComponent<MeshFilter>().sharedMesh = sharedMesh;
            MeshRenderer meshRenderer = coinObject.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = theme.coinGold != null ? theme.coinGold : theme.autoCanopy;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // many small shadows cost a lot on phones

            return coinObject.AddComponent<Coin>();
        }

        // Builds the coin: a flat disc standing upright (facing along the road) with a raised middle on both faces
        private static Mesh BuildMesh()
        {
            MeshBuilder builder = new MeshBuilder(1);
            // A cylinder stands along +Y; turning it 90 degrees around X stands the disc up facing the runner.
            // Each cylinder starts half its thickness back, so it is centred on the coin's middle.
            AddUprightDisc(builder, CoinRadius, CoinThickness);
            AddUprightDisc(builder, CoinRadius - RimWidth * 2f, CoinThickness * RaisedMiddleScale);
            return builder.Build("Coin");
        }

        // Adds one disc standing upright, centred on the coin's middle
        private static void AddUprightDisc(MeshBuilder builder, float radius, float thickness)
        {
            builder.SetTransform(new Vector3(0f, 0f, -thickness * 0.5f), Quaternion.Euler(90f, 0f, 0f));
            builder.AddCylinder(Vector3.zero, radius, thickness, CoinSegments, 0);
            builder.ResetTransform();
        }

        // Every frame: spin, and check whether the runner has reached the coin (or the magnet pulls it)
        private void Update()
        {
            transform.Rotate(0f, SpinSpeed * Time.deltaTime, 0f, Space.World);

            GameManager game = GameManager.Instance;
            PlayerController runner = PlayerController.Current;
            if (game == null || runner == null || game.State != GameState.Running) return;

            Vector3 runnerPosition = runner.transform.position;
            Vector3 coinPosition = transform.position;

            // Caught by the magnet: fly straight to the runner's chest
            if (flying)
            {
                Vector3 target = runnerPosition + Vector3.up * MagnetTargetHeight;
                transform.position = Vector3.MoveTowards(coinPosition, target, (MagnetFlySpeed + game.CurrentSpeed) * Time.deltaTime);
                if ((transform.position - target).sqrMagnitude < PickupHalfLength * PickupHalfLength) Collect(game);
                return;
            }

            float ahead = coinPosition.z - runnerPosition.z;
            if (game.MagnetActive && ahead > -1f && ahead < MagnetReachAhead && Mathf.Abs(coinPosition.x - runnerPosition.x) < MagnetReachSideways)
            {
                flying = true;
                return;
            }

            // Touching: lined up sideways, at the runner's height, and passed (or about to be passed) this frame.
            // The runner may move more than a coin's width in one frame at top speed, so the frame's movement counts too.
            if (Mathf.Abs(coinPosition.x - runnerPosition.x) > PickupHalfWidth) return;
            float frameMove = game.CurrentSpeed * Time.deltaTime;
            if (ahead > PickupHalfLength || ahead < -PickupHalfLength - frameMove) return;
            float bodyHeight = runner.IsSliding ? SlidingHeight : StandingHeight;
            float feet = runnerPosition.y;
            if (coinPosition.y < feet - PickupHeightMargin || coinPosition.y > feet + bodyHeight + PickupHeightMargin) return;

            Collect(game);
        }

        // Counts the coin and removes it
        private void Collect(GameManager game)
        {
            game.AddCoin();
            Destroy(gameObject);
        }
    }
}
