using Lanefront.AR;
using Lanefront.Core;
using Lanefront.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lanefront.App
{
    /// <summary>Wires the Match_AR HUD view to <see cref="ISharedOrigin"/> without leaking AR types.</summary>
    public sealed class MatchArController : MonoBehaviour
    {
        [SerializeField] MatchArHudView _hudView;
        [SerializeField] MonoBehaviour _sharedOriginComponent;

        ISharedOrigin _sharedOrigin;
        IOriginSpikeStatus _statusSource;

        void Awake()
        {
            _sharedOrigin = _sharedOriginComponent as ISharedOrigin;
            _statusSource = _sharedOriginComponent as IOriginSpikeStatus;
        }

        void OnEnable()
        {
            if (_hudView != null)
            {
                _hudView.BackRequested += HandleBackRequested;
                _hudView.ResetRequested += HandleResetRequested;
            }

            if (_statusSource != null)
            {
                _statusSource.StatusMessageChanged += HandleStatusChanged;
                if (_hudView != null)
                {
                    _hudView.SetStatus(_statusSource.StatusMessage);
                }
            }
        }

        void OnDisable()
        {
            if (_hudView != null)
            {
                _hudView.BackRequested -= HandleBackRequested;
                _hudView.ResetRequested -= HandleResetRequested;
            }

            if (_statusSource != null)
            {
                _statusSource.StatusMessageChanged -= HandleStatusChanged;
            }
        }

        void HandleStatusChanged(string message)
        {
            if (_hudView != null)
            {
                _hudView.SetStatus(message);
            }
        }

        void HandleResetRequested()
        {
            _sharedOrigin?.Reset();
        }

        void HandleBackRequested()
        {
            SceneManager.LoadScene(AppScenes.MainMenu);
        }
    }
}
