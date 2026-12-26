using System;
using InfiniteRoad.Core;
using InfiniteRoad.Player;
using UnityEngine;

namespace InfiniteRoad.World
{
    // SuddenTimings holds every timing for sudden obstacles, measured in SECONDS BEFORE THE RUNNER ARRIVES.
    // Using seconds (not meters) keeps them fair at any speed: at top speed the warning comes from
    // further away, so the reaction time stays the same.
    // Step 6 (difficulty levels) can make these shorter (Hard) or longer (Easy).
    [Serializable]
    public class SuddenTimings
    {
        [Header("Oncoming van")]
        [Tooltip("Seconds before meeting the runner when the van appears out of the haze.")]
        public float vanAppearSeconds = 6f;

        [Tooltip("Seconds before meeting when the van flashes its lights and the lane alert shows.")]
        public float vanWarningSeconds = 3.2f;

        [Tooltip("How fast the van drives towards the runner (m/s).")]
        public float vanSpeed = 11f;

        [Header("Pop-up blocker")]
        [Tooltip("The blocker is fully up this many seconds before the runner arrives.")]
        public float popUpRaisedLead = 1.0f;

        [Tooltip("Seconds the blocker takes to rise.")]
        public float popUpRiseDuration = 0.3f;

        [Tooltip("Seconds the amber lamps flash before the blocker starts rising.")]
        public float popUpWarningSeconds = 1.1f;

        [Header("Barrier gate")]
        [Tooltip("The gate is fully closed this many seconds before the runner arrives.")]
        public float gateClosedLead = 1.1f;

        [Tooltip("Seconds the gate arm takes to swing down.")]
        public float gateCloseDuration = 0.55f;

        [Tooltip("Seconds the red lamps flash before the arm starts moving.")]
        public float gateWarningSeconds = 1.0f;

        // How far ahead of the meeting point the van starts (its lane must stay clear of other obstacles up to here)
        public float VanTravelDistance => vanSpeed * vanAppearSeconds;

        // Returns a copy where every warning and "ready before arrival" time is multiplied by warningMultiplier.
        // Easy (> 1) warns earlier, Hard (< 1) warns later. Movement times (rise, swing) and the
        // physics (van speed, gravity, drop height) stay the same, so obstacles look the same in every mode.
        public SuddenTimings Scaled(float warningMultiplier)
        {
            float m = Mathf.Max(warningMultiplier, 0.1f); // a zero or negative value would remove the warnings entirely
            SuddenTimings copy = (SuddenTimings)MemberwiseClone();
            copy.vanAppearSeconds *= m;
            copy.vanWarningSeconds *= m;
            copy.popUpRaisedLead *= m;
            copy.popUpWarningSeconds *= m;
            copy.gateClosedLead *= m;
            copy.gateWarningSeconds *= m;
            return copy;
        }
    }

    // SuddenObstacle is the base for every obstacle that appears or moves in front of the runner.
    // Each frame it works out how many seconds remain until the runner reaches it, and the
    // obstacle type uses that number to decide what to show: nothing yet, a warning, the obstacle
    // moving into place, or the obstacle ready. Because everything depends on "seconds until arrival",
    // the warning time is always the same no matter how fast the runner is going.
    [DefaultExecutionOrder(-50)] // move before the player checks for collisions this frame
    public abstract class SuddenObstacle : MonoBehaviour
    {
        // Raised once when a sudden obstacle starts warning: (lane 0-2, seconds until the runner arrives).
        // The HUD uses it to show a lane alert.
        public static event Action<int, float> WarningRaised;


        // Timings shared with the spawner
        protected SuddenTimings Timings { get; private set; }

        // Which lane this obstacle is in (0 = left, 1 = middle, 2 = right)
        protected int Lane { get; private set; }

        // True once the warning event has been sent (it is sent only once)
        private bool warningSent;

        // Re-used to change lamp brightness without creating new materials
        private static MaterialPropertyBlock lampBlock;

        // Seconds before arrival when this obstacle starts warning the player
        protected abstract float WarningTime { get; }

        // Shows the obstacle as it should look with "secondsUntilArrival" left.
        // clock is a running time value used to blink lamps.
        protected abstract void ApplyTime(float secondsUntilArrival, float clock);

        // Called by the factory after building the obstacle
        public void Initialize(int lane, SuddenTimings timings)
        {
            Lane = lane;
            Timings = timings;
            ApplyTime(float.PositiveInfinity, 0f); // start in the "not visible yet" state
        }

        // Update runs every frame
        private void Update()
        {
            GameManager game = GameManager.Instance;
            PlayerController player = PlayerController.Current;
            if (game == null || player == null || Timings == null) return;

            // Freeze in place while paused or after a crash (a crashed van stays where it hit)
            if (game.State != GameState.Running && game.State != GameState.Ready) return;

            // Seconds until the runner reaches this obstacle
            float speed = Mathf.Max(game.CurrentSpeed, 0.1f);
            float secondsUntilArrival = (transform.position.z - player.transform.position.z) / speed;

            // Tell the HUD once, when the warning starts
            if (!warningSent && game.State == GameState.Running && secondsUntilArrival > 0f && secondsUntilArrival <= WarningTime)
            {
                warningSent = true;
                WarningRaised?.Invoke(Lane, secondsUntilArrival);
            }

            ApplyTime(secondsUntilArrival, Time.time);

            // The collision box may have moved; let the physics system know before the player checks it
            Physics.SyncTransforms();
        }

        // Shows the obstacle at a chosen moment without playing (used by the editor preview screenshots)
        public void PreviewAt(float secondsUntilArrival)
        {
            ApplyTime(secondsUntilArrival, 0.1f);
        }

        // Sets how brightly a lamp glows (only on this one object, the shared material is untouched)
        protected static void SetGlow(Renderer lamp, Color color, float intensity, int materialSlot = 0)
        {
            if (lamp == null) return;
            if (lampBlock == null) lampBlock = new MaterialPropertyBlock();
            lamp.GetPropertyBlock(lampBlock, materialSlot);
            lampBlock.SetColor("_EmissionColor", color * intensity);
            lamp.SetPropertyBlock(lampBlock, materialSlot);
        }

        // A blinking on/off value: 1 when on, 0 when off, "timesPerSecond" blinks every second
        protected static float Blink(float clock, float timesPerSecond, float offset = 0f)
        {
            return Mathf.Repeat(clock * timesPerSecond + offset, 1f) < 0.5f ? 1f : 0f;
        }

        // Clears the events when play mode starts, so old listeners are never called
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetEvents()
        {
            WarningRaised = null;
        }
    }
}
