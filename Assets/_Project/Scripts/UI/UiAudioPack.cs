using UnityEngine;

namespace Lanefront.UI
{
    public enum UiSfxType : byte
    {
        SoftClick = 0,
        DockNav = 1,
        CardSelect = 2,
        CardDeselect = 3,
        CardDeploy = 4,
        CardReject = 5,
        ModalOpen = 6,
        ModalClose = 7,
        ToggleOn = 8,
        ToggleOff = 9,
        SliderTick = 10,
        BattleStart = 11,
        ArScanStart = 12,
    }

    /// <summary>Serialized collection of non-repetitive Clash-styled UI and interactive sound variations.</summary>
    [CreateAssetMenu(fileName = "UiAudioPack", menuName = "Lanefront/UI Audio Pack")]
    public sealed class UiAudioPack : ScriptableObject
    {
        public AudioClip[] SoftClicks;
        public AudioClip DockNav;
        public AudioClip[] CardFlicks;
        public AudioClip CardDeselect;
        public AudioClip[] CardDeploys;
        public AudioClip CardReject;
        public AudioClip ModalOpen;
        public AudioClip ModalClose;
        public AudioClip ToggleOn;
        public AudioClip ToggleOff;
        public AudioClip SliderTick;
        public AudioClip BattleStart;
        public AudioClip ArScanStart;
    }
}
