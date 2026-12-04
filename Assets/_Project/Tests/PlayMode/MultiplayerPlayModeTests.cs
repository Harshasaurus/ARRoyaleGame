using System.Collections;
using Lanefront.Core;
using Lanefront.Net;
using Lanefront.Presentation;
using Lanefront.Sim;
using NUnit.Framework;
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Lanefront.Tests.PlayMode
{
    public sealed class MultiplayerPlayModeTests
    {
        const ushort LoopbackPort = 17877;

        [UnityTest]
        public IEnumerator TwoEndpointNgoDuel_HostAndClient_SyncUnitsEnergySpoofGuardAndDisconnectForfeit()
        {
            var hostGo = new GameObject("TestHostNM");
            var clientGo = new GameObject("TestClientNM");
            NgoMatchLink hostLink = null;
            NgoMatchLink clientLink = null;

            try
            {
                NetworkManager hostNm = hostGo.AddComponent<NetworkManager>();
                UnityTransport hostUtp = hostGo.AddComponent<UnityTransport>();
                hostNm.NetworkConfig = new NetworkConfig
                {
                    NetworkTransport = hostUtp,
                    EnableSceneManagement = false
                };
                hostUtp.SetConnectionData("127.0.0.1", LoopbackPort, "127.0.0.1");

                NetworkManager clientNm = clientGo.AddComponent<NetworkManager>();
                UnityTransport clientUtp = clientGo.AddComponent<UnityTransport>();
                clientNm.NetworkConfig = new NetworkConfig
                {
                    NetworkTransport = clientUtp,
                    EnableSceneManagement = false
                };
                clientUtp.SetConnectionData("127.0.0.1", LoopbackPort);

                Assert.IsTrue(hostNm.StartHost());
                Assert.IsTrue(clientNm.StartClient());

                float connectWait = 0f;
                while ((!clientNm.IsConnectedClient || hostNm.ConnectedClientsIds.Count < 2) && connectWait < 5f)
                {
                    connectWait += Time.unscaledDeltaTime;
                    yield return null;
                }

                Assert.IsTrue(clientNm.IsConnectedClient, "Client failed to connect to Host over UDP loopback.");
                Assert.GreaterOrEqual(hostNm.ConnectedClientsIds.Count, 2);

                ulong guestId = 0ul;
                foreach (ulong id in hostNm.ConnectedClientsIds)
                {
                    if (id != NetworkManager.ServerClientId)
                    {
                        guestId = id;
                        break;
                    }
                }
                Assert.AreNotEqual(0ul, guestId);

                MatchRules rules = CreateRules();
                hostLink = new NgoMatchLink(hostNm, isHost: true, in rules, 101u, 202u, skipCountdown: true, remoteClientId: guestId);
                clientLink = new NgoMatchLink(clientNm, isHost: false, in rules, 101u, 202u, skipCountdown: true, remoteClientId: NetworkManager.ServerClientId);

                Assert.AreEqual(SimConstants.OwnerA, hostLink.LocalPlayerSlot);
                Assert.AreEqual(SimConstants.OwnerB, clientLink.LocalPlayerSlot);
                Assert.IsFalse(hostLink.CanPauseLocally);
                Assert.IsFalse(clientLink.CanPauseLocally);

                var clientReplica = new ClientReplica(in rules);
                clientReplica.Attach(clientLink);
                PlayerSnapshotState clientPlayerState = default;
                bool receivedClientState = false;
                clientLink.PlayerStateReceived += ps =>
                {
                    clientPlayerState = ps;
                    receivedClientState = true;
                };

                clientLink.RequestInitialSync();

                // Pump network & sim ticks briefly until Client replica catches Regulation phase + OwnerB state
                for (int i = 0; i < 20; i++)
                {
                    hostLink.Tick(0.05f);
                    clientLink.Tick(0.05f);
                    clientReplica.AdvanceFrame(0.05f);
                    yield return null;
                }

                Assert.IsTrue(receivedClientState, "Client never received OwnerB PlayerSnapshotState.");
                Assert.AreEqual(SimConstants.OwnerB, clientPlayerState.PlayerSlot);
                Assert.AreEqual(MatchPhase.Regulation, clientReplica.Phase);

                // Spoof attempt: Client claims OwnerA, Host MUST override cleanly to OwnerB
                clientLink.Send(new PlayCardCommand(SimConstants.OwnerA, 0, 1, 13.0f));
                hostLink.Send(new PlayCardCommand(SimConstants.OwnerA, 0, 1, 3.0f));

                for (int i = 0; i < 30; i++)
                {
                    hostLink.Tick(0.05f);
                    clientLink.Tick(0.05f);
                    clientReplica.AdvanceFrame(0.05f);
                    yield return null;
                }

                Assert.GreaterOrEqual(clientReplica.UnitCount, 2, "Expected synced OwnerA and OwnerB units on Client.");
                bool sawOwnerA = false;
                bool sawOwnerB = false;
                for (int i = 0; i < clientReplica.UnitCount; i++)
                {
                    InterpolatedUnitState u = clientReplica.GetUnit(i);
                    if (u.Owner == SimConstants.OwnerA) sawOwnerA = true;
                    if (u.Owner == SimConstants.OwnerB) sawOwnerB = true;
                }
                Assert.IsTrue(sawOwnerA && sawOwnerB, "Expected both OwnerA and OwnerB units present after spoof-guarded commands.");

                // Disconnect Client & verify 10s disconnect grace forfeits to Host cleanly
                clientLink.Dispose();
                clientLink = null;
                clientNm.Shutdown();

                float disconnectWait = 0f;
                while (hostLink.IsOpponentConnected && disconnectWait < 6f)
                {
                    disconnectWait += Time.unscaledDeltaTime;
                    yield return null;
                }
                Assert.IsFalse(hostLink.IsOpponentConnected, "Host did not observe guest disconnect.");

                for (int i = 0; i < 220 && hostLink.HostRunner.World.Phase != MatchPhase.Ended; i++)
                {
                    hostLink.Tick(0.05f);
                    if ((i % 20) == 0)
                    {
                        yield return null;
                    }
                }

                Assert.AreEqual(MatchPhase.Ended, hostLink.HostRunner.World.Phase);
                Assert.AreEqual(SimConstants.OwnerA, hostLink.HostRunner.World.WinnerSlot);
                Assert.AreEqual(MatchEndReason.ForfeitDisconnect, hostLink.HostRunner.World.EndReason);
            }
            finally
            {
                clientLink?.Dispose();
                hostLink?.Dispose();
                Object.Destroy(clientGo);
                Object.Destroy(hostGo);
            }
        }

        [UnityTest]
        public IEnumerator TwoEndpointNgoRematch_ForfeitDeclineAndMutualAccept_StartsBothPeersTogether()
        {
            var hostGo = new GameObject("TestRematchHostNM");
            var clientGo = new GameObject("TestRematchClientNM");
            NgoMatchLink hostLink = null;
            NgoMatchLink clientLink = null;

            try
            {
                NetworkManager hostNm = hostGo.AddComponent<NetworkManager>();
                UnityTransport hostUtp = hostGo.AddComponent<UnityTransport>();
                hostNm.NetworkConfig = new NetworkConfig { NetworkTransport = hostUtp, EnableSceneManagement = false };
                hostUtp.SetConnectionData("127.0.0.1", LoopbackPort + 2, "127.0.0.1");

                NetworkManager clientNm = clientGo.AddComponent<NetworkManager>();
                UnityTransport clientUtp = clientGo.AddComponent<UnityTransport>();
                clientNm.NetworkConfig = new NetworkConfig { NetworkTransport = clientUtp, EnableSceneManagement = false };
                clientUtp.SetConnectionData("127.0.0.1", LoopbackPort + 2);

                Assert.IsTrue(hostNm.StartHost());
                Assert.IsTrue(clientNm.StartClient());

                float connectWait = 0f;
                while ((!clientNm.IsConnectedClient || hostNm.ConnectedClientsIds.Count < 2) && connectWait < 5f)
                {
                    connectWait += Time.unscaledDeltaTime;
                    yield return null;
                }
                Assert.IsTrue(clientNm.IsConnectedClient);

                ulong guestId = 0ul;
                foreach (ulong id in hostNm.ConnectedClientsIds)
                {
                    if (id != NetworkManager.ServerClientId) { guestId = id; break; }
                }

                MatchRules rules = CreateRules();
                hostLink = new NgoMatchLink(hostNm, isHost: true, in rules, 11u, 22u, skipCountdown: true, remoteClientId: guestId);
                clientLink = new NgoMatchLink(clientNm, isHost: false, in rules, 11u, 22u, skipCountdown: true, remoteClientId: NetworkManager.ServerClientId);

                var clientReplica = new ClientReplica(in rules);
                clientReplica.Attach(clientLink);
                bool hostRestarted = false;
                bool clientRestarted = false;
                hostLink.MatchRestarted += () => hostRestarted = true;
                clientLink.MatchRestarted += () => clientRestarted = true;

                clientLink.RequestInitialSync();
                for (int i = 0; i < 15; i++)
                {
                    hostLink.Tick(0.05f);
                    clientLink.Tick(0.05f);
                    clientReplica.AdvanceFrame(0.05f);
                    yield return null;
                }
                Assert.AreEqual(MatchPhase.Regulation, clientReplica.Phase);

                // 1. Player A (Host) forfeits -> Player B wins & sees Ended
                hostLink.RequestForfeit();
                for (int i = 0; i < 12; i++)
                {
                    hostLink.Tick(0.05f);
                    clientReplica.AdvanceFrame(0.05f);
                    yield return null;
                }
                Assert.AreEqual(MatchPhase.Ended, hostLink.HostRunner.World.Phase);
                Assert.AreEqual(MatchPhase.Ended, clientReplica.Phase);
                Assert.AreEqual(SimConstants.OwnerB, clientReplica.WinnerSlot);

                // 2. Player B requests Rematch -> NO match starts alone; Host receives IncomingOffer
                clientLink.RequestRematch(33u, 44u, skipCountdown: true);
                Assert.AreEqual(RematchFlowState.WaitingForOpponent, clientLink.RematchState);
                for (int i = 0; i < 10 && hostLink.RematchState != RematchFlowState.IncomingOffer; i++)
                {
                    yield return null;
                }
                Assert.AreEqual(RematchFlowState.IncomingOffer, hostLink.RematchState);
                Assert.AreEqual(MatchPhase.Ended, clientReplica.Phase, "Rematch must NOT start solo before opponent accepts.");

                // 3. Host declines -> Player B receives Declined state and still no solo match starts
                hostLink.RespondToRematch(accept: false);
                for (int i = 0; i < 10 && clientLink.RematchState != RematchFlowState.Declined; i++)
                {
                    yield return null;
                }
                Assert.AreEqual(RematchFlowState.Declined, clientLink.RematchState);
                Assert.IsTrue(clientLink.RematchStatusDetail.Contains("declined"));
                Assert.AreEqual(MatchPhase.Ended, clientReplica.Phase);
                clientLink.DismissRematchNotice();
                Assert.AreEqual(RematchFlowState.None, clientLink.RematchState);

                // 4. Player B requests again -> Host accepts -> BOTH peers restart together!
                clientLink.RequestRematch(55u, 66u, skipCountdown: true);
                for (int i = 0; i < 10 && hostLink.RematchState != RematchFlowState.IncomingOffer; i++)
                {
                    yield return null;
                }
                Assert.AreEqual(RematchFlowState.IncomingOffer, hostLink.RematchState);

                hostLink.RespondToRematch(accept: true);
                for (int i = 0; i < 20; i++)
                {
                    hostLink.Tick(0.05f);
                    clientLink.Tick(0.05f);
                    clientReplica.AdvanceFrame(0.05f);
                    yield return null;
                }

                Assert.IsTrue(hostRestarted, "Host MatchRestarted event should fire on mutual accept.");
                Assert.IsTrue(clientRestarted, "Client MatchRestarted event should fire on mutual accept.");
                Assert.AreEqual(MatchPhase.Regulation, hostLink.HostRunner.World.Phase);
                Assert.AreEqual(MatchPhase.Regulation, clientReplica.Phase);
                Assert.AreEqual(SimConstants.NoPlayer, clientReplica.WinnerSlot);
            }
            finally
            {
                clientLink?.Dispose();
                hostLink?.Dispose();
                Object.Destroy(clientGo);
                Object.Destroy(hostGo);
            }
        }

        [UnityTest]
        public IEnumerator PartyLobbyUi_OpenHostAndLeave_WiresMainMenuAndSessionController()
        {
            AsyncOperation loadOp = SceneManager.LoadSceneAsync(AppScenes.MainMenu);
            while (!loadOp.isDone)
            {
                yield return null;
            }
            yield return null;

            MultiplayerSessionController session = MultiplayerSessionController.ResolveOrCreate();
            try
            {
                Canvas canvas = Object.FindFirstObjectByType<Canvas>();
                Assert.IsNotNull(canvas);
                GameObject partyModal = canvas.transform.Find("PartyModalBackdrop")?.gameObject;
                Button partyDockBtn = GameObject.Find("MultiplayerButton")?.GetComponent<Button>();
                Assert.IsNotNull(partyModal);
                Assert.IsNotNull(partyDockBtn);
                Assert.IsFalse(partyModal.activeSelf);

                partyDockBtn.onClick.Invoke();
                yield return null;
                Assert.IsTrue(partyModal.activeSelf);

                Button arenaBtn = partyModal.transform.Find("PartyPanel/PartyArenaToggleButton")?.GetComponent<Button>();
                Button hostBtn = partyModal.transform.Find("PartyPanel/PartyHostButton")?.GetComponent<Button>();
                Button leaveBtn = partyModal.transform.Find("PartyPanel/PartyLeaveButton")?.GetComponent<Button>();
                TMP_Text roomCodeLbl = partyModal.transform.Find("PartyPanel/RoomCodeBanner/PartyRoomCodeLabel")?.GetComponent<TMP_Text>();

                Assert.IsNotNull(arenaBtn);
                Assert.IsNotNull(hostBtn);
                Assert.IsNotNull(leaveBtn);
                Assert.IsNotNull(roomCodeLbl);

                arenaBtn.onClick.Invoke();
                yield return null;
                Assert.IsTrue(session.UseArArena);

                hostBtn.onClick.Invoke();
                float wait = 0f;
                while (session.State != LobbyState.WaitingForGuest && wait < 3f)
                {
                    wait += Time.unscaledDeltaTime;
                    yield return null;
                }

                Assert.AreEqual(LobbyState.WaitingForGuest, session.State);
                Assert.AreEqual(7, session.RoomCode.Length);
                Assert.IsTrue(RoomCodeCodec.TryDecodeLanCode(session.RoomCode, out _));
                Assert.IsTrue(roomCodeLbl.text.Contains(session.RoomCode));
                Assert.IsTrue(leaveBtn.gameObject.activeSelf);

                leaveBtn.onClick.Invoke();
                yield return null;
                Assert.AreEqual(LobbyState.Idle, session.State);
                Assert.AreEqual("ROOM CODE: -------", roomCodeLbl.text);
            }
            finally
            {
                session?.LeaveSession();
                session?.StopRoomDiscovery();
            }
        }

        [UnityTest]
        public IEnumerator PartyLobbyUi_AutoDetectsWifiRoom_ShowsListWithRefreshAndCodeJoin()
        {
            AsyncOperation loadOp = SceneManager.LoadSceneAsync(AppScenes.MainMenu);
            while (!loadOp.isDone)
            {
                yield return null;
            }
            yield return null;

            MultiplayerSessionController session = MultiplayerSessionController.ResolveOrCreate();
            using var remoteHost = new LanRoomDiscovery(LanRoomDiscovery.DefaultDiscoveryPort, filterSelfCode: false);
            try
            {
                Canvas canvas = Object.FindFirstObjectByType<Canvas>();
                GameObject partyModal = canvas.transform.Find("PartyModalBackdrop")?.gameObject;
                Button partyDockBtn = GameObject.Find("MultiplayerButton")?.GetComponent<Button>();
                Assert.IsNotNull(partyModal);
                Assert.IsNotNull(partyDockBtn);

                // Click Multiplayer tab -> both Available Rooms list (+ Refresh) AND Join by Code input must be visible
                partyDockBtn.onClick.Invoke();
                yield return null;
                Assert.IsTrue(partyModal.activeSelf);

                GameObject roomsSection = partyModal.transform.Find("PartyPanel/PartyRoomsSection")?.gameObject;
                Button refreshBtn = partyModal.transform.Find("PartyPanel/PartyRoomsSection/PartyRefreshButton")?.GetComponent<Button>();
                Button row0Btn = partyModal.transform.Find("PartyPanel/PartyRoomsSection/AvailableRoomsPanel/RoomRow_0")?.GetComponent<Button>();
                TMP_Text row0Label = partyModal.transform.Find("PartyPanel/PartyRoomsSection/AvailableRoomsPanel/RoomRow_0/RoomInfoLabel")?.GetComponent<TMP_Text>();
                GameObject joinInputGo = partyModal.transform.Find("PartyPanel/PartyJoinInput")?.gameObject;
                Button joinBtn = partyModal.transform.Find("PartyPanel/PartyJoinButton")?.GetComponent<Button>();

                Assert.IsNotNull(roomsSection);
                Assert.IsTrue(roomsSection.activeSelf);
                Assert.IsNotNull(refreshBtn);
                Assert.IsNotNull(row0Btn);
                Assert.IsNotNull(row0Label);
                Assert.IsNotNull(joinInputGo);
                Assert.IsTrue(joinInputGo.activeSelf, "Join by code input must remain visible alongside room list.");
                Assert.IsNotNull(joinBtn);
                Assert.IsTrue(joinBtn.gameObject.activeSelf);

                // Advertise a simulated Wi-Fi / Hotspot host room and verify it populates RoomRow_0 automatically
                remoteHost.SetAdvertising(true, "6G20001", RoomCodeCodec.DefaultLanPort, useArArena: true);
                float wait = 0f;
                while (!row0Btn.gameObject.activeSelf && wait < 3f)
                {
                    remoteHost.Tick();
                    wait += Time.unscaledDeltaTime;
                    yield return null;
                }

                Assert.IsTrue(row0Btn.gameObject.activeSelf, "Available RoomRow_0 must auto-populate from LAN beacon.");
                Assert.IsTrue(row0Label.text.Contains("6G20001"));
                Assert.IsTrue(row0Label.text.Contains("AR Table"));

                // Stop host advertising, click Refresh -> stale entry clears cleanly
                remoteHost.SetAdvertising(false);
                refreshBtn.onClick.Invoke();
                yield return null;
                Assert.IsFalse(row0Btn.gameObject.activeSelf, "Refresh button must clear and re-scan room list.");

                // Re-advertise and click Refresh -> room reappears cleanly
                remoteHost.SetAdvertising(true, "6G20002", RoomCodeCodec.DefaultLanPort, useArArena: false);
                refreshBtn.onClick.Invoke();
                wait = 0f;
                while (!row0Btn.gameObject.activeSelf && wait < 3f)
                {
                    remoteHost.Tick();
                    wait += Time.unscaledDeltaTime;
                    yield return null;
                }

                Assert.IsTrue(row0Btn.gameObject.activeSelf);
                Assert.IsTrue(row0Label.text.Contains("6G20002"));
                Assert.IsTrue(row0Label.text.Contains("Flat 3D"));
            }
            finally
            {
                remoteHost.SetAdvertising(false);
                session?.StopRoomDiscovery();
                session?.LeaveSession();
            }
        }

        [UnityTest]
        public IEnumerator PersistentRoom_ReturnToLobby_KeepsBothPeersInSameRoomAndReopensModal()
        {
            const ushort testPort = 17881;
            MultiplayerSessionController hostSession = MultiplayerSessionController.ResolveOrCreate();
            var clientGo = new GameObject("PersistentRoomClientNM");
            try
            {
                Assert.IsTrue(hostSession.StartLanHost(testPort, "127.0.0.1"));
                string roomCode = hostSession.RoomCode;

                NetworkManager clientNm = clientGo.AddComponent<NetworkManager>();
                UnityTransport clientUtp = clientGo.AddComponent<UnityTransport>();
                clientNm.NetworkConfig = new NetworkConfig { NetworkTransport = clientUtp, EnableSceneManagement = false };
                clientUtp.SetConnectionData("127.0.0.1", testPort);
                Assert.IsTrue(clientNm.StartClient());

                float wait = 0f;
                while ((!clientNm.IsConnectedClient || !hostSession.IsGuestConnected) && wait < 5f)
                {
                    wait += Time.unscaledDeltaTime;
                    yield return null;
                }
                Assert.IsTrue(clientNm.IsConnectedClient);
                Assert.AreEqual(LobbyState.ReadyToStart, hostSession.State);

                int clientStartCount = 0;
                bool clientSawReturnToLobby = false;
                clientNm.CustomMessagingManager.RegisterNamedMessageHandler(NetworkPacketCodec.MsgMatchStart, (senderId, reader) =>
                {
                    NetworkPacketCodec.ReadControl(ref reader, out NetControlType action, out uint _, out uint _, out bool _);
                    if (action == NetControlType.StartMatch) clientStartCount++;
                    if (action == NetControlType.ReturnToLobby) clientSawReturnToLobby = true;
                });

                // Match #1 starts
                MatchRules rules = CreateRules();
                var opts = new Lanefront.Core.MatchLaunchOptions();
                Assert.IsTrue(hostSession.StartHostedMatch(in rules, 1u, 2u, opts));
                for (int i = 0; i < 10 && clientStartCount == 0; i++) yield return null;
                Assert.AreEqual(1, clientStartCount);

                // Match ends -> ReturnToLobby keeps connection & same room alive (does NOT disband!)
                hostSession.ReturnToLobby(notifyPeer: true);
                for (int i = 0; i < 10 && !clientSawReturnToLobby; i++) yield return null;

                Assert.IsTrue(clientSawReturnToLobby, "Guest must be notified when Host returns to Room.");
                Assert.AreEqual(LobbyState.ReadyToStart, hostSession.State);
                Assert.AreEqual(roomCode, hostSession.RoomCode);
                Assert.IsTrue(hostSession.IsGuestConnected);
                Assert.IsTrue(hostSession.PendingOpenRoomModal);

                // Loading MainMenu while still in room automatically opens PartyModalBackdrop cleanly
                AsyncOperation menuOp = SceneManager.LoadSceneAsync(AppScenes.MainMenu);
                while (!menuOp.isDone) yield return null;
                yield return null;

                Canvas canvas = Object.FindFirstObjectByType<Canvas>();
                GameObject partyModal = canvas.transform.Find("PartyModalBackdrop")?.gameObject;
                Assert.IsNotNull(partyModal);
                Assert.IsTrue(partyModal.activeSelf, "Returning from match into persistent room must reopen the Multiplayer modal.");

                // Match #2 launches immediately from the same kept room without re-joining!
                Assert.IsTrue(hostSession.StartHostedMatch(in rules, 3u, 4u, opts));
                for (int i = 0; i < 10 && clientStartCount < 2; i++) yield return null;
                Assert.AreEqual(2, clientStartCount, "Host must be able to start next duel directly from persistent room.");
            }
            finally
            {
                hostSession?.LeaveSession();
                Object.Destroy(clientGo);
            }
        }

        static MatchRules CreateRules()
        {
            UnitStats[] units =
            {
                new UnitStats(0, UnitLayer.Ground, TargetMask.Ground, 200f, 24f, 1.0f, 0.8f, 0f, 1.3f, 0f, 0f, 0f, 0f, 1f, 0f, 1.0f),
                new UnitStats(1, UnitLayer.Ground, TargetMask.Both,   150f, 26f, 0.9f, 4.5f, 0f, 1.2f, 0f, 0f, 0f, 0f, 1f, 0f, 1.0f),
                new UnitStats(2, UnitLayer.Ground, TargetMask.Ground,  60f, 14f, 0.8f, 0.6f, 0f, 1.8f, 0f, 0f, 0f, 0f, 1f, 0f, 1.0f),
                new UnitStats(3, UnitLayer.Ground, TargetMask.Ground, 900f, 55f, 1.5f, 0.9f, 0f, 0.8f, 0f, 0f, 0f, 0f, 1f, 0f, 1.0f),
                new UnitStats(4, UnitLayer.Air,    TargetMask.Both,   220f, 40f, 1.2f, 1.0f, 0f, 1.5f, 0f, 0f, 0f, 0f, 1f, 0f, 1.0f),
                new UnitStats(5, UnitLayer.Ground, TargetMask.None,   140f,  0f, 0.0f, 0.0f, 0f, 1.1f, 0f, 25f, 1.5f, 3.0f, 1f, 3.5f, 1.0f),
                new UnitStats(6, UnitLayer.Ground, TargetMask.Ground, 160f, 70f, 2.5f, 6.0f, 1.5f, 0.9f, 1.2f, 0f, 0f, 0f, 1f, 0f, 1.0f),
                new UnitStats(7, UnitLayer.Ground, TargetMask.Ground, 700f, 90f, 1.2f, 1.0f, 0f, 1.1f, 0f, 0f, 0f, 0f, 2.0f, 0f, 1.0f)
            };
            CardStats[] cards =
            {
                new CardStats(0, 2, 0, 1, 0f),
                new CardStats(1, 3, 1, 1, 0f),
                new CardStats(2, 3, 2, 3, 0.4f),
                new CardStats(3, 5, 3, 1, 0f),
                new CardStats(4, 4, 4, 1, 0f),
                new CardStats(5, 3, 5, 1, 0f),
                new CardStats(6, 4, 6, 1, 0f),
                new CardStats(7, 6, 7, 1, 0f)
            };
            return new MatchRules(20, 3f, 180f, 120f, 60f, 10f, 5f, 0.5f, 1.0f, 3, 16f, 3f, 1f, 6f, 10f, 15f, 3000f, 1f, 30f, 1f, 4f, 40, 14, 5, 0.5f, 0.2f, 0.6f, 0.5f, units, cards);
        }
    }
}
