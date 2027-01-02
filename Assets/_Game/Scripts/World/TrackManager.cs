using System.Collections.Generic;
using InfiniteRoad.Core;
using InfiniteRoad.Journey;
using InfiniteRoad.Player;
using UnityEngine;

namespace InfiniteRoad.World
{
    // TrackManager makes the road infinite.
    // It keeps a fixed number of 30 m chunks in front of the runner and deletes chunks
    // once they are behind the camera. Each new chunk gets fresh random scenery and obstacles.
    // Where the journey reaches a city with a choice of roads, it builds the split (see ForkScenery):
    // a sign gantry, a divider in the middle lane and two roads turning away. The road ahead is only
    // built further once the runner has picked a road, so the new chunks belong to the chosen highway.
    // When a road is picked, the whole world turns smoothly (like a real turn) until the chosen branch
    // lies straight ahead. New chunks then carry on from the far end of that branch, out in the haze.
    // It also moves the whole world back towards the origin every few hundred meters,
    // so positions never get large enough to cause jitter (see WorldShift).
    public class TrackManager : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("All materials used to build the street.")]
        [SerializeField] private WorldTheme theme;

        // The street materials, for other world builders (the state showcase uses them)
        public WorldTheme Theme => theme;

        [Tooltip("The runner. Chunks are created and removed based on its position.")]
        [SerializeField] private Transform player;

        [Tooltip("Places obstacles in each new chunk.")]
        [SerializeField] private ObstacleSpawner obstacleSpawner;

        [Header("Chunks")]
        [Tooltip("Length of one road chunk in meters. Must be a multiple of 7.5 so lane dashes line up.")]
        [SerializeField] private float chunkLength = 30f;

        [Tooltip("How many chunks to keep built in front of the runner (view distance).")]
        [SerializeField] private int chunksAhead = 8;

        [Tooltip("How many chunks to keep behind the runner (so the camera never sees a gap).")]
        [SerializeField] private int chunksBehind = 2;

        [Header("Precision")]
        [Tooltip("When the runner passes this distance from the origin, the whole world is moved back.")]
        [SerializeField] private float originShiftDistance = 300f;

        [Tooltip("Random seed. 0 = a different street every run.")]
        [SerializeField] private int seed;

        // Chunks that currently exist, ordered from back to front
        private readonly List<TrackChunk> activeChunks = new List<TrackChunk>();

        // World Z position where the next chunk will start
        private float nextChunkZ;

        // How far into the run the next chunk starts, in game meters. Unlike nextChunkZ this is
        // never moved by world shifts, so it can be turned into real kilometres on the route.
        private float nextChunkRunDistance;

        // Re-used list of the boards for one chunk (avoids creating garbage for every chunk)
        private readonly List<RoadSign> signBuffer = new List<RoadSign>();

        // The boards planned for the chunk being built (the sign, and where it stands along the chunk)
        private readonly List<RoadSign> plannedSigns = new List<RoadSign>();
        private readonly List<float> plannedSignZ = new List<float>();

        // The same boards, plus those just past the chunk's end, as places the avenue trees keep clear of
        private readonly List<SignClearing> signClearings = new List<SignClearing>();

        // How far into the next chunk to look for boards: a tree near this chunk's end could hide one standing there
        private const float SignLookAhead = 12f;

        // Boards keep this far from the chunk's ends, and this far from each other on the same side (meters)
        private const float SignEdgeGap = 1f;
        private const float MinSignSpacing = 9f;

        // Where the electricity pole stands in every chunk (left side), and how far boards keep from it
        private const float PoleLocalZ = 15f;
        private const float PoleClearance = 3.5f;

        // How built-up the roadside is when there is no journey (editor preview screenshots).
        // 1 = a busy town, which matches the real start of every run: Nagpur city.
        private const float NoJourneySettlement = 1f;

        // ---------- Road splits ----------

        // The sign gantry stands this far before the split (game meters), so there is time to read it and pick a lane
        private const float GantryAheadMeters = 150f;

        // No obstacle rows this far before and after a split, so choosing a road is never spoiled by a crash
        private const float QuietBeforeSplit = 150f;
        private const float QuietAfterSplit = 45f;

        // The divider ends this far before the split
        private const float DividerGap = 0.4f;

        // At most this many chunks are built in one frame during a run (after a split many are needed at once)
        private const int MaxChunksPerFrame = 2;

        // After a continue, obstacles this far behind and ahead of the runner are removed (meters)
        private const float ReviveClearBehind = 4f;
        private const float ReviveClearAhead = 45f;

        // ---------- Bridges over real rivers ----------

        // A bridge over one of India's big rivers is 4 chunks long (120 m), over a smaller river 3 chunks (90 m):
        // long enough to look at the water, short enough to keep the run going
        private const int MajorBridgeChunks = 4;
        private const int MinorBridgeChunks = 3;

        // No bridge this close to a road split (game meters), nor in the first metres of a run
        private const float BridgeAwayFromSplit = 90f;
        private const float BridgeAfterStart = 60f;

        // Coins on a bridge start and end this far inside each chunk (meters)
        private const float BridgeCoinMargin = 3f;

        // ---------- Treasures ----------

        // The first treasure comes this far into a run, then one every this many game meters
        // (about once a minute of running): rare enough to stay special, and the speed rush does not take over the trip
        private const float FirstTreasureRun = 400f;
        private const float TreasureEveryMeters = 1100f;

        // No treasure this close before a river (game meters): its speed rush (about 200 m) would rush the runner
        // over the bridge, and the river's card and water sound would be over too quickly
        private const float TreasureRiverClearMeters = 400f;

        // Run distance where the next treasure is due
        private float nextTreasureRun;

        // ---------- Famous monuments ----------

        // A monument right beside the road stands this far from the road centre; one that is really some km
        // away stands further out and bigger, on the horizon (meters)
        private const float MonumentNearX = 60f;
        private const float MonumentFarX = 125f;
        private const float MonumentFarScale = 1.4f;

        // Monuments are turned this much towards the road, so the runner sees their front as they approach (degrees)
        private const float MonumentTurn = 45f;

        // The monument stands a little after its brown board (meters along the road)
        private const float MonumentAfterBoard = 12f;

        // Chunks this close to a monument (meters) keep the land on its side open (no big trees, hills or dunes)
        private const float MonumentClearMargin = 45f;

        // Re-used list of the boards near a chunk, to look for monuments
        private readonly List<RoadSign> monumentSigns = new List<RoadSign>();

        // ---------- Animals beside the road ----------

        // Chance that a chunk of open countryside has a group of animals in its fields
        private const float AnimalChance = 0.15f; // now and then: each state's animals still show up, but the road is not crowded with herds

        // Animals stand in the fields this far from the road centre (meters): close enough to see well,
        // clear of the road, the shoulder and the roadside trees
        private const float AnimalMinX = 10f;
        private const float AnimalMaxX = 13.5f;

        // The animals call out (and their card shows) when the runner is still this far before the group (meters),
        // so the player hears them while they are in front, in plain view - not after running past them
        private const float AnimalCallAheadMeters = 60f;

        // Animals are only placed where the roadside is mostly fields (settlement below this)
        private const float AnimalMaxSettlement = 0.3f;

        // How a group stands together (the spacing itself depends on the kind: Animals.GroupSpacing), and how far inside the chunk
        private const float AnimalGroupStepShare = 0.75f;   // along the road, each animal is this share of the spacing past the one before
        private const float AnimalGroupRowShare = 0.8f;     // the second row stands this share of the spacing further from the road
        private const float AnimalBabyScale = 0.62f;        // a young animal's size compared with the grown-ups
        private const float AnimalEdgeMargin = 4f;

        // Animals are drawn a little bigger than life, so children can see them well from the road
        private const float AnimalScale = 1.25f;

        // Raised when a group of animals comes into view just ahead of the runner (the animal's call plays and the
        // HUD shows a card about them, while the animals are still in front of the runner)
        public static event System.Action<AnimalKind> AnimalPassed;

        // Where animal groups stand (world Z) and their kind, until the runner passes them
        private readonly List<KeyValuePair<float, AnimalKind>> animalSightings = new List<KeyValuePair<float, AnimalKind>>();

        // Raised when the runner reaches the start of a bridge, with the river's name ("Narmada River")
        public static event System.Action<string> BridgeReached;

        private int bridgeChunksLeft;    // chunks of the bridge being built still to come (0 = no bridge)
        private int bridgeChunkTotal;    // how many chunks the bridge being built has
        private string bridgeRiver;      // the river it crosses

        // Where bridges start (world Z) and their river, until the runner gets there
        private readonly List<KeyValuePair<float, string>> bridgeStarts = new List<KeyValuePair<float, string>>();

        // The split scenery while a road is being chosen (null otherwise)
        private TrackChunk splitChunk;

        // The split the runner has already passed: kept (its chosen branch is the road now)
        // until the runner has run past the end of the branch
        private TrackChunk passedSplit;

        // While turning onto a new road, every chunk hangs under this object. Each frame it is placed so that
        // the point of the chosen (curved) branch where the runner is sits right under the runner, pointing
        // straight ahead: the runner follows the bend of the road exactly and never leaves their lane.
        // (null when not turning)
        private Transform turnPivot;

        // The turn in progress:
        private float turnSide;              // which branch: -1 left, +1 right
        private float turnStartRun;          // run distance where it started (used if there is no runner)
        private float turnSplitZ;            // world Z of the split point (where both branches start)
        private float turnYaw;               // the world's rotation at the end of the turn (degrees, around the up axis)
        private Vector3 turnFinalPosition;   // where the pivot ends up when the turn is over

        // Counts chunks, so each chunk gets a unique random seed
        private int chunkCounter;

        // The seed this run uses
        private int runSeed;

        // True once the first chunks have been built
        private bool initialized;

        // OnEnable runs when the object becomes active; start listening for world shifts
        private void OnEnable()
        {
            WorldShift.Shifted += OnWorldShifted;
        }

        // OnDisable runs when the object is turned off or destroyed; stop listening
        private void OnDisable()
        {
            WorldShift.Shifted -= OnWorldShifted;
        }

        // Start runs once before the first frame; build the starting stretch of road
        private void Start()
        {
            GenerateInitialTrack();

            // If the player picks another mode on the start screen, the obstacles already built
            // were planned for the old mode, so build the road again
            GameManager game = GameManager.Instance;
            if (game != null)
            {
                game.ModeChanged += OnModeChanged;
                game.StateChanged += OnStateChanged;
            }

            // A new starting city means a different first split: rebuild; a chosen road means: build on
            JourneyManager journey = JourneyManager.Instance;
            if (journey != null)
            {
                journey.StartCityChanged += OnStartCityChanged;
                journey.RoadChosen += OnRoadChosen;
            }
        }

        // OnDestroy: stop listening to the game manager
        private void OnDestroy()
        {
            GameManager game = GameManager.Instance;
            if (game != null)
            {
                game.ModeChanged -= OnModeChanged;
                game.StateChanged -= OnStateChanged;
            }
            JourneyManager journey = JourneyManager.Instance;
            if (journey != null)
            {
                journey.StartCityChanged -= OnStartCityChanged;
                journey.RoadChosen -= OnRoadChosen;
            }
        }

        // The player picked another starting city: the first split changed, so build the road again
        private void OnStartCityChanged(CityData city)
        {
            OnModeChanged(GameManager.Instance != null ? GameManager.Instance.Mode : DifficultyPrefs.SavedMode); // editor previews: the same (explore) mode as the game
        }

        // A road was picked at a split: turn smoothly onto the chosen branch
        //   side - -1 the left road, +1 the right road, 0 no split (the very first road of a run)
        private void OnRoadChosen(JourneyLeg leg, int side)
        {
            if (side == 0 || splitChunk == null)
            {
                // No split scenery to turn onto: the road simply carries on straight.
                // Only an unused split is thrown away. The split already passed is kept, because the runner
                // may still be on its branch: removing it would leave the runner running beside the road.
                if (splitChunk != null) Destroy(splitChunk.gameObject);
                splitChunk = null;
                return;
            }
            StartTurn(side);
        }

        // Starts the turn onto the chosen branch of the split.
        // All chunks are put under a pivot at the split point; UpdateTurn then rotates the pivot a little
        // every frame until the chosen branch points straight ahead (+Z) like the rest of the road.
        private void StartTurn(int side)
        {
            FinishTurn(); // a turn still running (should never happen): end it first

            float pivotZ = splitChunk.transform.position.z;
            turnPivot = new GameObject("Road turn").transform;
            turnPivot.SetParent(transform, false);
            turnPivot.position = new Vector3(0f, 0f, pivotZ);

            foreach (TrackChunk chunk in activeChunks) chunk.transform.SetParent(turnPivot, true);
            splitChunk.transform.SetParent(turnPivot, true);

            // The split is now the road being run on: keep it until the runner is past it
            if (passedSplit != null) Destroy(passedSplit.gameObject);
            passedSplit = splitChunk;
            splitChunk = null;
            ForkScenery.RemoveUnusedBranch(passedSplit, side); // only the chosen road stays (no stray white lines)

            // The chosen branch bends away to side * BranchAngle; turning the world the other way straightens it
            turnSide = side;
            turnSplitZ = pivotZ;
            turnYaw = -side * ForkScenery.BranchAngle;
            GameManager game = GameManager.Instance;
            turnStartRun = game != null ? game.Distance : 0f;

            // Where the pivot will be when the bend is over (worked out now, so chunks built during the turn
            // can be put exactly where they belong): the end of the bend lies CurveLength ahead of the split
            ForkScenery.BranchFrame(side, ForkScenery.CurveLength, out Vector3 bendEnd, out float bendHeading);
            turnFinalPosition = new Vector3(0f, 0f, pivotZ + ForkScenery.CurveLength) - Quaternion.Euler(0f, turnYaw, 0f) * bendEnd;

            // The chosen branch is the road for its whole length; the next chunk starts where it ends
            nextChunkZ = pivotZ + ForkScenery.BranchLength;
            nextChunkRunDistance += ForkScenery.BranchLength;

            // No obstacles on the branch, nor right after it joins the normal road
            obstacleSpawner.SkipTo(nextChunkZ + QuietAfterSplit);
        }

        // Moves the world so the runner follows the chosen branch's bend: the point of the branch the runner
        // has reached is placed under the runner, and the world is turned so the road there points straight ahead
        private void UpdateTurn()
        {
            float runnerZ = RunnerZ();
            float along = Mathf.Max(0f, runnerZ - turnSplitZ); // distance run along the branch since the split
            if (along >= ForkScenery.CurveLength)
            {
                FinishTurn(); // the bend is over: the road is straight from here
                return;
            }

            ForkScenery.BranchFrame(turnSide, along, out Vector3 roadPoint, out float roadHeading);
            Quaternion turn = Quaternion.Euler(0f, -roadHeading, 0f);
            turnPivot.SetPositionAndRotation(new Vector3(0f, 0f, runnerZ) - turn * roadPoint, turn);
        }

        // The runner's Z position (or, without a runner, where the run distance says it is)
        private float RunnerZ()
        {
            PlayerController runner = PlayerController.Current;
            if (runner != null) return runner.transform.position.z;
            GameManager game = GameManager.Instance;
            return turnSplitZ + (game != null ? game.Distance - turnStartRun : ForkScenery.CurveLength);
        }

        // Ends the turn: the chunks go back under the track manager, keeping where they now are
        private void FinishTurn()
        {
            if (turnPivot == null) return;
            turnPivot.SetPositionAndRotation(turnFinalPosition, Quaternion.Euler(0f, turnYaw, 0f)); // exactly the end of the turn
            foreach (TrackChunk chunk in activeChunks) chunk.transform.SetParent(transform, true);
            if (passedSplit != null) passedSplit.transform.SetParent(transform, true);
            Destroy(turnPivot.gameObject);
            turnPivot = null;
        }

        // A chunk built during a turn: hang it under the turning pivot so that, when the turn ends,
        // it lies straight along +Z exactly where it was built (it turns into place with the branch)
        private void AttachToTurn(Transform chunk)
        {
            Quaternion undoFinalTurn = Quaternion.Inverse(Quaternion.Euler(0f, turnYaw, 0f));
            Vector3 offset = chunk.position - turnFinalPosition; // relative to where the pivot will finally be
            chunk.SetParent(turnPivot, false);
            chunk.localPosition = undoFinalTurn * offset;
            chunk.localRotation = undoFinalTurn;
        }

        // Removes the split scenery (if any), and any turn in progress
        private void RemoveSplit()
        {
            if (turnPivot != null)
            {
                // The chunks under the pivot are destroyed with it unless they are moved out first
                foreach (TrackChunk chunk in activeChunks) chunk.transform.SetParent(transform, true);
                Destroy(turnPivot.gameObject);
                turnPivot = null;
            }
            if (splitChunk != null) Destroy(splitChunk.gameObject);
            if (passedSplit != null) Destroy(passedSplit.gameObject);
            splitChunk = null;
            passedSplit = null;
        }

        // The game continues after a crash (the player chose to continue): clear the obstacles around the runner
        private void OnStateChanged(GameState oldState, GameState newState)
        {
            if (oldState != GameState.GameOver || newState != GameState.Running) return;
            float fromZ = PlayerZ() - ReviveClearBehind;
            float toZ = PlayerZ() + ReviveClearAhead;
            foreach (TrackChunk chunk in activeChunks)
            {
                foreach (Obstacle obstacle in chunk.GetComponentsInChildren<Obstacle>())
                {
                    float z = obstacle.transform.position.z;
                    if (z >= fromZ && z <= toZ) Destroy(obstacle.gameObject);
                }
            }
        }

        // The difficulty mode changed before the run: throw the road away and build it again
        private void OnModeChanged(DifficultyMode mode)
        {
            foreach (TrackChunk chunk in activeChunks)
            {
                if (chunk != null) Destroy(chunk.gameObject);
            }
            activeChunks.Clear();
            RemoveSplit();
            chunkCounter = 0;
            initialized = false;
            GenerateInitialTrack();
        }

        // Builds the first chunks. Public so the editor can also show a preview of the street.
        public void GenerateInitialTrack()
        {
            if (initialized) return;
            initialized = true;

            runSeed = seed != 0 ? seed : System.Environment.TickCount;

            // Start a couple of chunks behind the runner, so the start screen has a street behind it too
            nextChunkZ = PlayerZ() - chunkLength * chunksBehind;
            nextChunkRunDistance = -chunkLength * chunksBehind; // the runner starts the run at distance 0
            bridgeChunksLeft = 0;
            bridgeStarts.Clear();
            animalSightings.Clear();
            nextTreasureRun = FirstTreasureRun;
            GameManager game = GameManager.Instance;
            obstacleSpawner.Initialize(runSeed, PlayerZ(), game != null ? game.Profile : null);
            FillAhead(int.MaxValue); // the whole view at once (the start screen is showing)
        }

        // Update runs once per frame
        private void Update()
        {
            if (!initialized) return;
            if (turnPivot != null) UpdateTurn();
            FillAhead(MaxChunksPerFrame);
            CheckBridgesReached();
            CheckAnimalsPassed();
            RemoveBehind();
            if (turnPivot == null) CheckOriginShift(); // never shift the world in the middle of a turn
        }

        // Builds new chunks until the road reaches far enough ahead of the runner.
        // At a split where a road must still be chosen, it stops and shows the split instead.
        //   maxChunks - the most chunks to build now (spreads the work over frames during a run)
        private void FillAhead(int maxChunks)
        {
            float buildUntil = PlayerZ() + chunkLength * chunksAhead;
            int built = 0;
            while (nextChunkZ < buildUntil && built < maxChunks)
            {
                if (SplitReached())
                {
                    BuildSplit();
                    return;
                }
                SpawnChunk();
                built++;
            }
        }

        // True when the next chunk would start at (or past) a split whose road is not chosen yet
        private bool SplitReached()
        {
            JourneyManager journey = JourneyManager.Instance;
            return journey != null && journey.ForkPending && nextChunkRunDistance >= journey.ForkRun - 0.01f;
        }

        // Shows the split (two roads turning away) where the road ends for now; only once per split
        private void BuildSplit()
        {
            if (splitChunk != null) return;
            GameObject splitObject = new GameObject("Road split");
            splitObject.transform.SetParent(transform, false);
            splitObject.transform.position = new Vector3(0f, 0f, nextChunkZ);
            splitChunk = splitObject.AddComponent<TrackChunk>();
            ForkScenery.BuildSplit(splitChunk, theme, new System.Random(runSeed + chunkCounter));
        }

        // Turns a run distance into a world Z position (using the next chunk as the reference point)
        private float RunToZ(float run)
        {
            return nextChunkZ + (run - nextChunkRunDistance);
        }

        // Adds the split's sign gantry and middle-lane divider to the chunks just before a split,
        // and keeps obstacle rows away from it
        private void PrepareForSplit(TrackChunk chunk, float chunkStartDistance)
        {
            JourneyManager journey = JourneyManager.Instance;
            if (journey == null || !journey.ForkPending) return;

            float forkRun = journey.ForkRun;
            obstacleSpawner.SetQuietZone(RunToZ(forkRun - QuietBeforeSplit), RunToZ(forkRun + QuietAfterSplit));

            float chunkEndDistance = chunkStartDistance + chunkLength;
            float gantryRun = forkRun - GantryAheadMeters;
            if (gantryRun >= chunkStartDistance && gantryRun < chunkEndDistance)
            {
                ForkScenery.CreateGantry(chunk.transform, theme, gantryRun - chunkStartDistance,
                    "← " + JourneyManager.ChoiceNames(journey.LeftChoices).ToUpperInvariant(), GantrySubtitle(journey.LeftChoices),
                    JourneyManager.ChoiceNames(journey.RightChoices).ToUpperInvariant() + " →", GantrySubtitle(journey.RightChoices),
                    chunk.OwnedMeshes);
            }

            // The divider closes the middle lane right at the end of the last chunk before the split
            if (Mathf.Abs(chunkEndDistance - forkRun) < 0.5f)
            {
                ForkScenery.CreateDivider(chunk.transform, theme, chunkLength - DividerGap - 1.3f, chunk.OwnedMeshes);
            }
        }

        // The small line under a side of the split gantry: "NH44  ·  340 km" for one road,
        // "2 ROADS  ·  SPLIT AHEAD" when that side leads to another split
        private static string GantrySubtitle(IReadOnlyList<JourneyLeg> choices)
        {
            if (choices.Count != 1) return choices.Count + " ROADS  ·  SPLIT AHEAD";
            return choices[0].Highway + "  ·  " + choices[0].TotalKm.ToString("N0") + " km";
        }

        // Creates one new chunk at the end of the road
        private void SpawnChunk()
        {
            GameObject chunkObject = new GameObject("Chunk " + chunkCounter);
            chunkObject.transform.SetParent(transform, false);
            chunkObject.transform.position = new Vector3(0f, 0f, nextChunkZ);

            TrackChunk chunk = chunkObject.AddComponent<TrackChunk>();

            // Where the road crosses a real river, this chunk (and the next one or two) is a bridge
            if (bridgeChunksLeft == 0) TryStartBridge();
            if (bridgeChunksLeft > 0)
            {
                BuildBridgeChunk(chunk);
                FinishChunk(chunk);
                return;
            }

            // How far into the run this chunk's middle is, in game meters (negative = behind the start line)
            float chunkMiddleDistance = nextChunkRunDistance + chunkLength * 0.5f;
            // Boards are planned first, so the scenery can leave out the tree that would stand in front of each
            PlanRoadSigns(nextChunkRunDistance);
            HighwayBuilder.SnowyLand = SnowyAt(chunkMiddleDistance); // Jammu and Kashmir and Ladakh: snow and ice
            chunk.Build(theme, chunkLength, runSeed + chunkCounter * 7919, // 7919 is a prime number: seeds don't repeat in patterns
                SettlementAt(chunkMiddleDistance), RegionAt(chunkMiddleDistance), MonumentSideNear(nextChunkRunDistance), signClearings);
            PlaceRoadSigns(chunk);
            PrepareForSplit(chunk, nextChunkRunDistance);
            PlaceAnimals(chunk, chunkMiddleDistance);

            // Plan obstacle gaps for the speed the runner will have when reaching this chunk
            GameManager game = GameManager.Instance;
            float speed = game != null ? Mathf.Max(game.CurrentSpeed, game.StartSpeed) : 11f;
            float difficulty = game != null ? game.Difficulty : 0f;
            RequestTreasureIfDue(chunkMiddleDistance);
            obstacleSpawner.Populate(chunk, theme, speed, difficulty);
            FinishChunk(chunk);
        }

        // When a treasure is due, asks the spawner to place the treasure of the state this chunk is in
        private void RequestTreasureIfDue(float run)
        {
            JourneyManager journey = JourneyManager.Instance;
            if (journey == null || run < nextTreasureRun || obstacleSpawner.TreasurePending) return;
            // A river is coming up: wait until it is behind (the next chunks ask again)
            if (journey.RiverCrossingBetween(run, run + TreasureRiverClearMeters, out _, out _)) return;
            nextTreasureRun = run + TreasureEveryMeters;
            TreasureInfo treasure = Treasures.ForState(journey.StateAtRun(run));
            if (treasure != null) obstacleSpawner.RequestTreasure(treasure);
        }

        // The last steps for every new chunk: join a turn in progress, and move the road's end forward
        private void FinishChunk(TrackChunk chunk)
        {
            if (turnPivot != null) AttachToTurn(chunk.transform); // built while turning onto a new road

            activeChunks.Add(chunk);
            nextChunkZ += chunkLength;
            nextChunkRunDistance += chunkLength;
            chunkCounter++;
        }

        // Deletes chunks that are far enough behind the runner
        private void RemoveBehind()
        {
            float removeBefore = PlayerZ() - chunkLength * chunksBehind;
            while (activeChunks.Count > 0 && activeChunks[0].EndZ < removeBefore)
            {
                Destroy(activeChunks[0].gameObject);
                activeChunks.RemoveAt(0);
            }

            // The split already passed goes once the runner is past the end of its branch
            if (turnPivot == null && passedSplit != null && passedSplit.EndZ < removeBefore)
            {
                Destroy(passedSplit.gameObject);
                passedSplit = null;
            }
        }

        // Moves the whole world back when the runner has gone too far from the origin
        private void CheckOriginShift()
        {
            if (PlayerZ() > originShiftDistance)
            {
                WorldShift.Shift(new Vector3(0f, 0f, -originShiftDistance));
            }
        }

        // Starts a bridge if the road crosses a river in the next chunk (not near a split or the start line)
        private void TryStartBridge()
        {
            JourneyManager journey = JourneyManager.Instance;
            float chunkStart = nextChunkRunDistance;
            if (journey == null || splitChunk != null || chunkStart < BridgeAfterStart) return;
            if (!journey.RiverCrossingBetween(chunkStart, chunkStart + chunkLength, out string river, out bool major)) return;

            int chunks = major ? MajorBridgeChunks : MinorBridgeChunks;
            float bridgeEnd = chunkStart + chunks * chunkLength;
            if (journey.ForkPending && journey.ForkRun > chunkStart - BridgeAwayFromSplit && journey.ForkRun < bridgeEnd + BridgeAwayFromSplit)
            {
                return; // too close to a road split: this river has no bridge scene
            }

            bridgeChunksLeft = chunks;
            bridgeChunkTotal = chunks;
            bridgeRiver = river;
            bridgeStarts.Add(new KeyValuePair<float, string>(nextChunkZ, river));

            // No obstacles on the bridge, nor right after it
            obstacleSpawner.SkipTo(nextChunkZ + chunks * chunkLength + BridgeCoinMargin * 3f);
        }

        // Builds the next chunk of the bridge in progress, with a line of coins along it
        private void BuildBridgeChunk(TrackChunk chunk)
        {
            int index = bridgeChunkTotal - bridgeChunksLeft;
            BridgePart part = index == 0 ? BridgePart.Start : bridgeChunksLeft == 1 ? BridgePart.End : BridgePart.Middle;
            chunk.BuildBridge(theme, chunkLength, runSeed + chunkCounter * 7919, part, index == 0 ? bridgeRiver : null, bridgeChunkTotal);
            obstacleSpawner.PlaceBridgeCoins(chunk, theme, nextChunkZ + BridgeCoinMargin, nextChunkZ + chunkLength - BridgeCoinMargin);
            bridgeChunksLeft--;
        }

        // Tells the game when the runner reaches the start of a bridge (the HUD shows the river's name)
        private void CheckBridgesReached()
        {
            float runnerZ = PlayerZ();
            while (bridgeStarts.Count > 0 && bridgeStarts[0].Key <= runnerZ)
            {
                string river = bridgeStarts[0].Value;
                bridgeStarts.RemoveAt(0);
                BridgeReached?.Invoke(river);
            }
        }

        // Sometimes puts a small group of animals in the fields of this chunk: the kind depends on the region
        // (camels in the desert, elephants in the south, deer in the forests ...). Never in towns, never on the
        // side of a famous monument, and not at a road split.
        private void PlaceAnimals(TrackChunk chunk, float chunkMiddleRun)
        {
            if (SettlementAt(chunkMiddleRun) > AnimalMaxSettlement) return;
            JourneyManager journey = JourneyManager.Instance;
            if (journey != null && journey.ForkPending && Mathf.Abs(journey.ForkRun - chunkMiddleRun) < chunkLength * 2f) return;

            System.Random random = new System.Random(runSeed + chunkCounter * 104729 + 17); // its own numbers, so the scenery does not change
            if (random.NextDouble() > AnimalChance) return;

            // A side without a monument (the monument's land stays open)
            float monumentSide = MonumentSideNear(nextChunkRunDistance);
            float side = random.NextDouble() < 0.5 ? -1f : 1f;
            if (side == monumentSide) side = -side;

            AnimalKind kind = Animals.PickForPlace(RegionAt(chunkMiddleRun), journey != null ? journey.StateAtRun(chunkMiddleRun) : null, random); // rhinos in Assam
            Vector2Int groupSize = Animals.GroupSize(kind);
            int count = random.Next(groupSize.x, groupSize.y + 1);

            // A close little herd in two staggered rows (one near the road, one a step further out),
            // all facing roughly the same way, so it reads clearly as a group
            float spacing = Animals.GroupSpacing(kind) * AnimalScale;
            float stepZ = spacing * AnimalGroupStepShare;
            float groupLength = stepZ * (count - 1);
            float firstZ = (float)(AnimalEdgeMargin + random.NextDouble() * Mathf.Max(0f, chunkLength - AnimalEdgeMargin * 2f - groupLength));
            float baseX = side * (float)(AnimalMinX + random.NextDouble() * (AnimalMaxX - AnimalMinX));
            float herdYaw = (float)(random.NextDouble() * 360f);
            int babyIndex = count >= 3 ? random.Next(1, count) : -1; // bigger groups have one young animal
            for (int i = 0; i < count; i++)
            {
                float rowOffset = i % 2 == 0 ? 0f : spacing * AnimalGroupRowShare;
                Vector3 position = new Vector3(baseX + side * (rowOffset + (float)(random.NextDouble() * 0.6f)), FieldGroundY,
                    firstZ + i * stepZ + (float)(random.NextDouble() * 0.6f - 0.3f));
                // Peacocks turn their fanned tail towards the road; the others face about the same way, like a herd
                float yaw = kind == AnimalKind.Peacock
                    ? -side * 90f + (float)(random.NextDouble() * 30f - 15f)
                    : herdYaw + (float)(random.NextDouble() * 50f - 25f);
                float scale = AnimalScale * (i == babyIndex ? AnimalBabyScale : (float)(0.9 + random.NextDouble() * 0.15));
                AnimalBuilder.Create(chunk.transform, theme, kind, position, yaw, scale);
            }
            animalSightings.Add(new KeyValuePair<float, AnimalKind>(nextChunkZ + firstZ, kind));
        }

        // Tells the game when a group of animals is just ahead of the runner (AnimalCallAheadMeters before the first animal)
        private void CheckAnimalsPassed()
        {
            float runnerZ = PlayerZ();
            while (animalSightings.Count > 0 && animalSightings[0].Key - AnimalCallAheadMeters <= runnerZ)
            {
                AnimalKind kind = animalSightings[0].Value;
                animalSightings.RemoveAt(0);
                AnimalPassed?.Invoke(kind);
            }
        }

        // Called by WorldShift: move every chunk and the planning bookmarks by the same amount
        private void OnWorldShifted(Vector3 offset)
        {
            for (int i = 0; i < animalSightings.Count; i++)
            {
                animalSightings[i] = new KeyValuePair<float, AnimalKind>(animalSightings[i].Key + offset.z, animalSightings[i].Value);
            }
            for (int i = 0; i < bridgeStarts.Count; i++)
            {
                bridgeStarts[i] = new KeyValuePair<float, string>(bridgeStarts[i].Key + offset.z, bridgeStarts[i].Value);
            }
            // Chunks hanging under a turn pivot move with the pivot, so only move the others
            foreach (TrackChunk chunk in activeChunks)
            {
                if (chunk.transform.parent == transform) chunk.transform.position += offset;
            }
            if (turnPivot != null)
            {
                turnPivot.position += offset;
                turnSplitZ += offset.z;
                turnFinalPosition += offset;
            }
            if (splitChunk != null && splitChunk.transform.parent == transform) splitChunk.transform.position += offset;
            if (passedSplit != null && passedSplit.transform.parent == transform) passedSplit.transform.position += offset;
            nextChunkZ += offset.z;
            obstacleSpawner.Shift(offset.z);
        }

        // How built-up the roadside is at a distance into the run (0 = fields, 1 = town).
        // The journey knows where the real towns are; without it (editor preview) a quiet village look is used.
        private float SettlementAt(float runDistance)
        {
            // Editor screenshots can ask for open countryside (0) or town (1) everywhere
            if (PreviewSettlementOverride.HasValue) return PreviewSettlementOverride.Value;
            JourneyManager journey = JourneyManager.Instance;
            if (journey == null) return NoJourneySettlement;
            return journey.SettlementAtRun(runDistance);
        }

        // Puts up the roadside boards (towns, famous places, distances) that stand along this chunk's stretch of road
        // Works out which roadside boards the chunk starting at chunkStartDistance gets, and where each one stands.
        // Fills plannedSigns / plannedSignZ (used by PlaceRoadSigns) and signClearings (used by the tree avenue).
        private void PlanRoadSigns(float chunkStartDistance)
        {
            plannedSigns.Clear();
            plannedSignZ.Clear();
            signClearings.Clear();
            JourneyManager journey = JourneyManager.Instance;
            if (journey == null) return; // no journey (editor previews): no boards

            journey.SignsBetweenRun(chunkStartDistance, chunkStartDistance + chunkLength, signBuffer);

            float lastLeftZ = float.NegativeInfinity, lastRightZ = float.NegativeInfinity;
            foreach (RoadSign sign in signBuffer)
            {
                float localZ = Mathf.Clamp(sign.run - chunkStartDistance, SignEdgeGap, chunkLength - SignEdgeGap);

                // Two boards on the same side must not overlap: move the second one further along
                float lastZ = sign.rightSide ? lastRightZ : lastLeftZ;
                if (localZ - lastZ < MinSignSpacing) localZ = lastZ + MinSignSpacing;

                // Keep clear of the electricity pole on the left side
                if (!sign.rightSide && Mathf.Abs(localZ - PoleLocalZ) < PoleClearance) localZ = PoleLocalZ + PoleClearance;
                if (localZ > chunkLength - SignEdgeGap) continue; // no room left in this chunk: skip it

                plannedSigns.Add(sign);
                plannedSignZ.Add(localZ);
                signClearings.Add(new SignClearing(sign.rightSide ? 1f : -1f, localZ));
                if (sign.rightSide) lastRightZ = localZ;
                else lastLeftZ = localZ;
            }

            // Boards near the start of the next chunk: a tree at the end of this chunk could stand in front of them.
            // Their exact spot is worked out with the next chunk; the run distance is close enough here.
            journey.SignsBetweenRun(chunkStartDistance + chunkLength, chunkStartDistance + chunkLength + SignLookAhead, signBuffer);
            foreach (RoadSign sign in signBuffer)
            {
                signClearings.Add(new SignClearing(sign.rightSide ? 1f : -1f, sign.run - chunkStartDistance));
            }
        }

        // Puts up the boards planned by PlanRoadSigns on a chunk that has just been built
        private void PlaceRoadSigns(TrackChunk chunk)
        {
            for (int i = 0; i < plannedSigns.Count; i++)
            {
                RoadsideSigns.Create(chunk.transform, theme, plannedSigns[i], plannedSignZ[i]);
                if (plannedSigns[i].kind == RoadSignKind.Landmark) TryPlaceMonument(chunk, plannedSigns[i], plannedSignZ[i]);
            }
        }

        // The kind of countryside at a run distance: from the state the road is in there
        private static ScenicRegion RegionAt(float run)
        {
            JourneyManager journey = JourneyManager.Instance;
            if (journey == null) return ScenicRegions.ForState(null);
            Vector2 place = journey.MapPositionAtRun(run); // some parts of a state look different (the Darjeeling hills)
            return ScenicRegions.ForPlace(journey.StateAtRun(run), place.x, place.y);
        }

        // True where the land is snowy (Jammu and Kashmir and Ladakh), from the state the road is in there
        private static bool SnowyAt(float run)
        {
            JourneyManager journey = JourneyManager.Instance;
            return ScenicRegions.IsSnowy(journey != null ? journey.StateAtRun(run) : null);
        }

        // The side (-1 left, +1 right) of a famous monument standing near the chunk that starts at a run distance; 0 = none
        private float MonumentSideNear(float chunkStartRun)
        {
            JourneyManager journey = JourneyManager.Instance;
            if (journey == null) return 0f;
            journey.SignsBetweenRun(chunkStartRun - MonumentClearMargin, chunkStartRun + chunkLength + MonumentClearMargin, monumentSigns);
            foreach (RoadSign sign in monumentSigns)
            {
                if (sign.kind != RoadSignKind.Landmark) continue;
                FamousPlace place = FamousPlaces.Find(sign.title);
                if (place != null && place.HasModel) return sign.rightSide ? 1f : -1f;
            }
            return 0f;
        }

        // Puts the 3D monument of a famous place beside the road, a little after its brown board
        //   localZ - where the board stands in the chunk
        private void TryPlaceMonument(TrackChunk chunk, RoadSign sign, float localZ)
        {
            FamousPlace place = FamousPlaces.Find(sign.title);
            if (place == null || !place.HasModel) return;

            float side = sign.rightSide ? 1f : -1f;
            bool farAway = sign.offKm > 0f; // the place is really some km off the road: show it on the horizon
            Vector3 position = new Vector3(side * (farAway ? MonumentFarX : MonumentNearX), FieldGroundY, localZ + MonumentAfterBoard);
            LandmarkBuilder.Create(chunk.transform, theme, place, position, side * MonumentTurn, farAway ? MonumentFarScale : 1f);
        }

        // Height of the fields beside the road, where monuments stand (just below the road surface)
        private const float FieldGroundY = -0.12f;

        // Editor screenshots only: when set, every chunk uses this settlement amount (0 = fields, 1 = town) instead of the journey's
        public static float? PreviewSettlementOverride;

        // Editor screenshots only: throws the chunks away and builds them again (after changing the countryside)
        public void RebuildChunksForPreview()
        {
            foreach (TrackChunk chunk in activeChunks)
            {
                if (chunk != null) DestroyImmediate(chunk.gameObject);
            }
            activeChunks.Clear();
            chunkCounter = 0;
            initialized = false;
            GenerateInitialTrack();
        }

        // The runner's current forward position
        private float PlayerZ()
        {
            return player != null ? player.position.z : 0f;
        }
    }
}
