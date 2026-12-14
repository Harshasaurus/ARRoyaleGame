using System;
using UnityEngine;

namespace Lanefront.Core
{
    /// <summary>Snapshot delta returned after applying a match outcome to persistent player progress.</summary>
    public readonly struct MatchRewardDelta
    {
        public readonly int TrophyDelta;
        public readonly int GoldDelta;
        public readonly int ElixirShardsDelta;
        public readonly int XpDelta;
        public readonly int ChestDelta;

        public MatchRewardDelta(int trophyDelta, int goldDelta, int elixirShardsDelta, int xpDelta, int chestDelta)
        {
            TrophyDelta = trophyDelta;
            GoldDelta = goldDelta;
            ElixirShardsDelta = elixirShardsDelta;
            XpDelta = xpDelta;
            ChestDelta = chestDelta;
        }
    }

    /// <summary>PlayerPrefs-backed progression wallet for Trophies, Gold, Elixir Shards, XP, King Level, and Chest inventory.</summary>
    public static class ARRoyalePlayerProgress
    {
        public const string KeyTrophies = "arroyale.progress.trophies";
        public const string KeyGold = "arroyale.progress.gold";
        public const string KeyElixirShards = "arroyale.progress.elixirShards";
        public const string KeyXp = "arroyale.progress.xp";
        public const string KeyLevel = "arroyale.progress.level";
        public const string KeyChests = "arroyale.progress.chests";

        public const int DefaultTrophies = 1450;
        public const int DefaultGold = 500;
        public const int DefaultElixirShards = 40;
        public const int DefaultXp = 120;
        public const int DefaultLevel = 8;
        public const int DefaultChests = 1;
        public const int MaxChestSlots = 4;

        public static int Trophies => Mathf.Max(0, PlayerPrefs.GetInt(KeyTrophies, DefaultTrophies));
        public static int Gold => Mathf.Max(0, PlayerPrefs.GetInt(KeyGold, DefaultGold));
        public static int ElixirShards => Mathf.Max(0, PlayerPrefs.GetInt(KeyElixirShards, DefaultElixirShards));
        public static int Xp => Mathf.Max(0, PlayerPrefs.GetInt(KeyXp, DefaultXp));
        public static int Level => Mathf.Max(1, PlayerPrefs.GetInt(KeyLevel, DefaultLevel));
        public static int ChestCount => Mathf.Clamp(PlayerPrefs.GetInt(KeyChests, DefaultChests), 0, MaxChestSlots);

        /// <summary>Applies Victory/Defeat/Draw rewards, updates PlayerPrefs wallet and chest slot, and saves cleanly.</summary>
        public static MatchRewardDelta ApplyMatchResult(bool isVictory, bool isDraw)
        {
            MatchRewardDelta delta = isDraw
                ? new MatchRewardDelta(trophyDelta: 0, goldDelta: 100, elixirShardsDelta: 10, xpDelta: 10, chestDelta: 0)
                : (isVictory
                    ? new MatchRewardDelta(trophyDelta: 30, goldDelta: 250, elixirShardsDelta: 25, xpDelta: 25, chestDelta: 1)
                    : new MatchRewardDelta(trophyDelta: -15, goldDelta: 50, elixirShardsDelta: 0, xpDelta: 15, chestDelta: 0));

            int nextTrophies = Mathf.Max(0, Trophies + delta.TrophyDelta);
            int nextGold = Mathf.Max(0, Gold + delta.GoldDelta);
            int nextShards = Mathf.Max(0, ElixirShards + delta.ElixirShardsDelta);
            int nextXp = Mathf.Max(0, Xp + delta.XpDelta);
            int nextChests = Mathf.Clamp(ChestCount + delta.ChestDelta, 0, MaxChestSlots);

            int nextLevel = Level;
            int xpThreshold = 200 * nextLevel;
            if (nextXp >= xpThreshold)
            {
                nextLevel++;
                nextXp -= xpThreshold;
            }

            PlayerPrefs.SetInt(KeyTrophies, nextTrophies);
            PlayerPrefs.SetInt(KeyGold, nextGold);
            PlayerPrefs.SetInt(KeyElixirShards, nextShards);
            PlayerPrefs.SetInt(KeyXp, nextXp);
            PlayerPrefs.SetInt(KeyLevel, nextLevel);
            PlayerPrefs.SetInt(KeyChests, nextChests);
            PlayerPrefs.Save();
            return delta;
        }

        /// <summary>Resets all progression keys back to starting defaults (used by automated verification tests).</summary>
        public static void ResetToDefaults()
        {
            PlayerPrefs.SetInt(KeyTrophies, DefaultTrophies);
            PlayerPrefs.SetInt(KeyGold, DefaultGold);
            PlayerPrefs.SetInt(KeyElixirShards, DefaultElixirShards);
            PlayerPrefs.SetInt(KeyXp, DefaultXp);
            PlayerPrefs.SetInt(KeyLevel, DefaultLevel);
            PlayerPrefs.SetInt(KeyChests, DefaultChests);
            PlayerPrefs.Save();
        }
    }
}
