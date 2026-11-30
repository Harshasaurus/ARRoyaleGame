namespace Lanefront.Sim
{
    /// <summary>Owner-only energy and hand state broadcast cleanly without heap array allocations.</summary>
    public readonly struct PlayerSnapshotState
    {
        public readonly byte PlayerSlot;
        public readonly float Energy;
        public readonly float EnergyMax;
        public readonly byte Hand0;
        public readonly byte Hand1;
        public readonly byte Hand2;
        public readonly byte Hand3;
        public readonly byte NextCardId;

        /// <summary>Constructs an immutable owner hand/energy state packet.</summary>
        public PlayerSnapshotState(
            byte playerSlot,
            float energy,
            float energyMax,
            byte hand0,
            byte hand1,
            byte hand2,
            byte hand3,
            byte nextCardId)
        {
            PlayerSlot = playerSlot;
            Energy = energy;
            EnergyMax = energyMax;
            Hand0 = hand0;
            Hand1 = hand1;
            Hand2 = hand2;
            Hand3 = hand3;
            NextCardId = nextCardId;
        }

        /// <summary>Returns the card ID at hand slot index 0..3.</summary>
        public byte GetHandCardId(int slotIndex)
        {
            return slotIndex switch
            {
                0 => Hand0,
                1 => Hand1,
                2 => Hand2,
                3 => Hand3,
                _ => 0
            };
        }

        /// <summary>Captures a player's current energy and 4+1 hand queue state.</summary>
        public static PlayerSnapshotState Capture(PlayerData player, float energyMax)
        {
            return new PlayerSnapshotState(
                player.Slot,
                player.Energy,
                energyMax,
                player.Hand[0],
                player.Hand[1],
                player.Hand[2],
                player.Hand[3],
                player.NextCardId);
        }
    }
}
