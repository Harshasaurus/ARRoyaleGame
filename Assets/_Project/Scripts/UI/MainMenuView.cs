using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lanefront.UI
{
    /// <summary>Minimal M0 main menu view exposing navigation events.</summary>
    public sealed class MainMenuView : MonoBehaviour
    {
        [SerializeField] TMP_Text _titleLabel;
        [SerializeField] TMP_Text _subtitleLabel;
        [SerializeField] Button _openMatchArButton;

        /// <summary>Raised when the player chooses to open the AR camera / origin spike scene.</summary>
        public event Action MatchArRequested;

        void OnEnable()
        {
            if (_openMatchArButton != null)
            {
                _openMatchArButton.onClick.AddListener(HandleMatchArClicked);
            }
        }

        void OnDisable()
        {
            if (_openMatchArButton != null)
            {
                _openMatchArButton.onClick.RemoveListener(HandleMatchArClicked);
            }
        }

        /// <summary>Updates header labels on initial screen setup.</summary>
        public void SetHeader(string title, string subtitle)
        {
            if (_titleLabel != null)
            {
                _titleLabel.text = title;
            }

            if (_subtitleLabel != null)
            {
                _subtitleLabel.text = subtitle;
            }
        }

        void HandleMatchArClicked()
        {
            MatchArRequested?.Invoke();
        }
    }
}
