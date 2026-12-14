using UnityEngine;
using TMPro;

namespace Lanefront.UI
{
    /// <summary>Central Chibi Toybox Kingdom design tokens, sprites, icons, and typography references.</summary>
    [CreateAssetMenu(fileName = "ARRoyaleThemeConfig", menuName = "ARRoyale/UI/Theme Config")]
    public sealed class ARRoyaleThemeConfig : ScriptableObject
    {
        [Header("Typography")]
        public TMP_FontAsset DisplayFont;
        public TMP_FontAsset BodyFont;
        public Material DisplayOutlinedMaterial;
        public Material DisplayCleanPlumMaterial;
        public Material DisplayBadgeNumbersMaterial;

        [Header("Locked Chibi Toybox Color Palette")]
        public Color CreamPanel = new Color32(0xFF, 0xF8, 0xEC, 0xFF);
        public Color CreamBorder = new Color32(0xE8, 0xD7, 0xB8, 0xFF);
        public Color InsetSlot = new Color32(0xF5, 0xE8, 0xD0, 0xFF);
        public Color PlumInk = new Color32(0x2A, 0x1E, 0x3D, 0xFF);
        public Color MutedSubtext = new Color32(0x6B, 0x5F, 0x7A, 0xFF);

        public Color ActionBlue = new Color32(0x2D, 0x9C, 0xFF, 0xFF);
        public Color BlueLip = new Color32(0x15, 0x6A, 0xC4, 0xFF);
        public Color BlueHighlight = new Color32(0x7C, 0xC8, 0xFF, 0xFF);

        public Color ReadyGreen = new Color32(0x38, 0xC9, 0x58, 0xFF);
        public Color GreenLip = new Color32(0x1F, 0x8E, 0x3B, 0xFF);
        public Color GreenHighlight = new Color32(0x7A, 0xE8, 0x8F, 0xFF);

        public Color GoldCta = new Color32(0xFF, 0xB8, 0x2E, 0xFF);
        public Color GoldLip = new Color32(0xD6, 0x7E, 0x00, 0xFF);
        public Color GoldHighlight = new Color32(0xFF, 0xE4, 0x84, 0xFF);

        public Color AlertRed = new Color32(0xF2, 0x48, 0x4B, 0xFF);
        public Color RedLip = new Color32(0xB5, 0x1F, 0x28, 0xFF);

        public Color ElixirPurple = new Color32(0xD6, 0x42, 0xFF, 0xFF);
        public Color ElixirGlow = new Color32(0xFF, 0x78, 0xFF, 0xFF);
        public Color ElixirEmptyTrack = new Color32(0x4B, 0x2E, 0x5E, 0xFF);
        public Color ArSurfaceMint = new Color32(0xA6, 0xF4, 0xB8, 0xFF);
        public Color ToggleBeigeOff = new Color32(0xDF, 0xD1, 0xBC, 0xFF);
        public Color SliderTrackBeige = new Color32(0xE8, 0xD9, 0xC0, 0xFF);

        [Header("Backgrounds & 9-Slice Primitives")]
        public Sprite BackgroundKingdom;
        public Sprite PanelCream;
        public Sprite SlotInset;
        public Sprite TicketDashed;
        public Sprite BtnBlue;
        public Sprite BtnGreen;
        public Sprite BtnGold;
        public Sprite BtnCream;
        public Sprite BtnRed;
        public Sprite BtnRedCircle;
        public Sprite ArReticleCorner;
        public Sprite SpeechTail;
        public Sprite RibbonRed;
        public Sprite RibbonBlue;
        public Sprite PillTrack;
        public Sprite PillBadge;
        public Sprite SliderFillBlue;
        public Sprite SliderKnobGold;
        public Sprite ElixirPip;
        public Sprite ElixirPipCandy;
        public Sprite ElixirTrack;
        public Sprite HpBarFill;
        public Sprite ScoreboardSilver;

        [Header("Phase 7 End-Match Results")]
        public Sprite RibbonVictoryRed;
        public Sprite RibbonDefeatBlue;
        public Sprite PedestalBlueVelvet;
        public Sprite ChestGoldenToy;
        public Sprite CrownGold3D;
        public Sprite CrownSilverOpp;
        public Sprite CrownVictoryTop;
        public Sprite ChibiKingVictory;
        public Sprite ChibiKnightVictory;
        public Sprite ChibiKnightDefeatDizzy;
        public Sprite ChibiKingComfort;
        public Sprite SunbeamBurst;
        public Sprite SparkleStar;
        public Sprite ConfettiPiece;

        [Header("Official Chibi Toybox Icons")]
        public Sprite IconBack;
        public Sprite IconBattle;
        public Sprite IconDeck;
        public Sprite IconWifiSwords;
        public Sprite IconGuide;
        public Sprite IconSettings;
        public Sprite IconHelp;
        public Sprite IconCloseX;
        public Sprite IconFlashlight;
        public Sprite IconRotateCamera;
        public Sprite IconEyeView;
        public Sprite IconZoomIn;
        public Sprite IconZoomOut;
        public Sprite IconMapPin;
        public Sprite IconArBracket;
        public Sprite IconCrownAnchor;
        public Sprite IconMusic;
        public Sprite IconSfx;
        public Sprite IconChat;
        public Sprite IconController;
        public Sprite IconGraphics;
        public Sprite IconLanguage;
        public Sprite IconDevice;
        public Sprite IconWrench;
        public Sprite IconElixir;
        public Sprite IconKingCrown;
        public Sprite IconHp;
        public Sprite IconDamage;
        public Sprite IconSpeed;
        public Sprite IconCheckmark;
        public Sprite IconPause;
        public Sprite IconCopy;
        public Sprite IconRefresh;
        public Sprite IconReplay;
        public Sprite IconPlus;
        public Sprite IconMinus;
        public Sprite IconMapPinLight;
        public Sprite IconTrophyGold;
        public Sprite IconTrophyLoss;
        public Sprite IconCoinStack;
        public Sprite IconElixirShard;
        public Sprite IconXpStar;
        public Sprite IconShare;
        public Sprite IconArrowRight;
    }
}
