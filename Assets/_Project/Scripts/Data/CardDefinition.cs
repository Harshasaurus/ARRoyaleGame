using UnityEngine;
using Lanefront.Sim;

namespace Lanefront.Data
{
    /// <summary>ScriptableObject defining one playable deck card, cost, spawn count, and linked UnitDefinition.</summary>
    [CreateAssetMenu(fileName = "Card_", menuName = "Lanefront/Data/Card Definition")]
    public sealed class CardDefinition : ScriptableObject
    {
        [Header("Identity")]
        public byte Id;
        public string DisplayName;
        public string ShortRoleDescription;

        [Header("Gameplay")]
        public byte Cost = 2;
        public CardKind Kind = CardKind.Unit;
        public UnitDefinition Unit;
        public byte SpawnCount = 1;
        public float SpawnSpacing = 0f;

        [Header("Spell Stats (when Kind != Unit)")]
        public float SpellRadius = 2.6f;
        public float SpellPower = 240f;
        public float SpellDuration = 4.0f;

        [Header("UI")]
        public Sprite Icon;
        public Color AccentColor = Color.white;

        /// <summary>Bakes this card asset into an immutable pure-C# CardStats struct.</summary>
        public CardStats ToSimStats()
        {
            byte unitId = Unit != null ? Unit.Id : (byte)0;
            return new CardStats(Id, Cost, unitId, SpawnCount, SpawnSpacing, Kind, SpellRadius, SpellPower, SpellDuration);
        }
    }
}
