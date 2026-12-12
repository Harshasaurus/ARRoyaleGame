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
            LaneCount = rules.LaneCount > 0 ? rules.LaneCount : 2;
            LaneSpacing = rules.LaneSpacing > 0f ? rules.LaneSpacing : 5.0f;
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
            _renderScale = Mathf.Clamp(scale, 0.025f, 0.12f);
            if (BattlefieldRoot != null)
            {
                BattlefieldRoot.localScale = Vector3.one * _renderScale;
            }
        }

        /// <summary>Converts (lane, s) to BattlefieldRoot local coordinates (Y = 0 on surface). Supports KingLaneSentinel (centered at x = 0).</summary>
        public Vector3 SimToLocal(int lane, float s, float simHeight = 0f)
        {
            float centerLane = (LaneCount - 1) * 0.5f;
            float x = lane == SimConstants.KingLaneSentinel ? 0f : (lane - centerLane) * LaneSpacing;
            float z = s - LaneLength * 0.5f;
            return new Vector3(x, simHeight, z);
        }

        /// <summary>Returns centered King Tower local coordinates at longitudinal coordinate s.</summary>
        public Vector3 SimToLocalKing(float s, float simHeight = 0f)
        {
            return new Vector3(0f, simHeight, s - LaneLength * 0.5f);
        }

        /// <summary>Converts explicit battlefield-local (localX, s, simHeight) directly into world space (used when converging onto Middle King Tower).</summary>
        public Vector3 SimPosToWorld(float localX, float s, float simHeight = 0f)
        {
            Vector3 local = new Vector3(localX, simHeight, s - LaneLength * 0.5f);
            return BattlefieldRoot != null ? BattlefieldRoot.TransformPoint(local) : local;
        }

        /// <summary>Samples tabletop surface height in sim units at (localX, s) so ground units walk up and over the arched bridges cleanly.</summary>
        public float SampleGroundHeight(float localX, float s)
        {
            float z = s - LaneLength * 0.5f;
            float absZ = Mathf.Abs(z);
            if (absZ >= 1.08f)
            {
                return 0f;
            }

            float centerLane = (LaneCount - 1) * 0.5f;
            bool onBridgeWidth = false;
            for (int lane = 0; lane < LaneCount; lane++)
            {
                float bridgeX = (lane - centerLane) * LaneSpacing;
                if (Mathf.Abs(localX - bridgeX) <= 0.85f)
                {
                    onBridgeWidth = true;
                    break;
                }
            }

            if (!onBridgeWidth)
            {
                return 0f;
            }

            // Matches Arena/Buildings/building_bridge_A placed at local y=0.04, scale=(1.16, 1.00, 1.06).
            float rawZ = absZ / 1.06f;
            if (rawZ <= 0.40f) return 0.240f;
            if (rawZ <= 0.50f) return Mathf.Lerp(0.2400f, 0.2384f, (rawZ - 0.40f) / 0.10f);
            if (rawZ <= 0.60f) return Mathf.Lerp(0.2384f, 0.2253f, (rawZ - 0.50f) / 0.10f);
            if (rawZ <= 0.70f) return Mathf.Lerp(0.2253f, 0.1937f, (rawZ - 0.60f) / 0.10f);
            if (rawZ <= 0.80f) return Mathf.Lerp(0.1937f, 0.1501f, (rawZ - 0.70f) / 0.10f);
            if (rawZ <= 0.90f) return Mathf.Lerp(0.1501f, 0.0925f, (rawZ - 0.80f) / 0.10f);
            if (rawZ <= 1.00f) return Mathf.Lerp(0.0925f, 0.0244f, (rawZ - 0.90f) / 0.10f);
            return Mathf.Lerp(0.0244f, 0f, Mathf.Clamp01((absZ - 1.06f) / 0.02f));
        }

        /// <summary>Samples ground height along a discrete lane center at longitudinal coordinate s.</summary>
        public float SampleGroundHeightForLane(int lane, float s)
        {
            float centerLane = (LaneCount - 1) * 0.5f;
            float x = lane == SimConstants.KingLaneSentinel ? 0f : (lane - centerLane) * LaneSpacing;
            return SampleGroundHeight(x, s);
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
