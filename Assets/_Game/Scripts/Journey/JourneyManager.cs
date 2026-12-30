using System;
using System.Collections.Generic;
using InfiniteRoad.Core;
using InfiniteRoad.Player;
using UnityEngine;

namespace InfiniteRoad.Journey
{
    // JourneyManager turns the meters the runner covers into an endless trip across India.
    //  - The player picks a starting city on the start screen (Ahmedabad, Delhi, Mumbai ...); it is remembered.
    //  - The run starts in that city. A short way out of town the road splits in two: the lane the runner
    //    is in when passing the split decides which highway the trip follows ("left to Jaipur, right to Mumbai").
    //  - Every game meter counts as a slice of a real kilometre (see metersPerKm).
    //  - Each highway between two cities is one "leg" (see JourneyLeg). When the runner reaches the city
    //    at the end of a leg, the road splits again with two new highways to choose from - and so on, forever.
    //    If a city has only one other road, the trip simply carries on along it.
    //  - A city with three or more other roads (Agra: Jaipur, Jhansi, Lucknow) gets splits one after another:
    //    first "JAIPUR" or "JHANSI / LUCKNOW", and if the group was taken, a second split a little further
    //    on between Jhansi and Lucknow. So every road out of a city can be chosen.
    //  - When the runner passes a town it tells the UI ("Welcome to Jhansi"), with a special note for a new state.
    //  - The furthest km is saved for every starting city and difficulty mode.
    //  - It knows the real shape of each highway (RouteGeometry) for the road's turns and the mini-map,
    //    and which roadside boards (towns, famous places, distances) stand along each stretch of road.
    [DefaultExecutionOrder(-90)] // right after the GameManager, before the UI reads the values
    public class JourneyManager : MonoBehaviour
    {
        // The one JourneyManager in the scene
        public static JourneyManager Instance { get; private set; }

        [Tooltip("Game meters the runner must cover for one real kilometre. " +
                 "13 means: a new town about every 30 s, a new big city every few minutes on Normal.")]
        [SerializeField] private float metersPerKm = 13f;

        [Tooltip("Run distance (game meters) of the first road split, just outside the starting city.")]
        [SerializeField] private float startForkMeters = 240f;

        [Tooltip("Road splits are placed on a multiple of this many meters. Must equal the TrackManager's chunk length.")]
        [SerializeField] private float forkAlignMeters = 30f;

        // Read-only access to the scale, so the road builder can turn game meters into real km
        public float MetersPerKm => metersPerKm;

        // How far (in real km) the houses of a place reach along the road on each side of it.
        // Big cities spread much further than villages and small towns.
        private const float TownRadiusKm = 3f;
        private const float CityRadiusKm = 7f;

        // How built-up the centre of a small town is (1 = shops on both sides; cities are always 1)
        private const float TownPeakDensity = 0.8f;

        // The road's heading this many km before a junction counts as "the direction the runner arrives from"
        private const float ArrivalHeadingKm = 15f;

        // Game meters from one split to the next one when a side with several roads was taken.
        // The branch of the first split is 210 m long (ForkScenery.BranchLength) and the next split's sign
        // gantry stands 150 m before that split (TrackManager.GantryAheadMeters): 360 m is the least that fits.
        private const float FollowUpSplitMeters = 360f;

        // Run distance of the last junction reached (where the current leg was chosen); the next split
        // is planned at least FollowUpSplitMeters after it
        private float lastSplitRun;

        // Saved choice of starting city, and the prefixes of the saved best km and place
        private const string StartCityKey = "InfiniteWorld.StartCity";
        // (the old bests, one per starting city and mode, are only read once to fill in the overall best)
        private const string BestKmKeyPrefix = "InfiniteWorld.BestKm.";
        private const string BestPlaceKeyPrefix = "InfiniteWorld.BestPlace.";

        // The one overall best trip: its km, the place reached, and the city it started from
        private const string OverallBestKmKey = "InfiniteWorld.Best.Km";
        private const string OverallBestPlaceKey = "InfiniteWorld.Best.Place";
        private const string OverallBestFromKey = "InfiniteWorld.Best.From";

        // The city used the very first time: Zero Mile, the centre of India
        private const string DefaultStartCityId = "nagpur";

        // The id of the starting city picked last time (also readable without a JourneyManager, e.g. in editor previews)
        public static string SavedStartCityId => PlayerPrefs.GetString(StartCityKey, DefaultStartCityId);

        // ---------- Read-only information for the UI and the road builder ----------

        // The road network (null when the network file could not be loaded)
        public NetworkDatabase Database { get; private set; }

        // True when journey features can be used
        public bool HasNetwork => Database != null && StartCity != null;

        // The city this run starts in
        public CityData StartCity { get; private set; }

        // The highway being run now (null until the first road is chosen, just outside the start city)
        public JourneyLeg CurrentLeg { get; private set; }

        // Every leg of this run so far, in order (the last one is CurrentLeg)
        public IReadOnlyList<JourneyLeg> Legs => legs;
        private readonly List<JourneyLeg> legs = new List<JourneyLeg>();

        // The road offered on each side of the next split (both null when no choice is waiting).
        // When a side leads to several roads (another split follows), this is the first of them.
        public JourneyLeg LeftOption { get; private set; }
        public JourneyLeg RightOption { get; private set; }

        // Every road reached through the left / right side of the next split, from left to right.
        // One road: taking that side starts it. Two or more: taking that side leads to another split between them.
        public IReadOnlyList<JourneyLeg> LeftChoices => leftChoices;
        public IReadOnlyList<JourneyLeg> RightChoices => rightChoices;
        private readonly List<JourneyLeg> leftChoices = new List<JourneyLeg>();
        private readonly List<JourneyLeg> rightChoices = new List<JourneyLeg>();

        // The compass heading the runner "arrives" with at the current city (used again for a follow-up split)
        private float junctionHeading;

        // True while the runner is heading towards a split where a road must be chosen
        public bool ForkPending => LeftOption != null && RightOption != null;

        // The road the trip continues on automatically at the next city (when that city has only one other road)
        public JourneyLeg NextLeg { get; private set; }

        // Run distance (game meters) of the next split or junction
        public float ForkRun { get; private set; } = float.PositiveInfinity;

        // The cities reached in this run, starting with the start city
        public IReadOnlyList<CityData> CitiesVisited => citiesVisited;
        private readonly List<CityData> citiesVisited = new List<CityData>();

        // Real km travelled in this run (all legs together)
        public float KmTravelled => CurrentDistance() / Mathf.Max(metersPerKm, 0.01f);

        // Real km travelled along the current leg
        public float LegKm => CurrentLeg != null ? KmOnLeg(CurrentLeg, CurrentDistance()) : 0f;

        // Index of the last town passed on the current leg (-1 = none yet)
        public int LastReachedIndex { get; private set; } = -1;

        // The last town passed, or the city the current leg (or the run) started in
        public TownData LastReached
        {
            get
            {
                if (CurrentLeg == null) return StartCity?.AsTown(0);
                return LastReachedIndex >= 0 ? CurrentLeg.towns[LastReachedIndex] : CurrentLeg.from.AsTown(0);
            }
        }

        // The next town ahead on the current leg, or null
        public TownData NextTown => CurrentLeg != null && LastReachedIndex + 1 < CurrentLeg.towns.Length
            ? CurrentLeg.towns[LastReachedIndex + 1] : null;

        // Real km left to the next town
        public float KmToNextTown => NextTown != null ? Mathf.Max(0f, NextTown.km - LegKm) : 0f;

        // 0 at the start of the current leg, 1 at the city at its end
        public float LegProgress => CurrentLeg != null ? Mathf.Clamp01(LegKm / Mathf.Max(CurrentLeg.TotalKm, 1)) : 0f;

        // Game meters left before the next split (infinite when none is planned)
        public float MetersToFork => ForkRun - CurrentDistance();

        // The real shape of the current leg on the map (null before the first road is chosen)
        public RouteGeometry Geometry => CurrentLeg?.geometry;

        // The best trip ever (from any starting city, in any mode): its km, the place reached, and where it started
        public int BestKm { get; private set; }
        public string BestPlace { get; private set; } = "";
        public string BestFrom { get; private set; } = "";

        // True when the run that just ended went further than the old best
        public bool IsNewBest { get; private set; }

        // ---------- Events ----------

        // A town was passed: (town, true if it is in a different state than the previous stop)
        public event Action<TownData, bool> TownReached;

        // The player picked a different starting city on the start screen
        public event Action<CityData> StartCityChanged;

        // A side was taken at a split, or a new leg began without one:
        // (the leg, -1 = the left road was chosen, +1 = the right one, 0 = no choice was needed).
        // The leg is null when the side taken leads to several roads: another split follows (see LeftChoices).
        public event Action<JourneyLeg, int> RoadChosen;

        // Awake: become the one instance, load the network and plan the first split
        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            Database = NetworkDatabase.Load();
            if (Database != null)
            {
                // The saved city, or the default one if the saved id no longer exists
                StartCity = Database.City(SavedStartCityId) ?? Database.City(DefaultStartCityId) ?? Database.cities[0];
                PlanStartFork();
            }
        }

        // Start: listen to the game (the GameManager exists by now)
        private void Start()
        {
            GameManager game = GameManager.Instance;
            if (game != null)
            {
                game.StateChanged += OnStateChanged;
                game.ModeChanged += OnModeChanged;
            }
            LoadBest();
        }

        // OnDestroy: stop listening and clear the static reference
        private void OnDestroy()
        {
            GameManager game = GameManager.Instance;
            if (game != null)
            {
                game.StateChanged -= OnStateChanged;
                game.ModeChanged -= OnModeChanged;
            }
            if (Instance == this) Instance = null;
        }

        // Update: handle a split or junction the runner has reached, and towns passed
        private void Update()
        {
            GameManager game = GameManager.Instance;
            if (game == null || !HasNetwork || game.State != GameState.Running) return;

            // A runner still in the middle lane stops before the divider and waits for a choice
            UpdateForkStop(game);

            // The runner reached the split (or the end of the leg)
            if (game.Distance >= ForkRun)
            {
                if (ForkPending) ResolveFork();
                else if (NextLeg != null) BeginLeg(NextLeg, NextLeg.startRun, 0);
            }

            CheckTownsPassed();
        }

        // Announces every town the runner has passed since the last frame (a loop, in case a long frame passed two)
        private void CheckTownsPassed()
        {
            if (CurrentLeg == null) return;
            float km = LegKm;
            while (NextTown != null && km >= NextTown.km)
            {
                string previousState = LastReached != null ? LastReached.state : "";
                LastReachedIndex++;
                TownData town = CurrentLeg.towns[LastReachedIndex];
                bool newState = !string.IsNullOrEmpty(town.state) && town.state != previousState;

                // The last town of a leg is the next big city: remember it as visited
                if (LastReachedIndex == CurrentLeg.towns.Length - 1) citiesVisited.Add(CurrentLeg.to);
                TownReached?.Invoke(town, newState);
            }
        }

        // Picks a starting city by its id. Only on the start screen.
        public void SetStartCity(string cityId)
        {
            GameManager game = GameManager.Instance;
            if (Database == null || (game != null && game.State != GameState.Ready)) return;

            CityData city = Database.City(cityId);
            if (city == null || city == StartCity) return;

            StartCity = city;
            PlayerPrefs.SetString(StartCityKey, city.id);
            PlayerPrefs.Save();
            PlanStartFork();
            LoadBest();
            StartCityChanged?.Invoke(city);
        }

        // ------------------------------------------------------------------
        // Splits and legs
        // ------------------------------------------------------------------

        // Resets the trip to the start city and plans the first split just outside it
        private void PlanStartFork()
        {
            legs.Clear();
            citiesVisited.Clear();
            citiesVisited.Add(StartCity);
            CurrentLeg = null;
            LastReachedIndex = -1;
            NextLeg = null;
            ClearChoices();
            ForkRun = startForkMeters;
            lastSplitRun = 0f; // a new trip: no junction reached yet

            List<JourneyLeg> options = OptionsFrom(StartCity.id, null);
            if (options.Count == 0) return; // a city without roads (bad data): no journey, the run still works
            if (options.Count == 1)
            {
                // Only one highway leaves this city: no choice, just go
                NextLeg = options[0];
                NextLeg.startRun = 0f;
                return;
            }

            // No road arrives at the start: "straight ahead" points away from the widest stretch without roads
            junctionHeading = StartHeading(options);
            AssignSides(options, junctionHeading);
        }

        // Plans what happens at the end of a leg: a split between its roads, or one road to carry on along
        private void PlanJunction(JourneyLeg leg)
        {
            ClearChoices();
            NextLeg = null;

            // The junction is placed exactly on a chunk boundary, so the road builder can put the split there
            float align = Mathf.Max(forkAlignMeters, 1f);
            float rawRun = leg.startRun + leg.TotalKm * metersPerKm;

            // The next split never comes sooner than the gap one split needs after the last one: the branch
            // just run on, and the next split's sign, need that much road. A split planned closer (a very short
            // road) would lie on road that is already built, or even behind the runner, and the road builder
            // would never get to show it.
            float earliestRun = lastSplitRun + FollowUpSplitMeters;
            ForkRun = Mathf.Ceil(Mathf.Max(rawRun, earliestRun) / align) * align;

            List<JourneyLeg> options = OptionsFrom(leg.to.id, leg.road.id);
            if (options.Count == 0)
            {
                // A dead end (should not happen: every city has two roads): drive back the same way
                options.Add(new JourneyLeg(Database, leg.road, leg.to.id));
            }
            if (options.Count == 1)
            {
                NextLeg = options[0];
                NextLeg.startRun = ForkRun;
                return;
            }

            junctionHeading = leg.geometry.HeadingAtKm(Mathf.Max(0f, leg.TotalKm - ArrivalHeadingKm));
            AssignSides(options, junctionHeading);
        }

        // Every road leaving a city except the one the runner arrives on
        // (all of them are offered: AssignSides puts them in order from left to right)
        private List<JourneyLeg> OptionsFrom(string cityId, string arrivingRoadId)
        {
            List<JourneyLeg> options = new List<JourneyLeg>();
            foreach (RoadData road in Database.RoadsAt(cityId))
            {
                if (road.id == arrivingRoadId) continue;
                JourneyLeg leg = new JourneyLeg(Database, road, cityId);
                if (leg.from == null || leg.to == null) continue; // a road to an unknown city (bad data): skip it
                options.Add(leg);
            }
            return options;
        }

        // No split is waiting any more
        private void ClearChoices()
        {
            LeftOption = RightOption = null;
            leftChoices.Clear();
            rightChoices.Clear();
        }

        // The "straight ahead" direction at the start city, where no road arrives: the opposite of the middle
        // of the widest gap between the roads (for two roads that is exactly half-way between them)
        private static float StartHeading(List<JourneyLeg> options)
        {
            List<float> bearings = new List<float>();
            foreach (JourneyLeg option in options) bearings.Add(option.StartBearing());
            bearings.Sort();

            float widestGap = -1f, gapMiddle = 0f;
            for (int i = 0; i < bearings.Count; i++)
            {
                // The gap from this road to the next one clockwise (the last one wraps round to the first)
                float next = i + 1 < bearings.Count ? bearings[i + 1] : bearings[0] + 360f;
                float gap = next - bearings[i];
                if (gap > widestGap)
                {
                    widestGap = gap;
                    gapMiddle = bearings[i] + gap * 0.5f;
                }
            }
            return Mathf.Repeat(gapMiddle + 180f, 360f);
        }

        // Shares roads out between the two sides of a split, seen by a runner heading "heading" (compass degrees).
        // The roads are put in order from the sharpest left turn to the sharpest right turn, and cut in two
        // where the angle between neighbouring roads is widest, so each side holds roads that really lie that way.
        // A side with one road starts it; a side with several leads to another split (see ResolveFork).
        private void AssignSides(List<JourneyLeg> options, float heading)
        {
            ClearChoices();

            // Each road with its turn: negative = to the left, positive = to the right
            List<KeyValuePair<float, JourneyLeg>> turns = new List<KeyValuePair<float, JourneyLeg>>();
            foreach (JourneyLeg option in options)
            {
                turns.Add(new KeyValuePair<float, JourneyLeg>(Mathf.DeltaAngle(heading, option.StartBearing()), option));
            }
            turns.Sort((a, b) => a.Key.CompareTo(b.Key));

            // Where to cut: after the road with the widest gap to its right-hand neighbour
            int cut = 1;
            float widestGap = -1f;
            for (int i = 1; i < turns.Count; i++)
            {
                float gap = turns[i].Key - turns[i - 1].Key;
                if (gap > widestGap)
                {
                    widestGap = gap;
                    cut = i;
                }
            }

            for (int i = 0; i < turns.Count; i++) (i < cut ? leftChoices : rightChoices).Add(turns[i].Value);
            LeftOption = leftChoices[0];
            RightOption = rightChoices[0];
        }

        // Where a waiting runner stops: this far before the split point (the divider's front is 3 m before it)
        private const float ForkStopBeforeMeters = 5f;

        // Tells the game to stop the runner before the divider while they are in the middle lane at a split
        // (no choice made yet), and to carry on as soon as they move to a side
        private void UpdateForkStop(GameManager game)
        {
            PlayerController runner = PlayerController.Current;
            bool undecided = ForkPending && runner != null && runner.CurrentLane == 1;
            game.SetForkStop(undecided ? ForkRun - ForkStopBeforeMeters : (float?)null);
        }

        // The runner reached the split: the lane decides the side (left lane = left side, right lane = right side).
        // A side with one road starts that road; a side with several roads leads to another split a little further on.
        private void ResolveFork()
        {
            PlayerController runner = PlayerController.Current;
            int lane = runner != null ? runner.CurrentLane : 0;
            // The middle lane is blocked by the divider at the split; if the runner got through anyway
            // (after a continue), the left road is taken
            bool right = lane > 1;
            int side = right ? 1 : -1;
            List<JourneyLeg> chosen = new List<JourneyLeg>(right ? rightChoices : leftChoices);

            if (chosen.Count > 1)
            {
                // Several roads that way: the next split, between just those roads, comes after the branch.
                // Still the same city, so the current leg (or the start city) carries on until then.
                float align = Mathf.Max(forkAlignMeters, 1f);
                ForkRun += Mathf.Ceil(FollowUpSplitMeters / align) * align;
                AssignSides(chosen, junctionHeading);
                RoadChosen?.Invoke(null, side);
                return;
            }

            // The very first leg counts from the start city itself: normally run 0. When the start city had
            // follow-up splits (a side with several roads), the runner is already further out, so the leg's
            // km 0 moves on by those extra metres too. Otherwise a short first road (Haridwar - Rishikesh, 27 km)
            // would be "over" before it began, and its next split would lie behind the runner.
            // Later legs start at the split.
            float startRun = CurrentLeg == null ? Mathf.Max(0f, ForkRun - startForkMeters) : ForkRun;
            BeginLeg(chosen[0], startRun, side);
        }

        // The names of the cities a side of a split leads to, e.g. "Jhansi / Lucknow"
        //   separator - put between two names (" / " for signs, " or " for speech)
        public static string ChoiceNames(IReadOnlyList<JourneyLeg> choices, string separator = " / ")
        {
            if (choices == null) return "";
            System.Text.StringBuilder names = new System.Text.StringBuilder();
            for (int i = 0; i < choices.Count; i++)
            {
                if (i > 0) names.Append(separator);
                names.Append(choices[i].to.name);
            }
            return names.ToString();
        }

        // Starts driving a leg and plans the junction at its end.
        //   startRun - the run distance where the leg's km 0 lies (0 for the very first leg: the start city)
        //   side     - which road was chosen at the split (-1 left, +1 right, 0 no choice)
        private void BeginLeg(JourneyLeg leg, float startRun, int side)
        {
            lastSplitRun = ForkRun; // the junction just reached (a split, or a city with one road on)
            leg.startRun = startRun;
            CurrentLeg = leg;
            legs.Add(leg);

            // Towns already behind the runner (the first leg starts inside the start city) pass silently
            LastReachedIndex = -1;
            float km = LegKm;
            while (NextTown != null && NextTown.km <= km) LastReachedIndex++;

            PlanJunction(leg);
            RoadChosen?.Invoke(leg, side);
        }

        // ------------------------------------------------------------------
        // Questions from the road builder (by run distance)
        // ------------------------------------------------------------------

        // The leg a run distance belongs to (null = still in the start city, before the first split)
        public JourneyLeg LegAtRun(float run)
        {
            // Already decided (a city with only one other road): the road after the junction
            if (NextLeg != null && run >= Mathf.Min(ForkRun, NextLeg.startRun)) return NextLeg;
            for (int i = legs.Count - 1; i >= 0; i--)
            {
                if (run >= legs[i].startRun) return legs[i];
            }
            return legs.Count > 0 ? legs[0] : null;
        }

        // How built-up the roadside is at a run distance, from 0 (open fields) to 1 (busy town bazaar).
        // It is highest right at a real town or city and fades out around it, so the player sees houses
        // and shops appear just as the town banner pops up.
        public float SettlementAtRun(float run)
        {
            JourneyLeg leg = LegAtRun(run);
            if (leg == null) return StartCity != null ? DensityAround(StartCity.AsTown(0), Mathf.Abs(run) / metersPerKm) : 0f;

            float km = KmOnLeg(leg, run);
            float density = DensityAround(leg.from.AsTown(0), Mathf.Abs(km));
            foreach (TownData town in leg.towns)
            {
                density = Mathf.Max(density, DensityAround(town, km));
            }
            return density;
        }

        // A distance board ("DELHI 650 km") stands every this many km
        private const int DistanceBoardEveryKm = 50;

        // After a junction, famous places this close to the city (km) are skipped: the city's own landmark
        // (e.g. Agra Fort) was already shown at the end of the road we arrived on
        private const float SkipLandmarksAfterJunctionKm = 3f;

        // The welcome board of the start city stands just after the start line (game meters)
        private const float StartBoardRun = 6f;

        // Fills "results" with every roadside board that stands between two run distances:
        //   - the start city's welcome board at the start line
        //   - a green board for every town (its name and state), on the left like real Indian road signs
        //   - a brown tourist board for every famous place, on the side where the place really is
        //   - a green distance board to the next big city every 50 km
        public void SignsBetweenRun(float runFrom, float runTo, List<RoadSign> results)
        {
            results.Clear();
            if (!HasNetwork) return;

            if (StartBoardRun >= runFrom && StartBoardRun < runTo)
            {
                string subtitle = StartCity.id == DefaultStartCityId ? "ZERO MILE  ·  CENTRE OF INDIA" : "WELCOME  ·  " + StartCity.state.ToUpperInvariant();
                results.Add(new RoadSign(RoadSignKind.Town, StartCity.name.ToUpperInvariant(), subtitle, StartBoardRun, false));
            }

            JourneyLeg leg = LegAtRun(runFrom);
            if (leg == null) return;

            foreach (TownData town in leg.towns)
            {
                float run = leg.startRun + town.km * metersPerKm;
                if (run < runFrom || run >= runTo) continue;
                string subtitle = string.IsNullOrEmpty(town.state) ? "WELCOME" : "WELCOME  ·  " + town.state.ToUpperInvariant();
                results.Add(new RoadSign(RoadSignKind.Town, town.name.ToUpperInvariant(), subtitle, run, false));
            }

            bool afterJunction = legs.Count > 0 && leg != legs[0];
            foreach (LandmarkData landmark in leg.landmarks)
            {
                if (afterJunction && landmark.km < SkipLandmarksAfterJunctionKm) continue;
                float run = leg.startRun + landmark.km * metersPerKm;
                if (run < runFrom || run >= runTo) continue;
                bool right = landmark.side == "R";
                string subtitle = landmark.type.ToUpperInvariant();
                if (landmark.offKm > 0)
                {
                    // e.g. "FORT  ·  12 km →" - the arrow points to where the place really is
                    subtitle += "  ·  " + landmark.offKm + " km " + (right ? "→" : "←");
                }
                results.Add(new RoadSign(RoadSignKind.Landmark, landmark.name, subtitle, run, right, landmark.offKm));
            }

            // Distance boards: every 50 km, how far the next big city still is
            for (int km = DistanceBoardEveryKm; km < leg.TotalKm; km += DistanceBoardEveryKm)
            {
                float run = leg.startRun + (km + 0.5f) * metersPerKm;
                if (run < runFrom || run >= runTo) continue;
                int left = leg.TotalKm - km;
                results.Add(new RoadSign(RoadSignKind.Distance, leg.to.name.ToUpperInvariant(), left.ToString("N0") + " km", run, false));
            }
        }

        // Big rivers get a longer bridge (lower-case words to look for in the river's name)
        private static readonly string[] MajorRivers =
        {
            "ganga", "ganges", "yamuna", "narmada", "godavari", "krishna", "mahanadi", "chambal", "tapi", "tapti",
            "mahi", "wainganga", "damodar", "betwa", "sabarmati", "kaveri", "indravati", "penna", "bhima", "gomti",
            "sone", "tungabhadra"
        };

        // Finds a river that the road really crosses between two run distances (from the OpenStreetMap data:
        // a "River" landmark right on the road). Returns false if there is none.
        //   riverName - e.g. "Narmada River"
        //   major     - true for India's big rivers (they get a longer bridge)
        public bool RiverCrossingBetween(float runFrom, float runTo, out string riverName, out bool major)
        {
            riverName = null;
            major = false;
            if (!HasNetwork) return false;

            JourneyLeg leg = LegAtRun(runFrom);
            if (leg == null || leg.landmarks == null) return false;

            foreach (LandmarkData landmark in leg.landmarks)
            {
                if (landmark.type != "River" || landmark.offKm > 0) continue; // only rivers the road crosses
                float run = leg.startRun + landmark.km * metersPerKm;
                if (run < runFrom || run >= runTo) continue;

                riverName = landmark.name;
                string lower = landmark.name.ToLowerInvariant();
                foreach (string big in MajorRivers)
                {
                    if (lower.Contains(big)) major = true;
                }
                return true;
            }
            return false;
        }

        // The state the road is in at a run distance: the state of the last town passed on that road
        // (or of the city the road started from). Used to pick the treasure of that state.
        public string StateAtRun(float run)
        {
            JourneyLeg leg = LegAtRun(run);
            if (leg == null) return StartCity != null ? StartCity.state : null;

            float km = KmOnLeg(leg, run);
            string state = leg.from != null ? leg.from.state : null;
            foreach (TownData town in leg.towns)
            {
                if (town.km > km) break; // the towns are in driving order: the rest are still ahead
                if (!string.IsNullOrEmpty(town.state)) state = town.state;
            }
            return state;
        }

        // Where on the map (latitude, longitude) a run distance lies: between the last town passed and the next one
        public Vector2 MapPositionAtRun(float run)
        {
            JourneyLeg leg = LegAtRun(run);
            if (leg == null) return StartCity != null ? new Vector2(StartCity.lat, StartCity.lon) : Vector2.zero;

            float km = KmOnLeg(leg, run);
            TownData previous = leg.from != null ? leg.from.AsTown(0) : null;
            foreach (TownData town in leg.towns)
            {
                if (town.km > km)
                {
                    if (previous == null) return new Vector2(town.lat, town.lon);
                    float share = Mathf.InverseLerp(previous.km, town.km, km);
                    return new Vector2(Mathf.Lerp(previous.lat, town.lat, share), Mathf.Lerp(previous.lon, town.lon, share));
                }
                previous = town;
            }
            return previous != null ? new Vector2(previous.lat, previous.lon) : Vector2.zero;
        }

        // How far along a leg a run distance is (real km)
        private float KmOnLeg(JourneyLeg leg, float run)
        {
            return (run - leg.startRun) / Mathf.Max(metersPerKm, 0.01f);
        }

        // The run distance right now
        private static float CurrentDistance()
        {
            GameManager game = GameManager.Instance;
            return game != null ? game.Distance : 0f;
        }

        // How built-up the road is at "km" because of one particular place
        private static float DensityAround(TownData town, float km)
        {
            if (town == null) return 0f;

            float radius = town.isCity ? CityRadiusKm : TownRadiusKm;
            float peak = town.isCity ? 1f : TownPeakDensity;
            float closeness = 1f - Mathf.Abs(town.km - km) / radius; // 1 at the town, 0 at the edge
            return Mathf.Clamp01(closeness) * peak;
        }

        // ------------------------------------------------------------------
        // Best scores
        // ------------------------------------------------------------------

        // The run ended (crash): save a new best
        private void OnStateChanged(GameState oldState, GameState newState)
        {
            if (newState != GameState.GameOver || !HasNetwork) return;

            int km = Mathf.FloorToInt(KmTravelled);
            IsNewBest = km > BestKm;
            if (IsNewBest)
            {
                BestKm = km;
                BestPlace = LastReached != null ? LastReached.name : "";
                BestFrom = StartCity.name;
                SaveOverallBest();
            }
        }

        // The best is the same in every mode now, so nothing changes when the mode does
        private void OnModeChanged(DifficultyMode mode)
        {
        }

        // Reads the overall best. The first time (after this update) it is filled in from the old bests,
        // which were kept per starting city and mode, so no record the player already had is lost.
        private void LoadBest()
        {
            if (!HasNetwork)
            {
                BestKm = 0;
                BestPlace = "";
                BestFrom = "";
                return;
            }
            if (!PlayerPrefs.HasKey(OverallBestKmKey)) MoveOldBests();
            BestKm = PlayerPrefs.GetInt(OverallBestKmKey, 0);
            BestPlace = PlayerPrefs.GetString(OverallBestPlaceKey, "");
            BestFrom = PlayerPrefs.GetString(OverallBestFromKey, "");
        }

        // Looks through the old bests (one per starting city and mode) and keeps the longest as the overall best
        private void MoveOldBests()
        {
            BestKm = 0;
            BestPlace = "";
            BestFrom = "";
            foreach (CityData city in Database.cities)
            {
                foreach (DifficultyMode mode in System.Enum.GetValues(typeof(DifficultyMode)))
                {
                    string suffix = city.id + "." + mode;
                    int km = PlayerPrefs.GetInt(BestKmKeyPrefix + suffix, 0);
                    if (km <= BestKm) continue;
                    BestKm = km;
                    BestPlace = PlayerPrefs.GetString(BestPlaceKeyPrefix + suffix, "");
                    BestFrom = city.name;
                }
            }
            SaveOverallBest();
        }

        // Writes the overall best to the phone now, in case the app is closed
        private void SaveOverallBest()
        {
            PlayerPrefs.SetInt(OverallBestKmKey, BestKm);
            PlayerPrefs.SetString(OverallBestPlaceKey, BestPlace);
            PlayerPrefs.SetString(OverallBestFromKey, BestFrom);
            PlayerPrefs.Save();
        }
    }

    // The kinds of roadside board
    public enum RoadSignKind
    {
        Town,      // green: "JHANSI - WELCOME - UTTAR PRADESH"
        Landmark,  // brown tourist board: "Gwalior Fort - FORT - 8 km ←"
        Distance   // green: "DELHI - 320 km"
    }

    // One roadside board: what it says and where it stands
    public readonly struct RoadSign
    {
        public readonly RoadSignKind kind;  // colour and style of the board
        public readonly string title;       // the big line
        public readonly string subtitle;    // the small line underneath
        public readonly float run;          // run distance (game meters) where it stands
        public readonly bool rightSide;     // true = right side of the road, false = left side
        public readonly float offKm;        // famous places: how far from the road the place really is (0 = right beside it)

        // Creates a board description
        public RoadSign(RoadSignKind kind, string title, string subtitle, float run, bool rightSide, float offKm = 0f)
        {
            this.kind = kind;
            this.title = title;
            this.subtitle = subtitle;
            this.run = run;
            this.rightSide = rightSide;
            this.offKm = offKm;
        }
    }
}
