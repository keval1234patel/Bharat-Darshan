using System.Collections.Generic;
using InfiniteRoad.Core;
using InfiniteRoad.Journey;
using UnityEngine;

namespace InfiniteRoad.World
{
    // ObstacleSpawner decides WHERE obstacles go and WHICH ones, every time a new chunk is built.
    //
    // Obstacles are placed in "rows" across the road. Each row can block 1, 2 or 3 lanes.
    // Fairness rules (so the game is hard but never impossible):
    //  1. At least ONE lane in every row is completely empty, so there is always a clear way through.
    //     (A lane with an oncoming vehicle coming down it counts as blocked.)
    //  1b. The empty lane of a row is never more than one lane-change away from the empty lane of
    //     the row before, so the player never has to cross the whole road in a hurry.
    //  2. Rows are spaced by TIME, not distance: at higher speed the gaps get longer in meters,
    //     so the player always has enough time to react.
    //  3. The first stretch of every run is empty, so the player can settle in.
    // Obstacles are random every run, as the game design asks for.
    //
    // It also lays out the COINS: lines of coins along a lane that a row leaves open (they lead the
    // player along a safe path), and arcs of coins over some jump obstacles (collected by jumping).
    public class ObstacleSpawner : MonoBehaviour
    {
        [Header("Start of the run")]
        [Tooltip("Meters with no obstacles at the start of a run.")]
        [SerializeField] private float safeStartDistance = 80f;

        [Header("Spacing between rows (seconds of running)")]
        [Tooltip("Average gap between rows at the start of a run.")]
        [SerializeField] private float gapSecondsAtStart = 1.6f;

        [Tooltip("Average gap between rows at top speed.")]
        [SerializeField] private float gapSecondsAtMax = 0.95f;

        [Tooltip("The gap is never shorter than this, no matter what. Protects fairness.")]
        [SerializeField] private float minimumGapSeconds = 0.8f;

        [Tooltip("Chance of an extra-long breather gap after a row.")]
        [Range(0f, 1f)]
        [SerializeField] private float breatherChance = 0.1f;

        [Header("How many lanes a row blocks (never all of them)")]
        [Tooltip("Chance that a row blocks 2 lanes, at the start and at top speed. Otherwise it blocks 1.")]
        [SerializeField] private Vector2 twoLaneChance = new Vector2(0.32f, 0.45f);

        [Header("Obstacle mix")]
        [Tooltip("Relative chance of jump obstacles.")]
        [SerializeField] private float jumpWeight = 0.36f;

        [Tooltip("Relative chance of slide obstacles.")]
        [SerializeField] private float slideWeight = 0.24f;

        [Tooltip("Relative chance of obstacles that must be dodged.")]
        [SerializeField] private float dodgeWeight = 0.40f;

        [Header("Sudden obstacles (they appear or move in front of the runner)")]
        [Tooltip("Turn sudden obstacles on or off.")]
        [SerializeField] private bool suddenObstaclesEnabled = true;

        [Tooltip("Meters into the run before the first sudden obstacle can appear.")]
        [SerializeField] private float suddenStartDistance = 150f;

        [Tooltip("Chance that a row is a sudden-obstacle row, at the start and at top speed.")]
        [SerializeField] private Vector2 suddenRowChance = new Vector2(0.12f, 0.3f);

        [Tooltip("Sudden obstacles are at least this many seconds of running apart.")]
        [SerializeField] private float minSecondsBetweenSudden = 3.5f;

        [Tooltip("Chance that a sudden row also has a normal jump/slide obstacle in another lane, at the start and at top speed.")]
        [SerializeField] private Vector2 suddenCompanionChance = new Vector2(0.1f, 0.5f);

        [Tooltip("Relative chances of each sudden obstacle.")]
        [SerializeField] private float vanWeight = 0.3f;
        [SerializeField] private float popUpWeight = 0.25f;
        [SerializeField] private float gateWeight = 0.2f;

        [Tooltip("Warning and movement timings for sudden obstacles.")]
        [SerializeField] private SuddenTimings suddenTimings = new SuddenTimings();

        // Extra meters kept clear behind (beyond) the van's starting point, so it never drives through anything
        private const float VanClearanceMeters = 8f;

        // ---------- Riding motorbikes ----------

        // The furthest a riding bike rides towards its planned spot (meters), and the room it keeps from the row behind
        private const float MaxBikeRide = 15f;
        private const float BikeRideMargin = 1.5f;

        // ---------- Coins ----------

        // Chance that the open lane after a row gets a line of coins, and the space between coins (meters).
        // Kept low (about 75% fewer than at first): the game is about getting to know the places, not chasing coins.
        private const double CoinLineChance = 0.11;
        private const float CoinSpacing = 2.5f;

        // Coins stop this far before the next row, so a coin line never runs into an obstacle (meters)
        private const float CoinEndGap = 2.5f;

        // The longest coin line (meters). Coins belong to the chunk they start in, so a line must not reach
        // so far ahead that its chunk is removed while some of its coins are still in front of the runner.
        private const float MaxCoinLineLength = 30f;

        // Height of the coins above the road: running height, and the top of an arc over a jump obstacle
        private const float CoinHeight = 0.9f;
        private const float CoinArcTop = 2.1f;

        // Chance of an arc of coins over a jump obstacle, how many coins it has, and how far it reaches
        // before and after the obstacle (meters)
        private const double CoinArcChance = 0.09; // about 75% fewer than at first, like the coin lines
        private const int CoinArcCount = 5;
        private const float CoinArcReach = 2.6f;

        // World Z where the last row of obstacles ended (riding bikes never ride back past it)
        private float lastRowEndZ;

        // The coins of the most recent coin line, and its lane (a riding bike placed in that lane removes the
        // coins it would otherwise ride through)
        private readonly List<Coin> lastCoinLine = new List<Coin>();
        private int lastCoinLane = -1;

        // Chance that a sudden row's companion obstacle is a jump (otherwise a slide)
        private const double JumpInsteadOfSlideChance = 0.5;

        // How many lanes must always stay completely empty in every row (fairness rule 1)
        private const int MinOpenLanes = 1;

        // "See more of India": fewer obstacles than a classic runner, so there is time to look around.
        // Gaps between rows are this much longer, rows block two lanes less often, sudden obstacles are rarer,
        // and long breathers come more often.
        private const float ExploreGapScale = 1.6f;
        private const float ExploreTwoLaneScale = 0.6f;
        private const float ExploreSuddenScale = 0.5f;
        private const float ExploreExtraBreather = 0.1f;

        // ---------- Treasures ----------

        // A treasure floats in the empty gap after a row: at most this far after the row (meters), so it stays
        // close to the chunk that owns it, and only in gaps at least this long (meters), so it never touches a row
        private const float TreasureMaxAfterRow = 12f;
        private const float TreasureMinGap = 8f;

        // The treasure waiting to be placed in the next good gap (null = none asked for)
        private TreasureInfo pendingTreasure;

        // The last treasure placed and its lane (a riding bike placed in that lane removes it, so it never rides through it)
        private Treasure lastTreasure;
        private int lastTreasureLane = -1;

        // Explorer mode: no obstacles at all, only coins and treasures
        private bool obstaclesOff;

        // For each lane, true when it was completely empty in the previous row (fairness rule 1b)
        private readonly bool[] previousOpenLanes = new bool[StreetLayout.LaneCount];

        // World Z position where the next row will be placed
        private float nextRowZ;

        // World Z where this run started (sudden obstacles begin a set distance after it)
        private float runStartZ;

        // World Z of the last sudden obstacle (so they are spread out)
        private float lastSuddenZ = float.NegativeInfinity;

        // For each lane, the world Z up to which it must stay empty (a van is driving down it)
        private readonly float[] laneReservedUntil = new float[StreetLayout.LaneCount];

        // A stretch (world Z) where no rows are built: around a road split, so choosing a road is never spoiled
        private float quietFromZ = float.PositiveInfinity;
        private float quietToZ = float.NegativeInfinity;

        // Random number generator for this run
        private System.Random random;

        // Re-used list of lane numbers, to avoid creating garbage every row
        private readonly List<int> laneOrder = new List<int>();

        // ---------- Difficulty mode multipliers (all 1 in Normal) ----------
        private float gapMultiplier = 1f;          // scales the space between rows
        private float multiLaneMultiplier = 1f;    // scales the chance of 2-lane rows
        private float suddenChanceMultiplier = 1f; // scales how often sudden obstacles appear

        // The sudden-obstacle timings for this run, after the mode's warning multiplier is applied
        private SuddenTimings activeTimings;

        // Prepares the spawner for a new run.
        //   profile - the difficulty mode's settings; null means Normal (used by the editor preview)
        public void Initialize(int seed, float runStartZ, DifficultyProfile profile)
        {
            gapMultiplier = profile != null ? profile.gapMultiplier : 1f;
            multiLaneMultiplier = profile != null ? profile.multiLaneMultiplier : 1f;
            suddenChanceMultiplier = profile != null ? profile.suddenChanceMultiplier : 1f;
            // The game is explore-only now: no profile (editor previews) also means no obstacles
            obstaclesOff = profile == null || profile.obstaclesOff;
            pendingTreasure = null;
            lastTreasure = null;
            lastTreasureLane = -1;
            activeTimings = suddenTimings.Scaled(profile != null ? profile.warningTimeMultiplier : 1f);

            random = new System.Random(seed);
            this.runStartZ = runStartZ;
            nextRowZ = runStartZ + safeStartDistance;
            lastRowEndZ = runStartZ;
            lastCoinLine.Clear();
            lastCoinLane = -1;
            lastSuddenZ = float.NegativeInfinity;
            quietFromZ = float.PositiveInfinity;
            quietToZ = float.NegativeInfinity;
            for (int lane = 0; lane < laneReservedUntil.Length; lane++) laneReservedUntil[lane] = float.NegativeInfinity;

            // Before the first row every lane counts as open (the runner can be in any lane)
            for (int lane = 0; lane < previousOpenLanes.Length; lane++) previousOpenLanes[lane] = true;
        }

        // Moves every saved position when the world is shifted back towards the origin
        public void Shift(float deltaZ)
        {
            nextRowZ += deltaZ;
            runStartZ += deltaZ;
            lastRowEndZ += deltaZ;
            lastSuddenZ += deltaZ;
            quietFromZ += deltaZ;
            quietToZ += deltaZ;
            for (int lane = 0; lane < laneReservedUntil.Length; lane++) laneReservedUntil[lane] += deltaZ;
        }

        // Places no rows before a world Z position (the road after a split: the chosen branch stays empty)
        public void SkipTo(float worldZ)
        {
            nextRowZ = Mathf.Max(nextRowZ, worldZ);
        }

        // Asks for a treasure to be placed in the next empty gap that is long enough
        public void RequestTreasure(TreasureInfo treasure)
        {
            pendingTreasure = treasure;
        }

        // True while a requested treasure has not been placed yet
        public bool TreasurePending => pendingTreasure != null;

        // Keeps the stretch between two world Z positions free of obstacle rows (a road split)
        public void SetQuietZone(float fromZ, float toZ)
        {
            quietFromZ = fromZ;
            quietToZ = toZ;
        }

        // Places all rows that fall inside the given chunk.
        //   speed      - the running speed to plan the gaps for
        //   difficulty - 0 at the start of a run, 1 at top speed
        public void Populate(TrackChunk chunk, WorldTheme theme, float speed, float difficulty)
        {
            while (nextRowZ < chunk.EndZ)
            {
                // Inside the quiet stretch of a split: jump to its end. The runner may come out of the split
                // in any lane, so every lane counts as open for the fairness rules again.
                if (nextRowZ >= quietFromZ && nextRowZ < quietToZ)
                {
                    nextRowZ = quietToZ;
                    lastRowEndZ = quietToZ; // nothing may ride back into the split
                    for (int lane = 0; lane < previousOpenLanes.Length; lane++) previousOpenLanes[lane] = true;
                    continue;
                }

                float rowZ = nextRowZ;
                float rowLength;
                if (obstaclesOff) rowLength = SpawnEmptyRow();                  // Explorer mode: nothing to dodge
                else if (ShouldSpawnSuddenRow(rowZ, speed, difficulty)) rowLength = SpawnSuddenRow(chunk, theme, rowZ, difficulty);
                else rowLength = SpawnRow(chunk, theme, rowZ, difficulty);
                float gap = PickGapMeters(speed, difficulty);
                nextRowZ += rowLength + gap;
                lastRowEndZ = rowZ + rowLength;

                // A line of coins along one of the lanes this row left open, up to a little before the next row
                PlaceCoinLine(chunk, theme, rowZ, rowZ + rowLength + gap - CoinEndGap);

                // A treasure that was asked for floats in this gap, if it is long enough
                TryPlaceTreasure(chunk, theme, rowZ + rowLength, gap);
            }
        }

        // Explorer mode: a "row" with nothing in it. Every lane stays open, so coins can go in any lane.
        private float SpawnEmptyRow()
        {
            for (int lane = 0; lane < previousOpenLanes.Length; lane++) previousOpenLanes[lane] = true;
            return 0f;
        }

        // Puts the waiting treasure in the gap after a row: a little after the row, in a lane with no oncoming
        // vehicle, and if possible not in the lane with the coin line (so it stands out)
        //   rowEndZ - where the row just built ends (world Z)
        //   gap     - the empty space after it (meters)
        private void TryPlaceTreasure(TrackChunk chunk, WorldTheme theme, float rowEndZ, float gap)
        {
            if (pendingTreasure == null || gap < TreasureMinGap) return;
            float z = rowEndZ + Mathf.Min(gap * 0.5f, TreasureMaxAfterRow);

            // Lanes with no oncoming vehicle at that spot, in random order
            FillFreeLanes(z);
            if (laneOrder.Count == 0) return; // every lane is busy: try the next gap
            int lane = laneOrder[0];
            if (lane == lastCoinLane && laneOrder.Count > 1) lane = laneOrder[1];

            lastTreasure = Treasure.Create(pendingTreasure, theme, new Vector3(StreetLayout.LaneToX(lane), Treasure.FloatHeight, z), chunk.transform);
            lastTreasureLane = lane;
            pendingTreasure = null;
        }

        // Gives a riding bike its ride: as far back as the free road behind its spot allows (never past the
        // row before), and clears any coins it would ride through
        private void SetUpRidingBike(Obstacle bike, int lane, float rowZ)
        {
            float ride = Mathf.Clamp(rowZ - lastRowEndZ - BikeRideMargin, 0f, MaxBikeRide);
            bike.gameObject.AddComponent<RidingBike>().Setup(ride);

            // A treasure in this lane would be ridden through: take it away (another one comes later)
            if (lane == lastTreasureLane && lastTreasure != null && lastTreasure.transform.position.z >= rowZ - ride - BikeRideMargin)
            {
                Destroy(lastTreasure.gameObject);
                lastTreasure = null;
            }

            if (lane != lastCoinLane) return;
            for (int i = lastCoinLine.Count - 1; i >= 0; i--)
            {
                Coin coin = lastCoinLine[i];
                if (coin != null && coin.transform.position.z >= rowZ - ride - BikeRideMargin) Destroy(coin.gameObject);
            }
        }

        // A line of coins along a bridge (bridges have no obstacles, only coins)
        public void PlaceBridgeCoins(TrackChunk chunk, WorldTheme theme, float fromZ, float toZ)
        {
            PlaceCoinLine(chunk, theme, fromZ, toZ);
        }

        // Lays a line of coins along one of the lanes the row just built left completely empty
        //   fromZ, toZ - where the line starts and ends (world Z)
        private void PlaceCoinLine(TrackChunk chunk, WorldTheme theme, float fromZ, float toZ)
        {
            lastCoinLine.Clear();
            lastCoinLane = -1;
            toZ = Mathf.Min(toZ, fromZ + MaxCoinLineLength);
            if (toZ - fromZ < CoinSpacing * 2f || random.NextDouble() > CoinLineChance) return; // too short, or no coins this time

            // Pick one of the open lanes at random
            int openCount = 0;
            foreach (bool open in previousOpenLanes) if (open) openCount++;
            if (openCount == 0) return;
            int pick = random.Next(openCount);
            int lane = -1;
            for (int i = 0; i < previousOpenLanes.Length; i++)
            {
                if (!previousOpenLanes[i]) continue;
                if (pick-- == 0) { lane = i; break; }
            }

            float x = StreetLayout.LaneToX(lane);
            for (float z = fromZ; z <= toZ; z += CoinSpacing)
            {
                lastCoinLine.Add(Coin.Create(theme, new Vector3(x, CoinHeight, z), chunk.transform));
            }
            lastCoinLane = lane;
        }

        // Lays an arc of coins over a jump obstacle, highest right above it
        private void PlaceCoinArc(TrackChunk chunk, WorldTheme theme, float x, float obstacleZ, float obstacleLength)
        {
            float startZ = obstacleZ - CoinArcReach;
            float endZ = obstacleZ + obstacleLength + CoinArcReach;
            for (int i = 0; i < CoinArcCount; i++)
            {
                float t = i / (float)(CoinArcCount - 1);                              // 0 at the start, 1 at the end
                float height = Mathf.Lerp(CoinHeight, CoinArcTop, Mathf.Sin(t * Mathf.PI)); // up and down again
                Coin.Create(theme, new Vector3(x, height, Mathf.Lerp(startZ, endZ, t)), chunk.transform);
            }
        }

        // Builds one row of obstacles at the given Z position and returns how long the row is
        private float SpawnRow(TrackChunk chunk, WorldTheme theme, float rowZ, float difficulty)
        {
            // Only lanes that are not reserved for an oncoming vehicle can be used
            FillFreeLanes(rowZ);

            // Fairness rule 1: always leave at least one free lane completely empty
            int maxBlocked = Mathf.Max(laneOrder.Count - MinOpenLanes, 0);
            int laneCount = Mathf.Min(PickBlockedLaneCount(difficulty), maxBlocked);

            // Fairness rule 1b: make sure the empty lane is easy to reach from the last empty lane
            KeepOpenLaneReachable(laneCount);

            // Create the obstacles (any action is fine, because a clear lane always exists)
            float rowLength = 0f;
            for (int i = 0; i < laneCount; i++)
            {
                ObstacleKind kind = PickKind(PickAction());
                Vector3 position = new Vector3(StreetLayout.LaneToX(laneOrder[i]), 0f, rowZ);
                Obstacle obstacle = ObstacleFactory.Create(kind, theme, position, chunk.transform, random);
                rowLength = Mathf.Max(rowLength, obstacle.Length);

                // A riding motorbike rides towards this spot from the free road behind it
                if (kind == ObstacleKind.RidingBike) SetUpRidingBike(obstacle, laneOrder[i], rowZ);

                // Sometimes an arc of coins over a jump obstacle: jump to collect them
                if (obstacle.Action == ObstacleAction.Jump && random.NextDouble() < CoinArcChance)
                {
                    PlaceCoinArc(chunk, theme, position.x, rowZ, obstacle.Length);
                }
            }

            RememberOpenLanes(laneCount);
            return rowLength;
        }

        // The first "blockedCount" lanes in laneOrder will be blocked and the rest stay empty.
        // If none of the empty lanes is next to (or the same as) a lane that was empty in the previous row,
        // this swaps a reachable lane into the empty part of the list.
        //   firstMovable - entries before this index are already placed and must not move
        // Returns false if no reachable empty lane could be arranged.
        private bool KeepOpenLaneReachable(int blockedCount, int firstMovable = 0)
        {
            if (blockedCount >= laneOrder.Count) return false; // nothing would stay empty

            // Is one of the lanes that will stay empty already reachable?
            for (int i = blockedCount; i < laneOrder.Count; i++)
            {
                if (IsReachable(laneOrder[i])) return true;
            }

            // No: find a reachable lane among the ones about to be blocked and swap it with an empty one
            for (int i = blockedCount - 1; i >= firstMovable; i--)
            {
                if (IsReachable(laneOrder[i]))
                {
                    (laneOrder[i], laneOrder[blockedCount]) = (laneOrder[blockedCount], laneOrder[i]);
                    return true;
                }
            }
            return false;
        }

        // True when the lane was empty in the previous row, or is right next to a lane that was
        // (one quick swipe away)
        private bool IsReachable(int lane)
        {
            int first = Mathf.Max(lane - 1, 0);
            int last = Mathf.Min(lane + 1, StreetLayout.LaneCount - 1);
            for (int other = first; other <= last; other++)
            {
                if (previousOpenLanes[other]) return true;
            }
            return false;
        }

        // Saves which lanes stayed completely empty in the row just built.
        // Blocked lanes are the first "blockedCount" entries of laneOrder; reserved (vehicle) lanes are not in laneOrder at all.
        private void RememberOpenLanes(int blockedCount)
        {
            for (int lane = 0; lane < previousOpenLanes.Length; lane++) previousOpenLanes[lane] = false;
            for (int i = blockedCount; i < laneOrder.Count; i++) previousOpenLanes[laneOrder[i]] = true;
        }

        // Decides whether the row at rowZ should be a sudden-obstacle row
        private bool ShouldSpawnSuddenRow(float rowZ, float speed, float difficulty)
        {
            if (!suddenObstaclesEnabled) return false;

            // Not too early in the run: let the player learn the normal obstacles first
            if (rowZ < runStartZ + suddenStartDistance) return false;

            // Keep sudden obstacles spread out in time, so warnings never pile up
            if (rowZ - lastSuddenZ < minSecondsBetweenSudden * speed) return false;

            float chance = Mathf.Lerp(suddenRowChance.x, suddenRowChance.y, difficulty) * suddenChanceMultiplier * ExploreSuddenScale;
            return random.NextDouble() < chance;
        }

        // Builds a row with one sudden obstacle and, sometimes, a normal jump/slide obstacle beside it.
        // Returns how long the row is.
        private float SpawnSuddenRow(TrackChunk chunk, WorldTheme theme, float rowZ, float difficulty)
        {
            FillFreeLanes(rowZ);

            // Fairness rule 1: the sudden obstacle needs a lane AND another lane must stay empty
            if (laneOrder.Count <= MinOpenLanes)
            {
                RememberOpenLanes(0);
                return 0f; // too many lanes are busy: leave this row empty
            }

            // An oncoming vehicle needs its whole lane clear ahead; allow only one on the road at a time
            ObstacleKind kind = PickSuddenKind();
            if (kind == ObstacleKind.OncomingVehicle && ReservedLaneCount(rowZ) > 0)
            {
                kind = ObstacleKind.PopUpBlocker;
            }

            // The sudden obstacle goes in the first free lane (the list is shuffled).
            // Fairness rule 1b: first make sure a lane that stays empty is easy to reach.
            KeepOpenLaneReachable(1);
            int suddenLane = laneOrder[0];
            Vector3 position = new Vector3(StreetLayout.LaneToX(suddenLane), 0f, rowZ);
            Obstacle sudden = SuddenObstacleFactory.Create(kind, theme, position, chunk.transform, suddenLane, activeTimings, random);
            float rowLength = sudden.Length;
            lastSuddenZ = rowZ;

            // Keep the vehicle's lane empty all the way to where it starts driving from
            if (kind == ObstacleKind.OncomingVehicle)
            {
                laneReservedUntil[suddenLane] = rowZ + activeTimings.VanTravelDistance + sudden.Length + VanClearanceMeters;
            }

            // Sometimes add one companion obstacle in another lane. It is always jump or slide,
            // and only when a third lane is still free, so one lane always stays completely empty.
            int blockedCount = 1;
            float companionChance = Mathf.Lerp(suddenCompanionChance.x, suddenCompanionChance.y, difficulty);
            // KeepOpenLaneReachable never moves laneOrder[0] here (the sudden obstacle is already there);
            // if it cannot keep an easy-to-reach lane empty, the companion is simply left out
            if (laneOrder.Count > 1 + MinOpenLanes && random.NextDouble() < companionChance
                && KeepOpenLaneReachable(2, 1))
            {
                blockedCount = 2;
                ObstacleAction action = random.NextDouble() < JumpInsteadOfSlideChance ? ObstacleAction.Jump : ObstacleAction.Slide;
                Vector3 companionPosition = new Vector3(StreetLayout.LaneToX(laneOrder[1]), 0f, rowZ);
                Obstacle companion = ObstacleFactory.Create(PickKind(action), theme, companionPosition, chunk.transform, random);
                rowLength = Mathf.Max(rowLength, companion.Length);
            }

            RememberOpenLanes(blockedCount);
            return rowLength;
        }

        // Picks a sudden obstacle using the weights from the inspector
        private ObstacleKind PickSuddenKind()
        {
            float total = vanWeight + popUpWeight + gateWeight;
            float roll = (float)random.NextDouble() * total;
            if (roll < vanWeight) return ObstacleKind.OncomingVehicle;
            if (roll < vanWeight + popUpWeight) return ObstacleKind.PopUpBlocker;
            return ObstacleKind.SwingGate;
        }

        // Fills laneOrder with the lanes that are free at rowZ (not reserved for a van), in random order
        private void FillFreeLanes(float rowZ)
        {
            laneOrder.Clear();
            for (int lane = 0; lane < StreetLayout.LaneCount; lane++)
            {
                if (rowZ > laneReservedUntil[lane]) laneOrder.Add(lane);
            }
            Shuffle(laneOrder);
        }

        // Counts the lanes that are reserved for an oncoming van at rowZ
        private int ReservedLaneCount(float rowZ)
        {
            int count = 0;
            for (int lane = 0; lane < StreetLayout.LaneCount; lane++)
            {
                if (rowZ <= laneReservedUntil[lane]) count++;
            }
            return count;
        }

        // Picks how many lanes the next row would like to block (1 or 2); 2-lane rows become more
        // common as speed rises. SpawnRow then makes sure at least one lane stays empty.
        private int PickBlockedLaneCount(float difficulty)
        {
            float chanceTwo = Mathf.Clamp01(Mathf.Lerp(twoLaneChance.x, twoLaneChance.y, difficulty) * multiLaneMultiplier * ExploreTwoLaneScale);
            return random.NextDouble() < chanceTwo ? 2 : 1;
        }

        // Picks jump, slide or dodge using the weights from the inspector
        private ObstacleAction PickAction()
        {
            float total = jumpWeight + slideWeight + dodgeWeight;
            float roll = (float)random.NextDouble() * total;
            if (roll < jumpWeight) return ObstacleAction.Jump;
            if (roll < jumpWeight + slideWeight) return ObstacleAction.Slide;
            return ObstacleAction.Dodge;
        }

        // Picks a random obstacle model that needs the given action
        private ObstacleKind PickKind(ObstacleAction action)
        {
            ObstacleKind[] options;
            switch (action)
            {
                case ObstacleAction.Jump: options = ObstacleFactory.JumpKinds; break;
                case ObstacleAction.Slide: options = ObstacleFactory.SlideKinds; break;
                default: options = ObstacleFactory.DodgeKinds; break;
            }
            return options[random.Next(options.Length)];
        }

        // Works out the empty space after a row, in meters.
        // The gap is planned in seconds and then turned into meters using the speed (fairness rule 2).
        private float PickGapMeters(float speed, float difficulty)
        {
            float averageSeconds = Mathf.Lerp(gapSecondsAtStart, gapSecondsAtMax, difficulty) * gapMultiplier * ExploreGapScale;
            float seconds = averageSeconds * (0.85f + (float)random.NextDouble() * 0.5f);

            // Sometimes give the player a longer breather
            if (random.NextDouble() < breatherChance + ExploreExtraBreather) seconds *= 2f;

            seconds = Mathf.Max(seconds, minimumGapSeconds);
            return seconds * speed;
        }

        // Puts the items of a list in random order (Fisher-Yates shuffle)
        private void Shuffle(List<int> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
