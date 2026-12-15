using System;
using Lanefront.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lanefront.UI
{
    public enum ARRoyaleScreenState : byte
    {
        Home = 0,
        DeckBuilder = 1,
        WifiParty = 2,
        FlatBattle = 3,
        ArPlacement = 4,
        ArBattle = 5,
    }

    /// <summary>
    /// Central navigation & live settings coordinator across all 6 Chibi Toybox screens and Settings Modal.
    /// Bridges Home / Deck Builder / 2P Wi-Fi Party / Flat 3D Battle HUD / AR Placement Overlay / AR Battle HUD
    /// while persisting the 4 Settings controls via PlayerPrefs and broadcasting live BattleDock mirroring.
    /// </summary>
    public sealed class ARRoyaleUIManager : MonoBehaviour
    {
        [Header("Scene Names")]
        [SerializeField] string _mainMenuScene = "MainMenu";
        [SerializeField] string _matchFlatScene = "Match_Flat";
        [SerializeField] string _matchArScene = "Match_AR";

        [Header("Optional Screen & Overlay References")]
        [SerializeField] GameObject _homeScreenRoot;
        [SerializeField] GameObject _deckBuilderRoot;
        [SerializeField] GameObject _wifiPartyRoot;
        [SerializeField] GameObject _flatBattleHudRoot;
        [SerializeField] GameObject _arPlacementOverlayRoot;
        [SerializeField] GameObject _arBattleHudRoot;
        [SerializeField] BottomNavDock _bottomNavDock;
        [SerializeField] ChibiGameSettingsModal _settingsModal;
        [SerializeField] BattleDock _activeBattleDock;
        [SerializeField] Light _sceneDirectionalLight;

        [SerializeField] ARRoyaleScreenState _currentState = ARRoyaleScreenState.Home;

        ISettingsService _settings;

        public ARRoyaleScreenState CurrentState => _currentState;
        public ChibiGameSettingsModal SettingsModal => _settingsModal;

        public event Action<ARRoyaleScreenState> ScreenChanged;
        public event Action<bool> LeftHandedBattleDockChanged;
        public event Action<bool> TabletopShadowsChanged;
        public event Action<float> RenderScaleChanged;
        public event Action<float> SfxVolumeChanged;

        /// <summary>Binds screen roots, active BattleDock, directional light, and persistent settings service cleanly.</summary>
        public void Initialize(
            ISettingsService settings,
            ChibiGameSettingsModal settingsModal,
            BattleDock activeBattleDock = null,
            Light directionalLight = null)
        {
            _settings = settings ?? new PlayerPrefsSettingsService();
            _settingsModal = settingsModal;
            if (activeBattleDock != null) _activeBattleDock = activeBattleDock;
            if (directionalLight != null) _sceneDirectionalLight = directionalLight;

            WireSettingsModal(true);
            ApplyAllPersistedSettings();
        }

        void Awake()
        {
            if (_settings == null)
            {
                _settings = new PlayerPrefsSettingsService();
            }
        }

        void OnEnable()
        {
            WireSettingsModal(true);
            if (_bottomNavDock != null)
            {
                _bottomNavDock.TabSelected += HandleDockTabSelected;
            }
        }

        void OnDisable()
        {
            WireSettingsModal(false);
            if (_bottomNavDock != null)
            {
                _bottomNavDock.TabSelected -= HandleDockTabSelected;
            }
        }

        /// <summary>Transitions between Home, Deck Builder, 2P Wi-Fi Party, Flat 3D Battle, AR Placement, and AR Battle.</summary>
        public void NavigateTo(ARRoyaleScreenState targetState, bool loadSceneIfNeeded = false)
        {
            _currentState = targetState;

            if (loadSceneIfNeeded)
            {
                if (targetState == ARRoyaleScreenState.FlatBattle)
                {
                    SceneManager.LoadScene(_matchFlatScene);
                    return;
                }

                if (targetState == ARRoyaleScreenState.ArPlacement || targetState == ARRoyaleScreenState.ArBattle)
                {
                    SceneManager.LoadScene(_matchArScene);
                    return;
                }

                if ((targetState == ARRoyaleScreenState.Home || targetState == ARRoyaleScreenState.DeckBuilder || targetState == ARRoyaleScreenState.WifiParty) &&
                    SceneManager.GetActiveScene().name != _mainMenuScene)
                {
                    SceneManager.LoadScene(_mainMenuScene);
                    return;
                }
            }

            if (_homeScreenRoot != null) _homeScreenRoot.SetActive(targetState == ARRoyaleScreenState.Home);
            if (_deckBuilderRoot != null) _deckBuilderRoot.SetActive(targetState == ARRoyaleScreenState.DeckBuilder);
            if (_wifiPartyRoot != null) _wifiPartyRoot.SetActive(targetState == ARRoyaleScreenState.WifiParty);
            if (_flatBattleHudRoot != null) _flatBattleHudRoot.SetActive(targetState == ARRoyaleScreenState.FlatBattle);
            if (_arPlacementOverlayRoot != null) _arPlacementOverlayRoot.SetActive(targetState == ARRoyaleScreenState.ArPlacement);
            if (_arBattleHudRoot != null) _arBattleHudRoot.SetActive(targetState == ARRoyaleScreenState.ArBattle);

            if (_bottomNavDock != null && (int)targetState <= 2)
            {
                _bottomNavDock.SetActiveTab((int)targetState, notify: false);
            }

            ScreenChanged?.Invoke(targetState);
        }

        /// <summary>Opens the Game Settings Modal overlay from the Home gear trigger or in-match Pause menu.</summary>
        public void OpenGameSettings()
        {
            if (_settingsModal == null)
            {
                return;
            }

            _settingsModal.BindSettings(_settings);
            _settingsModal.Open();
        }

        /// <summary>Closes the Game Settings Modal overlay cleanly.</summary>
        public void CloseGameSettings()
        {
            _settingsModal?.Close();
        }

        /// <summary>Applies all 4 persisted PlayerPrefs settings onto active HUD BattleDocks and lights.</summary>
        public void ApplyAllPersistedSettings()
        {
            if (_settings == null)
            {
                _settings = new PlayerPrefsSettingsService();
            }

            ApplyLeftHandedToDocks(_settings.LeftHandedLayout);
            ApplyShadowsToScene(_settings.ShadowsEnabled);
        }

        public void SetLeftHandedBattleDock(bool leftHanded)
        {
            if (_settings == null) _settings = new PlayerPrefsSettingsService();
            _settings.LeftHandedLayout = leftHanded;
            _settings.Save();
            ApplyLeftHandedToDocks(leftHanded);
            LeftHandedBattleDockChanged?.Invoke(leftHanded);
        }

        public void SetTabletopDropShadows(bool enabled)
        {
            if (_settings == null) _settings = new PlayerPrefsSettingsService();
            _settings.ShadowsEnabled = enabled;
            _settings.Save();
            ApplyShadowsToScene(enabled);
            TabletopShadowsChanged?.Invoke(enabled);
        }

        public void SetRenderQualityScale(float scale)
        {
            if (_settings == null) _settings = new PlayerPrefsSettingsService();
            _settings.RenderScale = Mathf.Clamp(scale, 0.03f, 0.08f);
            _settings.Save();
            RenderScaleChanged?.Invoke(_settings.RenderScale);
        }

        public void SetToySfxVolume(float volume)
        {
            if (_settings == null) _settings = new PlayerPrefsSettingsService();
            _settings.SfxVolume = Mathf.Clamp01(volume);
            _settings.Save();
            SfxVolumeChanged?.Invoke(_settings.SfxVolume);
        }

        void HandleDockTabSelected(int tabIndex)
        {
            if (tabIndex == 0) NavigateTo(ARRoyaleScreenState.Home);
            else if (tabIndex == 1) NavigateTo(ARRoyaleScreenState.DeckBuilder);
            else if (tabIndex == 2) NavigateTo(ARRoyaleScreenState.WifiParty);
        }

        void WireSettingsModal(bool add)
        {
            if (_settingsModal == null)
            {
                return;
            }

            if (add)
            {
                _settingsModal.LeftHandedChanged += HandleModalLeftHanded;
                _settingsModal.ShadowsChanged += HandleModalShadows;
                _settingsModal.RenderScaleChanged += HandleModalScale;
                _settingsModal.SfxVolumeChanged += HandleModalSfx;
            }
            else
            {
                _settingsModal.LeftHandedChanged -= HandleModalLeftHanded;
                _settingsModal.ShadowsChanged -= HandleModalShadows;
                _settingsModal.RenderScaleChanged -= HandleModalScale;
                _settingsModal.SfxVolumeChanged -= HandleModalSfx;
            }
        }

        void HandleModalLeftHanded(bool on)
        {
            ApplyLeftHandedToDocks(on);
            LeftHandedBattleDockChanged?.Invoke(on);
        }

        void HandleModalShadows(bool on)
        {
            ApplyShadowsToScene(on);
            TabletopShadowsChanged?.Invoke(on);
        }

        void HandleModalScale(float scale)
        {
            RenderScaleChanged?.Invoke(scale);
        }

        void HandleModalSfx(float vol)
        {
            SfxVolumeChanged?.Invoke(vol);
        }

        void ApplyLeftHandedToDocks(bool leftHanded)
        {
            if (_activeBattleDock != null)
            {
                _activeBattleDock.SetLeftHanded(leftHanded);
            }
            else
            {
                BattleDock[] docks = FindObjectsByType<BattleDock>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                for (int i = 0; i < docks.Length; i++)
                {
                    if (docks[i] != null) docks[i].SetLeftHanded(leftHanded);
                }
            }

            MatchHudView hud = FindFirstObjectByType<MatchHudView>();
            if (hud != null)
            {
                hud.RefreshSettingsFromModal();
            }
        }

        void ApplyShadowsToScene(bool enabled)
        {
            if (SceneManager.GetActiveScene().name == Lanefront.Core.AppScenes.MatchAr)
            {
                enabled = false;
            }

            Light lightRef = _sceneDirectionalLight;
            if (lightRef == null)
            {
                Light[] lights = FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                for (int i = 0; i < lights.Length; i++)
                {
                    if (lights[i] != null && lights[i].type == LightType.Directional)
                    {
                        lightRef = lights[i];
                        break;
                    }
                }
            }

            if (lightRef != null)
            {
                lightRef.shadows = enabled ? LightShadows.Hard : LightShadows.None;
            }
        }
    }
}
