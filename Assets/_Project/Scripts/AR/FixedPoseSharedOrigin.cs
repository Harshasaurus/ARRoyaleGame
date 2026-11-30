using System;
using Lanefront.Core;
using UnityEngine;

namespace Lanefront.AR
{
    /// <summary>Non-AR fixed-pose shared origin used in Match_Flat, Editor iteration, and automated tests.</summary>
    public sealed class FixedPoseSharedOrigin : MonoBehaviour, ISharedOrigin
    {
        [SerializeField] Vector3 _originPosition = Vector3.zero;
        [SerializeField] Vector3 _originEuler = Vector3.zero;

        // ASSUMPTION: Non-AR Match_Flat locks immediately on Awake so tabletop gameplay starts without AR scan gating.
        /// <summary>Fixed pose origin is immediately locked in flat mode.</summary>
        public OriginState State { get; private set; } = OriginState.Locked;

        /// <summary>Configured world pose of the flat battlefield origin.</summary>
        public Pose BattlefieldPose { get; private set; }

        /// <summary>Raised whenever origin search or lock state updates.</summary>
        public event Action<OriginState> StateChanged;

        void Awake()
        {
            ApplyFixedPose();
        }

        /// <summary>Immediately locks to the serialized fixed pose.</summary>
        public void BeginSearch()
        {
            ApplyFixedPose();
            State = OriginState.Locked;
            StateChanged?.Invoke(State);
        }

        /// <summary>Re-applies the fixed pose cleanly.</summary>
        public void Reset()
        {
            BeginSearch();
        }

        void ApplyFixedPose()
        {
            BattlefieldPose = new Pose(_originPosition, Quaternion.Euler(_originEuler));
            State = OriginState.Locked;
        }
    }
}
