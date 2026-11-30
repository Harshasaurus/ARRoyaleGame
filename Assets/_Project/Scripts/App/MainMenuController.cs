using Lanefront.Core;
using Lanefront.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lanefront.App
{
    /// <summary>Wires MainMenuView actions and persistent preferences cleanly without singletons.</summary>
    public sealed class MainMenuController : MonoBehaviour, IServiceRegistryConsumer
    {
        [SerializeField] MainMenuView _view;

        ServiceRegistry _services;
        ISettingsService _settings;

        /// <summary>Receives Boot ServiceRegistry prior to menu interaction.</summary>
        public void InjectServices(ServiceRegistry services)
        {
            _services = services;
            _settings = services != null && services.TryGet(out ISettingsService s) ? s : new PlayerPrefsSettingsService();
            if (_view != null)
            {
                _view.BindSettings(_settings);
            }
        }

        void Awake()
        {
            // Fallback when launched directly from MainMenu scene in Editor without Boot.
            if (_settings == null)
            {
                _settings = new PlayerPrefsSettingsService();
            }
        }

        void OnEnable()
        {
            if (_view != null)
            {
                _view.SetHeader(
                    "ARRoyale",
                    "Tabletop 3-Lane Strategy  |  Battle AI on a flat table now or test the AR Camera feed.");
                _view.BindSettings(_settings);
                _view.PlayVsAiRequested += HandlePlayVsAiRequested;
                _view.MatchArRequested += HandleMatchArRequested;
            }
        }

        void OnDisable()
        {
            if (_view != null)
            {
                _view.PlayVsAiRequested -= HandlePlayVsAiRequested;
                _view.MatchArRequested -= HandleMatchArRequested;
            }
        }

        void HandlePlayVsAiRequested()
        {
            if (_services != null && _services.TryGet(out MatchLaunchOptions opts))
            {
                opts.AiDifficultyIndex = _settings != null ? _settings.AiDifficultyIndex : 1;
                uint salt = (uint)System.Environment.TickCount;
                opts.SeedA = 0x1A2B3C4Du ^ (salt * 7919u);
                opts.SeedB = 0x9E8D7C6Bu ^ (salt * 104729u);
                opts.SkipCountdown = false;
            }

            SceneManager.LoadScene(AppScenes.MatchFlat);
        }

        void HandleMatchArRequested()
        {
            SceneManager.LoadScene(AppScenes.MatchAr);
        }
    }
}
