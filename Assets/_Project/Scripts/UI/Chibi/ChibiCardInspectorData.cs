using UnityEngine;

namespace Lanefront.UI
{
    /// <summary>Decoupled ViewModel entry describing one playable ARRoyale card for Deck Builder & Inspector panels.</summary>
    public readonly struct ChibiCardInfo
    {
        public readonly byte Id;
        public readonly string Name;
        public readonly string RoleBadge;
        public readonly Color32 RoleColor;
        public readonly byte Cost;
        public readonly string Description;
        public readonly bool IsSpell;
        public readonly string Stat1Label;
        public readonly string Stat1Value;
        public readonly string Stat2Label;
        public readonly string Stat2Value;
        public readonly string Stat3Label;
        public readonly string Stat3Value;

        public ChibiCardInfo(
            byte id,
            string name,
            string roleBadge,
            Color32 roleColor,
            byte cost,
            string description,
            bool isSpell,
            string stat1Label,
            string stat1Value,
            string stat2Label,
            string stat2Value,
            string stat3Label,
            string stat3Value)
        {
            Id = id;
            Name = name;
            RoleBadge = roleBadge;
            RoleColor = roleColor;
            Cost = cost;
            Description = description;
            IsSpell = isSpell;
            Stat1Label = stat1Label;
            Stat1Value = stat1Value;
            Stat2Label = stat2Label;
            Stat2Value = stat2Value;
            Stat3Label = stat3Label;
            Stat3Value = stat3Value;
        }
    }

    /// <summary>Canonical 12-card Chibi Toybox metadata catalog aligned with MatchDataAssetGenerator balance stats.</summary>
    public static class ChibiCardCatalog
    {
        static readonly Color32 OrangeBadge = new Color32(0xF0, 0x7A, 0x24, 0xFF);
        static readonly Color32 BlueBadge = new Color32(0x2D, 0x9C, 0xFF, 0xFF);
        static readonly Color32 GreenBadge = new Color32(0x38, 0xC9, 0x58, 0xFF);
        static readonly Color32 PurpleBadge = new Color32(0x9C, 0x4E, 0xFF, 0xFF);
        static readonly Color32 RedBadge = new Color32(0xE8, 0x45, 0x45, 0xFF);
        static readonly Color32 TealBadge = new Color32(0x1E, 0xA8, 0x96, 0xFF);

        public static readonly ChibiCardInfo[] Cards =
        {
            new ChibiCardInfo(0, "Footman",   "FIGHTER",  OrangeBadge, 2, "Brave little warrior ready for frontline duty!", false, "HP",  "208",   "DMG", "24",  "SPD", "1.3"),
            new ChibiCardInfo(1, "Archer",    "RANGED",   GreenBadge,  3, "Sharp-eyed ranger who picks off air and ground.", false, "HP",  "148",   "DMG", "24",  "SPD", "1.2"),
            new ChibiCardInfo(2, "Swarm",     "SWARM",    TealBadge,   3, "Three speedy scouts that overwhelm lone tanks.", false, "HP",  "74x3",  "DMG", "16",  "SPD", "1.7"),
            new ChibiCardInfo(3, "Bulwark",   "TANK",     BlueBadge,   5, "Towering iron shield-bearer built to soak hits.", false, "HP",  "815",   "DMG", "48",  "SPD", "0.8"),
            new ChibiCardInfo(4, "Skyraider", "FLYING",   BlueBadge,   4, "Daring biplane ace soaring right over the river!", false, "HP",  "210",   "DMG", "36",  "SPD", "1.5"),
            new ChibiCardInfo(5, "Mender",    "HEALER",   GreenBadge,  3, "Kind wizard who restores wounded allies in aura.", false, "HP",  "305",   "HEAL","54",  "SPD", "1.1"),
            new ChibiCardInfo(6, "Mortar",    "SIEGE",    OrangeBadge, 4, "Long-range catapult tossing booming splash boulders.", false, "HP",  "193",   "DMG", "73",  "SPD", "0.9"),
            new ChibiCardInfo(7, "Warlord",   "CHAMPION", RedBadge,    6, "Fierce horned chieftain packing a crushing strike!", false, "HP",  "485",   "DMG", "56",  "SPD", "1.0"),
            new ChibiCardInfo(8, "Fireball",  "SPELL",    RedBadge,    4, "Blazing meteor blast roasting clustered foes.", true,  "PWR", "240",   "RAD", "2.6m","DUR", "Instant"),
            new ChibiCardInfo(9, "Frost",     "SPELL",    TealBadge,   3, "Icy blizzard zone chilling enemies by 50%.", true,  "SLOW","50%",   "RAD", "2.8m","DUR", "4.0s"),
            new ChibiCardInfo(10,"Rage",      "SPELL",    PurpleBadge, 2, "Hyper potion boosting ally speed & attack +40%!", true, "BST", "+40%",  "RAD", "3.0m","DUR", "4.5s"),
            new ChibiCardInfo(11,"Lancer",    "STRIKER",  OrangeBadge, 3, "Galloping knight dealing 2x damage on first charge!", false, "HP",  "245",   "DMG", "34",  "SPD", "2.2"),
        };

        public static ChibiCardInfo Get(int cardId)
        {
            if (cardId < 0 || cardId >= Cards.Length)
            {
                return Cards[0];
            }

            return Cards[cardId];
        }
    }
}
