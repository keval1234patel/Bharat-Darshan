using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using InfiniteRoad.Core;
using InfiniteRoad.Journey;
using InfiniteRoad.Player;
using InfiniteRoad.World;

namespace InfiniteRoad.EditorTools
{
    // A test that plays the real game in the editor and takes several road splits on its own.
    // Every frame it checks that the runner stands over a piece of road, and it writes to the log
    // ("[PROBE]" lines) every moment the runner is not on a road, with the numbers needed to see why.
    // Start it from the command line:
    //   Unity.exe -batchmode -projectPath ... -executeMethod InfiniteRoad.EditorTools.ForkTurnProbe.Run
    [InitializeOnLoad]
    public static class ForkTurnProbe
    {
        // Saved in the editor settings, so the test carries on after Unity reloads scripts on entering play mode
        private const string ActiveKey = "ForkTurnProbe.Active";

        // The city the test run starts from (short roads nearby, so splits come quickly)
        private const string StartCityId = "haridwar";

        // The game runs this many times faster than normal, so a test reaches many splits quickly
        private const float TestTimeScale = 4f;

        // How many road choices the test makes before it stops
        private const int ChoicesToMake = 6;

        // Real seconds after which the test stops anyway (so a stuck test never runs forever)
        private const double MaxTestSeconds = 900;

        // Seconds of play mode to wait before starting the run (the scene sets itself up first)
        private const double SettleSeconds = 2;

        // The runner moves to a side lane this many metres before a split
        private const float LaneChoiceLeadMeters = 60f;

        // The runner may stand this far past a road edge and still count as on the road (its body is wide)
        private const float EdgeTolerance = 0.4f;

        // Step (metres) used to measure the distance from the runner to a curved branch
        private const float BranchStep = 0.5f;

        // Screenshots of what the player sees are taken every this many metres of run, between ShotsFromRun and ShotsToRun
        // (the first split from Haridwar is a side with two roads, followed by a second split: the case to look at)
        private const float ShotEveryMeters = 25f;
        private const float ShotsFromRun = 10900f;
        private const float ShotsToRun = 11900f;

        // Size of each screenshot (pixels), and the folder they go to (inside the project, not part of the game)
        private const int ShotWidth = 640, ShotHeight = 360;
        private const string ShotFolder = "Previews/Probe";

        // The run distance of the next screenshot
        private static float nextShotRun = ShotsFromRun;

        // While a famous place flies in, a picture is also taken every this many real seconds (at most MaxShowShots)
        private const double ShowShotEverySeconds = 0.35;
        private const int MaxShowShots = 24;
        private static double nextShowShotTime;
        private static int showShots;

        // Test progress (kept in static fields; they last for the whole play session)
        private static double playStartTime = -1;
        private static bool runStarted;
        private static int choicesMade;
        private static int nextSide = -1;               // the next split is taken to the left (-1), then right (+1)...
        private static bool laneChosenForThisSplit;

        // How the road is chosen at each split, in turn (players choose in all these ways):
        //   0 - early: move to the side lane well before the split
        //   1 - wait: stay in the middle lane until the runner has stopped before the divider, then pick a side
        //   2 - late: move to the side lane only a few metres before the split
        //   3 - early, then swap to the far side lane while turning onto the new road
        private const int ChoiceStyles = 4;
        private static int choiceStyle;
        private static double waitingSince = -1;
        private static bool swappedDuringTurn = true;
        // A late choice is made this many metres before the split
        private const float LateChoiceMeters = 7f;
        // A waiting runner picks a side after standing still this long (real seconds)
        private const double WaitBeforeChoosingSeconds = 1.0;
        // The swap during the turn happens this many metres after the split
        private const float SwapAfterSplitMeters = 15f;
        private static float swapAtRun = -1f;
        private static float lastForkRun = -1f;
        private static int offRoadFrames;
        private static int frames;
        private static bool wasOffRoad;
        private static object lastLeg;

        // Runs when Unity loads the editor scripts: if a test is running, keep watching the game
        static ForkTurnProbe()
        {
            if (EditorPrefs.GetBool(ActiveKey, false)) EditorApplication.update += Tick;
        }

        // Command-line entry: opens the game scene and enters play mode; Tick does the rest
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/_Game/Scenes/Main.unity");
            EditorPrefs.SetBool(ActiveKey, true);
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        // Called on every editor update: drives the game and checks the runner
        private static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            if (playStartTime < 0) playStartTime = EditorApplication.timeSinceStartup;
            double playSeconds = EditorApplication.timeSinceStartup - playStartTime;

            // Safety stop: the test took too long
            if (playSeconds > MaxTestSeconds)
            {
                Finish("time limit reached");
                return;
            }
            if (playSeconds < SettleSeconds) return;

            GameManager game = GameManager.Instance;
            JourneyManager journey = JourneyManager.Instance;
            PlayerController runner = PlayerController.Current;
            if (game == null || journey == null || runner == null) return;

            // Start the run once, from the chosen city, at test speed
            if (!runStarted)
            {
                journey.SetStartCity(StartCityId);
                game.StartRun();
                Time.timeScale = TestTimeScale;
                runStarted = true;
                Debug.Log("[PROBE] run started from " + StartCityId);
                return;
            }

            // A crash ends the run: carry on (the test is about roads, not obstacles)
            if (game.State == GameState.GameOver) { game.ContinueRun(); return; }
            if (game.State != GameState.Running) return;

            PickLaneBeforeSplit(game, journey, runner);
            if (!swappedDuringTurn && game.Distance >= swapAtRun)
            {
                // Swap to the other side lane in the middle of the turn
                swappedDuringTurn = true;
                runner.MoveToLane(runner.CurrentLane == 0 ? StreetLayout.LaneCount - 1 : 0);
                Debug.Log("[PROBE] swapped lanes during the turn at run " + game.Distance.ToString("F0"));
            }
            ReportLegChange(game, journey);
            CheckRunnerOnRoad(game, journey, runner);
            TakeShotIfDue(game);

            if (choicesMade >= ChoicesToMake && journey.CurrentLeg != null && game.Distance > lastForkRun + 400f)
            {
                Finish("all choices made");
            }
        }

        // Before every split, moves the runner to a side lane (alternating left and right)
        private static void PickLaneBeforeSplit(GameManager game, JourneyManager journey, PlayerController runner)
        {
            if (!journey.ForkPending) return;
            if (journey.ForkRun != lastForkRun)
            {
                lastForkRun = journey.ForkRun;
                laneChosenForThisSplit = false;
            }
            if (laneChosenForThisSplit) return;

            // When to choose depends on this split's style
            if (choiceStyle == 1)
            {
                // Wait in the middle lane: the game stops the runner before the divider
                if (runner.CurrentLane != 1) runner.MoveToLane(1);
                if (!game.WaitingAtFork) { waitingSince = -1; return; }
                if (waitingSince < 0) waitingSince = EditorApplication.timeSinceStartup;
                if (EditorApplication.timeSinceStartup - waitingSince < WaitBeforeChoosingSeconds) return;
            }
            else
            {
                float lead = choiceStyle == 2 ? LateChoiceMeters : LaneChoiceLeadMeters;
                if (game.Distance < journey.ForkRun - lead) return;
            }

            runner.MoveToLane(nextSide < 0 ? 0 : StreetLayout.LaneCount - 1);
            if (choiceStyle == 3) { swappedDuringTurn = false; swapAtRun = journey.ForkRun + SwapAfterSplitMeters; }
            Debug.Log("[PROBE] choice style " + choiceStyle + " (0 early, 1 wait, 2 late, 3 swap while turning)");
            choiceStyle = (choiceStyle + 1) % ChoiceStyles;
            Debug.Log("[PROBE] split at run " + journey.ForkRun.ToString("F0") + ": taking the " + (nextSide < 0 ? "LEFT" : "RIGHT") +
                      " road (" + JourneyManager.ChoiceNames(nextSide < 0 ? journey.LeftChoices : journey.RightChoices) + ")");
            nextSide = -nextSide;
            laneChosenForThisSplit = true;
            choicesMade++;
        }

        // Writes a line whenever a new leg (road) starts
        private static void ReportLegChange(GameManager game, JourneyManager journey)
        {
            if (journey.CurrentLeg == lastLeg) return;
            lastLeg = journey.CurrentLeg;
            if (journey.CurrentLeg == null) return;
            Debug.Log("[PROBE] new road " + journey.CurrentLeg.road.id + " at run " + game.Distance.ToString("F1") +
                      " (leg " + journey.CurrentLeg.TotalKm.ToString("F0") + " km, next split at run " + journey.ForkRun.ToString("F0") + ")");
        }

        // Checks that some piece of road lies under the runner; logs the start and the end of every stretch off the road
        private static void CheckRunnerOnRoad(GameManager game, JourneyManager journey, PlayerController runner)
        {
            frames++;
            Vector3 feet = runner.transform.position;
            bool onRoad = false;
            foreach (TrackChunk chunk in Object.FindObjectsByType<TrackChunk>(FindObjectsSortMode.None))
            {
                if (OverChunk(chunk, feet)) { onRoad = true; break; }
            }

            if (!onRoad) offRoadFrames++;
            if (onRoad == !wasOffRoad) return; // no change
            wasOffRoad = !onRoad;
            Debug.Log("[PROBE] " + (onRoad ? "BACK ON ROAD" : "OFF ROAD") + " run=" + game.Distance.ToString("F1") +
                      " runnerZ=" + feet.z.ToString("F1") + " runnerX=" + feet.x.ToString("F2") +
                      " forkRun=" + journey.ForkRun.ToString("F0") + " " + TrackState());
        }

        // True when a point lies over the road of this chunk (a straight piece, or the two branches of a split)
        private static bool OverChunk(TrackChunk chunk, Vector3 worldPoint)
        {
            Vector3 local = chunk.transform.InverseTransformPoint(worldPoint);
            float halfWidth = StreetLayout.RoadHalfWidth + EdgeTolerance;
            if (chunk.name == "Road split")
            {
                // A split: the point must be near the centre line of one of the two branches
                for (int side = -1; side <= 1; side += 2)
                {
                    for (float s = 0f; s <= ForkScenery.BranchLength; s += BranchStep)
                    {
                        ForkScenery.BranchFrame(side, s, out Vector3 centre, out _);
                        if (new Vector2(local.x - centre.x, local.z - centre.z).sqrMagnitude <= halfWidth * halfWidth) return true;
                    }
                }
                return false;
            }
            return local.z >= -EdgeTolerance && local.z <= chunk.Length + EdgeTolerance && Mathf.Abs(local.x) <= halfWidth;
        }

        // The road builder's private state (read for the log only)
        private static string TrackState()
        {
            TrackManager track = Object.FindFirstObjectByType<TrackManager>();
            if (track == null) return "";
            return "nextChunkZ=" + Field(track, "nextChunkZ") + " nextRun=" + Field(track, "nextChunkRunDistance") +
                   " turning=" + (Field(track, "turnPivot") != "null") + " split=" + (Field(track, "splitChunk") != "null") +
                   " passedSplit=" + (Field(track, "passedSplit") != "null");
        }

        // Reads one private field as text
        private static string Field(object target, string name)
        {
            FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            object value = field != null ? field.GetValue(target) : null;
            if (value is Object unityObject) return unityObject == null ? "null" : unityObject.name;
            if (value is float number) return number.ToString("F1");
            return value == null ? "null" : value.ToString();
        }

        // Saves a picture of what the game camera sees, every ShotEveryMeters of run in the watched stretch
        private static void TakeShotIfDue(GameManager game)
        {
            bool showDue = InfiniteRoad.World.StateShowcase.Playing && showShots < MaxShowShots &&
                           EditorApplication.timeSinceStartup >= nextShowShotTime;
            bool runDue = game.Distance >= nextShotRun && nextShotRun <= ShotsToRun;
            if (!showDue && !runDue) return;
            if (runDue) nextShotRun += ShotEveryMeters;
            if (showDue) { showShots++; nextShowShotTime = EditorApplication.timeSinceStartup + ShowShotEverySeconds; }
            Camera camera = Camera.main;
            if (camera == null) return;
            try
            {
                System.IO.Directory.CreateDirectory(ShotFolder);
                RenderTexture target = RenderTexture.GetTemporary(ShotWidth, ShotHeight, 24);
                // Screen layers (the HUD, the fly-in name tag) are not in a camera picture: draw them through the camera for this one
                System.Collections.Generic.List<Canvas> switched = new System.Collections.Generic.List<Canvas>();
                foreach (Canvas canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                {
                    if (!canvas.isRootCanvas || canvas.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = camera;
                    canvas.planeDistance = camera.nearClipPlane + 0.05f;
                    switched.Add(canvas);
                }
                RenderTexture previousTarget = camera.targetTexture;
                camera.targetTexture = target;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                camera.targetTexture = previousTarget;
                foreach (Canvas canvas in switched) canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                RenderTexture previousActive = RenderTexture.active;
                RenderTexture.active = target;
                Texture2D picture = new Texture2D(ShotWidth, ShotHeight, TextureFormat.RGB24, false);
                picture.ReadPixels(new Rect(0, 0, ShotWidth, ShotHeight), 0, 0);
                picture.Apply();
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(target);
                string file = ShotFolder + (showDue ? "/show_" : "/run_") + Mathf.RoundToInt(game.Distance).ToString("00000") + ".png";
                System.IO.File.WriteAllBytes(file, picture.EncodeToPNG());
                Object.DestroyImmediate(picture);
            }
            catch (System.Exception problem)
            {
                // A failed picture must not stop the road test itself
                Debug.LogWarning("[PROBE] screenshot failed: " + problem.Message);
            }
        }

        // Ends the test: writes the result, leaves play mode and closes Unity
        private static void Finish(string reason)
        {
            Debug.Log("[PROBE] DONE (" + reason + "): " + choicesMade + " choices, off road in " + offRoadFrames + " of " + frames + " frames");
            EditorPrefs.SetBool(ActiveKey, false);
            EditorApplication.update -= Tick;
            Time.timeScale = 1f;
            EditorApplication.ExitPlaymode();
            EditorApplication.Exit(0);
        }
    }
}
