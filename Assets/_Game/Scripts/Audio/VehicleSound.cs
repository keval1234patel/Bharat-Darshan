using InfiniteRoad.Core;
using UnityEngine;

namespace InfiniteRoad.Audio
{
    // VehicleSound gives an auto-rickshaw, tempo or motorbike on the road its own engine sound.
    // The sound comes from the vehicle itself (3D sound): quiet in the distance, loud as the runner
    // passes, fading behind. Its pitch drops a little once it is behind, like a real pass-by.
    // Some vehicles honk once as the runner comes close ("paa-paa" for autos, "peep-peep" for bikes).
    // To save the phone's sound channels, a vehicle only plays while the camera is near it.
    public class VehicleSound : MonoBehaviour
    {
        // Distances (metres)
        private const float HearingDistance = 34f;   // starts playing when the camera is this close
        private const float FullVolumeDistance = 2.5f; // full loudness inside this distance
        private const float SilentDistance = 30f;     // fades to nothing at this distance

        // Pass-by pitch: a little higher while coming closer, a little lower once behind
        private const float PassPitchShift = 0.06f;   // 6 % up or down
        private const float PassPitchSoftness = 5f;   // metres over which the pitch slides from high to low

        // Honking: chance that a vehicle honks, and the distance ahead of the camera where it does
        private const float HonkChance = 0.35f;
        private const float HonkNearest = 8f;
        private const float HonkFarthest = 20f;

        // Loudness of the engine and horn
        private const float EngineVolume = 0.55f;
        private const float HornVolume = 0.8f;

        // Each vehicle's engine runs at a slightly different speed, so a row of autos does not sound identical
        private const float PitchVariety = 0.08f;

        private VehicleVoice voice;       // what kind of engine this is
        private bool mayHonk;             // false for vehicles whose honk is played elsewhere (the oncoming auto)
        private AudioSource engine;       // the 3D engine player (created on first use)
        private float basePitch = 1f;     // this vehicle's own engine speed
        private bool honkDecided;         // the honk chance was already rolled
        private static Transform listener; // the camera (where the "ears" are), shared by every vehicle

        // Adds an engine sound to a vehicle while the game is running (does nothing in the editor tools)
        public static void Attach(GameObject vehicle, VehicleVoice voice, bool mayHonk)
        {
            if (!Application.isPlaying || vehicle == null) return;
            VehicleSound sound = vehicle.AddComponent<VehicleSound>();
            sound.voice = voice;
            sound.mayHonk = mayHonk;
        }

        // Start: picks this vehicle's engine speed
        private void Start()
        {
            basePitch = 1f + Random.Range(-PitchVariety, PitchVariety);
        }

        // Update: plays the engine only when near, sets the pass-by pitch, and maybe honks
        private void Update()
        {
            if (!FindListener()) return;

            Vector3 offset = transform.position - listener.position;
            float distance = offset.magnitude;
            // Engines go quiet after a crash, so the "disappointed" tune is heard on its own
            bool crashed = GameManager.Instance != null && GameManager.Instance.State == GameState.GameOver;
            bool shouldPlay = GameAudio.SoundOn && !crashed && distance < HearingDistance && GameAudio.EngineClip(voice) != null;

            if (!shouldPlay)
            {
                if (engine != null && engine.isPlaying) engine.Stop();
                return;
            }

            if (engine == null) CreateEngine();
            if (!engine.isPlaying)
            {
                // Start somewhere random in the loop so nearby vehicles are not in step
                engine.time = Random.Range(0f, engine.clip.length * 0.9f);
                engine.Play();
            }

            // Quieter while a river or an animal is heard (see GameAudio.BackgroundShare)
            engine.volume = EngineVolume * GameAudio.BackgroundShare;

            // Ahead of the camera = coming closer = slightly higher; behind = going away = lower
            float ahead = Mathf.Clamp(offset.z / PassPitchSoftness, -1f, 1f);
            engine.pitch = basePitch * (1f + PassPitchShift * ahead);

            TryHonk(offset.z);
        }

        // Honks once, sometimes, when the runner gets close behind
        private void TryHonk(float distanceAhead)
        {
            if (!mayHonk || honkDecided) return;
            if (distanceAhead < HonkNearest || distanceAhead > HonkFarthest) return;

            honkDecided = true; // only roll the chance once per vehicle
            if (Random.value > HonkChance) return;

            AudioClip horn = GameAudio.HornClip(voice);
            if (horn != null) engine.PlayOneShot(horn, HornVolume / EngineVolume);
        }

        // Makes the 3D sound player for the engine
        private void CreateEngine()
        {
            engine = gameObject.AddComponent<AudioSource>();
            engine.clip = GameAudio.EngineClip(voice);
            engine.loop = true;
            engine.playOnAwake = false;
            engine.volume = EngineVolume;
            engine.spatialBlend = 1f;                     // fully 3D: comes from the vehicle
            engine.rolloffMode = AudioRolloffMode.Linear; // a smooth, even fade with distance
            engine.minDistance = FullVolumeDistance;
            engine.maxDistance = SilentDistance;
            engine.dopplerLevel = 0f;  // our own pass-by pitch instead (the world sometimes jumps back, which would glitch)
            engine.spread = 60f;       // not hard left/right, softer and more natural
            engine.priority = 160;     // less important than music and effects if channels run out
        }

        // Finds the camera's position once (the "ears"); false if there is no camera yet
        private static bool FindListener()
        {
            if (listener != null) return true;
            AudioListener ears = FindFirstObjectByType<AudioListener>();
            if (ears == null) return false;
            listener = ears.transform;
            return true;
        }
    }
}
