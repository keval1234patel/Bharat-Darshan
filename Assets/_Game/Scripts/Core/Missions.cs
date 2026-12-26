using System;
using System.Collections.Generic;
using UnityEngine;

namespace InfiniteRoad.Core
{
    // The kinds of mission. "InRun" missions must be done in one run (they start again at 0 every run);
    // "Total" missions add up over all runs.
    public enum MissionKind
    {
        CoinsInRun,      // collect N coins in one run
        KmInRun,         // travel N km in one run
        PointsInRun,     // jump over or slide under N obstacles in one run
        StatesInRun,     // visit N states in one run
        BridgesTotal,    // cross N river bridges
        QuizTotal,       // take the right road in N road quizzes
        TreasuresTotal,  // catch N treasures
        CitiesTotal      // reach N big cities
    }

    // One active mission: what to do, how far the player has got, and the coins it pays
    [Serializable]
    public class Mission
    {
        public MissionKind kind;  // what kind of mission
        public int target;        // the number to reach
        public int progress;      // how far the player has got (never more than target)
        public int reward;        // coins paid when it is done

        // True when it only counts inside one run
        public bool InRun => Missions.IsInRun(kind);

        // How far along it is, 0 to 1 (for the progress bar)
        public float Fraction => target > 0 ? Mathf.Clamp01(progress / (float)target) : 0f;

        // The sentence shown to the player, e.g. "Collect 60 coins in one run"
        public string Description => Missions.Describe(kind, target);
    }

    // Missions keeps three missions active at a time and saves them on the phone.
    // Finishing one pays coins straight away and brings a new, slightly bigger one of another kind,
    // so there is always something to aim for on the next run.
    // Other scripts report what happens (coins, km, bridges ...) and listen to Completed.
    public static class Missions
    {
        // How many missions are active at once
        public const int ActiveCount = 3;

        // Saved keys
        private const string SlotsKey = "missions_slots";       // the active missions
        private const string LevelKeyPrefix = "missions_level_"; // how many of each kind were done (they grow)
        private const string DoneKey = "missions_done";          // how many missions were finished in total

        // Characters between saved missions and between the numbers of one mission
        private const char MissionSeparator = '|';
        private const char FieldSeparator = ':';

        // Coins paid for a mission: a base amount plus a little more for each level, never more than the cap
        private const int RewardBase = 50;
        private const int RewardPerLevel = 25;
        private const int RewardCap = 300;

        // Raised when a mission is finished (the HUD shows it); the new mission is already in its place
        public static event Action<Mission> Completed;

        // Raised whenever progress or the list changes (the missions card refreshes)
        public static event Action Changed;

        // The active missions, loaded the first time they are used
        private static List<Mission> active;

        // Random numbers for picking the next mission
        private static readonly System.Random random = new System.Random();

        // The active missions (always three)
        public static IReadOnlyList<Mission> Active
        {
            get
            {
                EnsureLoaded();
                return active;
            }
        }

        // How many missions the player has finished, ever
        public static int DoneCount => PlayerPrefs.GetInt(DoneKey, 0);

        // True when a kind must be done inside one run
        public static bool IsInRun(MissionKind kind)
        {
            return kind == MissionKind.CoinsInRun || kind == MissionKind.KmInRun ||
                   kind == MissionKind.PointsInRun || kind == MissionKind.StatesInRun;
        }

        // The sentence for a mission
        public static string Describe(MissionKind kind, int target)
        {
            switch (kind)
            {
                case MissionKind.CoinsInRun: return "Collect " + target + " coins in one run";
                case MissionKind.KmInRun: return "Travel " + target + " km in one run";
                case MissionKind.PointsInRun: return "Jump or slide over " + target + " obstacles in one run";
                case MissionKind.StatesInRun: return "Visit " + target + " states in one run";
                case MissionKind.BridgesTotal: return "Cross " + target + " river bridges";
                case MissionKind.QuizTotal: return "Pick the right road in " + target + (target == 1 ? " quiz" : " quizzes");
                case MissionKind.TreasuresTotal: return "Catch " + target + (target == 1 ? " treasure" : " treasures");
                default: return "Reach " + target + " big cities";
            }
        }

        // A new run started: the one-run missions start again from 0
        public static void OnRunStarted()
        {
            EnsureLoaded();
            foreach (Mission mission in active)
            {
                if (mission.InRun) mission.progress = 0;
            }
            Save();
        }

        // Reports the current value of a one-run count (coins this run, km this run ...)
        public static void SetRunValue(MissionKind kind, int value)
        {
            EnsureLoaded();
            for (int i = 0; i < active.Count; i++)
            {
                Mission mission = active[i];
                if (mission.kind != kind || value <= mission.progress) continue;
                mission.progress = Mathf.Min(value, mission.target);
                if (mission.progress >= mission.target) Complete(i);
                else Changed?.Invoke();
            }
        }

        // Reports that something happened again (one more bridge, one more right answer ...)
        public static void AddProgress(MissionKind kind, int amount = 1)
        {
            EnsureLoaded();
            bool changed = false;
            for (int i = 0; i < active.Count; i++)
            {
                Mission mission = active[i];
                if (mission.kind != kind) continue;
                mission.progress = Mathf.Min(mission.progress + amount, mission.target);
                if (mission.progress >= mission.target) Complete(i);
                else changed = true;
            }
            if (changed)
            {
                Save();
                Changed?.Invoke();
            }
        }

        // Pays a finished mission, puts a new one in its place and tells everyone
        private static void Complete(int slot)
        {
            Mission done = active[slot];
            Shop.AddCoins(done.reward);
            Shop.Save();
            PlayerPrefs.SetInt(DoneKey, DoneCount + 1);
            PlayerPrefs.SetInt(LevelKeyPrefix + done.kind, Level(done.kind) + 1); // the next one of this kind is bigger

            active[slot] = CreateMission(PickNewKind(done.kind));
            Save();
            Completed?.Invoke(done);
            Changed?.Invoke();
        }

        // How many missions of a kind were finished (the next one gets bigger)
        private static int Level(MissionKind kind)
        {
            return PlayerPrefs.GetInt(LevelKeyPrefix + kind, 0);
        }

        // Kinds that can no longer be done: there are no obstacles to jump over any more, so no points.
        // They stay in the enum so saved numbers keep their meaning, but are never given out again.
        private static bool IsRetired(MissionKind kind)
        {
            return kind == MissionKind.PointsInRun;
        }

        // Picks a kind that is not active yet (and not the one just finished), at random
        private static MissionKind PickNewKind(MissionKind finished)
        {
            List<MissionKind> choices = new List<MissionKind>();
            foreach (MissionKind kind in (MissionKind[])Enum.GetValues(typeof(MissionKind)))
            {
                if (kind == finished || IsRetired(kind)) continue;
                bool inUse = false;
                foreach (Mission mission in active) if (mission.kind == kind) inUse = true;
                if (!inUse) choices.Add(kind);
            }
            return choices.Count > 0 ? choices[random.Next(choices.Count)] : finished;
        }

        // Makes a mission of a kind at the player's level for that kind
        private static Mission CreateMission(MissionKind kind)
        {
            int level = Level(kind);
            return new Mission
            {
                kind = kind,
                target = TargetFor(kind, level),
                progress = 0,
                reward = Mathf.Min(RewardBase + RewardPerLevel * level, RewardCap)
            };
        }

        // The number to reach for a kind at a level: starts easy and grows a little each time
        private static int TargetFor(MissionKind kind, int level)
        {
            switch (kind)
            {
                case MissionKind.CoinsInRun: return 30 + 30 * level;     // 30, 60, 90 ...
                case MissionKind.KmInRun: return 100 + 100 * level;      // 100 km, 200 km ...
                case MissionKind.PointsInRun: return 10 + 10 * level;    // 10, 20, 30 ...
                case MissionKind.StatesInRun: return 2 + level;          // 2, 3, 4 ...
                case MissionKind.BridgesTotal: return 2 + 2 * level;     // 2, 4, 6 ...
                case MissionKind.QuizTotal: return 1 + level;            // 1, 2, 3 ...
                case MissionKind.TreasuresTotal: return 2 + 2 * level;   // 2, 4, 6 ...
                default: return 2 + 2 * level;                           // cities: 2, 4, 6 ...
            }
        }

        // Loads the saved missions the first time; a first start (or damaged save) gets three fresh ones
        private static void EnsureLoaded()
        {
            if (active != null) return;
            active = new List<Mission>();

            string saved = PlayerPrefs.GetString(SlotsKey, "");
            foreach (string entry in saved.Split(new[] { MissionSeparator }, StringSplitOptions.RemoveEmptyEntries))
            {
                Mission mission = Parse(entry);
                if (mission != null && active.Count < ActiveCount) active.Add(mission);
            }

            // The very first missions are quick wins that teach the new features
            MissionKind[] starters = { MissionKind.TreasuresTotal, MissionKind.CoinsInRun, MissionKind.BridgesTotal };
            int next = 0;
            while (active.Count < ActiveCount)
            {
                MissionKind kind = next < starters.Length ? starters[next++] : PickNewKind(MissionKind.CitiesTotal);
                bool inUse = false;
                foreach (Mission mission in active) if (mission.kind == kind) inUse = true;
                if (!inUse) active.Add(CreateMission(kind));
            }
            Save();
        }

        // Reads one saved mission ("kind:target:progress:reward"); null if it is damaged
        private static Mission Parse(string entry)
        {
            string[] fields = entry.Split(FieldSeparator);
            if (fields.Length != 4) return null;
            if (!int.TryParse(fields[0], out int kind) || !Enum.IsDefined(typeof(MissionKind), kind)) return null;
            if (!int.TryParse(fields[1], out int target) || !int.TryParse(fields[2], out int progress) || !int.TryParse(fields[3], out int reward)) return null;
            if (target <= 0) return null;
            if (IsRetired((MissionKind)kind)) return null; // an old points mission: a fresh one takes its place
            return new Mission { kind = (MissionKind)kind, target = target, progress = Mathf.Clamp(progress, 0, target), reward = Mathf.Max(reward, 0) };
        }

        // Saves the active missions
        private static void Save()
        {
            List<string> entries = new List<string>();
            foreach (Mission mission in active)
            {
                entries.Add((int)mission.kind + FieldSeparator.ToString() + mission.target + FieldSeparator + mission.progress + FieldSeparator + mission.reward);
            }
            PlayerPrefs.SetString(SlotsKey, string.Join(MissionSeparator.ToString(), entries));
            PlayerPrefs.Save();
        }
    }
}
