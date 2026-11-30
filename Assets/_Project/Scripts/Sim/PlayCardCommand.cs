namespace Lanefront.Sim
{
    /// <summary>Command issued by a player or AI to play a card from hand onto a lane.</summary>
    public readonly struct PlayCardCommand
    {
        public readonly byte PlayerSlot;
        public readonly byte SlotIndex;
        public readonly byte Lane;
        public readonly float DeployS;

        /// <summary>Constructs a card play command.</summary>
        public PlayCardCommand(byte playerSlot, byte slotIndex, byte lane, float deployS)
        {
            PlayerSlot = playerSlot;
            SlotIndex = slotIndex;
            Lane = lane;
            DeployS = deployS;
        }
    }
}
