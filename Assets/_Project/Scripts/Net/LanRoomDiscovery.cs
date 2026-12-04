using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using Lanefront.Core;
using UnityEngine;

namespace Lanefront.Net
{
    /// <summary>
    /// Zero-cloud Wi-Fi / Mobile Hotspot UDP auto-discovery service.
    /// Broadcasts active hosted rooms and listens/probes for nearby rooms without blocking Unity's main thread.
    /// </summary>
    public sealed class LanRoomDiscovery : IDisposable
    {
        public const ushort DefaultDiscoveryPort = RoomCodeCodec.DefaultLanPort + 1; // 7778
        const string BeaconMagic = "LFR1";
        const string ProbeMagic = "LFP1";
        const float BeaconIntervalSeconds = 0.65f;
        const float ProbeIntervalSeconds = 1.6f;
        const float RoomExpirySeconds = 3.5f;

        struct TrackedRoom
        {
            public DiscoveredRoomInfo Info;
            public float LastSeenRealtime;
        }

        readonly ushort _discoveryPort;
        readonly List<TrackedRoom> _trackedRooms = new List<TrackedRoom>(8);
        readonly List<DiscoveredRoomInfo> _publicRooms = new List<DiscoveredRoomInfo>(8);
        readonly List<IPEndPoint> _broadcastEndpoints = new List<IPEndPoint>(12);

        UdpClient _beaconSender;
        UdpClient _probeResponder;
        UdpClient _scanListener;
        int _scanBoundPort;

        bool _isAdvertising;
        bool _isScanning;
        string _advRoomCode = string.Empty;
        ushort _advGamePort = RoomCodeCodec.DefaultLanPort;
        bool _advUseArArena;
        bool _filterSelfCode = true;

        float _nextBeaconTime;
        float _nextProbeTime;
        float _lastTargetRefreshTime = -100f;

        public IReadOnlyList<DiscoveredRoomInfo> DiscoveredRooms => _publicRooms;
        public bool IsAdvertising => _isAdvertising;
        public bool IsScanning => _isScanning;

        public event Action RoomsChanged;

        public LanRoomDiscovery(ushort discoveryPort = DefaultDiscoveryPort, bool filterSelfCode = true)
        {
            _discoveryPort = discoveryPort;
            _filterSelfCode = filterSelfCode;
        }

        /// <summary>Starts or updates room beacon advertising for an active Wi-Fi / Hotspot host.</summary>
        public void SetAdvertising(bool enabled, string roomCode = "", ushort gamePort = RoomCodeCodec.DefaultLanPort, bool useArArena = false)
        {
            _isAdvertising = enabled && !string.IsNullOrEmpty(roomCode);
            _advRoomCode = _isAdvertising ? roomCode : string.Empty;
            _advGamePort = gamePort;
            _advUseArArena = useArArena;

            if (_isAdvertising)
            {
                EnsureBeaconSockets();
                _nextBeaconTime = 0f; // Send immediately on next Tick
                SendBeaconNow();
            }
            else
            {
                CloseBeaconSockets();
            }
        }

        /// <summary>Starts listening for nearby LAN / Hotspot rooms and emits an initial discovery probe.</summary>
        public void StartScanning()
        {
            if (_isScanning)
            {
                RefreshScan(clearExisting: false);
                return;
            }

            _isScanning = true;
            EnsureScanSocket();
            RefreshScan(clearExisting: true);
        }

        /// <summary>Clears cached rooms (optional) and sends fresh Wi-Fi / Hotspot discovery probes immediately.</summary>
        public void RefreshScan(bool clearExisting = true)
        {
            if (clearExisting && _trackedRooms.Count > 0)
            {
                _trackedRooms.Clear();
                RebuildPublicListAndNotify();
            }

            if (!_isScanning)
            {
                _isScanning = true;
            }

            EnsureScanSocket();
            RefreshBroadcastTargets(force: true);
            SendProbeNow();
            _nextProbeTime = Time.realtimeSinceStartup + ProbeIntervalSeconds;
        }

        /// <summary>Stops active scanning and closes the discovery listener socket.</summary>
        public void StopScanning()
        {
            _isScanning = false;
            CloseScanSocket();
            if (_trackedRooms.Count > 0)
            {
                _trackedRooms.Clear();
                RebuildPublicListAndNotify();
            }
        }

        /// <summary>Non-blocking frame update handling beacons, probe replies, incoming rooms, and expiry.</summary>
        public void Tick()
        {
            float now = Time.realtimeSinceStartup;

            if (_isAdvertising)
            {
                if (now >= _nextBeaconTime)
                {
                    RefreshBroadcastTargets(force: false);
                    SendBeaconNow();
                    _nextBeaconTime = now + BeaconIntervalSeconds;
                }

                PollProbeRequests();
            }

            if (_isScanning)
            {
                PollDiscoveredBeacons(now);
                ExpireStaleRooms(now);

                if (now >= _nextProbeTime)
                {
                    RefreshBroadcastTargets(force: false);
                    SendProbeNow();
                    _nextProbeTime = now + ProbeIntervalSeconds;
                }
            }
        }

        public void Dispose()
        {
            _isAdvertising = false;
            _isScanning = false;
            CloseBeaconSockets();
            CloseScanSocket();
            _trackedRooms.Clear();
            _publicRooms.Clear();
        }

        void EnsureBeaconSockets()
        {
            if (_beaconSender == null)
            {
                try
                {
                    _beaconSender = new UdpClient(0);
                    _beaconSender.EnableBroadcast = true;
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[LanRoomDiscovery] Could not open beacon sender: {ex.Message}");
                }
            }

            if (_probeResponder == null)
            {
                try
                {
                    var sock = new UdpClient();
                    sock.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                    sock.Client.Bind(new IPEndPoint(IPAddress.Any, _discoveryPort));
                    sock.EnableBroadcast = true;
                    _probeResponder = sock;
                }
                catch
                {
                    // Non-fatal if another socket already owns _discoveryPort; periodic beacons still broadcast.
                    _probeResponder = null;
                }
            }

            RefreshBroadcastTargets(force: false);
        }

        void EnsureScanSocket()
        {
            if (_scanListener != null)
            {
                return;
            }

            try
            {
                var client = new UdpClient();
                client.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                client.Client.Bind(new IPEndPoint(IPAddress.Any, _discoveryPort));
                client.EnableBroadcast = true;
                _scanListener = client;
                _scanBoundPort = _discoveryPort;
            }
            catch
            {
                // Fallback to an ephemeral port: SendProbe carries our actual bound port so hosts reply unicast!
                try
                {
                    var ephemeral = new UdpClient(0);
                    ephemeral.EnableBroadcast = true;
                    _scanListener = ephemeral;
                    _scanBoundPort = ((IPEndPoint)ephemeral.Client.LocalEndPoint).Port;
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[LanRoomDiscovery] Failed to bind scanner socket: {ex.Message}");
                    _scanListener = null;
                    _scanBoundPort = 0;
                }
            }
        }

        void CloseBeaconSockets()
        {
            try { _beaconSender?.Close(); } catch { }
            try { _probeResponder?.Close(); } catch { }
            _beaconSender = null;
            _probeResponder = null;
        }

        void CloseScanSocket()
        {
            try { _scanListener?.Close(); } catch { }
            _scanListener = null;
            _scanBoundPort = 0;
        }

        void SendBeaconNow(IPEndPoint directTarget = null)
        {
            if (!_isAdvertising || _beaconSender == null)
            {
                return;
            }

            string msg = $"{BeaconMagic}|{_advRoomCode}|{(_advUseArArena ? '1' : '0')}|{_advGamePort}";
            byte[] bytes = Encoding.UTF8.GetBytes(msg);

            if (directTarget != null)
            {
                try { _beaconSender.Send(bytes, bytes.Length, directTarget); }
                catch { }
                return;
            }

            for (int i = 0; i < _broadcastEndpoints.Count; i++)
            {
                try
                {
                    _beaconSender.Send(bytes, bytes.Length, _broadcastEndpoints[i]);
                }
                catch
                {
                    // Ignore transient interface send errors cleanly.
                }
            }
        }

        void SendProbeNow()
        {
            if (!_isScanning || _scanListener == null || _scanBoundPort <= 0)
            {
                return;
            }

            string msg = $"{ProbeMagic}|{_scanBoundPort}";
            byte[] bytes = Encoding.UTF8.GetBytes(msg);

            for (int i = 0; i < _broadcastEndpoints.Count; i++)
            {
                try
                {
                    _scanListener.Send(bytes, bytes.Length, _broadcastEndpoints[i]);
                }
                catch
                {
                }
            }
        }

        void PollProbeRequests()
        {
            if (_probeResponder == null)
            {
                return;
            }

            int guard = 0;
            while (_probeResponder.Available > 0 && guard++ < 16)
            {
                try
                {
                    var remoteEp = new IPEndPoint(IPAddress.Any, 0);
                    byte[] data = _probeResponder.Receive(ref remoteEp);
                    string text = Encoding.UTF8.GetString(data);
                    if (TryParseProbe(text, out ushort replyPort))
                    {
                        SendBeaconNow(new IPEndPoint(remoteEp.Address, replyPort));
                    }
                }
                catch
                {
                    break;
                }
            }
        }

        void PollDiscoveredBeacons(float now)
        {
            if (_scanListener == null)
            {
                return;
            }

            bool dirty = false;
            int guard = 0;
            while (_scanListener.Available > 0 && guard++ < 32)
            {
                try
                {
                    var remoteEp = new IPEndPoint(IPAddress.Any, 0);
                    byte[] data = _scanListener.Receive(ref remoteEp);
                    string text = Encoding.UTF8.GetString(data);

                    // Also answer probes if the scanner socket happened to hold _discoveryPort while we're advertising.
                    if (_isAdvertising && TryParseProbe(text, out ushort probeReplyPort))
                    {
                        SendBeaconNow(new IPEndPoint(remoteEp.Address, probeReplyPort));
                        continue;
                    }

                    if (!TryParseBeacon(text, remoteEp.Address.ToString(), out DiscoveredRoomInfo info))
                    {
                        continue;
                    }

                    if (_filterSelfCode && _isAdvertising && string.Equals(info.RoomCode, _advRoomCode, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (UpsertRoom(info, now))
                    {
                        dirty = true;
                    }
                }
                catch
                {
                    break;
                }
            }

            if (dirty)
            {
                RebuildPublicListAndNotify();
            }
        }

        void ExpireStaleRooms(float now)
        {
            bool removedAny = false;
            for (int i = _trackedRooms.Count - 1; i >= 0; i--)
            {
                if (now - _trackedRooms[i].LastSeenRealtime > RoomExpirySeconds)
                {
                    _trackedRooms.RemoveAt(i);
                    removedAny = true;
                }
            }

            if (removedAny)
            {
                RebuildPublicListAndNotify();
            }
        }

        bool UpsertRoom(DiscoveredRoomInfo info, float now)
        {
            for (int i = 0; i < _trackedRooms.Count; i++)
            {
                DiscoveredRoomInfo existing = _trackedRooms[i].Info;
                bool sameRoom = string.Equals(existing.RoomCode, info.RoomCode, StringComparison.Ordinal) ||
                    (string.Equals(existing.HostIp, info.HostIp, StringComparison.Ordinal) && existing.Port == info.Port);
                if (sameRoom)
                {
                    bool keepExistingIp = existing.HostIp != "127.0.0.1" && info.HostIp == "127.0.0.1";
                    DiscoveredRoomInfo merged = keepExistingIp
                        ? new DiscoveredRoomInfo(info.RoomCode, existing.HostIp, info.Port, info.UseArArena)
                        : info;
                    bool changed = !existing.Equals(merged);
                    _trackedRooms[i] = new TrackedRoom { Info = merged, LastSeenRealtime = now };
                    return changed;
                }
            }

            _trackedRooms.Add(new TrackedRoom { Info = info, LastSeenRealtime = now });
            return true;
        }

        void RebuildPublicListAndNotify()
        {
            _publicRooms.Clear();
            for (int i = 0; i < _trackedRooms.Count; i++)
            {
                _publicRooms.Add(_trackedRooms[i].Info);
            }

            RoomsChanged?.Invoke();
        }

        void RefreshBroadcastTargets(bool force)
        {
            float now = Time.realtimeSinceStartup;
            if (!force && now - _lastTargetRefreshTime < 5.0f && _broadcastEndpoints.Count > 0)
            {
                return;
            }

            _lastTargetRefreshTime = now;
            _broadcastEndpoints.Clear();

            AddUniqueTarget(IPAddress.Broadcast);
            AddUniqueTarget(IPAddress.Loopback);

            // Common Android & Windows mobile hotspot AP gateway addresses as fallback targets.
            if (IPAddress.TryParse("192.168.43.1", out IPAddress androidAp)) AddUniqueTarget(androidAp);
            if (IPAddress.TryParse("192.168.137.1", out IPAddress winAp)) AddUniqueTarget(winAp);

            try
            {
                NetworkInterface[] ifaces = NetworkInterface.GetAllNetworkInterfaces();
                for (int i = 0; i < ifaces.Length; i++)
                {
                    NetworkInterface ni = ifaces[i];
                    if (ni.OperationalStatus != OperationalStatus.Up ||
                        ni.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    {
                        continue;
                    }

                    IPInterfaceProperties props = ni.GetIPProperties();
                    if (props == null)
                    {
                        continue;
                    }

                    for (int j = 0; j < props.UnicastAddresses.Count; j++)
                    {
                        UnicastIPAddressInformation uni = props.UnicastAddresses[j];
                        if (uni.Address.AddressFamily != AddressFamily.InterNetwork || uni.IPv4Mask == null)
                        {
                            continue;
                        }

                        byte[] ipBytes = uni.Address.GetAddressBytes();
                        byte[] maskBytes = uni.IPv4Mask.GetAddressBytes();
                        byte[] bcastBytes = new byte[4];
                        for (int b = 0; b < 4; b++)
                        {
                            bcastBytes[b] = (byte)(ipBytes[b] | ~maskBytes[b]);
                        }

                        AddUniqueTarget(new IPAddress(bcastBytes));
                    }

                    for (int g = 0; g < props.GatewayAddresses.Count; g++)
                    {
                        IPAddress gw = props.GatewayAddresses[g]?.Address;
                        if (gw != null && gw.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(gw))
                        {
                            AddUniqueTarget(gw);
                        }
                    }
                }
            }
            catch
            {
                // Fallback safely if OS denies interface enumeration.
            }
        }

        void AddUniqueTarget(IPAddress ip)
        {
            for (int i = 0; i < _broadcastEndpoints.Count; i++)
            {
                if (_broadcastEndpoints[i].Address.Equals(ip))
                {
                    return;
                }
            }

            _broadcastEndpoints.Add(new IPEndPoint(ip, _discoveryPort));
        }

        public static bool TryParseBeacon(string raw, string senderIp, out DiscoveredRoomInfo info)
        {
            info = default;
            if (string.IsNullOrEmpty(raw))
            {
                return false;
            }

            string[] parts = raw.Split('|');
            if (parts.Length < 4 || !string.Equals(parts[0], BeaconMagic, StringComparison.Ordinal))
            {
                return false;
            }

            string code = parts[1].Trim();
            if (string.IsNullOrEmpty(code))
            {
                return false;
            }

            bool useAr = parts[2] == "1";
            if (!ushort.TryParse(parts[3], out ushort port) || port == 0)
            {
                port = RoomCodeCodec.DefaultLanPort;
            }

            string resolvedIp = senderIp;
            if ((string.IsNullOrEmpty(resolvedIp) || resolvedIp == "0.0.0.0") &&
                RoomCodeCodec.TryDecodeLanCode(code, out string decoded))
            {
                resolvedIp = decoded;
            }

            info = new DiscoveredRoomInfo(code, resolvedIp, port, useAr);
            return true;
        }

        static bool TryParseProbe(string raw, out ushort replyPort)
        {
            replyPort = 0;
            if (string.IsNullOrEmpty(raw))
            {
                return false;
            }

            string[] parts = raw.Split('|');
            return parts.Length >= 2 &&
                   string.Equals(parts[0], ProbeMagic, StringComparison.Ordinal) &&
                   ushort.TryParse(parts[1], out replyPort) &&
                   replyPort > 0;
        }
    }
}
