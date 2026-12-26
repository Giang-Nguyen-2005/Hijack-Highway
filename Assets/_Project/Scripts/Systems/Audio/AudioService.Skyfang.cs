using System.Collections.Generic;
using HijackHighway.Core;
using UnityEngine;

namespace HijackHighway.Systems.Audio
{
    /// Skyfang Striker's own sounds (Resources/Audio/Skyfang). Whoosh, Hit and Splash come from Tools/Audio/skyfang_sounds.py,
    /// the rest are picked ElevenLabs takes cut by Tools/Audio/skyfang_takes.py: Launch, Rumble, Breach, Bite, Toss, the loops Glide and Ride,
    /// and Menu*, her entrance in the shop (cues in SkyfangTide).
    public partial class AudioService
    {
        private Dictionary<string,AudioClip> sharkClips;
        private readonly AudioSource[] sharkVoices=new AudioSource[5];
        private AudioSource sharkGlide, sharkRide;                   // wind under the wings, water under the shark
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
            AudioSource Loop(string sound)
            {
                var source=gameObject.AddComponent<AudioSource>();
                source.playOnAwake=false;
                source.loop=true;
                source.volume=0;
                source.priority=90;
                source.outputAudioMixerGroup=sfxSource.outputAudioMixerGroup;
                sharkClips.TryGetValue(sound,out var clip);
                source.clip=clip;
                return source;
            }
            sharkGlide=Loop("Glide");
            sharkRide=Loop("Ride");
        }

        /// Runs every frame of a run, so both loops also fade out when the flight is cut short.
        private void UpdateSharkLoops(float dt)
        {
            if(sharkClips==null) return;
            var jump=driver && driver.CurrentState==driver.JumpingState ? driver.JumpingState : null;
            FadeLoop(sharkGlide,jump!=null && jump.IsSkyfangGliding ? .30f : 0,dt);
            FadeLoop(sharkRide,jump!=null && jump.IsSkyfangRiding ? .45f : 0,dt*2);
        }

        private void StopSharkLoops()
        {
            if(sharkGlide) { sharkGlide.Stop(); sharkGlide.volume=0; }
            if(sharkRide) { sharkRide.Stop(); sharkRide.volume=0; }
        }

        private float menuDuckUntil;
        private bool menuDucked;

        /// Her entrance in the shop has its own music, so the lobby track steps far back while it plays.
        internal static void SharkStage(float seconds)
        {
            var s=SharkService();
            if(!s || !s.IsSFXEnabled || s.sfxVolume<=0f) return;
            s.menuDuckUntil=UnityEngine.Time.unscaledTime+seconds;
            s.menuDucked=true;
        }

        /// Leaving the entrance early: her sounds stop and the lobby track comes back.
        internal static void SharkHush()
        {
            var s=ServiceLocator.TryGet<IAudioService>(out var found) ? found as AudioService : null;
            if(!s || s.sharkClips==null) return;
            foreach(var voice in s.sharkVoices) if(voice) voice.Stop();
            s.menuDuckUntil=0;
        }

        private void UpdateMenuDuck()
        {
            if(!menuDucked || bgmCrossfadeCoroutine!=null || !IsBGMEnabled) return;
            bool low=UnityEngine.Time.unscaledTime<menuDuckUntil;
            float full=bgmVolume*bgmDuckMultiplier;
            bgmSource.volume=Mathf.MoveTowards(bgmSource.volume,low ? full*.10f : full,UnityEngine.Time.unscaledDeltaTime*(low ? 1.6f : .6f));
            menuDucked=low || bgmSource.volume<full;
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
