using UnityEngine;

namespace HijackHighway.Data
{
    /// <summary>
    /// Centralized Audio Library ScriptableObject loaded from Resources/Audio/AudioLibraryConfig.
    /// Maps Lobby BGM, Gameplay BGM, Intense Zone BGM, and all real SFX clips.
    /// </summary>
    [CreateAssetMenu(fileName = "AudioLibraryConfig", menuName = "Hijack Highway/Audio/Audio Library Config")]
    public class AudioLibrarySO : ScriptableObject
    {
        [Header("Background Music (Streaming)")]
        public AudioClip lobbyBgm;
        public AudioClip gameplayBgm;
        public AudioClip intenseZoneBgm;

        [Tooltip("Run music playlist: each track plays to its end, then crossfades into the next one. Empty slots are skipped; an empty list falls back to gameplay BGM.")]
        public AudioClip[] runPlaylist = new AudioClip[4];

        [Tooltip("Lobby music, played in turn like the run playlist. An empty list falls back to lobby BGM.")]
        public AudioClip[] lobbyPlaylist = new AudioClip[0];

        [Header("Sound Effects (DecompressOnLoad)")]
        public AudioClip clickSfx;
        public AudioClip coinSfx;
        public AudioClip jumpSfx;
        public AudioClip hijackSfx;
        public AudioClip crashSfx;
        public AudioClip sirenSfx;
    }
}
