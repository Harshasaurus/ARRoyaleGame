using System;
using System.Collections.Generic;
using Lanefront.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lanefront.UI
{
    /// <summary>Decoupled Phase 4 2P Wi-Fi & Hotspot Party view matching mockup and MultiplayerPlayModeTests contracts.</summary>
    [DisallowMultipleComponent]
    public sealed class ChibiWifiPartyScreen : MonoBehaviour
    {
        [Header("Top Navigation")]
        [SerializeField] Button _backToBattleButton;
        [SerializeField] BottomNavDock _bottomDock;

        [Header("Host A Duel (Left Panel)")]
        [SerializeField] Button _arenaToggleButton;
        [SerializeField] Image _flatModeBg;
        [SerializeField] TMP_Text _flatModeLabel;
        [SerializeField] GameObject _flatModeCheck;
        [SerializeField] Image _arModeBg;
        [SerializeField] TMP_Text _arModeLabel;
        [SerializeField] TMP_Text _roomCodeLabel;
        [SerializeField] Button _copyCodeButton;
        [SerializeField] TMP_Text _copyCodeLabel;
        [SerializeField] TMP_Text _statusLabel;
        [SerializeField] Image _p1Dot;
        [SerializeField] TMP_Text _p1SubLabel;
        [SerializeField] Image _p2Dot;
        [SerializeField] TMP_Text _p2MarkLabel;
        [SerializeField] TMP_Text _p2SubLabel;
        [SerializeField] Button _hostButton;
        [SerializeField] Button _startDuelButton;
        [SerializeField] Button _leaveButton;

        [Header("Nearby Wi-Fi Rooms (Right Panel)")]
        [SerializeField] Button _refreshButton;
        [SerializeField] GameObject _roomsSection;
        [SerializeField] TMP_Text _roomsEmptyLabel;
        [SerializeField] Button[] _roomRowButtons = new Button[3];
        [SerializeField] TMP_Text[] _roomRowTitleLabels = new TMP_Text[3];
        [SerializeField] TMP_Text[] _roomRowSubtitleLabels = new TMP_Text[3];
        [SerializeField] TMP_Text[] _roomRowCompatLabels = new TMP_Text[3];
        [SerializeField] TMP_InputField _joinInput;
        [SerializeField] Button _joinButton;

        [Header("Theme")]
        [SerializeField] ARRoyaleThemeConfig _theme;

        bool _useArArena;
        bool _wired;
        string _rawRoomCode = string.Empty;

        public event Action BackToBattleRequested;
        public event Action<int> DockTabRequested;
        public event Action ArenaToggleRequested;
        public event Action HostRequested;
        public event Action StartDuelRequested;
        public event Action LeaveRequested;
        public event Action RefreshRequested;
        public event Action<int> RoomRowClicked;
        public event Action<string> JoinSubmitted;

        /// <summary>Binds serialized UI widgets cleanly from ARRoyaleMetaScreensBuilder.</summary>
        public void BindReferences(
            Button backToBattleButton,
            BottomNavDock bottomDock,
            Button arenaToggleButton,
            Image flatModeBg,
            TMP_Text flatModeLabel,
            GameObject flatModeCheck,
            Image arModeBg,
            TMP_Text arModeLabel,
            TMP_Text roomCodeLabel,
            Button copyCodeButton,
            TMP_Text copyCodeLabel,
            TMP_Text statusLabel,
            Image p1Dot,
            TMP_Text p1SubLabel,
            Image p2Dot,
            TMP_Text p2MarkLabel,
            TMP_Text p2SubLabel,
            Button hostButton,
            Button startDuelButton,
            Button leaveButton,
            Button refreshButton,
            GameObject roomsSection,
            TMP_Text roomsEmptyLabel,
            Button[] roomRowButtons,
            TMP_Text[] roomRowTitleLabels,
            TMP_Text[] roomRowSubtitleLabels,
            TMP_Text[] roomRowCompatLabels,
            TMP_InputField joinInput,
            Button joinButton,
            ARRoyaleThemeConfig theme)
        {
            _backToBattleButton = backToBattleButton;
            _bottomDock = bottomDock;
            _arenaToggleButton = arenaToggleButton;
            _flatModeBg = flatModeBg;
            _flatModeLabel = flatModeLabel;
            _flatModeCheck = flatModeCheck;
            _arModeBg = arModeBg;
            _arModeLabel = arModeLabel;
            _roomCodeLabel = roomCodeLabel;
            _copyCodeButton = copyCodeButton;
            _copyCodeLabel = copyCodeLabel;
            _statusLabel = statusLabel;
            _p1Dot = p1Dot;
            _p1SubLabel = p1SubLabel;
            _p2Dot = p2Dot;
            _p2MarkLabel = p2MarkLabel;
            _p2SubLabel = p2SubLabel;
            _hostButton = hostButton;
            _startDuelButton = startDuelButton;
            _leaveButton = leaveButton;
            _refreshButton = refreshButton;
            _roomsSection = roomsSection;
            _roomsEmptyLabel = roomsEmptyLabel;
            _roomRowButtons = roomRowButtons;
            _roomRowTitleLabels = roomRowTitleLabels;
            _roomRowSubtitleLabels = roomRowSubtitleLabels;
            _roomRowCompatLabels = roomRowCompatLabels;
            _joinInput = joinInput;
            _joinButton = joinButton;
            _theme = theme;
        }

        void OnEnable()
        {
            WireEvents(true);
            if (_bottomDock != null)
            {
                _bottomDock.SetActiveTab(2, notify: false);
            }
        }

        void OnDisable()
        {
            WireEvents(false);
        }

        void WireEvents(bool add)
        {
            if (add && _wired) return;
            if (!add && !_wired) return;
            _wired = add;

            if (_backToBattleButton != null)
            {
                if (add) _backToBattleButton.onClick.AddListener(HandleBackClicked);
                else _backToBattleButton.onClick.RemoveListener(HandleBackClicked);
            }

            if (_bottomDock != null)
            {
                if (add) _bottomDock.TabSelected += HandleDockTabSelected;
                else _bottomDock.TabSelected -= HandleDockTabSelected;
            }

            if (_copyCodeButton != null)
            {
                if (add) _copyCodeButton.onClick.AddListener(HandleCopyCodeClicked);
                else _copyCodeButton.onClick.RemoveListener(HandleCopyCodeClicked);
            }

            if (_arenaToggleButton != null)
            {
                if (add) _arenaToggleButton.onClick.AddListener(() => ArenaToggleRequested?.Invoke());
                else _arenaToggleButton.onClick.RemoveAllListeners();
            }

            if (_hostButton != null)
            {
                if (add) _hostButton.onClick.AddListener(() => HostRequested?.Invoke());
                else _hostButton.onClick.RemoveAllListeners();
            }

            if (_startDuelButton != null)
            {
                if (add) _startDuelButton.onClick.AddListener(() => StartDuelRequested?.Invoke());
                else _startDuelButton.onClick.RemoveAllListeners();
            }

            if (_leaveButton != null)
            {
                if (add) _leaveButton.onClick.AddListener(() => LeaveRequested?.Invoke());
                else _leaveButton.onClick.RemoveAllListeners();
            }

            if (_refreshButton != null)
            {
                if (add) _refreshButton.onClick.AddListener(() => RefreshRequested?.Invoke());
                else _refreshButton.onClick.RemoveAllListeners();
            }

            if (_joinButton != null)
            {
                if (add) _joinButton.onClick.AddListener(HandleJoinClicked);
                else _joinButton.onClick.RemoveListener(HandleJoinClicked);
            }

            if (_roomRowButtons != null)
            {
                for (int i = 0; i < _roomRowButtons.Length; i++)
                {
                    Button btn = _roomRowButtons[i];
                    if (btn == null) continue;
                    int idx = i;
                    if (add) btn.onClick.AddListener(() => RoomRowClicked?.Invoke(idx));
                    else btn.onClick.RemoveAllListeners();
                }
            }
        }

        void HandleBackClicked() => BackToBattleRequested?.Invoke();
        void HandleDockTabSelected(int tab) => DockTabRequested?.Invoke(tab);

        void HandleJoinClicked()
        {
            string txt = _joinInput != null ? _joinInput.text.Trim() : string.Empty;
            JoinSubmitted?.Invoke(txt);
        }

        void HandleCopyCodeClicked()
        {
            if (string.IsNullOrEmpty(_rawRoomCode)) return;
            GUIUtility.systemCopyBuffer = _rawRoomCode;
            if (_copyCodeLabel != null)
            {
                _copyCodeLabel.text = "Copied!";
            }
        }

        /// <summary>Updates Arena Segmented Toggle visual + Host/Guest/Rooms state from runtime controller.</summary>
        public void ApplyLobbyState(
            string statusText,
            string roomCodeText,
            bool isHosting,
            bool isInLobby,
            bool canStartDuel,
            bool useArArena,
            bool isBusy)
        {
            _useArArena = useArArena;
            _rawRoomCode = ExtractRawCode(roomCodeText);

            if (_statusLabel != null)
            {
                _statusLabel.text = statusText;
            }

            if (_roomCodeLabel != null)
            {
                _roomCodeLabel.text = string.IsNullOrEmpty(roomCodeText) ? "ROOM CODE: -------" : roomCodeText;
            }

            if (_copyCodeButton != null)
            {
                _copyCodeButton.interactable = !string.IsNullOrEmpty(_rawRoomCode);
            }
            if (_copyCodeLabel != null)
            {
                _copyCodeLabel.text = "Copy";
            }

            UpdateSegmentedArenaToggle(useArArena);

            if (_p1Dot != null && _theme != null)
            {
                _p1Dot.color = _theme.ReadyGreen;
            }
            if (_p1SubLabel != null)
            {
                _p1SubLabel.text = isInLobby ? (isHosting ? "Host · Ready" : "Guest · Ready") : "You · Ready";
            }
            if (_p2Dot != null && _theme != null)
            {
                _p2Dot.color = canStartDuel ? _theme.ReadyGreen : _theme.GoldCta;
            }
            if (_p2MarkLabel != null)
            {
                _p2MarkLabel.text = canStartDuel ? "OK" : "!";
            }
            if (_p2SubLabel != null)
            {
                _p2SubLabel.text = canStartDuel ? "Peer · Connected" : (isInLobby ? "Waiting for peer..." : "Waiting...");
            }

            if (_hostButton != null)
            {
                _hostButton.gameObject.SetActive(!isInLobby);
                _hostButton.interactable = !isBusy;
            }
            if (_leaveButton != null)
            {
                _leaveButton.gameObject.SetActive(isInLobby);
            }
            if (_startDuelButton != null)
            {
                _startDuelButton.gameObject.SetActive(true);
                _startDuelButton.interactable = isHosting && isInLobby && canStartDuel;
            }
            if (_roomsSection != null)
            {
                _roomsSection.SetActive(!isInLobby);
            }
            if (_refreshButton != null)
            {
                _refreshButton.interactable = !isBusy && !isInLobby;
            }
            if (_joinInput != null)
            {
                _joinInput.gameObject.SetActive(!isInLobby);
                _joinInput.interactable = !isBusy;
            }
            if (_joinButton != null)
            {
                _joinButton.gameObject.SetActive(!isInLobby);
                _joinButton.interactable = !isBusy;
            }
        }

        /// <summary>Populates nearby LAN/Hotspot rooms cleanly inside Right Panel.</summary>
        public void ApplyDiscoveredRooms(IReadOnlyList<DiscoveredRoomInfo> rooms)
        {
            int count = rooms != null ? rooms.Count : 0;
            if (_roomsEmptyLabel != null)
            {
                _roomsEmptyLabel.gameObject.SetActive(count == 0);
            }

            int rowCap = _roomRowButtons != null ? _roomRowButtons.Length : 0;
            for (int i = 0; i < rowCap; i++)
            {
                Button btn = _roomRowButtons[i];
                if (btn == null) continue;
                bool show = i < count;
                btn.gameObject.SetActive(show);
                if (!show) continue;

                DiscoveredRoomInfo r = rooms[i];
                string arenaTag = r.UseArArena ? "AR Table" : "Flat 3D";
                if (_roomRowTitleLabels != null && i < _roomRowTitleLabels.Length && _roomRowTitleLabels[i] != null)
                {
                    _roomRowTitleLabels[i].text = $"Room {r.RoomCode} ({r.HostIp})";
                }
                if (_roomRowSubtitleLabels != null && i < _roomRowSubtitleLabels.Length && _roomRowSubtitleLabels[i] != null)
                {
                    _roomRowSubtitleLabels[i].text = $"{arenaTag} · 1/2";
                }
                if (_roomRowCompatLabels != null && i < _roomRowCompatLabels.Length && _roomRowCompatLabels[i] != null)
                {
                    _roomRowCompatLabels[i].text = $"{r.RoomCode} · {r.HostIp} · {arenaTag}";
                }
            }
        }

        /// <summary>Populates mockup-accurate sample data for Editor inspection & standalone screen preview.</summary>
        public void PopulateEditorPreview()
        {
            UpdateSegmentedArenaToggle(false);
            _rawRoomCode = "K7M-4QP";
            if (_roomCodeLabel != null) _roomCodeLabel.text = "K7M-4QP";
            if (_copyCodeButton != null) _copyCodeButton.interactable = true;
            if (_p1SubLabel != null) _p1SubLabel.text = "You · Ready";
            if (_p2SubLabel != null) _p2SubLabel.text = "Waiting...";
            if (_p2MarkLabel != null) _p2MarkLabel.text = "!";
            if (_roomsEmptyLabel != null) _roomsEmptyLabel.gameObject.SetActive(false);

            string[] names = { "Harshal's Pixel 8", "Guest Tablet Arena" };
            string[] subs = { "AR Tabletop · 1/2", "Flat 3D · 1/2" };
            if (_roomRowButtons != null)
            {
                for (int i = 0; i < _roomRowButtons.Length; i++)
                {
                    bool active = i < 2;
                    if (_roomRowButtons[i] != null) _roomRowButtons[i].gameObject.SetActive(active);
                    if (!active) continue;
                    if (_roomRowTitleLabels != null && i < _roomRowTitleLabels.Length && _roomRowTitleLabels[i] != null)
                        _roomRowTitleLabels[i].text = names[i];
                    if (_roomRowSubtitleLabels != null && i < _roomRowSubtitleLabels.Length && _roomRowSubtitleLabels[i] != null)
                        _roomRowSubtitleLabels[i].text = subs[i];
                    if (_roomRowCompatLabels != null && i < _roomRowCompatLabels.Length && _roomRowCompatLabels[i] != null)
                        _roomRowCompatLabels[i].text = string.Empty;
                }
            }
        }

        void UpdateSegmentedArenaToggle(bool useArArena)
        {
            if (_theme == null) return;
            if (_flatModeBg != null)
            {
                _flatModeBg.sprite = useArArena ? _theme.SlotInset : _theme.BtnBlue;
                _flatModeBg.color = useArArena ? new Color(1f, 1f, 1f, 0.01f) : Color.white;
            }
            if (_flatModeLabel != null)
            {
                _flatModeLabel.color = useArArena ? _theme.MutedSubtext : Color.white;
                if (_theme.DisplayFont != null)
                {
                    _flatModeLabel.fontSharedMaterial = (!useArArena && _theme.DisplayOutlinedMaterial != null)
                        ? _theme.DisplayOutlinedMaterial
                        : _theme.DisplayFont.material;
                }
            }
            if (_flatModeCheck != null)
            {
                _flatModeCheck.SetActive(!useArArena);
            }
            if (_arModeBg != null)
            {
                _arModeBg.sprite = useArArena ? _theme.BtnBlue : _theme.SlotInset;
                _arModeBg.color = useArArena ? Color.white : new Color(1f, 1f, 1f, 0.01f);
            }
            if (_arModeLabel != null)
            {
                _arModeLabel.color = useArArena ? Color.white : _theme.MutedSubtext;
                if (_theme.DisplayFont != null)
                {
                    _arModeLabel.fontSharedMaterial = (useArArena && _theme.DisplayOutlinedMaterial != null)
                        ? _theme.DisplayOutlinedMaterial
                        : _theme.DisplayFont.material;
                }
            }
        }

        static string ExtractRawCode(string roomCodeText)
        {
            if (string.IsNullOrEmpty(roomCodeText)) return string.Empty;
            string cleaned = roomCodeText.Replace("ROOM CODE:", string.Empty).Trim();
            return cleaned.Contains("-") && cleaned.Replace("-", string.Empty).Length == 0 ? string.Empty : cleaned;
        }
    }
}
