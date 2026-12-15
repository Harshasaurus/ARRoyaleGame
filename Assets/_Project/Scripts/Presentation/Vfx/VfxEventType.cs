namespace Lanefront.Presentation
{
    /// <summary>Gameplay and tabletop combat events mapped cleanly to pooled VFX prefabs in ToyVfxCatalog.</summary>
    public enum VfxEventType : byte
    {
        TroopSpawnDust = 0,
        RangedHit = 1,
        FireballImpact = 2,
        FrostImpact = 3,
        FrostStatusLoop = 4,
        RageAuraLoop = 5,
        HealPulse = 6,
        UnitDeath = 7,
        TowerHit = 8,
        TowerCollapse = 9,
        FrostZoneCircle = 10,
        RageZoneCircle = 11,
    }
}
