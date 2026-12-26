using UnityEngine;

namespace InfiniteRoad.World
{
    // PopUpBlocker: a steel road blocker hidden under a plate in the road.
    // Amber lamps on the plate flash as a warning, then the striped blocker shoots up.
    // The runner must jump over it.
    public class PopUpBlocker : SuddenObstacle
    {
        // The blocker model (child object that rises)
        [SerializeField] private Transform blocker;

        // The flashing lamps on the plate
        [SerializeField] private MeshRenderer lamps;

        // The collision box (on this root object)
        [SerializeField] private BoxCollider hitBox;

        // Height of the blocker when fully raised
        [SerializeField] private float blockerHeight = 0.8f;

        // How deep the blocker hides under the road
        private const float HiddenDepth = 0.9f;

        // Colour of the warning lamps
        private static readonly Color LampColor = new Color(1f, 0.55f, 0.05f);

        // Connects the parts built by the factory
        public void SetParts(Transform blockerBody, MeshRenderer warningLamps, BoxCollider collider, float height)
        {
            blocker = blockerBody;
            lamps = warningLamps;
            hitBox = collider;
            blockerHeight = height;
        }

        // Seconds before arrival when the blocker starts rising
        private float RiseStart => Timings.popUpRaisedLead + Timings.popUpRiseDuration;

        // Lamps start flashing before the rise
        protected override float WarningTime => RiseStart + Timings.popUpWarningSeconds;

        // Flashes the lamps and raises the blocker
        protected override void ApplyTime(float secondsUntilArrival, float clock)
        {
            // Lamps: dim when idle, flashing during the warning and while up
            bool warning = secondsUntilArrival <= WarningTime;
            SetGlow(lamps, LampColor, warning ? (Blink(clock, 4f) > 0.5f ? 6f : 0.3f) : 0.2f);

            // 0 = hidden under the road, 1 = fully up
            float progress = Mathf.Clamp01((RiseStart - secondsUntilArrival) / Timings.popUpRiseDuration);

            // Shoots up fast and slows at the top (ease-out)
            float eased = 1f - (1f - progress) * (1f - progress);
            float height = Mathf.Lerp(-HiddenDepth, 0f, eased);
            blocker.localPosition = new Vector3(0f, height, 0f);
            blocker.gameObject.SetActive(progress > 0f);

            // Dangerous once it is more than half way up
            hitBox.enabled = progress > 0.5f;
            hitBox.center = new Vector3(0f, height + blockerHeight * 0.5f, hitBox.center.z);
        }
    }
}
