using Lanefront.Sim;
using UnityEngine;

namespace Lanefront.Presentation
{
    /// <summary>Converts between 1D simulation lane coordinates (lane, s) and AR/flat 3D world space.</summary>
    public sealed class BattlefieldMapper
    {
        public readonly Transform BattlefieldRoot;
        public readonly int LaneCount;
        public readonly float LaneSpacing;
        public readonly float LaneLength;

        float _renderScale = 0.05f;

        /// <summary>Constructs a coordinate mapper anchored to BattlefieldRoot using MatchRules dimensions.</summary>
        public BattlefieldMapper(Transform battlefieldRoot, in MatchRules rules, float renderScale = 0.05f)
        {
            BattlefieldRoot = battlefieldRoot;
            LaneCount = rules.LaneCount > 0 ? rules.LaneCount : 3;
            LaneSpacing = rules.LaneSpacing > 0f ? rules.LaneSpacing : 3.0f;
            LaneLength = rules.LaneLength > 0f ? rules.LaneLength : 16.0f;
            SetRenderScale(renderScale);
        }

        /// <summary>Current visual scale in real meters per simulation meter (GDD default 0.05).</summary>
        public float RenderScale => _renderScale;

        /// <summary>Applies shared origin pose and render scale cleanly to BattlefieldRoot.</summary>
        public void ApplyOriginPose(Pose pose)
        {
            if (BattlefieldRoot == null)
            {
                return;
            }

            BattlefieldRoot.SetPositionAndRotation(pose.position, pose.rotation);
            BattlefieldRoot.localScale = Vector3.one * _renderScale;
        }

        /// <summary>Updates visual scale of BattlefieldRoot without affecting simulation coordinates.</summary>
        public void SetRenderScale(float scale)
        {
            _renderScale = Mathf.Clamp(scale, 0.03f, 0.08f);
            if (BattlefieldRoot != null)
            {
                BattlefieldRoot.localScale = Vector3.one * _renderScale;
            }
        }

        /// <summary>Converts (lane, s) to BattlefieldRoot local coordinates (Y = 0 on surface).</summary>
        public Vector3 SimToLocal(int lane, float s, float simHeight = 0f)
        {
            float centerLane = (LaneCount - 1) * 0.5f;
            float x = (lane - centerLane) * LaneSpacing;
            float z = s - LaneLength * 0.5f;
            return new Vector3(x, simHeight, z);
        }

        /// <summary>Converts (lane, s) directly into Unity world space through BattlefieldRoot.</summary>
        public Vector3 SimToWorld(int lane, float s, float simHeight = 0f)
        {
            Vector3 local = SimToLocal(lane, s, simHeight);
            return BattlefieldRoot != null ? BattlefieldRoot.TransformPoint(local) : local;
        }

        /// <summary>Converts a raycast world hit point on BattlefieldInput into clamped (lane, unclampedS).</summary>
        public void WorldToSim(Vector3 worldPos, out int lane, out float s)
        {
            Vector3 local = BattlefieldRoot != null ? BattlefieldRoot.InverseTransformPoint(worldPos) : worldPos;
            float centerLane = (LaneCount - 1) * 0.5f;
            lane = Mathf.Clamp(Mathf.RoundToInt(local.x / LaneSpacing + centerLane), 0, LaneCount - 1);
            s = local.z + LaneLength * 0.5f;
        }
    }
}
