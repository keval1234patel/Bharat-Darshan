using UnityEngine;

namespace InfiniteRoad.World
{
    // SwingGate: a barrier gate whose striped arm stands upright (open) as the runner approaches.
    // Two red lamps on the post flash alternately, then the arm swings down across the lane
    // at chest height. The runner must slide under it.
    public class SwingGate : SuddenObstacle
    {
        // The hinge the arm rotates around
        [SerializeField] private Transform armPivot;

        // The two red lamps on the post (they flash one after the other, like a level crossing)
        [SerializeField] private MeshRenderer lampTop;
        [SerializeField] private MeshRenderer lampBottom;

        // The collision box (on this root object)
        [SerializeField] private BoxCollider hitBox;

        // Arm angle when open (pointing up) and closed (across the lane)
        private const float OpenAngle = -84f;
        private const float ClosedAngle = 0f;

        // Colour of the warning lamps
        private static readonly Color LampColor = new Color(1f, 0.06f, 0.04f);

        // Connects the parts built by the factory
        public void SetParts(Transform pivot, MeshRenderer topLamp, MeshRenderer bottomLamp, BoxCollider collider)
        {
            armPivot = pivot;
            lampTop = topLamp;
            lampBottom = bottomLamp;
            hitBox = collider;
        }

        // Seconds before arrival when the arm starts moving
        private float CloseStart => Timings.gateClosedLead + Timings.gateCloseDuration;

        // Lamps start flashing before the arm moves
        protected override float WarningTime => CloseStart + Timings.gateWarningSeconds;

        // Flashes the lamps and swings the arm
        protected override void ApplyTime(float secondsUntilArrival, float clock)
        {
            // Lamps flash alternately during the warning and while the gate is closed
            bool warning = secondsUntilArrival <= WarningTime;
            float flash = Blink(clock, 2.2f);
            SetGlow(lampTop, LampColor, warning ? (flash > 0.5f ? 7f : 0.2f) : 0.15f);
            SetGlow(lampBottom, LampColor, warning ? (flash > 0.5f ? 0.2f : 7f) : 0.15f);

            // 0 = open, 1 = closed
            float progress = Mathf.Clamp01((CloseStart - secondsUntilArrival) / Timings.gateCloseDuration);

            // Swings down with a slight overshoot and settle, like a real weighted arm
            float eased = EaseOutBack(progress);
            armPivot.localRotation = Quaternion.Euler(0f, 0f, Mathf.LerpUnclamped(OpenAngle, ClosedAngle, eased));

            // Dangerous once the arm is mostly down
            hitBox.enabled = progress > 0.7f;
        }

        // An easing curve that goes slightly past 1 and comes back (overshoot)
        private static float EaseOutBack(float t)
        {
            const float overshoot = 1.4f;
            float x = t - 1f;
            return 1f + (overshoot + 1f) * x * x * x + overshoot * x * x;
        }
    }
}
