using System.Collections.Generic;
using HijackHighway.Core;
using UnityEngine;

namespace HijackHighway.Systems.Audio
{
    /// Kitsune Striker's own sounds (Resources/Audio/Kitsune, made by Tools/Audio/kitsune_sounds.py).
    public partial class AudioService
    {
        private Dictionary<string,AudioClip> foxClips;
        private readonly AudioSource[] foxVoices=new AudioSource[8];
        private AudioSource foxFlat, foxLoop;
        private int foxVoice;

        private static AudioService FoxService()
        {
            var service=ServiceLocator.TryGet<IAudioService>(out var found) ? found as AudioService : null;
            if(service) service.PrepareFox();
            return service;
        }

        /// Loads the clips ahead of the first swing, so the first sound does not cost a frame.
        internal static void LoadFox() => FoxService();

        private void PrepareFox()
        {
            if(foxClips!=null) return;
            foxClips=new Dictionary<string,AudioClip>();
            foreach(var clip in Resources.LoadAll<AudioClip>("Audio/Kitsune")) foxClips[clip.name]=clip;
            AudioSource Channel()
            {
                var source=gameObject.AddComponent<AudioSource>();
                source.playOnAwake=false;
                source.outputAudioMixerGroup=sfxSource.outputAudioMixerGroup;
                source.priority=90;
                return source;
            }
            foxFlat=Channel();
            for(int i=0;i<foxVoices.Length;i++) foxVoices[i]=Channel();
            foxLoop=Channel();
            foxLoop.loop=true;
            foxLoop.volume=0;
            foxClips.TryGetValue("FireLoop",out var fire);
            foxLoop.clip=fire;
        }

        /// duck: seconds the music steps back for a big moment.
        internal static void Fox(string sound,float gain,float pitch=1f,float duck=0f)
        {
            var s=FoxService();
            if(!s || !s.IsSFXEnabled || s.sfxVolume<=0f || !s.foxClips.TryGetValue(sound,out var clip)) return;
            // A source has one pitch for everything it plays, so tuned sounds take turns on their own sources.
            var source=Mathf.Approximately(pitch,1f) ? s.foxFlat : s.foxVoices[s.foxVoice=(s.foxVoice+1)%s.foxVoices.Length];
            source.pitch=pitch;
            source.volume=s.sfxVolume;
            source.PlayOneShot(clip,gain);
            if(duck>0f) s.duckUntil=Mathf.Max(s.duckUntil,UnityEngine.Time.unscaledTime+duck);
        }

        /// The burning of the rope, the tails and the fox. Call every frame while it can be heard.
        internal static void FoxFire(float gain,float dt)
        {
            var s=ServiceLocator.TryGet<IAudioService>(out var found) ? found as AudioService : null;
            if(s && s.foxLoop) s.FadeLoop(s.foxLoop,gain,dt);
        }
    }
}