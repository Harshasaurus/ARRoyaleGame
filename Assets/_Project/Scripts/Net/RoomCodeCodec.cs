using System;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Lanefront.Net
{
    public enum RoomCodeKind : byte
    {
        Invalid = 0,
        DirectLanCode = 1,
        DirectIpPort = 2,
        RelayCode = 3,
    }

    /// <summary>
    /// Encodes local IPv4 addresses into compact 7-character uppercase Crockford Base32 room codes
    /// (zero ambiguous I/L/O/U characters) and classifies entered join codes cleanly across LAN or Relay.
    /// </summary>
    public static class RoomCodeCodec
    {
        const string CrockfordAlphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
        public const ushort DefaultLanPort = 7777;

        /// <summary>Encodes an IPv4 string into a compact 7-character uppercase Wi-Fi Room Code.</summary>
        public static string EncodeIpv4(string ipv4)
        {
            if (!IPAddress.TryParse(ipv4, out IPAddress addr) || addr.AddressFamily != AddressFamily.InterNetwork)
            {
                return string.Empty;
            }

            byte[] b = addr.GetAddressBytes();
            uint raw = ((uint)b[0] << 24) | ((uint)b[1] << 16) | ((uint)b[2] << 8) | b[3];

            char[] chars = new char[7];
            for (int i = 6; i >= 0; i--)
            {
                chars[i] = CrockfordAlphabet[(int)(raw & 31u)];
                raw >>= 5;
            }

            return new string(chars);
        }

        /// <summary>Decodes a 7-character Crockford LAN code back into an IPv4 string cleanly.</summary>
        public static bool TryDecodeLanCode(string input, out string ipv4)
        {
            ipv4 = string.Empty;
            if (string.IsNullOrWhiteSpace(input))
            {
                return false;
            }

            string clean = NormalizeCode(input);
            if (clean.Length != 7)
            {
                return false;
            }

            ulong acc = 0;
            for (int i = 0; i < clean.Length; i++)
            {
                int val = IndexInAlphabet(clean[i]);
                if (val < 0)
                {
                    return false;
                }

                acc = (acc << 5) | (uint)val;
            }

            if (acc > uint.MaxValue)
            {
                return false;
            }

            uint ipRaw = (uint)acc;
            ipv4 = $"{(ipRaw >> 24) & 0xFF}.{(ipRaw >> 16) & 0xFF}.{(ipRaw >> 8) & 0xFF}.{ipRaw & 0xFF}";
            return true;
        }

        /// <summary>Parses a join string into a Direct LAN IPv4+Port, 7-char LAN code, or 6-char Relay code.</summary>
        public static RoomCodeKind ParseJoinInput(string rawInput, out string hostIpOrRelayCode, out ushort port)
        {
            hostIpOrRelayCode = string.Empty;
            port = DefaultLanPort;

            if (string.IsNullOrWhiteSpace(rawInput))
            {
                return RoomCodeKind.Invalid;
            }

            string trimmed = rawInput.Trim();
            int colonIdx = trimmed.IndexOf(':');
            if (colonIdx > 0)
            {
                string ipPart = trimmed.Substring(0, colonIdx).Trim();
                string portPart = trimmed.Substring(colonIdx + 1).Trim();
                if (IPAddress.TryParse(ipPart, out IPAddress parsedIp) &&
                    parsedIp.AddressFamily == AddressFamily.InterNetwork &&
                    ushort.TryParse(portPart, out ushort parsedPort) &&
                    parsedPort > 0)
                {
                    hostIpOrRelayCode = ipPart;
                    port = parsedPort;
                    return RoomCodeKind.DirectIpPort;
                }
            }

            if (IPAddress.TryParse(trimmed, out IPAddress plainIp) && plainIp.AddressFamily == AddressFamily.InterNetwork)
            {
                hostIpOrRelayCode = trimmed;
                return RoomCodeKind.DirectIpPort;
            }

            if (TryDecodeLanCode(trimmed, out string decodedIp))
            {
                hostIpOrRelayCode = decodedIp;
                return RoomCodeKind.DirectLanCode;
            }

            string upper = trimmed.ToUpperInvariant().Replace("-", "").Replace(" ", "");
            if (upper.Length >= 5 && upper.Length <= 8)
            {
                hostIpOrRelayCode = upper;
                return RoomCodeKind.RelayCode;
            }

            return RoomCodeKind.Invalid;
        }

        /// <summary>Returns the device's primary local Wi-Fi / Hotspot LAN IPv4 address or 127.0.0.1 fallback.</summary>
        public static string GetBestLocalLanIpv4()
        {
            string fallback = "127.0.0.1";
            try
            {
                NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
                for (int i = 0; i < nics.Length; i++)
                {
                    NetworkInterface nic = nics[i];
                    if (nic.OperationalStatus != OperationalStatus.Up ||
                        nic.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                        nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
                    {
                        continue;
                    }

                    IPInterfaceProperties props = nic.GetIPProperties();
                    foreach (UnicastIPAddressInformation ua in props.UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork)
                        {
                            continue;
                        }

                        byte[] b = ua.Address.GetAddressBytes();
                        // Skip link-local 169.254.x.x
                        if (b[0] == 169 && b[1] == 254)
                        {
                            continue;
                        }

                        // Prefer private Wi-Fi / Hotspot subnets (192.168.*, 10.*, 172.16-31.*)
                        if (b[0] == 192 && b[1] == 168)
                        {
                            return ua.Address.ToString();
                        }

                        if (b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31))
                        {
                            fallback = ua.Address.ToString();
                        }
                    }
                }
            }
            catch
            {
                // Keep loopback fallback cleanly on restricted sandboxes.
            }

            return fallback;
        }

        static string NormalizeCode(string raw)
        {
            string s = raw.Trim().ToUpperInvariant().Replace("-", "").Replace(" ", "");
            s = s.Replace('O', '0').Replace('I', '1').Replace('L', '1');
            return s;
        }

        static int IndexInAlphabet(char c)
        {
            for (int i = 0; i < CrockfordAlphabet.Length; i++)
            {
                if (CrockfordAlphabet[i] == c)
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
