using System;

namespace Lanefront.Sim
{
    /// <summary>Bitmask of unit layers an attacker may target.</summary>
    [Flags]
    public enum TargetMask : byte
    {
        None = 0,
        Ground = 1,
        Air = 2,
        Both = 3,
    }
}
