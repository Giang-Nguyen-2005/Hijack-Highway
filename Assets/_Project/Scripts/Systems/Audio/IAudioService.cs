using HijackHighway.Core;
using UnityEngine;

namespace HijackHighway.Systems.Audio
{
    /// <summary>
    /// Contract for Audio Service handling BGM, SFX, UI clicks, and Volume/Mute Settings.
    /// </summary>
    public interface IAudioService : IService
    {
        bool IsBGMEnabled { get; }
        bool IsSFXEnabled { get; }

        void PlayBGM(AudioClip clip, bool loop = true);
        void StopBGM();
        void PlaySFX(AudioClip clip, float volumeScale = 1.0f);
        void PlayUIClick();
        void PlayCameraShutter();
        void PlayPaperSlide();
        void PlayStampImpact();
        void SetBGMVolume(float volume);
        void SetSFXVolume(float volume);
        void SetBGMEnabled(bool enabled);
        void SetSFXEnabled(bool enabled);
    }
}
