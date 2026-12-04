using System;

namespace Lanefront.Sim
{
    /// <summary>Mutable per-player energy, rotating 8-card deck hand, and command rate limiter.</summary>
    public sealed class PlayerData
    {
        public readonly byte Slot;
        public float Energy;
        public readonly byte[] Hand;

        readonly byte[] _waitQueue;
        readonly byte[] _shuffleScratch;
        readonly int[] _recentCommandTicks;
        int _waitHead;
        int _recentCursor;

        /// <summary>Allocates fixed-size hand, queue, and rate-limiter storage for one player slot.</summary>
        public PlayerData(byte slot, int rateLimitPerSecond)
        {
            Slot = slot;
            Hand = new byte[SimConstants.HandSize];
            _waitQueue = new byte[SimConstants.WaitQueueSize];
            _shuffleScratch = new byte[SimConstants.DeckSize];
            int cap = rateLimitPerSecond > 0 ? rateLimitPerSecond : 1;
            _recentCommandTicks = new int[cap];
            ClearRateLimiter();
        }

        /// <summary>Card ID currently shown in the Next preview slot.</summary>
        public byte NextCardId => _waitQueue[_waitHead];

        /// <summary>Copies the 4-card wait queue in FIFO preview order for inspection.</summary>
        public byte GetWaitQueueCard(int offsetFromNext)
        {
            return _waitQueue[(_waitHead + offsetFromNext) % _waitQueue.Length];
        }

        /// <summary>Packs 8 card IDs (each 0..15) into a compact 32-bit mask for deck sync.</summary>
        public static uint PackDeckMask(byte[] cardIds)
        {
            if (cardIds == null || cardIds.Length < SimConstants.DeckSize)
            {
                return SimConstants.DefaultDeckMask;
            }

            uint mask = 0u;
            for (int i = 0; i < SimConstants.DeckSize; i++)
            {
                mask |= (uint)(cardIds[i] & 0xF) << (i * 4);
            }
            return mask;
        }

        /// <summary>Resets player energy, rate-limit history, and shuffles the 8-card deck using the match seed and optional custom deck mask.</summary>
        public void Reset(in MatchRules rules, uint seed, uint packedDeckMask = 0u)
        {
            Energy = rules.EnergyStart;
            ClearRateLimiter();

            int cardCount = rules.Cards != null ? rules.Cards.Length : 0;
            bool useCustom = packedDeckMask != 0u && cardCount > 0;
            for (int i = 0; i < SimConstants.DeckSize; i++)
            {
                if (useCustom)
                {
                    byte requestedId = (byte)((packedDeckMask >> (i * 4)) & 0xFu);
                    if (rules.TryGetCard(requestedId, out _))
                    {
                        _shuffleScratch[i] = requestedId;
                        continue;
                    }
                }

                _shuffleScratch[i] = cardCount > 0 ? rules.Cards[i % cardCount].Id : (byte)0;
            }

            DeterministicRng rng = new DeterministicRng(seed);
            for (int i = SimConstants.DeckSize - 1; i > 0; i--)
            {
                int j = rng.NextInt(i + 1);
                byte tmp = _shuffleScratch[i];
                _shuffleScratch[i] = _shuffleScratch[j];
                _shuffleScratch[j] = tmp;
            }

            for (int i = 0; i < SimConstants.HandSize; i++)
            {
                Hand[i] = _shuffleScratch[i];
            }

            for (int i = 0; i < SimConstants.WaitQueueSize; i++)
            {
                _waitQueue[i] = _shuffleScratch[SimConstants.HandSize + i];
            }

            _waitHead = 0;
        }

        /// <summary>Returns the card played from the given hand slot and rotates Next to the back of the queue.</summary>
        public byte CyclePlayedSlot(byte slotIndex)
        {
            byte played = Hand[slotIndex];
            Hand[slotIndex] = _waitQueue[_waitHead];
            _waitQueue[_waitHead] = played;
            _waitHead = (_waitHead + 1) % _waitQueue.Length;
            return played;
        }

        /// <summary>Checks whether issuing a command on currentTick would exceed the per-second rate limit.</summary>
        public bool IsRateLimited(int currentTick, int tickRateHz, int maxCommandsPerSecond)
        {
            if (maxCommandsPerSecond <= 0)
            {
                return true;
            }

            int activeInWindow = 0;
            for (int i = 0; i < _recentCommandTicks.Length; i++)
            {
                int recordedTick = _recentCommandTicks[i];
                if (recordedTick != int.MinValue && (currentTick - recordedTick) < tickRateHz)
                {
                    activeInWindow++;
                }
            }

            return activeInWindow >= maxCommandsPerSecond;
        }

        /// <summary>Records one incoming command timestamp into the fixed rate-limiter ring.</summary>
        public void RecordCommandTick(int currentTick)
        {
            _recentCommandTicks[_recentCursor] = currentTick;
            _recentCursor = (_recentCursor + 1) % _recentCommandTicks.Length;
        }

        /// <summary>Overrides hand and wait queue card IDs deterministically for unit tests.</summary>
        public void SetDeckOrder(byte c0, byte c1, byte c2, byte c3, byte q0, byte q1, byte q2, byte q3)
        {
            Hand[0] = c0;
            Hand[1] = c1;
            Hand[2] = c2;
            Hand[3] = c3;
            _waitQueue[0] = q0;
            _waitQueue[1] = q1;
            _waitQueue[2] = q2;
            _waitQueue[3] = q3;
            _waitHead = 0;
        }

        void ClearRateLimiter()
        {
            for (int i = 0; i < _recentCommandTicks.Length; i++)
            {
                _recentCommandTicks[i] = int.MinValue;
            }

            _recentCursor = 0;
        }
    }
}
