using System;
using UnityEngine;

namespace InfiniteRoad.Core
{
    // WorldShift solves the "infinite road" precision problem.
    // Computers store positions with limited precision. After a few kilometres, positions
    // become so large that movement starts to jitter. To avoid this, every few hundred
    // meters the whole world (road, obstacles, player and camera) is moved back towards
    // the origin (0, 0, 0). Because everything moves together, the player never notices.
    public static class WorldShift
    {
        // Every system that owns moving objects listens to this event and moves its objects by "offset"
        public static event Action<Vector3> Shifted;

        // The total distance the world has been moved so far (useful for debugging)
        public static Vector3 TotalOffset { get; private set; }

        // Moves the whole world by the given offset (usually a negative Z distance)
        public static void Shift(Vector3 offset)
        {
            TotalOffset += offset;          // remember the total for debugging
            Shifted?.Invoke(offset);        // tell every listener to move its objects
            Physics.SyncTransforms();       // let the physics system know objects have moved
        }

        // Clears listeners and totals; called when a new run starts so old objects are not kept alive.
        // RuntimeInitializeOnLoadMethod also makes this run when play mode starts in the editor.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetAll()
        {
            Shifted = null;
            TotalOffset = Vector3.zero;
        }
    }
}
