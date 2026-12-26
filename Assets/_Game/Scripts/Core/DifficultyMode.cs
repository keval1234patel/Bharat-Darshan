using System;
using UnityEngine;

namespace InfiniteRoad.Core
{
    // The difficulty modes the player can pick on the start screen
    // (new modes go at the end: the number of each mode is saved on the phone)
    public enum DifficultyMode
    {
        Easy,     // slower, more space, longer warnings: for young or new players
        Normal,   // the standard game
        Hard,     // faster, busier, shorter warnings: for experts
        Explorer  // no obstacles at all: a calm trip to see India, collect coins and treasures
    }

    // DifficultyProfile holds every number that changes between Easy, Normal and Hard.
    // Most values are multipliers (1 = Normal), so the spawner's own settings stay the
    // single place where obstacle rules are tuned, and each mode just scales them.
    [Serializable]
    public class DifficultyProfile
    {
        [Header("Speed (meters per second)")]
        [Tooltip("Speed at the start of every run.")]
        public float startSpeed = 11f;

        [Tooltip("The fastest the runner will ever go in this mode.")]
        public float maxSpeed = 26f;

        [Tooltip("Seconds it takes to get about two thirds of the way from start speed to max speed.")]
        public float speedRampSeconds = 110f;

        [Header("Obstacles (1 = Normal)")]
        [Tooltip("Scales the gaps between obstacle rows. Bigger = more space to react.")]
        public float gapMultiplier = 1f;

        [Tooltip("Scales the chance that a row blocks two lanes (one lane always stays empty). Smaller = easier rows.")]
        public float multiLaneMultiplier = 1f;

        [Tooltip("Scales how often sudden obstacles appear.")]
        public float suddenChanceMultiplier = 1f;

        [Tooltip("Scales every sudden-obstacle warning time. Bigger = earlier warnings.")]
        public float warningTimeMultiplier = 1f;

        [Tooltip("No obstacles at all (Explorer mode): only coins and treasures on the road.")]
        public bool obstaclesOff;

        // Creates a profile with all its values in one line (used for the built-in defaults)
        public static DifficultyProfile Create(float start, float max, float ramp, float gaps, float multiLane, float sudden, float warning)
        {
            return new DifficultyProfile
            {
                startSpeed = start,
                maxSpeed = max,
                speedRampSeconds = ramp,
                gapMultiplier = gaps,
                multiLaneMultiplier = multiLane,
                suddenChanceMultiplier = sudden,
                warningTimeMultiplier = warning
            };
        }
    }

    // Saves and loads the chosen mode, and gives each mode a display name
    // (best scores are kept per route and mode by the JourneyManager)
    public static class DifficultyPrefs
    {
        // The key used to remember the chosen mode on the device
        private const string ModeKey = "InfiniteRoad.Difficulty";

        // The game is now a calm journey with no obstacles, so every run uses Explorer.
        // (Easy, Normal and Hard stay in the code, but a mode saved by an older version is ignored.)
        public static DifficultyMode SavedMode => DifficultyMode.Explorer;

        // Remembers the chosen mode
        public static void SaveMode(DifficultyMode mode)
        {
            PlayerPrefs.SetInt(ModeKey, (int)mode);
            PlayerPrefs.Save();
        }

        // The name shown on screen, e.g. "EASY" (Explorer is shown as the shorter "EXPLORE")
        public static string DisplayName(DifficultyMode mode)
        {
            if (mode == DifficultyMode.Explorer) return "EXPLORE";
            return mode.ToString().ToUpperInvariant();
        }
    }
}
