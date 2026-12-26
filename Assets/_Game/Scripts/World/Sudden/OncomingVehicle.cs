using UnityEngine;

namespace InfiniteRoad.World
{
    // OncomingVehicle: an auto-rickshaw drives TOWARDS the runner in one lane (on Indian roads
    // someone always comes the wrong way!). It comes out of the distance haze, flashes its headlight
    // and the HUD shows a red lane alert when it gets close, and the runner must change lane.
    // Its position is worked out from "seconds until meeting", so it always meets the runner
    // exactly at the planned spot, where the lane was kept clear.
    public class OncomingVehicle : SuddenObstacle
    {
        // The moving part (an empty parent object); the visible model is its child
        [SerializeField] private Transform body;

        // The model's renderer, used to flash the headlight
        [SerializeField] private MeshRenderer bodyRenderer;

        // Which material slot of the model is the headlight
        [SerializeField] private int headlightSlot;

        // The collision box (on this root object, moved along with the vehicle)
        [SerializeField] private BoxCollider hitBox;

        // Length of the vehicle, used to place the collision box
        [SerializeField] private float vehicleLength = 2.7f;

        // Colour of the headlight
        private static readonly Color HeadlightColor = new Color(1f, 0.96f, 0.88f);

        // Seconds after passing the runner when the vehicle is hidden
        private const float HideAfterPassing = -4f;

        // How many times per second the headlight flashes during the warning
        private const float FlashesPerSecond = 3.5f;

        // Headlight brightness: flashing on, flashing off, and steady (before the warning)
        private const float FlashOnBrightness = 7f;
        private const float FlashOffBrightness = 1.2f;
        private const float SteadyBrightness = 2.5f;

        // Connects the parts built by the factory
        public void SetParts(Transform movingBody, MeshRenderer modelRenderer, int headlightMaterialSlot, BoxCollider collider, float length)
        {
            body = movingBody;
            bodyRenderer = modelRenderer;
            headlightSlot = headlightMaterialSlot;
            hitBox = collider;
            vehicleLength = length;
        }

        // The warning starts when the headlight begins flashing
        protected override float WarningTime => Timings.vanWarningSeconds;

        // Places the vehicle and flashes its light
        protected override void ApplyTime(float secondsUntilArrival, float clock)
        {
            // The vehicle only exists from when it appears in the distance until a little after it has passed
            bool visible = secondsUntilArrival <= Timings.vanAppearSeconds && secondsUntilArrival > HideAfterPassing;
            body.gameObject.SetActive(visible);
            hitBox.enabled = visible;
            if (!visible) return;

            // Distance ahead of the meeting point: shrinks to zero exactly when the runner gets here
            float distanceAhead = Timings.vanSpeed * secondsUntilArrival;
            body.localPosition = new Vector3(0f, 0f, distanceAhead);
            hitBox.center = new Vector3(0f, hitBox.center.y, distanceAhead + vehicleLength * 0.5f);

            // Headlight: steady at first, then flashing quickly as a warning
            bool warning = secondsUntilArrival <= Timings.vanWarningSeconds;
            float brightness = warning
                ? (Blink(clock, FlashesPerSecond) > 0.5f ? FlashOnBrightness : FlashOffBrightness)
                : SteadyBrightness;
            SetGlow(bodyRenderer, HeadlightColor, brightness, headlightSlot);
        }
    }
}
