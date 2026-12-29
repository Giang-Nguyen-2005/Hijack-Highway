using System.Collections;
using HijackHighway.Core;
using HijackHighway.Data;
using HijackHighway.Gameplay.Environment;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Vehicles;
using HijackHighway.Systems.Save;
using UnityEngine;

namespace HijackHighway.Systems.Audio
{
    /// <summary>
    /// Store-Grade Audio Service powered by Resources/Audio/AudioLibraryConfig:
    /// - Smooth BGM crossfading: Lobby playlist <-> run playlist (AudioLibrarySO), each track plays through then overlap-crossfades into the next
    /// - Dedicated Coin SFX channel with streak pitch-scaling so coins never distort Jump/Hijack/Crash SFX
    /// - Real WAV SFX playback (click, coin, jump, hijack, crash, siren) with procedural synth fallback for unmapped cues
    /// - Constant music tempo and GameOver volume ducking
    /// </summary>
    public partial class AudioService : MonoBehaviour, IAudioService
    {
        private const string AUDIO_LIBRARY_RESOURCE_PATH = "Audio/AudioLibraryConfig";

        [Header("Audio Sources")]
        [SerializeField] private AudioSource bgmSource;
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioSource coinSfxSource;

        [Header("Optional Manual Clip Overrides (Auto-loaded from AudioLibraryConfig)")]
        [SerializeField] private AudioClip customLobbyBgmClip;
        [SerializeField] private AudioClip customBgmClip;
        [SerializeField] private AudioClip customIntenseBgmClip;
        [SerializeField] private AudioClip customJumpClip;
        private AudioSource catchSource;
        private AudioClip safeCatch, sweetCatch, redlineCatch;
        [SerializeField] private AudioClip customCrashClip;
        [SerializeField] private AudioClip customCoinClip;
        [SerializeField] private AudioClip customSkillClip;
        [SerializeField] private AudioClip customUiClickClip;

        [Header("Volume Defaults")]
        [Range(0f, 1f)] [SerializeField] private float bgmVolume = 0.55f;
        [Range(0f, 1f)] [SerializeField] private float sfxVolume = 0.95f;

        public bool IsBGMEnabled { get; private set; } = true;
        public bool IsSFXEnabled { get; private set; } = true;

        private AudioLibrarySO audioLibrary;
        private AudioClip synthNearMissClip;
        private AudioClip synthPowerupClip;
        private AudioClip synthFallbackClickClip;
        private AudioClip synthShutterClip;
        private AudioClip synthPaperSlideClip;
        private AudioClip synthStampImpactClip;

        private Coroutine bgmCrossfadeCoroutine;
        private AudioSource bgmTailSource; // previous track while a playlist crossfade overlaps
        private const float PlaylistCrossfadeSeconds = 2.6f;
        private int playlistIndex = -1, lobbyIndex = -1;
        private float bgmDuckMultiplier = 1.0f;
        private float coinStreakPitch = 1.0f;
        private float lastCoinTime = -10f;

        private AudioSource engine, turnSource;
        private AudioClip motor, lowTank, emptyTank, direction, turnOk, turnGreat, turnMiss, runEnd;
        private PlayerController driver;
        private BaseVehicle ride;
        private VehicleRageController tank;
        private int version, warningStage;
        private float duckUntil, nextImpact, nextNearMiss, nextLookup;
        private float lastImpactGain;

        private void CreateDriveAudio()
        {
            AudioSource Channel()
            {
                var channel = gameObject.AddComponent<AudioSource>();
                channel.playOnAwake = false;
                channel.outputAudioMixerGroup = sfxSource.outputAudioMixerGroup;
                return channel;
            }
            engine = Channel();
            PrepareStreetAudio();
            turnSource = Channel();
            // Integer cycles over one second keep the seam continuous at any pitch.
            motor = CreateToneClip("Road motor", 22050, 1f, (t, _) =>
            {
                float phase = 2f * Mathf.PI * t;
                float rev = 72f * phase + .15f * Mathf.Sin(3f * phase);
                return (.43f * Mathf.Sin(rev) + .24f * Mathf.Sin(2f * rev) +
                        .1f * Mathf.Sin(3f * rev)) * (.88f + .1f * Mathf.Sin(9f * phase));
            });
            engine.clip = motor;
            engine.loop = true;
            engine.volume = 0f;
            lowTank = Notes("Fuel low", .115f, 880, 660);
            emptyTank = Notes("Fuel critical", .085f, 990, 990, 990);
            direction = Notes("Turn now", .105f, 587, 880);
            turnOk = Notes("Exit", .09f, 523, 784);
            turnGreat = Notes("Perfect exit", .085f, 659, 988, 1319);
            turnMiss = Notes("Missed exit", .13f, 392, 294);
            runEnd = Notes("Run end", .16f, 494, 370, 294, 247);
        }

        private AudioClip Notes(string label, float step, params float[] notes)
        {
            return CreateToneClip(label, 22050, step * notes.Length, (t, _) =>
            {
                int index = Mathf.Min((int)(t / step), notes.Length - 1);
                float local = t - index * step;
                float phase = 2f * Mathf.PI * notes[index] * local;
                float envelope = Mathf.Sin(Mathf.PI * local / step) * Mathf.Exp(-1.6f * local / step);
                return envelope * (.74f * Mathf.Sin(phase) + .14f * Mathf.Sin(2f * phase));
            });
        }

        private void DisposeDriveAudio()
        {
            DisposeStreetAudio();
            Destroy(motor); Destroy(lowTank); Destroy(emptyTank); Destroy(direction);
            Destroy(turnOk); Destroy(turnGreat); Destroy(turnMiss); Destroy(runEnd);
            Destroy(engine); Destroy(turnSource);
        }

        private void PlayImpact(float gain)
        {
            if (UnityEngine.Time.unscaledTime < nextImpact && gain <= lastImpactGain) return;
            lastImpactGain = gain;
            nextImpact = UnityEngine.Time.unscaledTime + .12f;
            Loud(.35f);
            PlaySFX(customCrashClip, gain);
        }

        private void Signal(AudioClip clip, float gain, float duckSeconds, bool heavy = false)
        {
            if (IsSFXEnabled && sfxVolume > 0f && clip != null)
            {
                PlaySFX(clip, gain);
                duckUntil = Mathf.Max(duckUntil, UnityEngine.Time.unscaledTime + duckSeconds);
            }
            if (ServiceLocator.TryGet<HapticService>(out var hap)) hap.TriggerImpactHaptic(heavy);
        }

        private void PlayChase() => Signal(customSkillClip != null ? customSkillClip : direction, .47f, .65f);

        private void PlayTurnPrompt(int side)
        {
            if (IsSFXEnabled && sfxVolume > 0f)
            {
                turnSource.panStereo = side * .55f;
                turnSource.PlayOneShot(direction, .9f);
                duckUntil = UnityEngine.Time.unscaledTime + .55f;
            }
            if (ServiceLocator.TryGet<HapticService>(out var hap)) hap.TriggerImpactHaptic(false);
        }

        private void PlayTurnResult(int grade)
        {
            turnSource.Stop();
            if(grade>0) StreetCue(skid,.36f);
            Signal(grade == 3 ? turnGreat : grade == 2 ? turnOk : turnMiss, .8f, .35f, grade == 3);
        }

        private void Update()
        {
            // Runs in pause/game over too, so a track ending mid-pause still hands over to the next.
            AdvancePlaylistIfEnding();
            TellNews();
            if (GameSessionManager.Instance?.CurrentState != SessionState.Playing) { UpdateMenuDuck(); return; }
            float now = UnityEngine.Time.unscaledTime;
            float dt = UnityEngine.Time.unscaledDeltaTime;
            if (bgmCrossfadeCoroutine == null && IsBGMEnabled)
            {
                float target = bgmVolume * bgmDuckMultiplier * (now < duckUntil ? .58f : 1f);
                bgmSource.volume = Mathf.MoveTowards(bgmSource.volume, target, dt * (now < duckUntil ? 4f : 1.2f));
            }
            if (driver == null && now >= nextLookup)
            {
                driver = FindFirstObjectByType<PlayerController>();
                nextLookup = now + 1f;
            }
            BaseVehicle car = driver != null ? driver.CurrentVehicle : null;
            bool riding = car != null && car.IsOperational && car.IsPlayerHijacked &&
                driver.CurrentState == driver.RidingState;
            float gain = 0f;
            UpdateStreetAudio(riding ? car : null,dt);
            if (riding)
            {
                if (car != ride || car.SpawnVersion != version)
                {
                    ride = car;
                    version = car.SpawnVersion;
                    SelectMotor(car);
                    tank = car.GetComponent<VehicleRageController>();
                    warningStage = 0;
                }
                float speed = Mathf.InverseLerp(5f, 40f, car.CurrentForwardSpeed);
                UpdateMotor(car,speed,dt);
                if (IsSFXEnabled) gain = sfxVolume * (.075f + speed * .08f);
                if (tank != null && CasualUpgradeHelper.ActiveFeverPowerupTimer <= 0f && HighwayActionDirector.Instance?.OnExitApproach(car) != true)
                {
                    float fuel = tank.FuelNormalized;
                    if (fuel > .45f) warningStage = 0;
                    if (fuel <= .1f && warningStage < 2)
                    {
                        warningStage = 2;
                        Signal(emptyTank, .78f, .4f);
                    }
                    else if (fuel <= .3f && warningStage == 0)
                    {
                        warningStage = 1;
                        PlaySFX(lowTank, .66f);
                    }
                }
            }
            else ride = null;
            engine.volume = Mathf.MoveTowards(engine.volume, gain, dt * 1.5f);
            if (gain > 0 && !engine.isPlaying) engine.Play();
            if (gain == 0 && engine.volume == 0 && engine.isPlaying) engine.Stop();
        }

        private void Awake()
        {
            ServiceLocator.Register<IAudioService>(this);

            if (bgmSource == null)
            {
                bgmSource = gameObject.AddComponent<AudioSource>();
                bgmSource.loop = true;
                bgmSource.playOnAwake = false;
            }
            bgmTailSource = gameObject.AddComponent<AudioSource>();
            bgmTailSource.playOnAwake = false;
            bgmTailSource.loop = true;
            bgmTailSource.outputAudioMixerGroup = bgmSource.outputAudioMixerGroup;
            bgmTailSource.priority = bgmSource.priority;

            if (sfxSource == null)
            {
                sfxSource = gameObject.AddComponent<AudioSource>();
                sfxSource.playOnAwake = false;
            }

            if (coinSfxSource == null)
            {
                coinSfxSource = gameObject.AddComponent<AudioSource>();
                coinSfxSource.playOnAwake = false;
            }

            audioLibrary = Resources.Load<AudioLibrarySO>(AUDIO_LIBRARY_RESOURCE_PATH);
            ApplyLibraryIfPresent();
            SynthesizeTinyUtilityCues();
            CreateDriveAudio();
            catchSource = gameObject.AddComponent<AudioSource>();
            catchSource.playOnAwake = false;
            catchSource.outputAudioMixerGroup = sfxSource.outputAudioMixerGroup;
            safeCatch = CreateCatchCue("Catch Soft", 0);
            sweetCatch = CreateCatchCue("Catch Mint", 1);
            redlineCatch = CreateCatchCue("Catch Gold", 2);
        }

        private void ApplyLibraryIfPresent()
        {
            if (audioLibrary == null) return;

            if (customLobbyBgmClip == null) customLobbyBgmClip = audioLibrary.lobbyBgm;
            if (customBgmClip == null) customBgmClip = audioLibrary.gameplayBgm;
            if (customIntenseBgmClip == null) customIntenseBgmClip = audioLibrary.intenseZoneBgm;
            if (customUiClickClip == null) customUiClickClip = audioLibrary.clickSfx;
            if (customCoinClip == null) customCoinClip = audioLibrary.coinSfx;
            if (customJumpClip == null) customJumpClip = audioLibrary.jumpSfx;
            if (customCrashClip == null) customCrashClip = audioLibrary.crashSfx;
            if (customSkillClip == null) customSkillClip = audioLibrary.sirenSfx;
        }

        private void Start()
        {
            if (ServiceLocator.TryGet<ISaveService>(out var save) && save is JsonSaveService jsonSave)
            {
                IsBGMEnabled = jsonSave.Data.bgmEnabled;
                IsSFXEnabled = jsonSave.Data.sfxEnabled;
            }

            RefreshSourceVolumes();

            // Subscribe to session state for Lobby vs Gameplay BGM transitions
            if (GameSessionManager.Instance != null)
            {
                GameSessionManager.Instance.OnSessionStateChanged += HandleSessionStateChanged;
                HandleSessionStateChanged(GameSessionManager.Instance.CurrentState);
            }
            else
            {
                CrossfadeToBGM(NextLobbyTrack());
            }

            PrepareComic();
            HighwayActionDirector.ChaseStarted += PlayChase;
            HighwayActionDirector.TurnPrompted += PlayTurnPrompt;
            HighwayActionDirector.TurnResolved += PlayTurnResult;
            // Subscribe to gameplay events
            PlayerController.OnPlayerJumpedGlobal += HandlePlayerJumped;
            PlayerController.OnCatchLanded += HandleCatchLanded;
            ExitCrash.Blast += ExitSound;
            BaseVehicle.OnAnyVehicleCrashed += HandleVehicleCrashed;
            BaseVehicle.OnNearMissTriggered += HandleNearMiss;
            BaseVehicle.OnSkillActivatedGlobal += HandleSkillActivated;
            BaseVehicle.OnAnyObstacleSmashed += HandleObstacleSmashed;
            HighwayCoin.OnCoinCollectedGlobal += HandleCoinCollected;
            HighwayPowerup.OnPowerupCollectedGlobal += HandlePowerupCollected;
            HighwayZoneDirector.OnZoneEnteredGlobal += HandleZoneEntered;
            ScoreManager.OnMissionCompletedGlobal += HandleMissionCompleted;
        }

        private void OnDestroy()
        {
            if (GameSessionManager.Instance != null)
            {
                GameSessionManager.Instance.OnSessionStateChanged -= HandleSessionStateChanged;
            }

            PlayerController.OnPlayerJumpedGlobal -= HandlePlayerJumped;
            PlayerController.OnCatchLanded -= HandleCatchLanded;
            HighwayActionDirector.ChaseStarted -= PlayChase;
            HighwayActionDirector.TurnPrompted -= PlayTurnPrompt;
            HighwayActionDirector.TurnResolved -= PlayTurnResult;
            DisposeDriveAudio();
            DisposeComic();
            Destroy(synthNearMissClip);
            Destroy(synthPowerupClip);
            Destroy(synthFallbackClickClip);
            Destroy(synthShutterClip);
            Destroy(synthPaperSlideClip);
            Destroy(synthStampImpactClip);
            Destroy(safeCatch);
            Destroy(sweetCatch);
            Destroy(redlineCatch);
            ExitCrash.Blast -= ExitSound;
            BaseVehicle.OnAnyVehicleCrashed -= HandleVehicleCrashed;
            BaseVehicle.OnNearMissTriggered -= HandleNearMiss;
            BaseVehicle.OnSkillActivatedGlobal -= HandleSkillActivated;
            BaseVehicle.OnAnyObstacleSmashed -= HandleObstacleSmashed;
            HighwayCoin.OnCoinCollectedGlobal -= HandleCoinCollected;
            HighwayPowerup.OnPowerupCollectedGlobal -= HandlePowerupCollected;
            HighwayZoneDirector.OnZoneEnteredGlobal -= HandleZoneEntered;
            ScoreManager.OnMissionCompletedGlobal -= HandleMissionCompleted;

            ServiceLocator.Unregister<IAudioService>();
        }

        private void HandleSessionStateChanged(SessionState state)
        {
            if (state != SessionState.Playing)
            {
                StopStreetAudio();
                engine.Stop();
                turnSource.Stop();
                duckUntil = 0f;
            }
            switch (state)
            {
                case SessionState.WaitingToStart:
                    bgmDuckMultiplier = 1.0f;
                    CrossfadeToBGM(IsLobbyTrack(bgmSource.clip) ? bgmSource.clip : NextLobbyTrack());
                    break;

                case SessionState.Playing:
                    bgmDuckMultiplier = 1.0f;
                    // Resume (unpause/revive) keeps the current run track; a fresh run starts the next playlist track.
                    AudioClip runClip = IsRunTrack(bgmSource.clip) ? bgmSource.clip : NextRunTrack();
                    CrossfadeToBGM(runClip != null ? runClip : customLobbyBgmClip);
                    break;

                case SessionState.Paused:
                    bgmDuckMultiplier = 0.40f;
                    RefreshSourceVolumes();
                    break;

                case SessionState.GameOver:
                    bgmDuckMultiplier = 0.32f;
                    PlaySFX(runEnd, .65f);
                    RefreshSourceVolumes();
                    break;
            }
        }

        private bool IsRunTrack(AudioClip clip) => InPlaylist(audioLibrary != null ? audioLibrary.runPlaylist : null, clip, customBgmClip);
        private bool IsLobbyTrack(AudioClip clip) => InPlaylist(audioLibrary != null ? audioLibrary.lobbyPlaylist : null, clip, customLobbyBgmClip);

        private static bool InPlaylist(AudioClip[] list, AudioClip clip, AudioClip fallback)
        {
            if (clip == null) return false;
            if (list == null || list.Length == 0) return clip == fallback;
            return System.Array.IndexOf(list, clip) >= 0;
        }

        /// <summary>Advances the run playlist, skipping empty slots. Falls back to the gameplay BGM.</summary>
        private AudioClip NextRunTrack() => NextInPlaylist(audioLibrary != null ? audioLibrary.runPlaylist : null, ref playlistIndex, customBgmClip);
        private AudioClip NextLobbyTrack() => NextInPlaylist(audioLibrary != null ? audioLibrary.lobbyPlaylist : null, ref lobbyIndex,
            customLobbyBgmClip != null ? customLobbyBgmClip : customBgmClip);

        private static AudioClip NextInPlaylist(AudioClip[] list, ref int index, AudioClip fallback)
        {
            if (list != null)
            {
                for (int i = 0; i < list.Length; i++)
                {
                    index = (index + 1) % list.Length;
                    if (list[index] != null) return list[index];
                }
            }
            return fallback;
        }

        /// <summary>When the current run or lobby track nears its end, crossfade into the next one in its playlist.</summary>
        private void AdvancePlaylistIfEnding()
        {
            if (bgmCrossfadeCoroutine != null || bgmSource == null || !bgmSource.isPlaying) return;
            AudioClip clip = bgmSource.clip;
            bool run = IsRunTrack(clip);
            if (!run && !IsLobbyTrack(clip) || clip.length <= PlaylistCrossfadeSeconds * 2f) return;
            // The next track is booked a little ahead, so it comes in exactly PlaylistCrossfadeSeconds before the end:
            // the lobby tracks are cut to meet there on the beat (Tools/Audio/lobby_music.py).
            float left = clip.length - PlaylistCrossfadeSeconds - bgmSource.time;
            if (left > .5f) return;

            AudioClip next = run ? NextRunTrack() : NextLobbyTrack();
            // Single-track playlist: the source loops on its own.
            if (next != null && next != clip) CrossfadeToBGM(next, PlaylistCrossfadeSeconds, Mathf.Max(0f, left));
        }

        private void CrossfadeToBGM(AudioClip targetClip, float fadeSeconds = 0.5f, float wait = 0f)
        {
            if (targetClip == null || bgmSource == null) return;
            if (bgmSource.clip == targetClip && bgmSource.isPlaying)
            {
                // A crossfade towards this same clip is already running: let it finish.
                if (bgmCrossfadeCoroutine == null) RefreshSourceVolumes();
                return;
            }

            if (bgmCrossfadeCoroutine != null) StopCoroutine(bgmCrossfadeCoroutine);
            bgmCrossfadeCoroutine = null;
            if (bgmTailSource != null && bgmTailSource.isPlaying) bgmTailSource.Stop();

            bool overlap = fadeSeconds >= 1f && bgmTailSource != null && bgmSource.isPlaying && bgmSource.volume > 0.01f;
            bgmCrossfadeCoroutine = StartCoroutine(overlap
                ? OverlapCrossfadeRoutine(targetClip, fadeSeconds, wait)
                : CrossfadeRoutine(targetClip, fadeSeconds));
        }

        /// <summary>
        /// Equal-power crossfade: the old track keeps playing on the tail source and fades out
        /// while the new one fades in from its start, so district changes never dip to silence.
        /// </summary>
        private IEnumerator OverlapCrossfadeRoutine(AudioClip nextClip, float fadeSeconds, float wait)
        {
            (bgmSource, bgmTailSource) = (bgmTailSource, bgmSource);
            float tailStart = bgmTailSource.volume;

            bgmSource.pitch = 1f;
            bgmSource.clip = nextClip;
            bgmSource.loop = true;
            bgmSource.volume = 0f;
            if (IsBGMEnabled) bgmSource.PlayScheduled(AudioSettings.dspTime + wait);

            float t = -wait;
            while (t < fadeSeconds)
            {
                t += UnityEngine.Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / fadeSeconds);
                float target = IsBGMEnabled ? bgmVolume * bgmDuckMultiplier : 0f;
                bgmSource.volume = target * Mathf.Sin(k * Mathf.PI * 0.5f);
                bgmTailSource.volume = IsBGMEnabled ? tailStart * Mathf.Cos(k * Mathf.PI * 0.5f) : 0f;
                yield return null;
            }

            bgmTailSource.Stop();
            bgmTailSource.clip = null;
            RefreshSourceVolumes();
            bgmCrossfadeCoroutine = null;
        }

        private IEnumerator CrossfadeRoutine(AudioClip nextClip, float fadeSeconds)
        {
            float targetVol = IsBGMEnabled ? bgmVolume * bgmDuckMultiplier : 0f;

            if (bgmSource.isPlaying && bgmSource.volume > 0.01f)
            {
                float startVol = bgmSource.volume;
                float t = 0f;
                while (t < fadeSeconds * 0.5f)
                {
                    t += UnityEngine.Time.unscaledDeltaTime;
                    bgmSource.volume = Mathf.Lerp(IsBGMEnabled ? startVol : 0f, 0f, t / (fadeSeconds * 0.5f));
                    yield return null;
                }
            }

            bgmSource.pitch = 1f;
            bgmSource.clip = nextClip;
            bgmSource.loop = true;
            bgmSource.volume = 0f;
            if (IsBGMEnabled) bgmSource.Play();

            float elapsed = 0f;
            while (elapsed < fadeSeconds * 0.5f)
            {
                elapsed += UnityEngine.Time.unscaledDeltaTime;
                targetVol = IsBGMEnabled ? bgmVolume * bgmDuckMultiplier : 0f;
                bgmSource.volume = Mathf.Lerp(0f, targetVol, elapsed / (fadeSeconds * 0.5f));
                yield return null;
            }

            RefreshSourceVolumes();
            bgmCrossfadeCoroutine = null;
        }


        private void HandlePlayerJumped()
        {
            if (!SkillJump()) PlaySFX(customJumpClip, 0.65f);
        }

        private void HandleCatchLanded(CatchFeedback result)
        {
            Landed();
            if (!IsSFXEnabled || catchSource == null) return;
            var clip = result.Perfect || result.Grade == CatchGrade.Redline ? redlineCatch :
                result.Grade == CatchGrade.Sweet ? sweetCatch : safeCatch;
            catchSource.pitch = Mathf.Pow(2f, (Mathf.Clamp(result.Combo - 1, 0, 7) + (result.Perfect ? 1 : 0)) / 12f);
            catchSource.volume = sfxVolume;
            catchSource.PlayOneShot(clip);
            if(result.Perfect && audioLibrary && audioLibrary.hijackSfx && UnityEngine.Time.unscaledTime>=nextPerfect)
            {
                nextPerfect=UnityEngine.Time.unscaledTime+1.5f;
                StreetCue(audioLibrary.hijackSfx,.24f);
            }
        }

        // A descending rubbery thump and staggered bell tones. Generated once at startup.
        private AudioClip CreateCatchCue(string label, int bells)
        {
            return CreateToneClip(label, 22050, 0.26f + 0.07f * bells, (t, duration) =>
            {
                const float tau = 2f * Mathf.PI;
                // Low body plus a short upper knock that survives phone speakers.
                float phase = tau * (75f * t + 2.3f * (1f - Mathf.Exp(-82f * t)));
                float sound = (0.53f * Mathf.Sin(phase) + 0.27f * Mathf.Sin(2f * phase)
                    + 0.12f * Mathf.Sin(3f * phase)) * Mathf.Exp(-18f * t);
                sound += 0.13f * Mathf.Sin(tau * 920f * t) * Mathf.Exp(-135f * t);
                for (int i = 0; i <= bells; i++)
                {
                    float age = t - 0.018f - i * 0.054f;
                    if (age <= 0f) continue;
                    float note = i == 0 ? 523.25f : i == 1 ? 784f : 1046.5f;
                    sound += 0.21f * Mathf.Sin(tau * note * age) * Mathf.Exp(-19f * age)
                        * Mathf.Clamp01(age * 320f);
                }
                return Mathf.Clamp(sound, -0.98f, 0.98f) * Mathf.Clamp01(t * 800f) * Mathf.Clamp01((duration - t) * 100f);
            });
        }

        private void ExitSound(BaseVehicle car,Vector3 position,bool primary)
        {
            PlayImpact(primary ? .78f : .34f);
        }

        private void HandleVehicleCrashed(BaseVehicle vehicle)
        {
            if (vehicle != null && !vehicle.FuelFailure) PlayImpact(1f);
        }

        private void HandleObstacleSmashed(BaseVehicle src, Vector3 pos)
        {
            PlayImpact(.42f);
        }

        private void HandleNearMiss(Vector3 pos)
        {
            // Weaving through traffic brings many at once: one is enough, and none over a bigger sound.
            if (UnityEngine.Time.unscaledTime < nextNearMiss || Busy) return;
            nextNearMiss = UnityEngine.Time.unscaledTime + .9f;
            if (!PlayComic("NearMiss", .38f, Random.Range(.94f, 1.08f))) PlaySFX(synthNearMissClip, .56f);
        }

        private void HandleSkillActivated(string skillLabel)
        {
            bool isPoliceSiren = !string.IsNullOrEmpty(skillLabel) && skillLabel.ToUpperInvariant().Contains("SIREN");
            if (!isPoliceSiren && PlayComic("Skill", .7f)) return;
            AudioClip clip = (isPoliceSiren && customSkillClip != null) ? customSkillClip : (synthPowerupClip != null ? synthPowerupClip : customSkillClip);
            PlaySFX(clip, 0.95f);
        }

        private void HandleMissionCompleted(string msg)
        {
            if (!PlayComic("Mission", .7f, 1f, .8f)) PlaySFX(synthPowerupClip, 1.0f);
        }

        private void HandlePowerupCollected(CasualPowerupType type, string msg)
        {
            // A skill won from a violet truck is silent (the user disliked its sound): the landing and the name on screen tell it.
            if (type >= CasualPowerupType.Bounce) return;
            if (!PlayComic("Pickup", .7f)) PlaySFX(synthPowerupClip, 0.95f);
        }

        private void HandleZoneEntered(int zone, string zoneName, int coins)
        {
            // The strip with the name of the map has its own sound (CutInPresenter).
            if (!comicClips.ContainsKey("Title")) PlaySFX(synthPowerupClip, 1.0f);
        }

        private void HandleCoinCollected(Vector3 pos, int val)
        {
            if (RingSound(val)) return;
            if (!IsSFXEnabled || customCoinClip == null || coinSfxSource == null) return;

            float now = UnityEngine.Time.unscaledTime;
            if (now - lastCoinTime < .09f) return;
            if (now - lastCoinTime < 0.55f)
            {
                coinStreakPitch = Mathf.Min(1.42f, coinStreakPitch + 0.05f);
            }
            else
            {
                coinStreakPitch = 1.0f;
            }
            lastCoinTime = now;

            coinSfxSource.pitch = coinStreakPitch;
            coinSfxSource.PlayOneShot(customCoinClip, Busy ? .14f : .36f);
        }

        public void PlayBGM(AudioClip clip, bool loop = true)
        {
            if (clip == null || bgmSource == null) return;
            bgmSource.loop = loop;
            CrossfadeToBGM(clip);
        }

        public void StopBGM()
        {
            if (bgmCrossfadeCoroutine != null) StopCoroutine(bgmCrossfadeCoroutine);
            bgmCrossfadeCoroutine = null;
            if (bgmTailSource != null) bgmTailSource.Stop();
            if (bgmSource != null && bgmSource.isPlaying) bgmSource.Stop();
        }

        public void PlaySFX(AudioClip clip, float volumeScale = 1.0f)
        {
            if (!IsSFXEnabled || clip == null || sfxSource == null) return;
            sfxSource.PlayOneShot(clip, volumeScale);
        }

        internal void PlayGarageUnlock() => PlaySFX(synthPowerupClip,.82f);

        public void PlayUIClick()
        {
            PlaySFX(customUiClickClip != null ? customUiClickClip : synthFallbackClickClip, 0.85f);
        }

        public void PlayCameraShutter()
        {
            PlaySFX(synthShutterClip, 0.92f);
        }

        public void PlayPaperSlide()
        {
            PlaySFX(synthPaperSlideClip, 0.62f);
        }

        public void PlayStampImpact()
        {
            PlaySFX(synthStampImpactClip, 0.98f);
        }

        public void SetBGMVolume(float volume)
        {
            bgmVolume = Mathf.Clamp01(volume);
            RefreshSourceVolumes();
        }

        public void SetSFXVolume(float volume)
        {
            sfxVolume = Mathf.Clamp01(volume);
            RefreshSourceVolumes();
        }

        public void SetBGMEnabled(bool enabled)
        {
            IsBGMEnabled = enabled;
            RefreshSourceVolumes();
            if (IsBGMEnabled && bgmSource != null && bgmSource.clip != null && !bgmSource.isPlaying)
            {
                bgmSource.Play();
            }

            if (ServiceLocator.TryGet<ISaveService>(out var save) && save is JsonSaveService jsonSave)
            {
                jsonSave.Data.bgmEnabled = enabled;
                jsonSave.SaveAll();
            }
        }

        public void SetSFXEnabled(bool enabled)
        {
            IsSFXEnabled = enabled;
            RefreshSourceVolumes();

            if (ServiceLocator.TryGet<ISaveService>(out var save) && save is JsonSaveService jsonSave)
            {
                jsonSave.Data.sfxEnabled = enabled;
                jsonSave.SaveAll();
            }
        }

        private void RefreshSourceVolumes()
        {
            if (bgmSource != null) bgmSource.volume = IsBGMEnabled ? (bgmVolume * bgmDuckMultiplier) : 0f;
            if (bgmTailSource != null && !IsBGMEnabled) bgmTailSource.volume = 0f;
            if (sfxSource != null) sfxSource.volume = IsSFXEnabled ? sfxVolume : 0f;
            if (turnSource != null) turnSource.volume = IsSFXEnabled ? sfxVolume : 0f;
            if(accents) accents.volume=IsSFXEnabled ? sfxVolume : 0;
            if (engine != null && (!IsSFXEnabled || sfxVolume<=0))
            {
                engine.Stop();
                StopStreetAudio();
            }
            if (catchSource != null) catchSource.volume = IsSFXEnabled ? sfxVolume : 0f;
            if (coinSfxSource != null) coinSfxSource.volume = IsSFXEnabled ? sfxVolume : 0f;
        }

        private void SynthesizeTinyUtilityCues()
        {
            const int sr = 22050;

            synthNearMissClip = CreateToneClip("Synth_NearMiss", sr, 0.16f, (t, dur) =>
            {
                float norm = t / dur;
                float freq = Mathf.Lerp(560f, 220f, norm);
                return Mathf.Sin(2f * Mathf.PI * freq * t) * Mathf.Sin(norm * Mathf.PI) * 0.42f;
            });

            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
            synthPowerupClip = CreateToneClip("Synth_Powerup", sr, 0.32f, (t, dur) =>
            {
                int idx = Mathf.Clamp(Mathf.FloorToInt((t / dur) * notes.Length), 0, notes.Length - 1);
                return Mathf.Sin(2f * Mathf.PI * notes[idx] * t) * (1f - (t / dur) * 0.45f) * 0.55f;
            });

            synthFallbackClickClip = CreateToneClip("Synth_Click", sr, 0.05f, (t, dur) =>
            {
                return Mathf.Sin(2f * Mathf.PI * 820f * t) * Mathf.Exp(-t * 70f) * 0.6f;
            });

            // Deterministic local RNG so gameplay UnityEngine.Random state is never touched
            var shutterRng = new System.Random(4109);
            synthShutterClip = CreateToneClip("Synth_CameraShutter", sr, 0.115f, (t, dur) =>
            {
                float noise = (float)(shutterRng.NextDouble() * 2.0 - 1.0);
                // Stage 1: sharp metallic mirror-flip click (0..22ms)
                float s1 = Mathf.Exp(-t * 175f) * (0.48f * noise + 0.34f * Mathf.Sin(2f * Mathf.PI * 2650f * t) + 0.18f * Mathf.Sin(2f * Mathf.PI * 4180f * t));
                // Stage 2: crisp mechanical shutter curtain return clack (38ms..110ms)
                float t2 = t - 0.038f;
                float s2 = t2 > 0f
                    ? Mathf.Exp(-t2 * 115f) * (0.40f * noise + 0.36f * Mathf.Sin(2f * Mathf.PI * 1480f * t2) + 0.22f * Mathf.Sin(2f * Mathf.PI * 620f * t2))
                    : 0f;
                float env = Mathf.Clamp01(t * 600f) * Mathf.Clamp01((dur - t) * 90f);
                return Mathf.Clamp((s1 + s2 * 0.88f) * 0.92f * env, -0.98f, 0.98f);
            });

            var paperRng = new System.Random(7331);
            float prevLp = 0f;
            float prevHp = 0f;
            synthPaperSlideClip = CreateToneClip("Synth_PaperSlide", sr, 0.15f, (t, dur) =>
            {
                float raw = (float)(paperRng.NextDouble() * 2.0 - 1.0);
                // Simple soft band-pass satin whoosh
                prevLp += 0.22f * (raw - prevLp);
                float high = raw - prevLp;
                prevHp += 0.55f * (high - prevHp);
                float norm = t / dur;
                float arch = Mathf.Sin(norm * Mathf.PI);
                float friction = prevHp * arch * (0.55f + 0.35f * norm);
                // Soft paper stop settle tap near tail
                float tapT = t - 0.115f;
                float tap = tapT > 0f ? Mathf.Sin(2f * Mathf.PI * 280f * tapT) * Mathf.Exp(-tapT * 95f) * 0.18f : 0f;
                return Mathf.Clamp((friction * 0.65f + tap), -0.92f, 0.92f);
            });

            var stampRng = new System.Random(8842);
            synthStampImpactClip = CreateToneClip("Synth_StampImpact", sr, 0.19f, (t, dur) =>
            {
                float noise = (float)(stampRng.NextDouble() * 2.0 - 1.0);
                // Heavy rubber stamp body thump (118Hz -> 44Hz rapid pitch drop)
                float phase = 2f * Mathf.PI * (44f * t + 1.85f * (1f - Mathf.Exp(-42f * t)));
                float body = (0.68f * Mathf.Sin(phase) + 0.24f * Mathf.Sin(2f * phase)) * Mathf.Exp(-19f * t);
                // Dry rubber-on-paper slap transient
                float slap = (0.42f * noise + 0.26f * Mathf.Sin(2f * Mathf.PI * 760f * t)) * Mathf.Exp(-110f * t);
                float env = Mathf.Clamp01(t * 900f) * Mathf.Clamp01((dur - t) * 65f);
                return Mathf.Clamp((body + slap) * 0.96f * env, -0.98f, 0.98f);
            });
        }

        private AudioClip CreateToneClip(string clipName, int sampleRate, float duration, System.Func<float, float, float> generator)
        {
            int sampleCount = Mathf.Max(64, Mathf.RoundToInt(sampleRate * duration));
            float[] samples = new float[sampleCount];
            for (int i = 0; i < sampleCount; i++)
            {
                float t = (float)i / sampleRate;
                samples[i] = generator(t, duration);
            }

            AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
