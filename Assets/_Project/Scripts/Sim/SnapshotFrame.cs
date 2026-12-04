using System;

namespace Lanefront.Sim
{
    /// <summary>Reusable fixed-capacity host simulation snapshot copied without heap allocations.</summary>
    public sealed class SnapshotFrame
    {
        public readonly SnapshotUnit[] Units = new SnapshotUnit[SimConstants.MaxUnits];
        public int Count;
        public int Tick;
        public float ElapsedSeconds;
        public float SuddenDeathElapsedSeconds;
        public float CountdownRemaining;
        public MatchPhase Phase;
        public PauseReason PauseReason;
        public MatchEndReason EndReason;
        public byte WinnerSlot;
        public bool SurgeActive;
        public float BaseHpA;
        public float BaseMaxHpA;
        public float BaseHpB;
        public float BaseMaxHpB;
        public float SideTowerMaxHp;
        public float LeftTowerHpA;
        public float RightTowerHpA;
        public float LeftTowerHpB;
        public float RightTowerHpB;
        public bool KingAwakeA;
        public bool KingAwakeB;
        public float LaneLength;

        /// <summary>Copies all state fields and active SnapshotUnits from source without allocating.</summary>
        public void CopyFrom(SnapshotFrame source)
        {
            Count = source.Count;
            Tick = source.Tick;
            ElapsedSeconds = source.ElapsedSeconds;
            SuddenDeathElapsedSeconds = source.SuddenDeathElapsedSeconds;
            CountdownRemaining = source.CountdownRemaining;
            Phase = source.Phase;
            PauseReason = source.PauseReason;
            EndReason = source.EndReason;
            WinnerSlot = source.WinnerSlot;
            SurgeActive = source.SurgeActive;
            BaseHpA = source.BaseHpA;
            BaseMaxHpA = source.BaseMaxHpA;
            BaseHpB = source.BaseHpB;
            BaseMaxHpB = source.BaseMaxHpB;
            SideTowerMaxHp = source.SideTowerMaxHp;
            LeftTowerHpA = source.LeftTowerHpA;
            RightTowerHpA = source.RightTowerHpA;
            LeftTowerHpB = source.LeftTowerHpB;
            RightTowerHpB = source.RightTowerHpB;
            KingAwakeA = source.KingAwakeA;
            KingAwakeB = source.KingAwakeB;
            LaneLength = source.LaneLength;

            if (Count > 0)
            {
                Array.Copy(source.Units, Units, Count);
            }
        }

        /// <summary>Captures the current state of world into this reusable snapshot buffer.</summary>
        public void CaptureFrom(SimWorld world)
        {
            Tick = world.Tick;
            ElapsedSeconds = world.ElapsedMatchSeconds;
            SuddenDeathElapsedSeconds = world.SuddenDeathElapsedSeconds;
            CountdownRemaining = world.CountdownRemaining;
            Phase = world.Phase;
            PauseReason = world.PauseReason;
            EndReason = world.EndReason;
            WinnerSlot = world.WinnerSlot;
            SurgeActive = world.SurgeActive;
            BaseHpA = world.Bases[SimConstants.OwnerA].Hp;
            BaseMaxHpA = world.Bases[SimConstants.OwnerA].MaxHp;
            BaseHpB = world.Bases[SimConstants.OwnerB].Hp;
            BaseMaxHpB = world.Bases[SimConstants.OwnerB].MaxHp;
            SideTowerMaxHp = world.SideTowers[0].MaxHp;
            LeftTowerHpA = world.SideTowers[0].Hp;
            RightTowerHpA = world.SideTowers[1].Hp;
            LeftTowerHpB = world.SideTowers[2].Hp;
            RightTowerHpB = world.SideTowers[3].Hp;
            KingAwakeA = world.Bases[SimConstants.OwnerA].IsAwake;
            KingAwakeB = world.Bases[SimConstants.OwnerB].IsAwake;
            LaneLength = world.Rules.LaneLength;

            UnitStore store = world.Units;
            Count = store.ActiveCount;
            for (int i = 0; i < Count; i++)
            {
                int slot = store.ActiveSlots[i];
                float maxHp = store.MaxHp[slot];
                float ratio = maxHp > 0f ? Math.Clamp(store.Hp[slot] / maxHp, 0f, 1f) : 0f;

                Units[i] = new SnapshotUnit
                {
                    UnitId = store.UnitId[slot],
                    DefId = store.DefId[slot],
                    Owner = store.Owner[slot],
                    Lane = store.Lane[slot],
                    Layer = store.Layer[slot],
                    State = store.State[slot],
                    QuantizedS = SimQuantization.EncodeS(store.PosS[slot], LaneLength),
                    HpRatio = (byte)MathF.Round(ratio * 255f)
                };
            }
        }
    }
}
