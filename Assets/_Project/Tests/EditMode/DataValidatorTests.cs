using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Lanefront.Data;
using Lanefront.Sim;

namespace Lanefront.Tests.EditMode
{
    public sealed class DataValidatorTests
    {
        const string ConfigPath = "Assets/_Project/Data/MatchConfig.asset";

        [Test]
        public void MatchConfigAsset_ExistsValidatesAndBakesEightCardsAndUnits()
        {
            MatchConfig config = AssetDatabase.LoadAssetAtPath<MatchConfig>(ConfigPath);
            Assert.IsNotNull(config, $"Expected {ConfigPath} to exist in project.");

            List<string> errors = new List<string>();
            bool valid = MatchDataValidator.Validate(config, errors);
            Assert.IsTrue(valid, "Validation errors: " + string.Join("; ", errors));

            MatchRules rules = MatchConfigBaker.Bake(config);
            Assert.That(rules.Cards.Length, Is.EqualTo(12));
            Assert.That(rules.Units.Length, Is.EqualTo(9));
            Assert.That(rules.RulesHash, Is.Not.EqualTo(0u));
        }

        [Test]
        public void MatchDataValidator_CatchesInvalidRangesCostsAndOverlappingZones()
        {
            MatchConfig src = AssetDatabase.LoadAssetAtPath<MatchConfig>(ConfigPath);
            Assert.IsNotNull(src);

            MatchConfig copy = Object.Instantiate(src);
            UnitDefinition badUnit = Object.Instantiate(src.Cards[6].Unit);
            CardDefinition badCard = Object.Instantiate(src.Cards[6]);

            try
            {
                badUnit.MinRange = 7.0f; // > Range (6.0)
                badCard.Cost = 0;
                badCard.Unit = badUnit;

                copy.DeployZoneMaxA = 11.0f; // overlaps DeployZoneMinB (10.0)
                copy.Cards[6] = badCard;

                List<string> errors = new List<string>();
                bool valid = MatchDataValidator.Validate(copy, errors);

                Assert.IsFalse(valid);
                Assert.That(errors.Count, Is.GreaterThanOrEqualTo(3));
            }
            finally
            {
                Object.DestroyImmediate(badCard);
                Object.DestroyImmediate(badUnit);
                Object.DestroyImmediate(copy);
            }
        }
    }
}
