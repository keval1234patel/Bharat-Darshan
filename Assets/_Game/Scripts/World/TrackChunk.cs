using System.Collections.Generic;
using UnityEngine;

namespace InfiniteRoad.World
{
    // TrackChunk is one 30 m piece of the endless highway.
    // It owns all the scenery and obstacles built for it, and cleans up its generated meshes
    // when it is removed, so memory use stays flat no matter how long the player runs.
    public class TrackChunk : MonoBehaviour
    {
        // Meshes that were built only for this chunk (road, fields, trees, houses ...)
        private readonly List<Mesh> ownedMeshes = new List<Mesh>();

        // Length of this chunk along the road
        public float Length { get; private set; }

        // World Z position where this chunk starts
        public float StartZ => transform.position.z;

        // World Z position where this chunk ends
        public float EndZ => transform.position.z + Length;

        // Builds all scenery for this chunk.
        //   settlement - how built-up this stretch is: 0 = open fields, 1 = busy town (see JourneyManager)
        //   region     - the kind of countryside of the state it is in (desert, palms, forest ...)
        //   clearSide  - -1 or +1: a famous monument stands on that side, so the land there is kept open; 0 = none
        //   signs - roadside boards that trees must not hide (see SignClearing); null = none
        public void Build(WorldTheme theme, float length, int seed, float settlement,
            ScenicRegion region = ScenicRegion.Plains, float clearSide = 0f, IReadOnlyList<SignClearing> signs = null)
        {
            Length = length;

            // Every chunk gets its own random generator so the road never repeats exactly
            System.Random random = new System.Random(seed);
            HighwayBuilder.Build(transform, theme, length, random, ownedMeshes, settlement, region, clearSide, signs);
        }

        // Builds this chunk as part of a bridge over a river (no buildings, no obstacles)
        //   bridgeChunks - how many chunks the whole bridge has (sets how much land is kept at each end)
        public void BuildBridge(WorldTheme theme, float length, int seed, BridgePart part, string riverName, int bridgeChunks = 4)
        {
            Length = length;
            BridgeBuilder.Build(transform, theme, length, new System.Random(seed), ownedMeshes, part, riverName, bridgeChunks);
        }

        // Sets up the chunk for scenery built by someone else (the road split): only its length is set,
        // and the builder adds its meshes to OwnedMeshes so they are cleaned up with the chunk
        public void Prepare(float length)
        {
            Length = length;
        }

        // The meshes this chunk will free when it is removed
        public List<Mesh> OwnedMeshes => ownedMeshes;

        // OnDestroy runs when the chunk is removed; free the meshes it created
        private void OnDestroy()
        {
            foreach (Mesh mesh in ownedMeshes)
            {
                if (mesh == null) continue;
                // Outside play mode (editor previews) objects must be destroyed immediately
                if (Application.isPlaying) Destroy(mesh);
                else DestroyImmediate(mesh);
            }
            ownedMeshes.Clear();
        }
    }
}
