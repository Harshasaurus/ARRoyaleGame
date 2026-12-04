using System;

namespace Lanefront.Core
{
    /// <summary>Lightweight UI-friendly descriptor for a LAN / Wi-Fi / Hotspot host room detected automatically.</summary>
    public readonly struct DiscoveredRoomInfo : IEquatable<DiscoveredRoomInfo>
    {
        public readonly string RoomCode;
        public readonly string HostIp;
        public readonly ushort Port;
        public readonly bool UseArArena;

        public DiscoveredRoomInfo(string roomCode, string hostIp, ushort port, bool useArArena)
        {
            RoomCode = roomCode ?? string.Empty;
            HostIp = hostIp ?? string.Empty;
            Port = port;
            UseArArena = useArArena;
        }

        public bool Equals(DiscoveredRoomInfo other)
        {
            return string.Equals(RoomCode, other.RoomCode, StringComparison.Ordinal) &&
                   string.Equals(HostIp, other.HostIp, StringComparison.Ordinal) &&
                   Port == other.Port &&
                   UseArArena == other.UseArArena;
        }

        public override bool Equals(object obj) => obj is DiscoveredRoomInfo other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(RoomCode, HostIp, Port, UseArArena);
    }
}
