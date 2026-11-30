using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lanefront.UI
{
    /// <summary>Minimal M0 edge-anchored HUD overlay for AR camera and origin spike feedback.</summary>
    public sealed class MatchArHudView : MonoBehaviour
    {
        [SerializeField] TMP_Text _statusLabel;
        [SerializeField] Button _backButton;
        [SerializeField] Button _resetButton;

        /// <summary>Raised when the user requests returning to the main menu.</summary>
        public event Action BackRequested;

        /// <summary>Raised when the user requests resetting the locked Battle Mat origin.</summary>
        public event Action ResetRequested;

        void OnEnable()
        {
            if (_backButton != null)
            {
                _backButton.onClick.AddListener(HandleBackClicked);
            }

            if (_resetButton != null)
            {
                _resetButton.onClick.AddListener(HandleResetClicked);
            }
        }

        void OnDisable()
        {
            if (_backButton != null)
            {
                _backButton.onClick.RemoveListener(HandleBackClicked);
            }

            if (_resetButton != null)
            {
                _resetButton.onClick.RemoveListener(HandleResetClicked);
            }
        }

        /// <summary>Displays the current AR status text on the edge banner.</summary>
        public void SetStatus(string status)
        {
            if (_statusLabel != null)
            {
                _statusLabel.text = status;
            }
        }

        void HandleBackClicked()
        {
            BackRequested?.Invoke();
        }

        void HandleResetClicked()
        {
            ResetRequested?.Invoke();
        }
    }
}
