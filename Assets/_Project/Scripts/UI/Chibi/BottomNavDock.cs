using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lanefront.UI
{
    /// <summary>Floating bottom cream dock with 4 tabs (Battle, Deck, 2P Wi-Fi, Guide); active tab pops into a raised glossy blue pill.</summary>
    [DisallowMultipleComponent]
    public sealed class BottomNavDock : MonoBehaviour
    {
        [Serializable]
        public struct TabSlot
        {
            public Button Button;
            public RectTransform Container;
            public Image ActivePillBg;
            public Image Icon;
            public TMP_Text Label;
        }

        [SerializeField] TabSlot[] _tabs = new TabSlot[4];
        [SerializeField] ARRoyaleThemeConfig _theme;
        [SerializeField] float _activeLiftPx = 10f;
        [SerializeField] float _activeScale = 1.0f;

        int _activeIndex;
        Action[] _clickHandlers;

        public int ActiveIndex => _activeIndex;
        public event Action<int> TabSelected;

        /// <summary>Binds serialized tab slots from Editor prefab builder.</summary>
        public void BindReferences(TabSlot[] tabs, ARRoyaleThemeConfig theme)
        {
            _tabs = tabs;
            _theme = theme;
        }

        void OnEnable()
        {
            WireTabs(true);
            SetActiveTab(_activeIndex, notify: false);
        }

        void OnDisable()
        {
            WireTabs(false);
        }

        void WireTabs(bool add)
        {
            if (_tabs == null)
            {
                return;
            }

            if (_clickHandlers == null || _clickHandlers.Length != _tabs.Length)
            {
                _clickHandlers = new Action[_tabs.Length];
                for (int i = 0; i < _tabs.Length; i++)
                {
                    int idx = i;
                    _clickHandlers[i] = () => HandleTabClicked(idx);
                }
            }

            for (int i = 0; i < _tabs.Length; i++)
            {
                Button btn = _tabs[i].Button;
                if (btn == null)
                {
                    continue;
                }

                if (add)
                {
                    btn.onClick.AddListener(_clickHandlers[i].Invoke);
                }
                else
                {
                    btn.onClick.RemoveAllListeners();
                }
            }
        }

        void HandleTabClicked(int index)
        {
            SetActiveTab(index, notify: true);
        }

        /// <summary>Updates tab visuals cleanly, raising active tab into the glossy blue pill.</summary>
        public void SetActiveTab(int index, bool notify = false)
        {
            _activeIndex = Mathf.Clamp(index, 0, _tabs != null ? Mathf.Max(0, _tabs.Length - 1) : 3);
            if (_tabs == null)
            {
                return;
            }

            for (int i = 0; i < _tabs.Length; i++)
            {
                bool active = i == _activeIndex;
                TabSlot slot = _tabs[i];

                if (slot.ActivePillBg != null)
                {
                    slot.ActivePillBg.enabled = active;
                }

                if (slot.Label != null)
                {
                    slot.Label.color = active
                        ? Color.white
                        : (_theme != null ? _theme.PlumInk : new Color32(0x2A, 0x1E, 0x3D, 0xFF));
                    if (_theme != null && _theme.DisplayFont != null && _theme.BodyFont != null)
                    {
                        slot.Label.font = active ? _theme.DisplayFont : _theme.BodyFont;
                        slot.Label.fontSharedMaterial = (active && _theme.DisplayOutlinedMaterial != null)
                            ? _theme.DisplayOutlinedMaterial
                            : slot.Label.font.material;
                    }
                }

                if (slot.Container != null)
                {
                    slot.Container.offsetMin = Vector2.zero;
                    slot.Container.offsetMax = active ? new Vector2(0f, _activeLiftPx) : Vector2.zero;
                    slot.Container.localScale = Vector3.one * (active ? _activeScale : 1f);
                }
            }

            if (notify)
            {
                TabSelected?.Invoke(_activeIndex);
            }
        }

        /// <summary>Updates a tab caption dynamically (e.g., showing Deck average cost on Deck tab).</summary>
        public void SetTabLabel(int index, string text)
        {
            if (_tabs != null && index >= 0 && index < _tabs.Length && _tabs[index].Label != null)
            {
                _tabs[index].Label.text = text;
            }
        }
    }
}
