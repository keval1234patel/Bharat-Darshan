using UnityEngine;

namespace InfiniteRoad.World
{
    // How the player gets past an obstacle
    public enum ObstacleAction
    {
        Jump,   // low obstacle: jump over it
        Slide,  // high obstacle: slide under it
        Dodge   // full blocker: change lane
    }

    // Every kind of obstacle the game can build
    public enum ObstacleKind
    {
        ConcreteBarrier,   // grey concrete road barrier        (jump)
        PlasticBarrier,    // red/white plastic barrier         (jump)
        RoadBarricade,     // striped A-frame barricade         (jump)
        Scaffold,          // scaffolding with a warning beam   (slide)
        BannerArch,        // cloth banner on bamboo poles      (slide)
        AutoRickshaw,      // parked three-wheeler auto-rickshaw (dodge)
        Tempo,             // small goods carrier with a tarpaulin load (dodge)
        ParkedBikes,       // two motorbikes parked side by side (only parked beside the road now, as scenery)
        RidingBike,        // a motorbike with its rider, riding ahead of the runner (dodge)

        // ----- Sudden obstacles: they appear or move in front of the runner, with a warning -----
        OncomingVehicle,   // auto-rickshaw driving towards the runner (dodge)
        PopUpBlocker,      // steel blocker rising from the road (jump)
        SwingGate,         // barrier arm swinging down         (slide)

        // ----- Road split -----
        ForkDivider        // striped crash cushion where the road splits in two (dodge: pick a road!)
    }

    // Obstacle sits on every obstacle in the road.
    // The player looks for this component when it touches something, to know it hit an obstacle.
    public class Obstacle : MonoBehaviour
    {
        // What kind of obstacle this is
        [SerializeField] private ObstacleKind kind;

        // What the player must do to get past it
        [SerializeField] private ObstacleAction action;

        // How long the obstacle is along the road (meters), used to space obstacles fairly
        [SerializeField] private float length = 1f;

        // Read-only access for other scripts
        public ObstacleKind Kind => kind;
        public ObstacleAction Action => action;
        public float Length => length;

        // True once the runner has jumped over it or slid under it (so it gives only one point)
        public bool Cleared { get; set; }

        // Fills in the obstacle's information; called by the ObstacleFactory when it builds one
        public void Setup(ObstacleKind obstacleKind, ObstacleAction obstacleAction, float obstacleLength)
        {
            kind = obstacleKind;
            action = obstacleAction;
            length = obstacleLength;
        }
    }
}
