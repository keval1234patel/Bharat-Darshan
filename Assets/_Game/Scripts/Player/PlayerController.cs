using System;
using InfiniteRoad.Core;
using InfiniteRoad.Input;
using InfiniteRoad.World;
using UnityEngine;

namespace InfiniteRoad.Player
{
    // PlayerController moves the runner. The runner:
    //  - always runs forward (it cannot stop), at the speed the GameManager sets
    //  - switches between 3 lanes
    //  - jumps over low obstacles and slides under high ones
    //  - crashes when it runs INTO an obstacle, but only stumbles when it bumps one from the SIDE
    //
    // Collisions are checked by the script itself (capsule "sweeps") instead of relying on physics
    // events, because at 26 m/s the runner moves almost half a meter per frame and could skip
    // straight through a thin obstacle otherwise.
    [RequireComponent(typeof(PlayerInputReader))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Lane changes")]
        [Tooltip("Roughly how long a lane change takes (seconds). Lower = snappier.")]
        [SerializeField] private float laneChangeSmoothTime = 0.075f;

        [Header("Jumping")]
        [Tooltip("How high the feet get at the top of a jump (meters).")]
        [SerializeField] private float jumpHeight = 1.45f;

        [Tooltip("Gravity while in the air. Higher than real gravity, so jumps feel snappy.")]
        [SerializeField] private float gravity = 34f;

        [Tooltip("Downward speed when the player slides while in the air (quick drop).")]
        [SerializeField] private float fastFallSpeed = 28f;

        [Header("Sliding")]
        [Tooltip("How long a slide lasts (seconds).")]
        [SerializeField] private float slideDuration = 0.75f;

        [Header("Forgiveness")]
        [Tooltip("A jump pressed this many seconds before landing still happens on landing.")]
        [SerializeField] private float jumpBufferTime = 0.15f;

        [Tooltip("Seconds after a side bump during which another bump is ignored.")]
        [SerializeField] private float stumbleCooldown = 0.5f;

        [Header("Body size for collisions")]
        [Tooltip("Radius of the runner's collision capsule.")]
        [SerializeField] private float bodyRadius = 0.28f;

        [Tooltip("Height of the collision capsule when running.")]
        [SerializeField] private float standingHeight = 1.75f;

        [Tooltip("Height of the collision capsule when sliding.")]
        [SerializeField] private float slidingHeight = 0.85f;

        // ---------- Events other scripts can listen to ----------
        public event Action Jumped;       // the runner took off
        public event Action Landed;       // the runner touched the ground again
        public event Action SlideStarted; // the runner started sliding
        public event Action LaneChanged;  // the runner moved to another lane
        public event Action Stumbled;     // the runner bumped something from the side
        public event Action Crashed;      // the runner ran into an obstacle (game over)

        // ---------- State other scripts can read ----------
        public bool IsGrounded { get; private set; } = true;  // true when feet are on the road
        public bool IsSliding => slideTimer > 0f;              // true during a slide
        public bool IsCrashed { get; private set; }            // true after a crash
        public float LateralVelocity => lateralVelocity;       // sideways speed (used for leaning)
        public int CurrentLane => targetLane;                  // 0 = left, 1 = middle, 2 = right

        // The lane the runner is moving to, and the one it came from (for bouncing back after a bump)
        private int targetLane = 1;
        private int previousLane = 1;

        // Current sideways speed, managed by SmoothDamp
        private float lateralVelocity;

        // Current up/down speed
        private float verticalVelocity;

        // Time left in the current slide
        private float slideTimer;

        // Timers for actions requested in the air, to be done on landing
        private float bufferedJumpTimer;
        private bool slideOnLanding;

        // Time left before another side bump counts
        private float stumbleTimer;

        // Speed of the body after a crash (it slides back a little and stops)
        private float crashVelocity;

        // References to other components
        private PlayerInputReader input;
        private GameManager game;

        // After continuing from a crash the runner cannot crash again for this many seconds
        private const float ContinueGraceSeconds = 1.5f;

        // After a shield saves the runner, obstacles are ignored for this many seconds (to get past the one it hit)
        private const float ShieldGraceSeconds = 1.2f;

        // While obstacles are ignored the runner blinks this many times per second, so the player can see it
        private const float GraceBlinksPerSecond = 8f;

        // Seconds left in which obstacles are ignored (after a continue, or after a shield saved the runner)
        private float graceTimer;

        // The runner's visible parts (for the blinking), found once
        private Renderer[] bodyRenderers;

        // Where the runner was when it crashed (it gets up there again after a continue)
        private Vector3 crashPosition;

        // Re-used arrays for collision checks (avoids creating garbage every frame)
        private readonly Collider[] overlapResults = new Collider[8];
        private readonly RaycastHit[] sweepResults = new RaycastHit[8];

        // Re-used list for finding obstacles the runner jumped over or slid under (avoids garbage)
        private readonly Collider[] clearedResults = new Collider[8];

        // Height of the space checked above the road for obstacles being passed (taller than any obstacle, meters)
        private const float ClearedCheckHeight = 6f;

        // The runner in the current scene, so obstacles can check how far away it is
        public static PlayerController Current { get; private set; }

        // Awake runs when the object is created; find the input reader and register as the current runner
        private void Awake()
        {
            input = GetComponent<PlayerInputReader>();
            Current = this;
        }

        // OnDestroy runs when the scene closes; forget the static reference
        private void OnDestroy()
        {
            if (Current == this) Current = null;
            if (game != null) game.StateChanged -= OnStateChanged;
        }

        // OnEnable: start listening to input and world shifts
        private void OnEnable()
        {
            input.CommandIssued += OnCommand;
            WorldShift.Shifted += OnWorldShifted;
        }

        // OnDisable: stop listening
        private void OnDisable()
        {
            input.CommandIssued -= OnCommand;
            WorldShift.Shifted -= OnWorldShifted;
        }

        // Start runs before the first frame; find the GameManager and stand in the middle lane
        private void Start()
        {
            game = GameManager.Instance;
            if (game != null) game.StateChanged += OnStateChanged;
            transform.position = new Vector3(StreetLayout.LaneToX(targetLane), 0f, transform.position.z);
        }

        // ------------------------------------------------------------------
        // Input
        // ------------------------------------------------------------------

        // Reacts to a move command from the input reader
        private void OnCommand(RunnerCommand command)
        {
            // Commands only work during a run
            if (game == null || game.State != GameState.Running || IsCrashed) return;

            switch (command)
            {
                case RunnerCommand.Left: ChangeLane(-1); break;
                case RunnerCommand.Right: ChangeLane(1); break;
                case RunnerCommand.Jump: RequestJump(); break;
                case RunnerCommand.Slide: RequestSlide(); break;
            }
        }

        // Moves to a lane (0 = left, 2 = right), one step at a time. Used when the player taps a road's name at a split.
        public void MoveToLane(int lane)
        {
            if (game == null || game.State != GameState.Running || IsCrashed) return;
            int wanted = Mathf.Clamp(lane, 0, StreetLayout.LaneCount - 1);
            while (targetLane != wanted) ChangeLane(wanted > targetLane ? 1 : -1);
        }

        // Moves one lane to the left (-1) or right (+1), if there is a lane there
        private void ChangeLane(int direction)
        {
            int newLane = Mathf.Clamp(targetLane + direction, 0, StreetLayout.LaneCount - 1);
            if (newLane == targetLane) return; // already in the outer lane
            previousLane = targetLane;
            targetLane = newLane;
            LaneChanged?.Invoke();
        }

        // Jumps now if on the ground, otherwise remembers the request for a moment
        private void RequestJump()
        {
            if (IsGrounded) Jump();
            else bufferedJumpTimer = jumpBufferTime;
        }

        // Slides now if on the ground; in the air, drops quickly and slides on landing
        private void RequestSlide()
        {
            if (IsGrounded)
            {
                StartSlide();
            }
            else
            {
                verticalVelocity = Mathf.Min(verticalVelocity, -fastFallSpeed);
                slideOnLanding = true;
                bufferedJumpTimer = 0f;
            }
        }

        // Launches the runner upwards. The speed is worked out so the jump reaches exactly jumpHeight.
        private void Jump()
        {
            slideTimer = 0f; // a jump cancels a slide
            verticalVelocity = Mathf.Sqrt(2f * gravity * jumpHeight);
            IsGrounded = false;
            bufferedJumpTimer = 0f;
            Jumped?.Invoke();
        }

        // Starts a slide
        private void StartSlide()
        {
            slideTimer = slideDuration;
            slideOnLanding = false;
            SlideStarted?.Invoke();
        }

        // ------------------------------------------------------------------
        // Movement
        // ------------------------------------------------------------------

        // Update runs once per frame and moves the runner
        private void Update()
        {
            if (game == null) return;

            if (IsCrashed)
            {
                UpdateCrashMotion();
                return;
            }

            // Only move during a run
            if (game.State != GameState.Running) return;

            float deltaTime = Time.deltaTime;
            Vector3 previousPosition = transform.position;
            Vector3 position = previousPosition;

            // Forward: always running
            position.z += game.CurrentSpeed * deltaTime;

            // Sideways: glide smoothly towards the middle of the target lane
            float targetX = StreetLayout.LaneToX(targetLane);
            position.x = Mathf.SmoothDamp(position.x, targetX, ref lateralVelocity, laneChangeSmoothTime, Mathf.Infinity, deltaTime);

            // Up and down: gravity pulls the runner back to the road
            if (!IsGrounded)
            {
                verticalVelocity -= gravity * deltaTime;
                position.y += verticalVelocity * deltaTime;
                if (position.y <= 0f)
                {
                    position.y = 0f;
                    Land();
                }
            }

            // Count down timers
            if (slideTimer > 0f) slideTimer -= deltaTime;
            if (bufferedJumpTimer > 0f) bufferedJumpTimer -= deltaTime;
            if (stumbleTimer > 0f) stumbleTimer -= deltaTime;
            if (graceTimer > 0f) graceTimer -= deltaTime;
            UpdateGraceBlink();

            transform.position = position;

            // Just after a continue the runner passes through anything (it blinks back into the run)
            if (graceTimer <= 0f) CheckCollisions(previousPosition, position);

            // Still running after that: obstacles passed over or under in this lane give a point
            if (graceTimer <= 0f && !IsCrashed) CheckClearedObstacles(previousPosition, position);
        }

        // Touches down after a jump, then does any action that was requested in the air
        private void Land()
        {
            IsGrounded = true;
            verticalVelocity = 0f;
            Landed?.Invoke();

            if (slideOnLanding) StartSlide();
            else if (bufferedJumpTimer > 0f) Jump();
        }

        // After a crash the body is knocked back a little and comes to rest
        private void UpdateCrashMotion()
        {
            float deltaTime = Time.deltaTime;
            crashVelocity = Mathf.MoveTowards(crashVelocity, 0f, 9f * deltaTime);
            verticalVelocity -= gravity * deltaTime;

            Vector3 position = transform.position;
            position.z += crashVelocity * deltaTime;
            position.y = Mathf.Max(0f, position.y + verticalVelocity * deltaTime);
            if (position.y <= 0f) verticalVelocity = 0f;
            transform.position = position;
        }

        // ------------------------------------------------------------------
        // Collisions
        // ------------------------------------------------------------------

        // Looks for obstacles touching the runner's body, or passed through since the last frame
        private void CheckCollisions(Vector3 fromPosition, Vector3 toPosition)
        {
            GetCapsule(toPosition, out Vector3 bottom, out Vector3 top);

            // 1) Is the body touching an obstacle right now?
            int overlapCount = Physics.OverlapCapsuleNonAlloc(bottom, top, bodyRadius, overlapResults, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < overlapCount; i++)
            {
                if (TryHandleHit(overlapResults[i], fromPosition)) return;
            }

            // 2) Did the body pass through an obstacle between frames (possible at high speed)?
            Vector3 movement = toPosition - fromPosition;
            float distance = movement.magnitude;
            if (distance < 0.0001f) return;

            GetCapsule(fromPosition, out Vector3 fromBottom, out Vector3 fromTop);
            int sweepCount = Physics.CapsuleCastNonAlloc(fromBottom, fromTop, bodyRadius, movement / distance, sweepResults, distance, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < sweepCount; i++)
            {
                if (TryHandleHit(sweepResults[i].collider, fromPosition)) return;
            }
        }

        // Gives a point for every jump-over or slide-under obstacle whose middle the runner passed
        // this frame while lined up with it (in its lane) without touching it.
        // Lane-blocking obstacles give nothing (they are dodged by changing lane, not jumped).
        private void CheckClearedObstacles(Vector3 fromPosition, Vector3 toPosition)
        {
            float startZ = fromPosition.z, endZ = toPosition.z;
            if (endZ <= startZ) return; // not moving forward (should not happen during a run)

            // A thin, tall box covering the stretch of lane the runner moved through this frame
            Vector3 center = new Vector3(toPosition.x, ClearedCheckHeight * 0.5f, (startZ + endZ) * 0.5f);
            Vector3 halfSize = new Vector3(bodyRadius, ClearedCheckHeight * 0.5f, (endZ - startZ) * 0.5f);
            int count = Physics.OverlapBoxNonAlloc(center, halfSize, clearedResults, Quaternion.identity, ~0, QueryTriggerInteraction.Collide);

            for (int i = 0; i < count; i++)
            {
                Obstacle obstacle = clearedResults[i].GetComponentInParent<Obstacle>();
                if (obstacle == null || obstacle.Cleared || obstacle.Action == ObstacleAction.Dodge) continue;

                // Count it once its middle is passed, and only when the runner was really over or under it
                Bounds bounds = clearedResults[i].bounds;
                if (bounds.center.z <= startZ || bounds.center.z > endZ) continue;
                if (Mathf.Abs(toPosition.x - bounds.center.x) > bounds.extents.x) continue;

                obstacle.Cleared = true;
                game.AddPoint();
            }
        }

        // Works out the top and bottom points of the body capsule (shorter while sliding)
        private void GetCapsule(Vector3 feetPosition, out Vector3 bottom, out Vector3 top)
        {
            float height = IsSliding ? slidingHeight : standingHeight;
            bottom = feetPosition + Vector3.up * bodyRadius;
            top = feetPosition + Vector3.up * (height - bodyRadius);
        }

        // Decides what touching an obstacle means: a crash (from the front or from above)
        // or just a stumble (bumped from the side while changing lanes). Returns true if handled.
        private bool TryHandleHit(Collider hitCollider, Vector3 fromPosition)
        {
            if (hitCollider == null) return false;
            Obstacle obstacle = hitCollider.GetComponentInParent<Obstacle>();
            if (obstacle == null) return false; // not an obstacle (should not happen, but be safe)

            // Right after a side bump the body may still touch the obstacle for a few frames
            // while it bounces back; that contact must not count as a crash
            if (stumbleTimer > 0f) return true;

            Bounds bounds = hitCollider.bounds;

            // Was the runner already lined up with the obstacle (same lane) on the previous frame?
            bool wasInSameLane = Mathf.Abs(fromPosition.x - bounds.center.x) < bounds.extents.x + bodyRadius - 0.05f;

            if (wasInSameLane)
            {
                // Hit from the front (or landed on it): a shield from the shop saves the run once
                // (the runner blinks and passes through); otherwise it is game over
                if (game.TryUseShield()) graceTimer = ShieldGraceSeconds;
                else Crash();
            }
            else
            {
                // Hit from the side: bounce back to the lane the runner came from
                Stumble();
            }
            return true;
        }

        // Blinks the runner while obstacles are ignored, and makes sure it is fully visible afterwards
        private void UpdateGraceBlink()
        {
            if (bodyRenderers == null) bodyRenderers = GetComponentsInChildren<Renderer>();
            bool visible = graceTimer <= 0f || Mathf.Repeat(Time.time * GraceBlinksPerSecond, 1f) < 0.6f;
            foreach (Renderer part in bodyRenderers)
            {
                if (part != null && part.enabled != visible) part.enabled = visible;
            }
        }

        // Bounces back to the previous lane with a short wobble
        private void Stumble()
        {
            if (stumbleTimer > 0f) return;
            stumbleTimer = stumbleCooldown;

            int bounceLane = previousLane;
            previousLane = targetLane;
            targetLane = bounceLane;
            lateralVelocity *= -0.4f; // push away from the obstacle straight away
            Stumbled?.Invoke();
        }

        // Ends the run
        private void Crash()
        {
            if (IsCrashed) return;
            IsCrashed = true;
            crashPosition = transform.position;
            slideTimer = 0f;
            crashVelocity = -Mathf.Min(6f, game.CurrentSpeed * 0.35f); // knocked backwards by the impact
            verticalVelocity = Mathf.Max(verticalVelocity, 2.5f);      // and slightly upwards
            IsGrounded = false;
            game.PlayerCrashed();
            Crashed?.Invoke();
        }

        // Called by WorldShift: move with the rest of the world
        private void OnWorldShifted(Vector3 offset)
        {
            transform.position += offset;
            crashPosition += offset;
        }

        // The game state changed: after a crash the run may continue (the player watched an ad)
        private void OnStateChanged(GameState oldState, GameState newState)
        {
            if (oldState == GameState.GameOver && newState == GameState.Running) GetUp();
        }

        // Stands up where the crash happened, in the same lane, ready to run on
        private void GetUp()
        {
            IsCrashed = false;
            IsGrounded = true;
            verticalVelocity = 0f;
            crashVelocity = 0f;
            slideTimer = 0f;
            stumbleTimer = 0f;
            bufferedJumpTimer = 0f;
            slideOnLanding = false;
            lateralVelocity = 0f;
            graceTimer = ContinueGraceSeconds;
            transform.position = new Vector3(StreetLayout.LaneToX(targetLane), 0f, crashPosition.z);
        }

        // Draws the collision capsule in the Scene view (editor only), to help tune sizes
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            GetCapsule(transform.position, out Vector3 bottom, out Vector3 top);
            Gizmos.DrawWireSphere(bottom, bodyRadius);
            Gizmos.DrawWireSphere(top, bodyRadius);
        }
    }
}
