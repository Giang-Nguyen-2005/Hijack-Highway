using System.Collections.Generic;
using HijackHighway.Core;
using HijackHighway.Gameplay.Environment;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Player;
using UnityEngine;

namespace HijackHighway.Systems.Audio
{
    /// Short comic sounds everybody shares (Resources/Audio/Comic, ElevenLabs takes cut by Tools/Audio/comic_takes.py):
    /// the road, the closing events, announcements, and the moves of the riders in lobby and shop (UI/LobbyFoley.cs).
    public partial class AudioService
    {
        private Dictionary<string,AudioClip> comicClips;
        private readonly AudioSource[] comicVoices=new AudioSource[6];
        private int comicVoice;

        private void PrepareComic()
        {
            if(comicClips!=null) return;
            comicClips=new Dictionary<string,AudioClip>();
            foreach(var clip in Resources.LoadAll<AudioClip>("Audio/Comic")) comicClips[clip.name]=clip;
            for(int i=0;i<comicVoices.Length;i++)
            {
                var source=comicVoices[i]=gameObject.AddComponent<AudioSource>();
                source.playOnAwake=false;
                source.outputAudioMixerGroup=sfxSource.outputAudioMixerGroup;
                source.priority=100;
            }
            CarHunt.Hijacked+=HuntCount;
            MapStars.Won+=StarWon;
        }

        private void DisposeComic()
        {
            CarHunt.Hijacked-=HuntCount;
            MapStars.Won-=StarWon;
            foreach(var voice in comicVoices) if(voice) Destroy(voice);
        }

        /// False when there is no such clip, so the caller can fall back on another sound.
        /// duck: seconds the music steps back for a big moment.
        internal static bool Comic(string sound,float gain,float pitch=1f,float duck=0f) =>
            ServiceLocator.TryGet<IAudioService>(out var found) && found is AudioService s && s.PlayComic(sound,gain,pitch,duck);

        private bool PlayComic(string sound,float gain,float pitch=1f,float duck=0f)
        {
            PrepareComic();
            if(!comicClips.TryGetValue(sound,out var clip)) return false;
            if(!IsSFXEnabled || sfxVolume<=0f) return true;
            // The same sound twice at almost the same time is only louder, not more.
            float now=UnityEngine.Time.unscaledTime;
            if(playedAt.TryGetValue(sound,out float last) && now-last<.12f) return true;
            int rank=Rank(sound);
            if(rank>0)
            {
                if(rank>=waitingRank) { waiting=(sound,gain,pitch,duck); waitingRank=rank; }
                return true;
            }
            playedAt[sound]=now;
            if(sound is "Boom" or "Safe" or "Snow" or "Yell") Loud(.5f);
            Sound(clip,gain,pitch,duck);
            return true;
        }

        // One thing at a time: after a big sound the small ones (coins, near misses) step back for a moment.
        private readonly Dictionary<string,float> playedAt=new Dictionary<string,float>();
        private float loudUntil;
        private void Loud(float seconds) => loudUntil=Mathf.Max(loudUntil,UnityEngine.Time.unscaledTime+seconds);
        private bool Busy => UnityEngine.Time.unscaledTime<Mathf.Max(loudUntil,duckUntil);

        // News of the run, in rising order. A landing can bring several at once: only the biggest is heard, just after the blow of the landing.
        private static int Rank(string sound) => sound switch { "Count"=>1, "Mission"=>2, "Title"=>3, "Win"=>4, _=>0 };
        private const float AfterLanding=.24f, NewsGap=.45f;
        private (string sound,float gain,float pitch,float duck) waiting;
        private int waitingRank, toldRank;
        private float landedAt=-9f, toldAt=-9f;

        /// Every frame, after the events of the one before.
        private void TellNews()
        {
            float now=UnityEngine.Time.unscaledTime;
            if(waitingRank==0 || now<landedAt+AfterLanding) return;
            if((now>toldAt+NewsGap || waitingRank>toldRank) && comicClips.TryGetValue(waiting.sound,out var clip))
            {
                Sound(clip,waiting.gain,waiting.pitch,waiting.duck);
                toldAt=now;
                Loud(.5f);
                toldRank=waitingRank;
            }
            waitingRank=0;
        }

        /// Down on a car: news waits for the blow, small sounds step back. The sound itself is in HandleCatchLanded.
        private void Landed()
        {
            landedAt=UnityEngine.Time.unscaledTime;
            Loud(.4f);
        }

        private void Sound(AudioClip clip,float gain,float pitch,float duck)
        {
            // Each voice has one pitch, so sounds take turns.
            var source=comicVoices[comicVoice=(comicVoice+1)%comicVoices.Length];
            source.pitch=pitch;
            source.volume=sfxVolume;
            source.PlayOneShot(clip,gain);
            if(duck>0f) duckUntil=Mathf.Max(duckUntil,UnityEngine.Time.unscaledTime+duck);
        }

        private void HuntCount(int car,int times) => PlayComic("Count",.5f,1f+.04f*Mathf.Min(times,9));
        // The star of a closing event comes with the fanfare of the strip.
        private void StarWon(int theme,int star) { if(star!=MapStars.Event) PlayComic("Count",.6f,1.3f); }

        /// A bounce starts with a spring, the wingsuit snaps open. The hook and the shark have their own sounds.
        private bool SkillJump()
        {
            var jump=driver && driver.CurrentState==driver.JumpingState ? driver.JumpingState : null;
            if(jump==null) return false;
            if(jump.IsRush) return PlayComic("Spring",.8f);
            if(jump.HasWings && !jump.IsSkyfangFlight) PlayComic("Wings",.7f);
            return false;
        }

        private static readonly float[] RingSteps={1f,1.122f,1.26f,1.335f,1.498f};
        private float lastRing=-9f;
        private int ringRow;

        /// Through a ring of the Green Hook (three coins for a paper one, six for a gold one): each ring in a row is a note higher.
        /// True when it was heard, then no coin rings over it. Kitsune's gates ring by themselves.
        private bool RingSound(int coins)
        {
            var jump=driver && driver.CurrentState==driver.JumpingState ? driver.JumpingState : null;
            if(coins is not (3 or 6) || jump==null || !jump.IsSwinging || jump.NineTails) return false;
            float now=UnityEngine.Time.unscaledTime;
            ringRow=now-lastRing<6f ? ringRow+1 : 0;
            lastRing=now;
            return PlayComic("Ring",coins==6 ? .85f : .65f,RingSteps[Mathf.Min(ringRow,RingSteps.Length-1)]);
        }

        internal void PlayChest() { if(!PlayComic("Chest",.8f)) PlayPaperSlide(); }
    }
}
