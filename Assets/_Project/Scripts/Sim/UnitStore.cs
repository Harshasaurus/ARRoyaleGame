namespace Lanefront.Sim
{
    /// <summary>Fixed-capacity struct-of-arrays container for up to 128 active units with non-reused IDs.</summary>
    public sealed class UnitStore
    {
        const int MaxLaneBuckets = 8;

        public readonly bool[] Alive = new bool[SimConstants.MaxUnits];
        public readonly ushort[] UnitId = new ushort[SimConstants.MaxUnits];
        public readonly byte[] Owner = new byte[SimConstants.MaxUnits];
        public readonly byte[] DefId = new byte[SimConstants.MaxUnits];
        public readonly byte[] Lane = new byte[SimConstants.MaxUnits];
        public readonly UnitLayer[] Layer = new UnitLayer[SimConstants.MaxUnits];
        public readonly TargetMask[] Targets = new TargetMask[SimConstants.MaxUnits];
        public readonly UnitState[] State = new UnitState[SimConstants.MaxUnits];
        public readonly float[] PosS = new float[SimConstants.MaxUnits];
        public readonly float[] NextS = new float[SimConstants.MaxUnits];
        public readonly float[] Hp = new float[SimConstants.MaxUnits];
        public readonly float[] MaxHp = new float[SimConstants.MaxUnits];
        public readonly float[] DeployRemaining = new float[SimConstants.MaxUnits];
        public readonly float[] Cooldown = new float[SimConstants.MaxUnits];
        public readonly float[] HealCooldown = new float[SimConstants.MaxUnits];
        public readonly float[] SlowRemaining = new float[SimConstants.MaxUnits];
        public readonly float[] RageRemaining = new float[SimConstants.MaxUnits];
        public readonly ushort[] TargetId = new ushort[SimConstants.MaxUnits];
        public readonly ushort[] LastHitTargetId = new ushort[SimConstants.MaxUnits];
        public readonly sbyte[] MoveDir = new sbyte[SimConstants.MaxUnits];
        public readonly float[] DamageDelta = new float[SimConstants.MaxUnits];
        public readonly float[] HealDelta = new float[SimConstants.MaxUnits];

        public readonly int[] ActiveSlots = new int[SimConstants.MaxUnits];
        public int ActiveCount;

        readonly int[] _freeSlots = new int[SimConstants.MaxUnits];
        readonly int[] _playerCounts = new int[SimConstants.PlayerCount];
        readonly int[,] _playerLaneCounts = new int[SimConstants.PlayerCount, MaxLaneBuckets];
        int _freeCount;
        ushort _nextUnitId;

        /// <summary>Initializes an empty 128-slot struct-of-arrays unit store.</summary>
        public UnitStore()
        {
            Reset();
        }

        /// <summary>Resets all unit slots, counts, and resets monotonic ID generator to 1.</summary>
        public void Reset()
        {
            for (int i = 0; i < SimConstants.MaxUnits; i++)
            {
                Alive[i] = false;
                UnitId[i] = 0;
                Owner[i] = 0;
                DefId[i] = 0;
                Lane[i] = 0;
                Layer[i] = UnitLayer.Ground;
                Targets[i] = TargetMask.None;
                State[i] = UnitState.Deploying;
                PosS[i] = 0f;
                NextS[i] = 0f;
                Hp[i] = 0f;
                MaxHp[i] = 0f;
                DeployRemaining[i] = 0f;
                Cooldown[i] = 0f;
                HealCooldown[i] = 0f;
                SlowRemaining[i] = 0f;
                RageRemaining[i] = 0f;
                TargetId[i] = SimConstants.NoTarget;
                LastHitTargetId[i] = SimConstants.NoTarget;
                MoveDir[i] = 0;
                DamageDelta[i] = 0f;
                HealDelta[i] = 0f;
                _freeSlots[i] = (SimConstants.MaxUnits - 1) - i;
            }

            _freeCount = SimConstants.MaxUnits;
            ActiveCount = 0;
            _nextUnitId = 1;

            for (int p = 0; p < SimConstants.PlayerCount; p++)
            {
                _playerCounts[p] = 0;
                for (int l = 0; l < MaxLaneBuckets; l++)
                {
                    _playerLaneCounts[p, l] = 0;
                }
            }
        }

        /// <summary>Returns the current active unit count owned by playerSlot.</summary>
        public int CountForPlayer(byte playerSlot)
        {
            return playerSlot < SimConstants.PlayerCount ? _playerCounts[playerSlot] : 0;
        }

        /// <summary>Returns the current active unit count owned by playerSlot in the specified lane.</summary>
        public int CountForPlayerInLane(byte playerSlot, byte lane)
        {
            if (playerSlot >= SimConstants.PlayerCount || lane >= MaxLaneBuckets)
            {
                return 0;
            }

            return _playerLaneCounts[playerSlot, lane];
        }

        /// <summary>Finds the array slot index for an active monotonic UnitId, or -1 if not alive.</summary>
        public int FindSlotById(ushort unitId)
        {
            if (unitId == SimConstants.NoTarget || unitId >= SimConstants.BaseAttackerSentinel)
            {
                return -1;
            }

            for (int i = 0; i < ActiveCount; i++)
            {
                int slot = ActiveSlots[i];
                if (UnitId[slot] == unitId)
                {
                    return slot;
                }
            }

            return -1;
        }

        /// <summary>Spawns one unit into a free slot and returns its allocated slot index or -1 if full.</summary>
        public int Spawn(byte owner, byte lane, in UnitStats stats, float posS, out ushort unitId)
        {
            if (_freeCount <= 0)
            {
                unitId = SimConstants.NoTarget;
                return -1;
            }

            int slot = _freeSlots[--_freeCount];
            unitId = AllocateUnitId();

            Alive[slot] = true;
            UnitId[slot] = unitId;
            Owner[slot] = owner;
            DefId[slot] = stats.Id;
            Lane[slot] = lane;
            Layer[slot] = stats.Layer;
            Targets[slot] = stats.Targets;
            State[slot] = stats.DeploySeconds > 0f ? UnitState.Deploying : UnitState.Moving;
            PosS[slot] = posS;
            NextS[slot] = posS;
            Hp[slot] = stats.MaxHp;
            MaxHp[slot] = stats.MaxHp;
            DeployRemaining[slot] = stats.DeploySeconds;
            Cooldown[slot] = 0f;
            HealCooldown[slot] = 0f;
            SlowRemaining[slot] = 0f;
            RageRemaining[slot] = 0f;
            TargetId[slot] = SimConstants.NoTarget;
            LastHitTargetId[slot] = SimConstants.NoTarget;
            MoveDir[slot] = (sbyte)(owner == SimConstants.OwnerA ? 1 : -1);
            DamageDelta[slot] = 0f;
            HealDelta[slot] = 0f;

            // Newly allocated unitId is highest so appending keeps ActiveSlots ascending by UnitId.
            ActiveSlots[ActiveCount++] = slot;
            if (owner < SimConstants.PlayerCount)
            {
                _playerCounts[owner]++;
                if (lane < MaxLaneBuckets)
                {
                    _playerLaneCounts[owner, lane]++;
                }
            }

            return slot;
        }

        /// <summary>Frees the unit at ActiveSlots[activeIndex] while preserving ascending ActiveSlots order.</summary>
        public void DestroyAtActiveIndex(int activeIndex)
        {
            int slot = ActiveSlots[activeIndex];
            byte owner = Owner[slot];
            byte lane = Lane[slot];

            if (owner < SimConstants.PlayerCount)
            {
                if (_playerCounts[owner] > 0)
                {
                    _playerCounts[owner]--;
                }

                if (lane < MaxLaneBuckets && _playerLaneCounts[owner, lane] > 0)
                {
                    _playerLaneCounts[owner, lane]--;
                }
            }

            Alive[slot] = false;
            UnitId[slot] = 0;
            TargetId[slot] = SimConstants.NoTarget;
            LastHitTargetId[slot] = SimConstants.NoTarget;
            MoveDir[slot] = (sbyte)(owner == SimConstants.OwnerA ? 1 : -1);
            DamageDelta[slot] = 0f;
            HealDelta[slot] = 0f;

            int newCount = ActiveCount - 1;
            for (int i = activeIndex; i < newCount; i++)
            {
                ActiveSlots[i] = ActiveSlots[i + 1];
            }

            ActiveCount = newCount;
            _freeSlots[_freeCount++] = slot;
        }

        ushort AllocateUnitId()
        {
            ushort id = _nextUnitId;
            _nextUnitId++;
            if (_nextUnitId == SimConstants.NoTarget || _nextUnitId >= SimConstants.BaseAttackerSentinel)
            {
                _nextUnitId = 1;
            }

            return id;
        }
    }
}
