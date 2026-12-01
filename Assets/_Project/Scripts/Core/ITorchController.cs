using System;

namespace Lanefront.Core
{
    /// <summary>Hardware camera torch control contract exposed to UI without AR assembly coupling.</summary>
    public interface ITorchController
    {
        bool IsSupported { get; }
        bool IsTorchOn { get; }
        event Action<bool> TorchStateChanged;
        bool SetTorchEnabled(bool enabled);
        void ToggleTorch();
    }
}
