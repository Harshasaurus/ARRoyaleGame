using System;

namespace Lanefront.AR
{
    /// <summary>Exposes user-facing AR calibration status text without leaking AR Foundation types.</summary>
    public interface IOriginSpikeStatus
    {
        /// <summary>Latest status message suitable for HUD display.</summary>
        string StatusMessage { get; }

        /// <summary>Raised when <see cref="StatusMessage"/> changes.</summary>
        event Action<string> StatusMessageChanged;
    }
}
