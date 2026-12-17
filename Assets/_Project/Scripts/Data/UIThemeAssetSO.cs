using TMPro;
using UnityEngine;

namespace HijackHighway.Data
{
    /// <summary>
    /// Centralized Store-Grade UI Theme asset loaded from Resources/UI/UIThemeConfig.
    /// Holds 9-slice Kenney glossy buttons, rounded cards, pill badges, crisp 2x white icons, and arcade font.
    /// </summary>
    [CreateAssetMenu(fileName = "UIThemeConfig", menuName = "Hijack Highway/UI/UI Theme Config")]
    public class UIThemeAssetSO : ScriptableObject
    {
        [Header("Typography")]
        public TMP_FontAsset arcadeFont;

        [Header("9-Slice Glossy Depth Buttons (Double 2x)")]
        public Sprite blueButton;
        public Sprite greenButton;
        public Sprite yellowButton;
        public Sprite redButton;
        public Sprite greyButton;

        [Header("9-Slice Circular Buttons & Panels")]
        public Sprite roundBlueButton;
        public Sprite roundGreyButton;
        public Sprite cardPanel;
        public Sprite pillBadge;

        [Header("Kenney 2x Crisp White Icons")]
        public Sprite iconPause;
        public Sprite iconGear;
        public Sprite iconHome;
        public Sprite iconReplay;
        public Sprite iconShop;
        public Sprite iconTrophy;
        public Sprite iconStar;
        public Sprite iconVideo;
        public Sprite iconMusicOn;
        public Sprite iconMusicOff;
        public Sprite iconSfxOn;
        public Sprite iconSfxOff;
        public Sprite iconHaptics;
        public Sprite iconSkill;
        public Sprite iconWrench;
        public Sprite iconArrowLeft;
        public Sprite iconArrowRight;
        public Sprite iconLocked;
        public Sprite iconCheck;
    }
}
