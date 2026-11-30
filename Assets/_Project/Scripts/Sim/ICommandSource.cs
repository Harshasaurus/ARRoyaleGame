using System.Collections.Generic;

namespace Lanefront.Sim
{
    /// <summary>Produces card play commands for one player slot without accessing opponent hidden state.</summary>
    public interface ICommandSource
    {
        byte PlayerSlot { get; }

        /// <summary>Collects zero or more commands into a reusable destination buffer for the current tick.</summary>
        void CollectCommands(SimWorld world, int tick, List<PlayCardCommand> destination);
    }
}
