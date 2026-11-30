using System;

namespace Lanefront.Sim
{
    /// <summary>Deterministic lane coordinate and ratio quantization helpers for networking and replays.</summary>
    public static class SimQuantization
    {
        /// <summary>Quantizes lane coordinate s in [0, laneLength] to 16-bit unsigned integer.</summary>
        public static ushort EncodeS(float s, float laneLength)
        {
            if (laneLength <= 0f)
            {
                return 0;
            }

            float norm = s / laneLength;
            if (norm < 0f)
            {
                norm = 0f;
            }
            else if (norm > 1f)
            {
                norm = 1f;
            }

            return (ushort)MathF.Round(norm * 65535f);
        }

        /// <summary>Dequantizes 16-bit lane coordinate back to simulation meters.</summary>
        public static float DecodeS(ushort quantizedS, float laneLength)
        {
            return quantizedS * (laneLength / 65535f);
        }

        /// <summary>Quantizes deployment s inside [zoneMin, zoneMax] into one byte.</summary>
        public static byte EncodeDeployS(float s, float zoneMin, float zoneMax)
        {
            float span = zoneMax - zoneMin;
            if (span <= 0f)
            {
                return 0;
            }

            float norm = (s - zoneMin) / span;
            if (norm < 0f)
            {
                norm = 0f;
            }
            else if (norm > 1f)
            {
                norm = 1f;
            }

            return (byte)MathF.Round(norm * 255f);
        }

        /// <summary>Dequantizes a one-byte deploy offset back to [zoneMin, zoneMax].</summary>
        public static float DecodeDeployS(byte quantizedDeployS, float zoneMin, float zoneMax)
        {
            return zoneMin + (quantizedDeployS / 255f) * (zoneMax - zoneMin);
        }
    }
}
