using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace InfiniteRoad.Core
{
    // The different moments of the game
    public enum GameState
    {
        Ready,      // the runner waits on the start screen
        Running,    // the run is in progress
        Paused,     // the game is paused
        GameOver    // the runner has crashed
    }

    // GameManager is the "brain" of the game. It controls:
    //  - the game state (ready, running, paused, game over)
    //  - the difficulty mode (Easy / Normal / Hard) and its settings
    //  - the running speed, which slowly increases during a run
    //  - the distance run (the JourneyManager turns it into km and keeps the best scores)
    // Other scripts read from it and listen to its events instead of talking to each other directly.
    [DefaultExecutionOrder(-100)] // run before other scripts so everyone sees the same speed each frame
    public class GameManager : MonoBehaviour
    {
        // The one GameManager in the scene, so any script can reach it easily
        public static GameManager Instance { get; private set; }

        // ---------- Difficulty modes ----------
        // Easy is made for young children: slow, roomy, long warnings, top speed well below Normal.
        // Hard is for experts: faster, busier rows, more sudden obstacles, shorter (but still fair) warnings.
        [Header("Difficulty modes")]
        [Tooltip("Settings used in Easy mode.")]
        [SerializeField] private DifficultyProfile easy = DifficultyProfile.Create(9f, 18f, 150f, 1.3f, 0.55f, 0.6f, 1.35f);

        [Tooltip("Settings used in Normal mode.")]
        [SerializeField] private DifficultyProfile normal = DifficultyProfile.Create(11f, 26f, 110f, 1f, 1f, 1f, 1f);

        [Tooltip("Settings used in Hard mode.")]
        [SerializeField] private DifficultyProfile hard = DifficultyProfile.Create(13f, 31f, 80f, 0.88f, 1.3f, 1.5f, 0.8f);

        // Explorer: a calm trip with no obstacles at all; a gentle speed so there is time to look at India
        [Tooltip("Settings used in Explorer mode (no obstacles).")]
        [SerializeField] private DifficultyProfile explorer = ExplorerProfile();

        // ---------- Game over settings ----------
        [Header("Crash")]
        [Tooltip("How slow time runs right after a crash (slow motion), 1 = normal.")]
        [SerializeField] private float crashSlowMotionScale = 0.3f;

        [Tooltip("How long the slow motion lasts, in real seconds.")]
        [SerializeField] private float crashSlowMotionDuration = 0.6f;

        // ---------- Public read-only information ----------

        // The difficulty mode of this run (chosen on the start screen, remembered between runs)
        public DifficultyMode Mode { get; private set; } = DifficultyMode.Normal;

        // The settings of the current mode
        public DifficultyProfile Profile => GetProfile(Mode);

        // The current game state
        public GameState State { get; private set; } = GameState.Ready;

        // How fast the world is moving right now (meters per second)
        public float CurrentSpeed { get; private set; }

        // Meters run in the current run
        public float Distance { get; private set; }

        // Seconds since the run started (only counts while running)
        public float RunTime { get; private set; }

        // Points in this run: +1 for every obstacle jumped over or slid under
        public int Points { get; private set; }

        // Coins collected in this run (they are also added to the shop savings straight away)
        public int Coins { get; private set; }

        // Shields left in this run (a shield bought in the shop saves the runner from one crash)
        public int ShieldsLeft { get; private set; }

        // True when this run has the coin magnet (bought in the shop): coins from every lane fly to the runner
        public bool MagnetActive { get; private set; }

        // How many times the player continued after a crash in this run
        public int ContinuesUsed { get; private set; }

        // True when the player ended the trip from the pause screen (END TRIP) instead of crashing
        public bool TripEnded { get; private set; }

        // True when the player may continue the run after this crash (by watching an ad).
        // There is no limit: every crash offers CONTINUE (watch an ad) or START AGAIN. A trip the player ended cannot be continued.
        public bool CanContinue => State == GameState.GameOver && !TripEnded;

        // ---------- Speed rush (catching a state's treasure) ----------

        // How much faster the runner goes at the peak of a rush (0.6 = 60 % faster)
        private const float RushExtraSpeed = 0.6f;

        // Seconds to speed up, to hold the top speed, and to slow down again
        private const float RushRampUpSeconds = 0.6f;
        private const float RushHoldSeconds = 5f;
        private const float RushRampDownSeconds = 2.5f;

        // Seconds since the current rush began (negative = no rush)
        private float rushElapsed = -1f;

        // True while a speed rush is going on
        public bool RushActive => rushElapsed >= 0f;

        // Fired when a speed rush starts (the UI shows "SPEED RUSH!")
        public event Action RushStarted;

        // ---------- Waiting at a road split ----------
        // A runner still in the middle lane at a split slows down and stops before the divider, and waits there
        // until the player picks a road (then speeds up again smoothly).
        private const float ForkBrakeRate = 9f;        // how hard the runner slows down (m/s every second)
        private const float SpeedRecoverRate = 6f;     // how quickly speed comes back after a stop (m/s every second)
        private const float StoppedSpeed = 0.3f;       // below this the runner counts as standing still (m/s)

        private float? forkStopDistance;               // where to stop (run distance), or null when not waiting
        private float speedLimit = float.PositiveInfinity; // the most speed allowed now (lowered by a stop, then grows back)

        // True while the runner is told to stop at a split (they may still be slowing down)
        public bool HoldingAtFork => forkStopDistance.HasValue;

        // True while the runner stands still at a split, waiting for a choice
        public bool WaitingAtFork => forkStopDistance.HasValue && CurrentSpeed < StoppedSpeed;

        // Asks the runner to stop at a run distance (null = carry on). Called by the JourneyManager.
        public void SetForkStop(float? stopDistance) { forkStopDistance = stopDistance; }

        // Speed settings, shared with the obstacle spawner so it can space obstacles fairly
        public float StartSpeed => Profile.startSpeed;
        public float MaxSpeed => Profile.maxSpeed;

        // How far through this run's speed-up we are, from 0 (start speed) to 1 (max speed).
        // (Not the same as the mode: Easy also goes from 0 to 1, just at lower speeds.)
        public float Difficulty => Mathf.InverseLerp(StartSpeed, MaxSpeed, CurrentSpeed);

        // ---------- Events ----------

        // Fired every time the state changes (old state, new state)
        public event Action<GameState, GameState> StateChanged;

        // Fired when the player picks another difficulty mode on the start screen
        public event Action<DifficultyMode> ModeChanged;

        // Fired when the runner earns a point (the new total)
        public event Action<int> PointScored;

        // Fired when a coin is collected (this run's new total)
        public event Action<int> CoinCollected;

        // Fired when a shield saves the runner from a crash
        public event Action ShieldUsed;

        // Awake runs first, when the scene loads
        private void Awake()
        {
            // Only one GameManager may exist
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            // Aim for smooth 60 frames per second (mobile devices default to 30)
            Application.targetFrameRate = 60;

            // The screen never switches itself off while the game is open: children watch the road, read the
            // cards, look at the map or do the quiz for a long time without touching the screen, and the phone's
            // auto-lock would turn it off. Leaving the game or pressing the power button still turns it off as usual.
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            // Make sure time runs normally (it may still be slowed down from a crash before a restart)
            Time.timeScale = 1f;

            // Use the mode the player picked last time (the best scores are kept by the JourneyManager)
            Mode = DifficultyPrefs.SavedMode;

            // Start in the ready state at start speed
            CurrentSpeed = StartSpeed;
        }

        // Returns the settings for a mode
        public DifficultyProfile GetProfile(DifficultyMode mode)
        {
            switch (mode)
            {
                case DifficultyMode.Easy: return easy;
                case DifficultyMode.Hard: return hard;
                case DifficultyMode.Explorer: return explorer;
                default: return normal;
            }
        }

        // The Explorer settings: slow start, a modest top speed, and the obstacles switched off
        private static DifficultyProfile ExplorerProfile()
        {
            DifficultyProfile profile = DifficultyProfile.Create(10f, 17f, 160f, 1f, 0f, 0f, 1f);
            profile.obstaclesOff = true;
            return profile;
        }

        // Changes the difficulty mode. Only allowed on the start screen, never in the middle of a run.
        public void SetMode(DifficultyMode mode)
        {
            if (State != GameState.Ready || mode == Mode) return;
            Mode = mode;
            DifficultyPrefs.SaveMode(mode);
            CurrentSpeed = StartSpeed;
            ModeChanged?.Invoke(mode);
        }

        // OnDestroy runs when the scene closes; clear the static reference
        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // Update runs once per frame
        private void Update()
        {
            // Nothing moves forward unless a run is in progress
            if (State != GameState.Running) return;

            RunTime += Time.deltaTime;

            // Speed grows quickly at first and then slowly levels off towards max speed.
            // This "ease-out" curve feels natural: early game ramps up, late game stays intense but fair.
            DifficultyProfile profile = Profile;
            float progress = 1f - Mathf.Exp(-RunTime / Mathf.Max(profile.speedRampSeconds, 1f)); // never divide by zero
            float wantedSpeed = Mathf.Lerp(profile.startSpeed, profile.maxSpeed, progress) * (1f + RushExtraSpeed * RushAmount());
            CurrentSpeed = Mathf.Min(wantedSpeed, SpeedLimitNow());

            // Distance = speed x time. At a split the runner never steps over the stop point
            // (and one who is already past it, just before the divider, simply stands still).
            float previousDistance = Distance;
            Distance += CurrentSpeed * Time.deltaTime;
            if (forkStopDistance.HasValue && Distance > forkStopDistance.Value)
            {
                Distance = Mathf.Max(forkStopDistance.Value, previousDistance);
            }
        }

        // The most speed allowed this frame: it falls smoothly to 0 at a split's stop point
        // (the speed from which the runner can still stop in the distance left), and grows back steadily afterwards.
        private float SpeedLimitNow()
        {
            speedLimit = Mathf.Min(speedLimit + SpeedRecoverRate * Time.deltaTime, float.MaxValue);
            if (forkStopDistance.HasValue)
            {
                float metersLeft = Mathf.Max(0f, forkStopDistance.Value - Distance);
                float canStopFrom = Mathf.Sqrt(2f * ForkBrakeRate * metersLeft); // v = sqrt(2 a d)
                speedLimit = Mathf.Min(speedLimit, canStopFrom);
            }
            return speedLimit;
        }

        // Starts a speed rush (a state's treasure was caught): faster for a few seconds, then back to normal.
        // Catching another treasure during a rush starts it again from the top.
        public void StartSpeedRush()
        {
            if (State != GameState.Running) return;
            bool alreadyFast = RushActive && rushElapsed > RushRampUpSeconds;
            // Already at top speed: jump straight to the hold, so the speed does not dip and climb again
            rushElapsed = alreadyFast ? RushRampUpSeconds : 0f;
            RushStarted?.Invoke();
        }

        // How strong the rush is right now, from 0 (none) to 1 (full), and moves the rush clock on.
        // It eases up, holds, then eases down, so the change of speed feels smooth.
        private float RushAmount()
        {
            if (rushElapsed < 0f) return 0f;
            rushElapsed += Time.deltaTime;

            float amount;
            if (rushElapsed < RushRampUpSeconds) amount = Mathf.SmoothStep(0f, 1f, rushElapsed / RushRampUpSeconds);
            else if (rushElapsed < RushRampUpSeconds + RushHoldSeconds) amount = 1f;
            else
            {
                float slowingFor = rushElapsed - RushRampUpSeconds - RushHoldSeconds;
                amount = 1f - Mathf.SmoothStep(0f, 1f, slowingFor / RushRampDownSeconds);
                if (slowingFor >= RushRampDownSeconds) rushElapsed = -1f; // the rush is over
            }
            return amount;
        }

        // Ends the trip on purpose (END TRIP on the pause screen): the summary screen shows how far the runner got,
        // and the best distance is saved, just like after a crash, but without the crash or the sad tune
        public void EndTrip()
        {
            if (State != GameState.Running && State != GameState.Paused) return;
            Time.timeScale = 1f; // the pause screen had frozen time
            TripEnded = true;
            rushElapsed = -1f;
            CurrentSpeed = 0f;
            SetState(GameState.GameOver);
            Shop.Save(); // keep the coins of this trip safe
        }

        // Starts a run from the ready screen
        public void StartRun()
        {
            if (State != GameState.Ready) return; // can only start once
            RunTime = 0f;
            Distance = 0f;
            Points = 0;
            Coins = 0;
            // No boosts: the shop no longer sells them (the explore-only trip has no crashes and needs no magnet)
            ShieldsLeft = 0;
            MagnetActive = false;
            rushElapsed = -1f;
            TripEnded = false;
            forkStopDistance = null;
            speedLimit = float.PositiveInfinity;
            CurrentSpeed = StartSpeed;
            SetState(GameState.Running);
        }

        // Pauses the run (freezes time)
        public void Pause()
        {
            if (State != GameState.Running) return;
            Time.timeScale = 0f;
            SetState(GameState.Paused);
        }

        // Continues a paused run
        public void Resume()
        {
            if (State != GameState.Paused) return;
            Time.timeScale = 1f;
            SetState(GameState.Running);
        }

        // Called by the player when the runner crashes into an obstacle
        public void PlayerCrashed()
        {
            if (State != GameState.Running) return; // ignore double hits

            CurrentSpeed = 0f;
            SetState(GameState.GameOver);
            Shop.Save(); // keep the coins of this run safe even if the app is closed now

            // A short slow-motion moment makes the crash feel dramatic
            StartCoroutine(CrashSlowMotion());
        }

        // What one coin on the road is worth. Coins are rare (the game is about the places), so each one
        // counts for more, and the shop can still be reached at a fair pace.
        private const int CoinValue = 3;

        // Adds one collected coin to this run and to the shop savings. Only counts during a run.
        public void AddCoin()
        {
            if (State != GameState.Running) return;
            Coins += CoinValue;
            Shop.AddCoins(CoinValue);
            CoinCollected?.Invoke(Coins);
        }

        // Adds a reward of several coins at once (a right answer in the road quiz)
        public void AddBonusCoins(int amount)
        {
            if (amount <= 0) return;
            Coins += amount;
            Shop.AddCoins(amount);
            CoinCollected?.Invoke(Coins);
        }

        // The runner hit an obstacle: uses a shield if there is one left. Returns true when a shield saved the run.
        public bool TryUseShield()
        {
            if (State != GameState.Running || ShieldsLeft <= 0) return false;
            ShieldsLeft--;
            ShieldUsed?.Invoke();
            return true;
        }

        // Adds one point (the runner jumped over or slid under an obstacle). Only counts during a run.
        public void AddPoint()
        {
            if (State != GameState.Running) return;
            Points++;
            PointScored?.Invoke(Points);
        }

        // Continues the run after a crash (the player watched an ad). The runner gets up where it fell,
        // the obstacles around it are cleared (TrackManager) and the run goes on with the same distance.
        public void ContinueRun()
        {
            if (!CanContinue) return; // only after a crash
            ContinuesUsed++;
            StopAllCoroutines();   // end the crash slow motion if it is still running
            Time.timeScale = 1f;
            SetState(GameState.Running); // Update sets the speed again from the run time
        }

        // Slows time down for a moment, then returns it to normal
        private IEnumerator CrashSlowMotion()
        {
            Time.timeScale = crashSlowMotionScale;
            // Real-time wait, because game time is slowed down
            yield return new WaitForSecondsRealtime(crashSlowMotionDuration);
            Time.timeScale = 1f;
        }

        // Reloads the scene to start a brand new run
        public void Restart()
        {
            Time.timeScale = 1f;
            WorldShift.ResetAll(); // forget listeners from the run that is ending
            Scene activeScene = SceneManager.GetActiveScene();
            SceneManager.LoadScene(activeScene.buildIndex >= 0 ? activeScene.buildIndex : 0);
        }

        // Pause automatically when the app goes to the background (phone call, home button)
        private void OnApplicationPause(bool isPaused)
        {
            if (isPaused) Shop.Save(); // the phone may close the app while it is in the background
            if (isPaused) Pause();
        }

        // Changes the state and tells every listener
        private void SetState(GameState newState)
        {
            GameState oldState = State;
            State = newState;
            StateChanged?.Invoke(oldState, newState);
        }
    }
}
