using System;
using System.Threading.Tasks;
using InfiniteRoad.Core;
using InfiniteRoad.Journey;
using InfiniteRoad.Player;
using InfiniteRoad.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace InfiniteRoad.Audio
{
    // GameAudio plays all the music and sound effects. It creates itself when the game starts
    // (nothing needs to be placed in the scene) and survives scene reloads ("START AGAIN"), so the music
    // carries on without a gap.
    //  - It listens to the game's events (jump, coin, crash, road chosen ...) and plays the matching effect.
    //  - The music is quieter on the start screen, louder while running, and stops after a crash
    //    (a "disappointed" tune plays instead; the music comes back on a continue or a new run).
    //  - MUSIC and SOUND can be switched off separately; the choice is saved on the phone.
    //  - It also builds the engine and horn sounds that VehicleSound uses for autos, tempos and bikes.
    [DefaultExecutionOrder(-90)]
    public class GameAudio : MonoBehaviour
    {
        // The one GameAudio of the game (null before it is created)
        public static GameAudio Instance { get; private set; }

        // Raised when MUSIC or SOUND is switched on or off (the buttons refresh their labels)
        public static event Action SettingsChanged;

        // Saved settings keys (1 = on, 0 = off)
        private const string MusicKey = "music_on";
        private const string SoundKey = "sound_on";
        private const string VoiceKey = "voice_on"; // spoken facts (the phone reads the cards aloud)

        // Music loudness on each screen
        private const float MenuMusicVolume = 0.24f;     // start screen: gentle (lowered a little: players found the music too loud)
        private const float RunMusicVolume = 0.32f;      // running: a bit fuller (lowered a little: players found the music too loud)

        // While the voice reads a card, every game sound (music, effects, engines) drops to this share,
        // so the child can hear the words clearly; it fades down and back up at this speed (share per second)
        private const float VoiceDuckVolume = 0.3f;
        private const float VoiceDuckFadePerSecond = 2.5f;
        private const float MusicFadePerSecond = 0.5f;   // how fast the music changes loudness
        private const float CrashFadePerSecond = 2f;     // after a crash the music stops quickly (about a quarter second)

        // The music speeds up a tiny bit as the runner gets faster (1.04 = 4 % faster at top speed)
        private const float MaxMusicSpeedUp = 0.04f;

        // Effect players: several, so effects can overlap (a coin while jumping, and so on)
        private const int EffectPlayerCount = 8;

        // Coins picked up quickly one after another ring higher and higher (notes of the scale, in semitones)
        private static readonly int[] CoinComboSemitones = { 0, 2, 4, 7, 9, 12, 14, 16 };
        private const float CoinComboSeconds = 0.45f; // a coin within this time of the last continues the run of notes

        // Waits so the same effect cannot pile up (several warnings arriving together)
        private const float WarningRepeatSeconds = 0.4f;

        // While a river or an animal is heard, the music and the vehicle engines drop to this share of their
        // loudness, so the water or the animal's call stands out; they fade down and back at this speed (share per second)
        private const float FocusBackgroundShare = 0.3f;
        private const float FocusFadePerSecond = 2f;

        // The "disappointed" tune starts just after the crash sound
        private const float GameOverTuneDelay = 0.55f;

        // Is the music / are sound effects switched on? (on by default)
        public static bool MusicOn => PlayerPrefs.GetInt(MusicKey, 1) == 1;
        public static bool SoundOn => PlayerPrefs.GetInt(SoundKey, 1) == 1;
        public static bool VoiceOn => PlayerPrefs.GetInt(VoiceKey, 1) == 1;

        private AudioSource musicPlayer;                        // plays the looping music
        private AudioSource[] effectPlayers;                    // round-robin players for effects
        private int nextEffectPlayer;                           // which effect player is used next
        private AudioSource gameOverPlayer;                     // plays the delayed crash-card tune (so it can be cancelled)
        private AudioClip[] effectClips;                        // one clip per Sfx, built at start
        private AudioClip[] engineClips;                        // one engine loop per VehicleVoice
        private AudioClip[] hornClips;                          // one horn per VehicleVoice
        private Task<float[]> musicTask;                        // builds the music on a background thread

        private GameManager game;                               // the game of the current scene
        private PlayerController player;                        // the runner of the current scene
        private JourneyManager journey;                         // the journey of the current scene
        private float lastCoinTime = -10f;                      // when the last coin was picked up
        private int coinCombo;                                  // how many coins in a quick row (for rising notes)
        private float lastWarningTime = -10f;                   // when the last warning horn played
        private bool adPlaying;                                 // a (placeholder) ad is on screen: silence
        private float focusUntil;                               // a river or animal sound plays until then (real seconds)

        // How loud the "background" (music, vehicle engines) is right now: 1 normally, lower while a river or
        // an animal is heard. Vehicle engines multiply their loudness by this.
        public static float BackgroundShare { get; private set; } = 1f;

        // Creates the GameAudio before the first scene loads, so it is ready for everything
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void CreateOnStartup()
        {
            if (Instance != null) return;
            GameObject audioObject = new GameObject("GameAudio");
            DontDestroyOnLoad(audioObject); // keeps playing across scene reloads
            audioObject.AddComponent<GameAudio>();
        }

        // Switches the music on or off and remembers the choice
        public static void SetMusicOn(bool on)
        {
            PlayerPrefs.SetInt(MusicKey, on ? 1 : 0);
            PlayerPrefs.Save();
            SettingsChanged?.Invoke();
        }

        // Switches the spoken facts on or off (off also stops what is being said now)
        public static void SetVoiceOn(bool on)
        {
            PlayerPrefs.SetInt(VoiceKey, on ? 1 : 0);
            PlayerPrefs.Save();
            if (!on) Speech.Stop();
            SettingsChanged?.Invoke();
        }

        // Switches the sound effects (and vehicle sounds) on or off and remembers the choice
        public static void SetSoundOn(bool on)
        {
            PlayerPrefs.SetInt(SoundKey, on ? 1 : 0);
            PlayerPrefs.Save();
            SettingsChanged?.Invoke();
        }

        // Plays an effect (does nothing if sound is off or the audio is not ready yet)
        public static void Play(Sfx sfx)
        {
            if (Instance != null) Instance.PlayEffect(sfx, 1f);
        }

        // Silences everything while an ad plays, and brings it back afterwards
        public static void SetAdPlaying(bool playing)
        {
            if (Instance == null) return;
            Instance.adPlaying = playing;
            AudioListener.pause = playing; // pauses the music and every vehicle sound
        }

        // The engine loop for a kind of vehicle (null if the audio is not ready)
        public static AudioClip EngineClip(VehicleVoice voice)
        {
            return Instance != null ? Instance.engineClips[(int)voice] : null;
        }

        // The horn for a kind of vehicle (null if the audio is not ready)
        public static AudioClip HornClip(VehicleVoice voice)
        {
            return Instance != null ? Instance.hornClips[(int)voice] : null;
        }

        // Awake: sets up the players, builds the effects, and starts composing the music in the background
        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject); // there is already one: keep only the first
                return;
            }
            Instance = this;

            // Music: a looping 2D player that pauses with the game
            musicPlayer = gameObject.AddComponent<AudioSource>();
            musicPlayer.loop = true;
            musicPlayer.playOnAwake = false;
            musicPlayer.spatialBlend = 0f;
            musicPlayer.volume = 0f;
            musicPlayer.priority = 0; // never cut off the music

            // Effects: 2D players that keep working in the pause menu (button clicks)
            effectPlayers = new AudioSource[EffectPlayerCount];
            for (int i = 0; i < EffectPlayerCount; i++) effectPlayers[i] = CreateEffectPlayer();
            gameOverPlayer = CreateEffectPlayer();

            BuildEffects();

            // The music takes a moment to compose, so it is done on another thread and starts when ready
            try
            {
                musicTask = Task.Run(() => MusicComposer.Compose());
            }
            catch (Exception error)
            {
                // Threads might not be available on some platform: compose right here instead
                Debug.LogWarning("Bharat Darshan: composing music on the main thread (" + error.Message + ")");
                musicTask = Task.FromResult(MusicComposer.Compose());
            }
        }

        // Makes one 2D effect player
        private AudioSource CreateEffectPlayer()
        {
            AudioSource source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.ignoreListenerPause = true; // clicks must work while the game is paused
            return source;
        }

        // Loads the real recording of an effect from Resources (only the animals have one).
        // Returns null when the effect has no recording or the file is missing, so the built sound is used instead.
        private static AudioClip LoadRecording(Sfx sfx)
        {
            string path = SoundEffects.RecordingPath(sfx);
            if (path == null) return null;
            AudioClip clip = Resources.Load<AudioClip>(path);
            if (clip == null) Debug.LogWarning("Animal recording missing, using the built sound: " + path);
            return clip;
        }

        // Builds every effect, engine and horn clip (fast: they are all short)
        private void BuildEffects()
        {
            Array effects = Enum.GetValues(typeof(Sfx));
            effectClips = new AudioClip[effects.Length];
            foreach (Sfx sfx in effects)
            {
                // A real recording (the animals' calls) is used when it is in the game; otherwise the sound is built
                effectClips[(int)sfx] = LoadRecording(sfx) ?? SoundSynth.ToClip("Sfx_" + sfx, SoundEffects.Build(sfx));
            }

            Array voices = Enum.GetValues(typeof(VehicleVoice));
            engineClips = new AudioClip[voices.Length];
            hornClips = new AudioClip[voices.Length];
            foreach (VehicleVoice voice in voices)
            {
                engineClips[(int)voice] = SoundSynth.ToClip("Engine_" + voice, SoundEffects.BuildEngine(voice));
                hornClips[(int)voice] = SoundSynth.ToClip("Horn_" + voice, SoundEffects.BuildHorn(voice));
            }
        }

        // OnEnable: hears about every scene load (the first one and every "START AGAIN")
        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            SuddenObstacle.WarningRaised += OnSuddenWarning;
        }

        // OnDisable: stops listening
        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SuddenObstacle.WarningRaised -= OnSuddenWarning;
            Unbind();
        }

        // A scene was loaded: connect to its game, runner and journey
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            Unbind();
            AudioListener.pause = false; // a fresh scene is never paused
            adPlaying = false;
            gameOverPlayer.Stop();

            game = GameManager.Instance != null ? GameManager.Instance : FindFirstObjectByType<GameManager>();
            player = FindFirstObjectByType<PlayerController>();
            journey = FindFirstObjectByType<JourneyManager>();

            if (game != null)
            {
                game.StateChanged += OnStateChanged;
                game.PointScored += OnPointScored;
                game.CoinCollected += OnCoinCollected;
                game.ShieldUsed += OnShieldUsed;
            }
            if (player != null)
            {
                player.Jumped += OnJumped;
                player.Landed += OnLanded;
                player.SlideStarted += OnSlideStarted;
                player.LaneChanged += OnLaneChanged;
                player.Stumbled += OnStumbled;
                player.Crashed += OnCrashed;
            }
            if (journey != null) journey.RoadChosen += OnRoadChosen;
            TrackManager.AnimalPassed -= OnAnimalPassed; // never twice (Bind can run again for a new scene)
            TrackManager.AnimalPassed += OnAnimalPassed;
        }

        // Disconnects from the previous scene's objects
        private void Unbind()
        {
            TrackManager.AnimalPassed -= OnAnimalPassed;
            if (game != null)
            {
                game.StateChanged -= OnStateChanged;
                game.PointScored -= OnPointScored;
                game.CoinCollected -= OnCoinCollected;
                game.ShieldUsed -= OnShieldUsed;
            }
            if (player != null)
            {
                player.Jumped -= OnJumped;
                player.Landed -= OnLanded;
                player.SlideStarted -= OnSlideStarted;
                player.LaneChanged -= OnLaneChanged;
                player.Stumbled -= OnStumbled;
                player.Crashed -= OnCrashed;
            }
            if (journey != null) journey.RoadChosen -= OnRoadChosen;
            game = null;
            player = null;
            journey = null;
        }

        // Update: starts the music when it is ready, and fades it to the right loudness for the screen
        private void Update()
        {
            // The voice: start the next waiting sentence, and keep the game quieter while it talks
            Speech.Tick();
            float duckTarget = Speech.IsSpeaking ? VoiceDuckVolume : 1f;
            AudioListener.volume = Mathf.MoveTowards(AudioListener.volume, duckTarget, VoiceDuckFadePerSecond * Time.unscaledDeltaTime);

            // A river or an animal is being heard: the music and the engines step back
            float backgroundTarget = Time.unscaledTime < focusUntil ? FocusBackgroundShare : 1f;
            BackgroundShare = Mathf.MoveTowards(BackgroundShare, backgroundTarget, FocusFadePerSecond * Time.unscaledDeltaTime);

            StartMusicWhenReady();
            if (musicPlayer.clip == null) return;

            float target = MusicOn && !adPlaying ? TargetMusicVolume() * BackgroundShare : 0f;
            bool crashed = game != null && game.State == GameState.GameOver;
            float fadeSpeed = crashed ? CrashFadePerSecond : MusicFadePerSecond;
            musicPlayer.volume = Mathf.MoveTowards(musicPlayer.volume, target, fadeSpeed * Time.unscaledDeltaTime);

            // Speed up very slightly with the runner (pitch also changes the tempo)
            float speedUp = game != null && game.State == GameState.Running ? game.Difficulty * MaxMusicSpeedUp : 0f;
            musicPlayer.pitch = Mathf.MoveTowards(musicPlayer.pitch, 1f + speedUp, 0.05f * Time.unscaledDeltaTime);
        }

        // Turns the composed samples into a clip and starts the loop (once)
        private void StartMusicWhenReady()
        {
            if (musicPlayer.clip != null || musicTask == null || !musicTask.IsCompleted) return;

            if (musicTask.IsFaulted || musicTask.Result == null)
            {
                // Composing failed: play without music rather than stopping the game
                Debug.LogWarning("Bharat Darshan: could not compose the music. " + musicTask.Exception);
                musicTask = null;
                return;
            }

            musicPlayer.clip = SoundSynth.ToClip("Music", musicTask.Result);
            musicTask = null;
            musicPlayer.Play();
        }

        // How loud the music should be on the current screen
        private float TargetMusicVolume()
        {
            if (game == null) return MenuMusicVolume;
            switch (game.State)
            {
                case GameState.Running: return RunMusicVolume;
                // Silence after a crash (only the "disappointed" tune plays); soft music when the player ended the trip
                case GameState.GameOver: return game.TripEnded ? MenuMusicVolume : 0f;
                default: return MenuMusicVolume;
            }
        }

        // Plays an effect on the next free player, at a given pitch (1 = normal)
        private void PlayEffect(Sfx sfx, float pitch)
        {
            if (!SoundOn || adPlaying || effectClips == null) return;

            AudioSource source = effectPlayers[nextEffectPlayer];
            nextEffectPlayer = (nextEffectPlayer + 1) % effectPlayers.Length;
            source.Stop();
            source.clip = effectClips[(int)sfx];
            source.pitch = pitch;
            source.volume = SoundEffects.Volume(sfx);
            source.Play();

            // The river and the animals are "focus" sounds: the rest of the game goes quieter while they play
            if (IsFocusSound(sfx) && source.clip != null) focusUntil = Mathf.Max(focusUntil, Time.unscaledTime + source.clip.length);
        }

        // True for the sounds the game steps back for (the river's water and the animals' calls)
        private static bool IsFocusSound(Sfx sfx)
        {
            return sfx >= Sfx.River; // River and every animal call come last in the list
        }

        // The call of each kind of animal (also used when an animal flies in for a famous place)
        public static Sfx AnimalCall(AnimalKind kind)
        {
            switch (kind)
            {
                case AnimalKind.Peacock: return Sfx.AnimalPeacock;
                case AnimalKind.Camel: return Sfx.AnimalCamel;
                case AnimalKind.Elephant: return Sfx.AnimalElephant;
                case AnimalKind.Deer: return Sfx.AnimalDeer;
                case AnimalKind.Monkey: return Sfx.AnimalMonkey;
                case AnimalKind.Yak: return Sfx.AnimalYak;
                case AnimalKind.Rhino: return Sfx.AnimalRhino;
                case AnimalKind.Tiger: return Sfx.AnimalTiger;
                default: return Sfx.AnimalCow;
            }
        }

        // The runner is passing a group of animals: play their call (only while running)
        private void OnAnimalPassed(AnimalKind kind)
        {
            if (game != null && game.State != GameState.Running) return;
            PlayEffect(AnimalCall(kind), 1f);
        }

        // ------------------------------------------------------------------
        // Reacting to the game
        // ------------------------------------------------------------------

        // The screen changed: pause sounds in the pause menu, play the start and crash tunes
        private void OnStateChanged(GameState oldState, GameState newState)
        {
            AudioListener.pause = newState == GameState.Paused || adPlaying;

            if (newState == GameState.Running && oldState != GameState.Paused)
            {
                gameOverPlayer.Stop(); // a continued run: no crash tune
                PlayEffect(Sfx.Go, 1f);
            }
            else if (newState == GameState.GameOver && game != null && game.TripEnded)
            {
                PlayEffect(Sfx.CityChime, 1f); // the player chose to end the trip: a happy chime, not the sad tune
            }
            else if (newState == GameState.GameOver && SoundOn)
            {
                gameOverPlayer.clip = effectClips[(int)Sfx.GameOver];
                gameOverPlayer.volume = SoundEffects.Volume(Sfx.GameOver);
                gameOverPlayer.PlayDelayed(GameOverTuneDelay);
            }
        }

        // Runner actions
        private void OnJumped() { PlayEffect(Sfx.Jump, 1f); }
        private void OnLanded() { PlayEffect(Sfx.Land, 1f); }
        private void OnSlideStarted() { PlayEffect(Sfx.Slide, 1f); }
        private void OnLaneChanged() { PlayEffect(Sfx.Lane, 1f); }
        private void OnStumbled() { PlayEffect(Sfx.Stumble, 1f); }
        private void OnCrashed() { PlayEffect(Sfx.Crash, 1f); }

        // +1 point for clearing an obstacle
        private void OnPointScored(int total) { PlayEffect(Sfx.Point, 1f); }

        // The shield saved the runner
        private void OnShieldUsed() { PlayEffect(Sfx.Shield, 1f); }

        // A road was chosen at a split
        private void OnRoadChosen(JourneyLeg leg, int side) { PlayEffect(Sfx.RoadChosen, 1f); }

        // A coin: quick coins in a row climb up the scale, which feels great
        private void OnCoinCollected(int total)
        {
            coinCombo = Time.time - lastCoinTime < CoinComboSeconds ? coinCombo + 1 : 0;
            lastCoinTime = Time.time;
            int semitones = CoinComboSemitones[Mathf.Min(coinCombo, CoinComboSemitones.Length - 1)];
            PlayEffect(Sfx.Coin, Mathf.Pow(2f, semitones / 12f));
        }

        // A sudden obstacle started its warning: honk (but not several times at once)
        private void OnSuddenWarning(int lane, float secondsUntilArrival)
        {
            if (Time.time - lastWarningTime < WarningRepeatSeconds) return;
            lastWarningTime = Time.time;
            PlayEffect(Sfx.Warning, 1f);
        }
    }
}
