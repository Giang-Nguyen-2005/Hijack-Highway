using System.Collections.Generic;
using HijackHighway.Core;
using UnityEngine;

namespace HijackHighway.Systems.Audio
{
    /// Skyfang Striker's own sounds (Resources/Audio/Skyfang, made by Tools/Audio/skyfang_sounds.py):
    /// Launch, Whoosh, Hit, Rumble, Breach, Bite, Splash, Ride.
    public partial class AudioService
    {
        private Dictionary<string,AudioClip> sharkClips;
        private readonly AudioSource[] sharkVoices=new AudioSource[5];
        private int sharkVoice;

        private static AudioService SharkService()
        {
            var service=ServiceLocator.TryGet<IAudioService>(out var found) ? found as AudioService : null;
            if(service) service.PrepareShark();
            return service;
        }

        /// Loads the clips ahead of the first flight, so the first sound does not cost a frame.
        internal static void LoadShark() => SharkService();

        private void PrepareShark()
        {
            if(sharkClips!=null) return;
            sharkClips=new Dictionary<string,AudioClip>();
            foreach(var clip in Resources.LoadAll<AudioClip>("Audio/Skyfang")) sharkClips[clip.name]=clip;
            for(int i=0;i<sharkVoices.Length;i++)
            {
                var source=sharkVoices[i]=gameObject.AddComponent<AudioSource>();
                source.playOnAwake=false;
                source.outputAudioMixerGroup=sfxSource.outputAudioMixerGroup;
                source.priority=90;
            }
        }

        /// duck: seconds the music steps back for a big moment.
        internal static void Shark(string sound,float gain,float pitch=1f,float duck=0f)
        {
            var s=SharkService();
            if(!s || !s.IsSFXEnabled || s.sfxVolume<=0f || !s.sharkClips.TryGetValue(sound,out var clip)) return;
            // Each voice has one pitch, so sounds take turns.
            var source=s.sharkVoices[s.sharkVoice=(s.sharkVoice+1)%s.sharkVoices.Length];
            source.pitch=pitch;
            source.volume=s.sfxVolume;
            source.PlayOneShot(clip,gain);
            if(duck>0f) s.duckUntil=Mathf.Max(s.duckUntil,UnityEngine.Time.unscaledTime+duck);
        }
    }
}
