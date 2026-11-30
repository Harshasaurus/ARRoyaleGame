using System;
using UnityEngine;

namespace Lanefront.AR
{
    /// <summary>Provides the shared table-anchored battlefield pose from the Battle Mat marker.</summary>
    public interface ISharedOrigin
    {
        /// <summary>Current detection and lock state.</summary>
        OriginState State { get; }

        /// <summary>World-space battlefield pose; valid when <see cref="State"/> is Locked.</summary>
        Pose BattlefieldPose { get; }

        /// <summary>Raised whenever <see cref="State"/> changes.</summary>
        event Action<OriginState> StateChanged;

        /// <summary>Begins searching for the Battle Mat marker.</summary>
        void BeginSearch();

        /// <summary>Resets any locked origin and resumes searching.</summary>
        void Reset();
    }
}
