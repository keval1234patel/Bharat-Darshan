using InfiniteRoad.Core;
using InfiniteRoad.Player;
using UnityEngine;

namespace InfiniteRoad.CameraSystem
{
    // CameraRig controls the game camera:
    //  - On the start screen it shows the runner from the front-side, like a character close-up.
    //  - When the run starts it swoops smoothly behind the runner into the chase view.
    //  - While running it follows lane changes with a little delay and partly follows jumps.
    //  - The field of view widens with speed, which makes high speed feel faster.
    //  - It adapts to portrait (phone) and landscape (PC) screens.
    //  - It shakes on side bumps and crashes.
    [RequireComponent(typeof(Camera))]
    [DefaultExecutionOrder(200)] // run after the player and the animator have moved
    public class CameraRig : MonoBehaviour
    {
        [Header("Target")]
        [Tooltip("The runner to follow.")]
        [SerializeField] private PlayerController target;

        [Header("Chase view (while running)")]
        [Tooltip("Camera position relative to the runner.")]
        [SerializeField] private Vector3 chaseOffset = new Vector3(0f, 3.0f, -6.0f);

        [Tooltip("Point the camera looks at, relative to the runner (ahead of it, to see obstacles coming).")]
        [SerializeField] private Vector3 chaseLookOffset = new Vector3(0f, 1.2f, 8f);

        [Tooltip("How much of the runner's sideways movement the camera copies (1 = all of it).")]
        [Range(0f, 1f)]
        [SerializeField] private float laneFollowAmount = 0.75f;

        [Tooltip("How much of a jump's height the camera copies.")]
        [Range(0f, 1f)]
        [SerializeField] private float jumpFollowAmount = 0.35f;

        [Tooltip("How quickly the camera catches up sideways (higher = tighter).")]
        [SerializeField] private float followSharpness = 7f;

        [Header("Start screen view")]
        [Tooltip("Camera position relative to the runner on the start screen.")]
        [SerializeField] private Vector3 introOffset = new Vector3(2.3f, 1.45f, 3.4f);

        [Tooltip("Point the camera looks at on the start screen.")]
        [SerializeField] private Vector3 introLookOffset = new Vector3(0.2f, 1.1f, 0f);

        [Tooltip("Seconds the swoop from start view to chase view takes.")]
        [SerializeField] private float introBlendDuration = 1.2f;

        [Header("Field of view")]
        [Tooltip("Horizontal field of view to aim for, in degrees. Keeps all lanes visible on any screen shape.")]
        [SerializeField] private float horizontalFov = 75f;

        [Tooltip("Smallest and largest allowed vertical field of view.")]
        [SerializeField] private Vector2 verticalFovLimits = new Vector2(52f, 88f);

        [Tooltip("Extra field of view at top speed.")]
        [SerializeField] private float speedFovBoost = 9f;

        // The camera component
        private Camera cam;

        // The camera's smoothed sideways and vertical follow positions
        private float smoothedX;
        private float smoothedY;

        // How far through the swoop from the start view to the chase view (0..1)
        private float introBlend;

        // Remaining shake time and its strength
        private float shakeTimer;
        private float shakeDuration;
        private float shakeStrength;

        // Awake runs when the object is created
        private void Awake()
        {
            cam = GetComponent<Camera>();
        }

        // OnEnable: listen to the player's bumps and crashes, and to world shifts
        private void OnEnable()
        {
            WorldShift.Shifted += OnWorldShifted;
            if (target != null)
            {
                target.Stumbled += OnStumbled;
                target.Crashed += OnCrashed;
            }
        }

        // OnDisable: stop listening
        private void OnDisable()
        {
            WorldShift.Shifted -= OnWorldShifted;
            if (target != null)
            {
                target.Stumbled -= OnStumbled;
                target.Crashed -= OnCrashed;
            }
        }

        // Start: put the camera in place immediately (no swoop on the first frame)
        private void Start()
        {
            if (target == null) return;
            smoothedX = target.transform.position.x;
            smoothedY = 0f;
            SnapToIntroView();
        }

        // Places the camera at the start-screen view right away (also used by the editor preview)
        public void SnapToIntroView()
        {
            if (target == null) return;
            Vector3 runner = target.transform.position;
            transform.position = runner + introOffset;
            transform.rotation = Quaternion.LookRotation(runner + introLookOffset - transform.position);
        }

        // Places the camera at the chase view right away (used by the editor preview)
        public void SnapToChaseView()
        {
            if (target == null) return;
            introBlend = 1f;
            smoothedX = target.transform.position.x;
            Vector3 runner = target.transform.position;
            transform.position = new Vector3(smoothedX * laneFollowAmount, chaseOffset.y, runner.z + chaseOffset.z);
            transform.rotation = Quaternion.LookRotation(new Vector3(smoothedX * laneFollowAmount, 0f, runner.z) + chaseLookOffset - transform.position);
            if (cam == null) cam = GetComponent<Camera>();
            cam.fieldOfView = CalculateVerticalFov(0f);
        }

        // LateUpdate runs after everything has moved: place the camera
        private void LateUpdate()
        {
            if (target == null) return;

            float deltaTime = Time.deltaTime;
            GameManager game = GameManager.Instance;
            Vector3 runner = target.transform.position;

            // Advance the swoop once the run has started
            bool started = game != null && game.State != GameState.Ready;
            if (started) introBlend = Mathf.MoveTowards(introBlend, 1f, deltaTime / introBlendDuration);

            // Smoothly follow the runner sideways and (partly) upwards
            float follow = 1f - Mathf.Exp(-followSharpness * deltaTime);
            smoothedX = Mathf.Lerp(smoothedX, runner.x, follow);
            smoothedY = Mathf.Lerp(smoothedY, runner.y, follow);

            // The chase view
            Vector3 chaseAnchor = new Vector3(smoothedX * laneFollowAmount, smoothedY * jumpFollowAmount, runner.z);
            Vector3 chasePosition = chaseAnchor + chaseOffset;
            Vector3 chaseLook = chaseAnchor + chaseLookOffset;

            // The start-screen view, with a slow gentle drift so the scene feels alive
            float drift = Mathf.Sin(Time.time * 0.35f) * 0.25f;
            Vector3 introPosition = runner + introOffset + new Vector3(drift, drift * 0.2f, 0f);
            Vector3 introLook = runner + introLookOffset;

            // Blend between the two views with an ease-in-out curve
            float t = Mathf.SmoothStep(0f, 1f, introBlend);
            Vector3 position = Vector3.Lerp(introPosition, chasePosition, t);
            Vector3 look = Vector3.Lerp(introLook, chaseLook, t);

            // Add shake
            position += CalculateShake(deltaTime);

            transform.position = position;
            transform.rotation = Quaternion.LookRotation(look - position);

            // Field of view: fits the screen shape, plus extra at high speed
            float speedFactor = game != null ? game.Difficulty : 0f;
            float targetFov = Mathf.Lerp(CalculateVerticalFov(0f) - 6f, CalculateVerticalFov(speedFactor), t);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, 1f - Mathf.Exp(-4f * deltaTime));
        }

        // Works out the vertical field of view that gives the wanted horizontal view on this screen
        private float CalculateVerticalFov(float speedFactor)
        {
            if (cam == null) cam = GetComponent<Camera>();
            float aspect = Mathf.Max(0.1f, cam.aspect);
            float halfHorizontal = horizontalFov * 0.5f * Mathf.Deg2Rad;
            float vertical = 2f * Mathf.Atan(Mathf.Tan(halfHorizontal) / aspect) * Mathf.Rad2Deg;
            vertical = Mathf.Clamp(vertical, verticalFovLimits.x, verticalFovLimits.y);
            return vertical + speedFovBoost * speedFactor;
        }

        // Starts a camera shake
        public void Shake(float strength, float duration)
        {
            // A stronger shake replaces a weaker one
            if (strength < shakeStrength && shakeTimer > 0f) return;
            shakeStrength = strength;
            shakeDuration = duration;
            shakeTimer = duration;
        }

        // Returns this frame's shake offset (smooth random wobble that fades out)
        private Vector3 CalculateShake(float deltaTime)
        {
            if (shakeTimer <= 0f) return Vector3.zero;
            shakeTimer -= deltaTime;
            float fade = Mathf.Clamp01(shakeTimer / shakeDuration);
            float time = Time.unscaledTime * 30f; // unscaled so it still shakes during slow motion
            Vector3 noise = new Vector3(
                Mathf.PerlinNoise(time, 0.1f) - 0.5f,
                Mathf.PerlinNoise(0.3f, time) - 0.5f,
                0f);
            return noise * (shakeStrength * fade * 2f);
        }

        // A small shake for a side bump
        private void OnStumbled()
        {
            Shake(0.18f, 0.3f);
        }

        // A big shake for a crash
        private void OnCrashed()
        {
            Shake(0.45f, 0.6f);
        }

        // Called by WorldShift: move with the world so the camera does not jump
        private void OnWorldShifted(Vector3 offset)
        {
            transform.position += offset;
        }
    }
}
