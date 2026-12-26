using InfiniteRoad.Core;
using InfiniteRoad.Journey;
using UnityEngine;

namespace InfiniteRoad.World
{
    // CurvedWorld makes the road ahead bend left and right like the real highway.
    //
    // The runner always plays on a straight road (so lanes, obstacles and fairness never change).
    // Every material uses the "Infinite World/Curved Lit" shader, which pushes things sideways more and
    // more the further ahead they are. This script decides HOW MUCH to bend, every frame:
    //   - mostly from the real route: if the highway turns right a few km ahead (on the real map of India),
    //     the road on screen bends right;
    //   - plus a gentle, slow wander, so even long straight highways never look perfectly ruler-straight.
    // The bend changes smoothly, so turns flow in and out instead of snapping.
    [DefaultExecutionOrder(150)] // after the player has moved this frame
    public class CurvedWorld : MonoBehaviour
    {
        [Tooltip("The runner; bending starts at the runner's position.")]
        [SerializeField] private Transform runner;

        [Tooltip("Sideways bend at a full turn (meters of shift per meter-squared ahead). " +
                 "0.0016 moves the road 100 m ahead 16 m sideways (and the far, hazy end about 85 m).")]
        [SerializeField] private float maxBend = 0.0016f;

        [Tooltip("A turn of this many degrees on the real map gives the full bend.")]
        [SerializeField] private float fullTurnDegrees = 35f;

        [Tooltip("How far ahead on the real route (km) a turn starts to show. The visible road ahead is about 18 km.")]
        [SerializeField] private float lookAheadKm = 16f;

        [Tooltip("Strength of the gentle wander between real turns (0 = none, 1 = as strong as a full turn).")]
        [Range(0f, 1f)]
        [SerializeField] private float wanderStrength = 0.3f;

        [Tooltip("Real km for one full left-right wander.")]
        [SerializeField] private float wanderPeriodKm = 28f;

        [Tooltip("Seconds the bend takes to settle on a new value (bigger = smoother, slower turns).")]
        [SerializeField] private float smoothTime = 1.8f;

        // Shader property ids (looked up once, faster than using the names every frame)
        private static readonly int CurveOriginId = Shader.PropertyToID("_CurveOrigin");
        private static readonly int CurveAmountId = Shader.PropertyToID("_CurveAmount");

        // The bend being shown right now, and how fast it is changing (used by SmoothDamp)
        private float currentBend;
        private float bendVelocity;

        // Start: begin with the right bend straight away (no swing on the first frame)
        private void Start()
        {
            currentBend = TargetBend();
            Apply(RunnerZ(), currentBend);
        }

        // LateUpdate: move the bend towards the wanted value and send it to the shaders
        private void LateUpdate()
        {
            currentBend = Mathf.SmoothDamp(currentBend, TargetBend(), ref bendVelocity, smoothTime);
            Apply(RunnerZ(), currentBend);
        }

        // Note: at a road split the bend is NOT changed suddenly. The track manager turns the world onto
        // the chosen road, and the bend of the new highway eases in through SmoothDamp above.

        // OnDisable: straighten the world (so the editor and other scenes are not left bent)
        private void OnDisable()
        {
            Apply(0f, 0f);
        }

        // Works out how much the road should bend right now, from the real route
        private float TargetBend()
        {
            JourneyManager journey = JourneyManager.Instance;
            if (journey == null || journey.Geometry == null || !journey.Geometry.IsValid) return 0f;

            // The real turn a little further along the current highway: right turns are positive
            float turn = Mathf.Clamp(journey.Geometry.TurnAhead(journey.LegKm, lookAheadKm) / fullTurnDegrees, -1f, 1f);

            // A slow, gentle wander so the road never looks ruler-straight
            float wander = Mathf.Sin(journey.KmTravelled / wanderPeriodKm * Mathf.PI * 2f) * wanderStrength;

            return Mathf.Clamp(turn + wander, -1f, 1f) * maxBend;
        }

        // The runner's forward position (where bending starts)
        private float RunnerZ()
        {
            return runner != null ? runner.position.z : 0f;
        }

        // Sends the bend to every shader. Public and static so the editor preview can show a bent road too.
        //   originZ - where bending starts (the runner)
        //   bend    - sideways bend; positive turns the road to the right
        public static void Apply(float originZ, float bend)
        {
            Shader.SetGlobalVector(CurveOriginId, new Vector4(0f, 0f, originZ, 0f));
            Shader.SetGlobalVector(CurveAmountId, new Vector4(bend, 0f, 0f, 0f));
        }
    }
}
