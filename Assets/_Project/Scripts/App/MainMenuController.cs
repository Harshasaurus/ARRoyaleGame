using Lanefront.Core;
using Lanefront.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lanefront.App
{
    /// <summary>Handles MainMenu scene navigation for Milestone M0.</summary>
    public sealed class MainMenuController : MonoBehaviour
    {
        [SerializeField] MainMenuView _view;

        void OnEnable()
        {
            if (_view != null)
            {
                _view.SetHeader(
                    "Lanefront AR",
                    "M0 Build Verification  |  Tap below to verify AR camera feed & Battle Mat origin spike.");
                _view.MatchArRequested += HandleMatchArRequested;
            }
        }

        void OnDisable()
        {
            if (_view != null)
            {
                _view.MatchArRequested -= HandleMatchArRequested;
            }
        }

        void HandleMatchArRequested()
        {
            SceneManager.LoadScene(AppScenes.MatchAr);
        }
    }
}
