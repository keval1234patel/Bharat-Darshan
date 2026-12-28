using System;
using System.Collections.Generic;
using InfiniteRoad.Core;
using InfiniteRoad.Journey;
using InfiniteRoad.Player;
using UnityEngine;

namespace InfiniteRoad.World
{
    // One state's famous thing, as written in Resources/Data/state_showcase.json
    [Serializable]
    public class StateShowcaseEntry
    {
        public string state;   // the state name, as in the road data, e.g. "Uttar Pradesh"
        public string title;   // what is shown, e.g. "Taj Mahal"
        public string model;   // a LandmarkBuilder model name, e.g. "Taj" (empty when it is an animal)
        public string color;   // the model's main colour as hex, e.g. "F4F1EA"
        public string accent;  // the model's second colour as hex
        public string animal;  // an AnimalKind name, e.g. "Rhino" (empty when it is a building)
    }

    // When the runner enters a new state, a small 3D model of that state's most famous thing (the Taj Mahal,
    // the Golden Temple, a one-horned rhino ...) comes flying down from the sky far ahead, turning as it comes,
    // floats for a moment in front of the runner, then shrinks away smoothly into nothing.
    // It is purely for show: it has no collider and never gets in the runner's way.
    public class StateShowcase : MonoBehaviour
    {
        // ------------------------------------------------------------------
        // Timing (seconds)
        // ------------------------------------------------------------------

        // How long the model takes to fly down from the sky to in front of the runner
        private const float FlyDuration = 3.2f;
        // How long it floats in front of the runner so the child can look at it
        private const float HoverDuration = 1.8f;
        // How long it takes to shrink away
        private const float VanishDuration = 1.2f;
        // The whole show from start to end
        public const float TotalDuration = FlyDuration + HoverDuration + VanishDuration;

        // ------------------------------------------------------------------
        // The flight path (meters, measured from the ground under the runner: x sideways, y up, z ahead)
        // ------------------------------------------------------------------

        // Where it first appears: high in the sky, far ahead, a little to one side
        private static readonly Vector3 StartPoint = new Vector3(-14f, 30f, 75f);
        // The bend of the path: it swoops in from the side in a gentle curve
        private static readonly Vector3 CurvePoint = new Vector3(10f, 16f, 38f);
        // Where it floats: above the road, in front of the runner, low enough to see well, high enough not to hide the runner
        private static readonly Vector3 HoverPoint = new Vector3(0f, 3.4f, 9.5f); // above road signs and gantries, close enough to see well
        // How far it rises while it shrinks away
        private const float VanishRise = 3f;
        // How far up and down it bobs while floating
        private const float HoverBobHeight = 0.25f;
        // How fast it bobs (full bobs per second)
        private const float HoverBobSpeed = 0.8f;
        // How much of the camera's lane following the model copies (the camera copies 0.75 of the runner's lane)
        private const float LaneFollowShare = 0.75f;

        // ------------------------------------------------------------------
        // Size and turning
        // ------------------------------------------------------------------

        // The biggest side of a building when it floats (meters)
        private const float BuildingSize = 5f;
        // The biggest side of an animal when it floats (meters; animals are smaller things, so a little smaller)
        private const float AnimalSize = 3.8f;
        // How big it is when it first appears, as a share of its floating size
        private const float StartSizeShare = 0.3f;
        // How many degrees it turns while flying in (a full turn and a bit, so the child sees all sides)
        private const float FlySpinDegrees = 400f;
        // How many degrees it turns while shrinking away (a quick little twirl)
        private const float VanishSpinDegrees = 180f;
        // How a building is turned when it floats: buildings face -Z (towards the runner); a little turn shows them in 3D
        private const float BuildingFacingYaw = -25f;
        // How an animal is turned when it floats: animals face +Z, so 135 shows its face and side (and the rhino's horn)
        private const float AnimalFacingYaw = 135f;
        // A gentle sway left and right while floating (degrees)
        private const float HoverSwayDegrees = 12f;

        // Where the list lives (inside a Resources folder, without the .json extension)
        private const string ResourcePath = "Data/state_showcase";

        // The whole file, as JsonUtility reads it
        [Serializable]
        private class ShowcaseFile
        {
            public StateShowcaseEntry[] showcases;
        }

        // State name (lower case) -> its famous thing; filled the first time it is needed
        private static Dictionary<string, StateShowcaseEntry> byState;

        // The one showcase object in the scene (made the first time a show starts)
        private static StateShowcase instance;

        // True while a model is on its way, floating or shrinking (other pop-ups wait for it)
        public static bool Playing => instance != null && instance.model != null;

        // The model now on show (null when nothing is showing)
        private GameObject model;
        // The size the model is scaled to when it floats
        private float fullScale = 1f;
        // How the model is turned when it floats (degrees)
        private float facingYaw;
        // Seconds since the show began
        private float elapsed;
        // The runner, to keep the model in front of them
        private Transform runner;

        // ------------------------------------------------------------------
        // Data
        // ------------------------------------------------------------------

        // The famous thing of a state, or null when the state has none in the file
        public static StateShowcaseEntry For(string stateName)
        {
            if (string.IsNullOrEmpty(stateName)) return null;
            LoadIfNeeded();
            byState.TryGetValue(stateName.Trim().ToLowerInvariant(), out StateShowcaseEntry entry);
            return entry;
        }

        // The name of a state's famous thing, e.g. "Taj Mahal" (null when it has none)
        public static string TitleFor(string stateName)
        {
            StateShowcaseEntry entry = For(stateName);
            return entry != null ? entry.title : null;
        }

        // Reads the file once. A missing or broken file only means no shows (the game carries on).
        private static void LoadIfNeeded()
        {
            if (byState != null) return;
            byState = new Dictionary<string, StateShowcaseEntry>();
            TextAsset file = Resources.Load<TextAsset>(ResourcePath);
            if (file == null)
            {
                Debug.LogWarning("StateShowcase: " + ResourcePath + " not found, no famous things will fly in.");
                return;
            }
            try
            {
                ShowcaseFile data = JsonUtility.FromJson<ShowcaseFile>(file.text);
                if (data == null || data.showcases == null) return;
                foreach (StateShowcaseEntry entry in data.showcases)
                {
                    if (entry == null || string.IsNullOrEmpty(entry.state)) continue; // skip broken rows
                    byState[entry.state.Trim().ToLowerInvariant()] = entry;
                }
            }
            catch (Exception error)
            {
                // A typing mistake in the JSON file: tell the developer, show nothing
                Debug.LogWarning("StateShowcase: could not read " + ResourcePath + ": " + error.Message);
            }
        }

        // ------------------------------------------------------------------
        // Building the model
        // ------------------------------------------------------------------

        // Builds the 3D model of a famous thing under "parent" (null when it cannot be built).
        //   fitScale - the scale that makes its biggest side the right floating size
        //   yaw - how it should be turned to show its best side
        public static GameObject BuildModel(Transform parent, WorldTheme theme, StateShowcaseEntry entry, out float fitScale, out float yaw)
        {
            fitScale = 1f;
            yaw = BuildingFacingYaw;
            if (entry == null || theme == null) return null;

            GameObject built;
            float size;
            if (!string.IsNullOrEmpty(entry.animal) && Enum.TryParse(entry.animal, out AnimalKind kind))
            {
                built = AnimalBuilder.Create(parent, theme, kind, Vector3.zero, 0f, 1f, false); // standing with its head up, never grazing
                size = AnimalSize;
                yaw = AnimalFacingYaw;
            }
            else
            {
                FamousPlace place = new FamousPlace { title = entry.title, model = entry.model, color = entry.color, accent = entry.accent };
                built = LandmarkBuilder.Create(parent, theme, place, Vector3.zero, 0f, 1f);
                size = BuildingSize;
            }
            if (built == null) return null; // an unknown model or animal name in the data file

            // Scale so the biggest side is "size" meters, whatever the model's real size
            MeshFilter filter = built.GetComponent<MeshFilter>();
            if (filter != null && filter.sharedMesh != null)
            {
                Vector3 extent = TrueSize(filter.sharedMesh);
                float biggest = Mathf.Max(extent.x, Mathf.Max(extent.y, extent.z));
                if (biggest > 0.01f) fitScale = size / biggest;
            }
            built.name = "Showcase " + entry.title;
            return built;
        }

        // Real sizes of meshes already measured (the shared meshes never change, so once is enough)
        private static readonly Dictionary<Mesh, Vector3> trueSizes = new Dictionary<Mesh, Vector3>();

        // The real size of a mesh, measured from its corners (points). The mesh's own bounds cannot be used:
        // every mesh gets extra-wide bounds so the curved world never cuts it off at the screen edge.
        private static Vector3 TrueSize(Mesh mesh)
        {
            if (trueSizes.TryGetValue(mesh, out Vector3 known)) return known;
            Vector3[] points = mesh.vertices;
            if (points.Length == 0) return Vector3.zero; // an empty mesh: nothing to measure
            Vector3 lowest = points[0];
            Vector3 highest = points[0];
            foreach (Vector3 point in points)
            {
                lowest = Vector3.Min(lowest, point);
                highest = Vector3.Max(highest, point);
            }
            Vector3 size = highest - lowest;
            trueSizes[mesh] = size;
            return size;
        }

        // ------------------------------------------------------------------
        // Playing
        // ------------------------------------------------------------------

        // Starts the show for a state. Returns false (and shows nothing) when the state has no famous thing,
        // the world is not ready, or a show is already on.
        public static bool Play(string stateName)
        {
            return PlayEntry(For(stateName));
        }

        // Starts the same show for a famous place the runner is passing: its monument (a monastery, a fort, a zoo's
        // animal ...) flies down, floats in front of the runner and shrinks away. Returns false when the place has
        // nothing to show (rivers, lakes) or another show is still on.
        public static bool PlayPlace(FamousPlace place)
        {
            return PlayEntry(EntryFor(place));
        }

        // Turns a famous place into a show entry (null when it has neither a model nor an animal, or is a river)
        public static StateShowcaseEntry EntryFor(FamousPlace place)
        {
            if (place == null || place.river || (!place.HasModel && !place.HasAnimal)) return null;
            return new StateShowcaseEntry
            {
                state = "",
                title = place.title,
                model = place.model,
                color = place.color,
                accent = place.accent,
                animal = place.animal
            };
        }

        // Starts a show for any entry (false when there is none, a show is on, or the world is not ready)
        private static bool PlayEntry(StateShowcaseEntry entry)
        {
            if (entry == null || Playing) return false;

            if (instance == null) instance = new GameObject("StateShowcase").AddComponent<StateShowcase>();
            return instance.Begin(entry);
        }

        // Stops a show at once (used when the run ends)
        public static void StopNow()
        {
            if (instance != null) instance.Clear();
        }

        // Builds the model and starts the clock
        private bool Begin(StateShowcaseEntry entry)
        {
            TrackManager track = FindAnyObjectByType<TrackManager>();
            PlayerController player = FindAnyObjectByType<PlayerController>();
            if (track == null || track.Theme == null || player == null) return false; // the world is not ready
            runner = player.transform;

            model = BuildModel(transform, track.Theme, entry, out fullScale, out facingYaw);
            if (model == null) return false;
            elapsed = 0f;

            // An animal calls out as it flies in (the rhino snorts, the tiger roars); the game sounds go quieter meanwhile
            if (!string.IsNullOrEmpty(entry.animal) && Enum.TryParse(entry.animal, out AnimalKind kind))
            {
                InfiniteRoad.Audio.GameAudio.Play(InfiniteRoad.Audio.GameAudio.AnimalCall(kind));
            }
            Pose(model.transform, AnchorNow(), 0f, fullScale, facingYaw);
            return true;
        }

        // Moves the model along its path every frame (frozen while paused, gone on game over)
        private void Update()
        {
            if (model == null) return;
            GameManager game = GameManager.Instance;
            if (runner == null || (game != null && game.State != GameState.Running && game.State != GameState.Paused))
            {
                Clear(); // the run ended or the runner is gone
                return;
            }
            if (game != null && game.State == GameState.Paused) return;

            elapsed += Time.deltaTime;
            if (elapsed >= TotalDuration)
            {
                Clear();
                return;
            }
            Pose(model.transform, AnchorNow(), elapsed, fullScale, facingYaw);
        }

        // The ground point the path is measured from: under the runner, following their lane like the camera does
        private Vector3 AnchorNow()
        {
            Vector3 runnerPosition = runner.position;
            return new Vector3(runnerPosition.x * LaneFollowShare, 0f, runnerPosition.z);
        }

        // Removes the model
        private void Clear()
        {
            if (model != null) Destroy(model);
            model = null;
        }

        // Places, turns and sizes a model for a moment of the show.
        //   anchor - the ground under the runner; time - seconds since the show began
        public static void Pose(Transform target, Vector3 anchor, float time, float fitScale, float yaw)
        {
            Vector3 offset;
            float sizeShare;
            float turn;
            if (time < FlyDuration)
            {
                // Flying in: fast at first, slowing down gently as it arrives (ease-out)
                float t = time / FlyDuration;
                float eased = 1f - Mathf.Pow(1f - t, 3f);
                offset = Bezier(StartPoint, CurvePoint, HoverPoint, eased);
                sizeShare = Mathf.Lerp(StartSizeShare, 1f, eased);
                turn = FlySpinDegrees * (1f - eased);
            }
            else if (time < FlyDuration + HoverDuration)
            {
                // Floating: a soft bob up and down and a gentle sway
                float hover = time - FlyDuration;
                float wave = Mathf.Sin(hover * HoverBobSpeed * Mathf.PI * 2f);
                offset = HoverPoint + Vector3.up * (HoverBobHeight * wave);
                sizeShare = 1f;
                turn = HoverSwayDegrees * Mathf.Sin(hover * Mathf.PI / HoverDuration);
            }
            else
            {
                // Vanishing: it rises a little, twirls and shrinks smoothly to nothing
                float t = Mathf.Clamp01((time - FlyDuration - HoverDuration) / VanishDuration);
                float eased = Mathf.SmoothStep(0f, 1f, t);
                offset = HoverPoint + Vector3.up * (VanishRise * eased);
                sizeShare = 1f - eased;
                turn = -VanishSpinDegrees * eased * eased;
            }

            target.position = anchor + offset;
            target.rotation = Quaternion.Euler(0f, yaw + turn, 0f);
            target.localScale = Vector3.one * Mathf.Max(0.0001f, fitScale * sizeShare); // never exactly 0 (Unity warns)
        }

        // A point on a smooth curve from "from" to "to", bent towards "bend" (t from 0 to 1)
        private static Vector3 Bezier(Vector3 from, Vector3 bend, Vector3 to, float t)
        {
            float rest = 1f - t;
            return rest * rest * from + 2f * rest * t * bend + t * t * to;
        }

        // Forgets the one instance when the scene closes
        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }
    }
}
