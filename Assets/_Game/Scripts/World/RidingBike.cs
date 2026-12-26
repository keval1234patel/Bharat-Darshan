using InfiniteRoad.Core;
using InfiniteRoad.Player;
using UnityEngine;

namespace InfiniteRoad.World
{
    // RidingBike makes a motorbike obstacle ride forward in its lane, slower than the runner, so the
    // runner catches up with it and has to change lane.
    //
    // FAIRNESS: the bike is planned at a spot on the road (where the obstacle spawner left room for it).
    // Its position is worked out from "seconds until the runner reaches that spot", so the runner always
    // catches it EXACTLY at the planned spot, just like a parked obstacle there. Before that it rides
    // towards the spot from a little behind it, but never further back than the free road behind the spot
    // (it never drives through another obstacle).
    [DefaultExecutionOrder(-50)] // move before the player checks for collisions this frame
    public class RidingBike : MonoBehaviour
    {
        // How fast the bike rides (m/s): clearly moving, but much slower than the runner
        private const float RideSpeed = 5f;

        // After the runner has passed, the bike keeps riding this many seconds, then stops being updated
        private const float RideOnAfterPassing = 1.5f;

        // A gentle side-to-side sway while riding: how far it tilts (degrees) and how fast (sways per second)
        private const float SwayDegrees = 2.5f;
        private const float SwaysPerSecond = 0.7f;

        // The planned spot (local Z inside the road chunk) where the runner catches up with the bike
        private float plannedLocalZ;

        // How far behind the planned spot the bike starts riding from (meters)
        private float travelDistance;

        // Sets the planned spot (the bike's current position) and how much free road there is behind it
        public void Setup(float freeRoadBehind)
        {
            plannedLocalZ = transform.localPosition.z;
            travelDistance = Mathf.Max(0f, freeRoadBehind);
            PlaceAt(float.PositiveInfinity); // wait at the start of its ride until the runner comes close
        }

        // Every frame: work out where the bike is now from the seconds until the runner reaches the planned spot
        private void Update()
        {
            GameManager game = GameManager.Instance;
            PlayerController player = PlayerController.Current;
            if (game == null || player == null) return;

            // Freeze while paused or after a crash
            if (game.State != GameState.Running) return;

            float speed = Mathf.Max(game.CurrentSpeed, 0.1f);
            float plannedWorldZ = transform.parent != null ? transform.parent.TransformPoint(0f, 0f, plannedLocalZ).z : plannedLocalZ;
            float secondsUntilArrival = (plannedWorldZ - player.transform.position.z) / speed;
            if (secondsUntilArrival < -RideOnAfterPassing) return; // far behind the runner now: nothing more to do

            PlaceAt(secondsUntilArrival);

            // The collision box moved with the bike; let the physics system know before the player checks it
            Physics.SyncTransforms();
        }

        // Puts the bike where it is "secondsUntilArrival" before the runner reaches the planned spot
        private void PlaceAt(float secondsUntilArrival)
        {
            // Before arrival: behind the spot by the distance it still has to ride (but never more than the free road).
            // After arrival: a little past the spot, still riding on (the runner is already ahead of it).
            float offset = secondsUntilArrival >= 0f
                ? -Mathf.Min(travelDistance, RideSpeed * secondsUntilArrival)
                : RideSpeed * -secondsUntilArrival;
            Vector3 position = transform.localPosition;
            position.z = plannedLocalZ + offset;
            transform.localPosition = position;

            // Sway gently only while it is actually riding (not while it waits at the start of its ride)
            bool riding = secondsUntilArrival < travelDistance / RideSpeed;
            float sway = riding ? Mathf.Sin(Time.time * SwaysPerSecond * Mathf.PI * 2f) * SwayDegrees : 0f;
            transform.localRotation = Quaternion.Euler(0f, 0f, sway);
        }
    }
}
