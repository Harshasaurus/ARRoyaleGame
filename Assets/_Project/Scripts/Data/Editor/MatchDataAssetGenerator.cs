using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Lanefront.Sim;
using Lanefront.Sim.Ai;

namespace Lanefront.Data.Editor
{
    /// <summary>Generates canonical GDD ScriptableObject assets, enforces pre-build validation, and writes BalanceLog.md.</summary>
    public sealed class MatchDataAssetGenerator : IPreprocessBuildWithReport
    {
        public const string MatchConfigAssetPath = "Assets/_Project/Data/MatchConfig.asset";
        const string UnitsFolder = "Assets/_Project/Data/Units";
        const string CardsFolder = "Assets/_Project/Data/Cards";

        public int callbackOrder => 0;

        /// <summary>Pre-build hook aborting player builds whenever MatchConfig data fails validation.</summary>
        public void OnPreprocessBuild(BuildReport report)
        {
            MatchConfig config = AssetDatabase.LoadAssetAtPath<MatchConfig>(MatchConfigAssetPath);
            List<string> errors = new List<string>();
            if (!MatchDataValidator.Validate(config, errors))
            {
                throw new BuildFailedException("MatchDataValidator failed:\n - " + string.Join("\n - ", errors));
            }
        }

        [MenuItem("Lanefront/Data/Generate Canonical M1 Data Assets")]
        public static void GenerateAllAssetsMenu()
        {
            GenerateAllAssets();
            Debug.Log("[M1] Canonical MatchConfig, 8 UnitDefinitions, and 8 CardDefinitions generated and validated.");
        }

        /// <summary>Batchmode entrypoint invoked via Unity CLI to generate and validate all M1 assets.</summary>
        public static void GenerateAllAssetsBatch()
        {
            try
            {
                GenerateAllAssets();
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[M1] Asset generation failed: {ex}");
                EditorApplication.Exit(1);
            }
        }

        /// <summary>Batchmode entrypoint regenerating assets and running the 100-match AI balance harness.</summary>
        public static void RunBalanceHarnessBatch()
        {
            try
            {
                GenerateAllAssets();
                RunAndWriteBalanceLog();
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[M1] Balance harness failed: {ex}");
                EditorApplication.Exit(1);
            }
        }

        [MenuItem("Lanefront/Data/Run M1 Balance Harness (Write BalanceLog.md)")]
        public static void RunBalanceHarnessMenu()
        {
            RunAndWriteBalanceLog();
        }

        public static MatchConfig GenerateAllAssets()
        {
            EnsureFolder(UnitsFolder);
            EnsureFolder(CardsFolder);

            UnitDefinition[] units = new[]
            {
                UpsertUnit($"{UnitsFolder}/Unit_0_Footman.asset", 0, "Footman", UnitLayer.Ground, TargetMask.Ground,
                    maxHp: 208f, damage: 24f, attackInterval: 1.0f, range: 0.8f, minRange: 0f, speed: 1.3f,
                    splashRadius: 0f, healAmount: 0f, healInterval: 0f, healRange: 0f, firstHitMult: 1f, haltWithin: 0f,
                    tint: new Color(0.24f, 0.54f, 0.96f)),

                UpsertUnit($"{UnitsFolder}/Unit_1_Archer.asset", 1, "Archer", UnitLayer.Ground, TargetMask.Both,
                    maxHp: 148f, damage: 23.5f, attackInterval: 0.9f, range: 4.5f, minRange: 0f, speed: 1.2f,
                    splashRadius: 0f, healAmount: 0f, healInterval: 0f, healRange: 0f, firstHitMult: 1f, haltWithin: 0f,
                    tint: new Color(0.18f, 0.80f, 0.62f)),

                UpsertUnit($"{UnitsFolder}/Unit_2_Swarm.asset", 2, "Swarm", UnitLayer.Ground, TargetMask.Ground,
                    maxHp: 74f, damage: 16.2f, attackInterval: 0.8f, range: 0.6f, minRange: 0f, speed: 1.7f,
                    splashRadius: 0f, healAmount: 0f, healInterval: 0f, healRange: 0f, firstHitMult: 1f, haltWithin: 0f,
                    tint: new Color(0.96f, 0.72f, 0.16f)),

                UpsertUnit($"{UnitsFolder}/Unit_3_Bulwark.asset", 3, "Bulwark", UnitLayer.Ground, TargetMask.Ground,
                    maxHp: 815f, damage: 48f, attackInterval: 1.5f, range: 0.9f, minRange: 0f, speed: 0.8f,
                    splashRadius: 0f, healAmount: 0f, healInterval: 0f, healRange: 0f, firstHitMult: 1f, haltWithin: 0f,
                    tint: new Color(0.32f, 0.40f, 0.58f)),

                UpsertUnit($"{UnitsFolder}/Unit_4_Skyraider.asset", 4, "Skyraider", UnitLayer.Air, TargetMask.Both,
                    maxHp: 210f, damage: 44f, attackInterval: 0.95f, range: 1.75f, minRange: 0f, speed: 1.5f,
                    splashRadius: 0f, healAmount: 0f, healInterval: 0f, healRange: 0f, firstHitMult: 1f, haltWithin: 0f,
                    tint: new Color(0.58f, 0.42f, 0.96f)),

                UpsertUnit($"{UnitsFolder}/Unit_5_Mender.asset", 5, "Mender", UnitLayer.Ground, TargetMask.None,
                    maxHp: 305f, damage: 0f, attackInterval: 0f, range: 0f, minRange: 0f, speed: 1.1f,
                    splashRadius: 0f, healAmount: 54f, healInterval: 1.15f, healRange: 3.0f, firstHitMult: 1f, haltWithin: 3.5f,
                    tint: new Color(0.95f, 0.45f, 0.68f)),

                UpsertUnit($"{UnitsFolder}/Unit_6_Mortar.asset", 6, "Mortar", UnitLayer.Ground, TargetMask.Ground,
                    maxHp: 193f, damage: 73f, attackInterval: 2.25f, range: 4.2f, minRange: 1.5f, speed: 0.85f,
                    splashRadius: 1.2f, healAmount: 0f, healInterval: 0f, healRange: 0f, firstHitMult: 1f, haltWithin: 0f,
                    tint: new Color(0.92f, 0.46f, 0.16f)),

                UpsertUnit($"{UnitsFolder}/Unit_7_Warlord.asset", 7, "Warlord", UnitLayer.Ground, TargetMask.Ground,
                    maxHp: 485f, damage: 56f, attackInterval: 1.2f, range: 1.0f, minRange: 0f, speed: 1.0f,
                    splashRadius: 0f, healAmount: 0f, healInterval: 0f, healRange: 0f, firstHitMult: 1.3f, haltWithin: 0f,
                    tint: new Color(0.88f, 0.18f, 0.28f)),

                UpsertUnit($"{UnitsFolder}/Unit_8_Lancer.asset", 8, "Lancer", UnitLayer.Ground, TargetMask.Ground,
                    maxHp: 245f, damage: 34f, attackInterval: 1.0f, range: 1.0f, minRange: 0f, speed: 2.15f,
                    splashRadius: 0f, healAmount: 0f, healInterval: 0f, healRange: 0f, firstHitMult: 2.0f, haltWithin: 0f,
                    tint: new Color(0.95f, 0.72f, 0.12f))
            };

            CardDefinition[] cards = new[]
            {
                UpsertCard($"{CardsFolder}/Card_0_Footman.asset", 0, "Footman", "Balanced melee fighter", 2, units[0], 1, 0f),
                UpsertCard($"{CardsFolder}/Card_1_Archer.asset", 1, "Archer", "Ranged anti-air", 3, units[1], 1, 0f),
                UpsertCard($"{CardsFolder}/Card_2_Swarm.asset", 2, "Swarm", "3 fast units; high DPS", 3, units[2], 3, 0.4f),
                UpsertCard($"{CardsFolder}/Card_3_Bulwark.asset", 3, "Bulwark", "Slow heavy tank", 5, units[3], 1, 0f),
                UpsertCard($"{CardsFolder}/Card_4_Skyraider.asset", 4, "Skyraider", "Flying striker", 4, units[4], 1, 0f),
                UpsertCard($"{CardsFolder}/Card_5_Mender.asset", 5, "Mender", "Heals injured allies", 3, units[5], 1, 0f),
                UpsertCard($"{CardsFolder}/Card_6_Mortar.asset", 6, "Mortar", "Long-range splash siege", 4, units[6], 1, 0f),
                UpsertCard($"{CardsFolder}/Card_7_Warlord.asset", 7, "Warlord", "Heavy brawler; 2x first hit", 6, units[7], 1, 0f),
                UpsertSpell($"{CardsFolder}/Card_8_Fireball.asset", 8, "Fireball", "AoE meteor blast", 4, CardKind.SpellFireball, 2.6f, 240f, 0f, new Color(1.0f, 0.38f, 0.14f)),
                UpsertSpell($"{CardsFolder}/Card_9_Frost.asset", 9, "Frost", "50% chill slow zone (4s)", 3, CardKind.SpellFrost, 2.8f, 0.5f, 4.0f, new Color(0.28f, 0.84f, 1.0f)),
                UpsertSpell($"{CardsFolder}/Card_10_Rage.asset", 10, "Rage", "+40% speed & hit rate (4.5s)", 2, CardKind.SpellRage, 3.0f, 1.4f, 4.5f, new Color(0.78f, 0.30f, 1.0f)),
                UpsertCard($"{CardsFolder}/Card_11_Lancer.asset", 11, "Lancer", "Fast striker; 2x charge hit", 3, units[8], 1, 0f)
            };

            MatchConfig config = AssetDatabase.LoadAssetAtPath<MatchConfig>(MatchConfigAssetPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<MatchConfig>();
                AssetDatabase.CreateAsset(config, MatchConfigAssetPath);
            }

            config.TickRateHz = 20;
            config.CountdownSeconds = 3.0f;
            config.RegulationSeconds = 180.0f;
            config.SurgeStartSeconds = 120.0f;
            config.SuddenDeathSeconds = 60.0f;
            config.EnergyMax = 10.0f;
            config.EnergyStart = 5.0f;
            config.EnergyRegenNormal = 0.5f;
            config.EnergyRegenSurge = 1.0f;
            config.LaneCount = 2;
            config.LaneLength = 16.0f;
            config.LaneSpacing = 5.0f;
            config.DeployZoneMinA = 1.0f;
            config.DeployZoneMaxA = 6.0f;
            config.DeployZoneMinB = 10.0f;
            config.DeployZoneMaxB = 15.0f;
            config.BaseHp = 3000.0f;
            config.BaseRadius = 1.0f;
            config.TurretDamage = 30.0f;
            config.TurretInterval = 1.0f;
            config.TurretRange = 4.0f;
            config.MaxUnitsPerPlayer = 40;
            config.MaxUnitsPerPlayerPerLane = 14;
            config.CommandRateLimitPerSecond = 5;
            config.TargetHysteresis = 0.5f;
            config.AttackWindUpSeconds = 0.2f;
            config.EnemyBlockDistance = 0.6f;
            config.FriendlyQueueSpacing = 0.5f;
            config.Cards = cards;

            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            List<string> errors = new List<string>();
            if (!MatchDataValidator.Validate(config, errors))
            {
                throw new InvalidOperationException("Generated MatchConfig failed validation: " + string.Join("; ", errors));
            }

            return config;
        }

        public static void RunAndWriteBalanceLog()
        {
            MatchConfig config = AssetDatabase.LoadAssetAtPath<MatchConfig>(MatchConfigAssetPath);
            if (config == null)
            {
                config = GenerateAllAssets();
            }

            MatchRules rules = MatchConfigBaker.Bake(config);
            CardBalanceResult[] results = BalanceHarness.EvaluateAllCards(in rules, matchesPerCard: 100, AiDifficulty.Normal);

            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string logPath = Path.Combine(projectRoot, "docs", "BalanceLog.md");

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# Balance Log");
            sb.AppendLine();
            sb.AppendLine($"Generated from `{MatchConfigAssetPath}` (`RulesHash: 0x{rules.RulesHash:X8}`) via `BalanceHarness` (100 seeded `Normal` AI-vs-AI matches per lead card, 50/50 seat alternation, target band 42%–58%).");
            sb.AppendLine();
            sb.AppendLine("| Card Id | Card | Cost | Efficiency `sqrt(HP*DPS)/cost` | Matches | W-L-D | Win Rate | Status |");
            sb.AppendLine("|---:|---|---:|---:|---:|---:|---:|---|");

            for (int i = 0; i < results.Length; i++)
            {
                CardBalanceResult r = results[i];
                CardDefinition cardDef = config.Cards[i];
                string name = cardDef != null ? cardDef.DisplayName : $"Card_{r.CardId}";
                bool inBand = r.WinRate >= 0.42f && r.WinRate <= 0.58f;
                string status = inBand ? "PASS (42%-58%)" : "OUTLIER";
                string effLabel = cardDef != null && cardDef.Unit != null && cardDef.Unit.Targets == TargetMask.None
                    ? $"{r.EfficiencyIndex:F2} (HPS)"
                    : $"{r.EfficiencyIndex:F2}";

                sb.AppendLine($"| {r.CardId} | {name} | {r.Cost} | {effLabel} | {r.MatchesPlayed} | {r.Wins}-{r.Losses}-{r.Draws} | {r.WinRate * 100f:F1}% | {status} |");
            }

            File.WriteAllText(logPath, sb.ToString());
            Debug.Log($"[M1] Wrote {logPath}");
        }

        static UnitDefinition UpsertUnit(
            string path,
            byte id,
            string displayName,
            UnitLayer layer,
            TargetMask targets,
            float maxHp,
            float damage,
            float attackInterval,
            float range,
            float minRange,
            float speed,
            float splashRadius,
            float healAmount,
            float healInterval,
            float healRange,
            float firstHitMult,
            float haltWithin,
            Color tint)
        {
            UnitDefinition asset = AssetDatabase.LoadAssetAtPath<UnitDefinition>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<UnitDefinition>();
                AssetDatabase.CreateAsset(asset, path);
            }

            asset.Id = id;
            asset.DisplayName = displayName;
            asset.Layer = layer;
            asset.Targets = targets;
            asset.MaxHp = maxHp;
            asset.Damage = damage;
            asset.AttackInterval = attackInterval;
            asset.Range = range;
            asset.MinRange = minRange;
            asset.Speed = speed;
            asset.SplashRadius = splashRadius;
            asset.HealAmount = healAmount;
            asset.HealInterval = healInterval;
            asset.HealRange = healRange;
            asset.FirstHitMultiplier = firstHitMult;
            asset.HaltWhenEnemyWithin = haltWithin;
            asset.DeploySeconds = 1.0f;
            asset.TintColor = tint;

            EditorUtility.SetDirty(asset);
            return asset;
        }

        static CardDefinition UpsertCard(
            string path,
            byte id,
            string displayName,
            string role,
            byte cost,
            UnitDefinition unit,
            byte spawnCount,
            float spawnSpacing)
        {
            CardDefinition asset = AssetDatabase.LoadAssetAtPath<CardDefinition>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<CardDefinition>();
                AssetDatabase.CreateAsset(asset, path);
            }

            asset.Id = id;
            asset.DisplayName = displayName;
            asset.ShortRoleDescription = role;
            asset.Cost = cost;
            asset.Kind = CardKind.Unit;
            asset.Unit = unit;
            asset.SpawnCount = spawnCount;
            asset.SpawnSpacing = spawnSpacing;
            asset.AccentColor = unit != null ? unit.TintColor : Color.white;

            EditorUtility.SetDirty(asset);
            return asset;
        }

        static CardDefinition UpsertSpell(
            string path,
            byte id,
            string displayName,
            string role,
            byte cost,
            CardKind kind,
            float radius,
            float power,
            float duration,
            Color tint)
        {
            CardDefinition asset = AssetDatabase.LoadAssetAtPath<CardDefinition>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<CardDefinition>();
                AssetDatabase.CreateAsset(asset, path);
            }

            asset.Id = id;
            asset.DisplayName = displayName;
            asset.ShortRoleDescription = role;
            asset.Cost = cost;
            asset.Kind = kind;
            asset.Unit = null;
            asset.SpawnCount = 1;
            asset.SpawnSpacing = 0f;
            asset.SpellRadius = radius;
            asset.SpellPower = power;
            asset.SpellDuration = duration;
            asset.AccentColor = tint;

            EditorUtility.SetDirty(asset);
            return asset;
        }

        static void EnsureFolder(string assetFolderPath)
        {
            if (AssetDatabase.IsValidFolder(assetFolderPath))
            {
                return;
            }

            string normalized = assetFolderPath.Replace('\\', '/');
            string[] parts = normalized.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }

                current = next;
            }
        }
    }
}
