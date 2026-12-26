#if UNITY_EDITOR
using System.IO;
using HijackHighway.Data;
using UnityEditor;
using UnityEngine;

namespace HijackHighway.Editor
{
    /// <summary>
    /// Automatically optimizes audio import settings for 60 FPS mobile release
    /// (Streaming + Vorbis for BGM, DecompressOnLoad + Mono for short SFX)
    /// and wires all real clips into Resources/Audio/AudioLibraryConfig.asset!
    /// </summary>
    [InitializeOnLoad]
    public static class AudioLibrarySetupEditor
    {
        private const string BGM_DIR = "Assets/Art/Audio/BMG";
        private const string SFX_DIR = "Assets/Art/Audio/SFX";
        private const string RESOURCES_AUDIO_DIR = "Assets/Resources/Audio";
        private const string CONFIG_ASSET_PATH = RESOURCES_AUDIO_DIR + "/AudioLibraryConfig.asset";

        private const string SETUP_VERSION_KEY = "HijackHighway_AudioLibraryVersion";
        private const int CURRENT_VERSION = 5;

        static AudioLibrarySetupEditor()
        {
            EditorApplication.delayCall += AutoSetupIfNeeded;
        }

        private static void AutoSetupIfNeeded()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Directory.Exists(BGM_DIR) && !Directory.Exists(SFX_DIR)) return;

            int doneVersion = EditorPrefs.GetInt(SETUP_VERSION_KEY, 0);
            var existing = AssetDatabase.LoadAssetAtPath<AudioLibrarySO>(CONFIG_ASSET_PATH);

            if (existing == null || existing.gameplayBgm == null || doneVersion < CURRENT_VERSION)
            {
                SetupAudioLibraryAndCompression();
                EditorPrefs.SetInt(SETUP_VERSION_KEY, CURRENT_VERSION);
            }
        }

        [MenuItem("Hijack Highway/Setup Audio Library & Mobile Compression")]
        public static void SetupAudioLibraryAndCompression()
        {
            if (!Directory.Exists(RESOURCES_AUDIO_DIR))
            {
                Directory.CreateDirectory(RESOURCES_AUDIO_DIR);
                AssetDatabase.Refresh();
            }

            AudioLibrarySO lib = AssetDatabase.LoadAssetAtPath<AudioLibrarySO>(CONFIG_ASSET_PATH);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<AudioLibrarySO>();
                AssetDatabase.CreateAsset(lib, CONFIG_ASSET_PATH);
            }

            // 1. Optimize & Wire BGM Clips (Streaming = near-zero RAM on Mobile!)
            lib.lobbyBgm = LoadAndOptimizeBgm($"{BGM_DIR}/sanh_funk.ogg");
            lib.gameplayBgm = LoadAndOptimizeBgm($"{BGM_DIR}/chay_breakbeat.ogg");
            lib.intenseZoneBgm = lib.gameplayBgm;

            // Run playlist: each track plays through, then crossfades into the next.
            lib.runPlaylist = new[]
            {
                lib.gameplayBgm,
                LoadAndOptimizeBgm($"{BGM_DIR}/moodmode-retro-funk-groove-and-upbeat-274955.mp3"),
                LoadAndOptimizeBgm($"{BGM_DIR}/moodmode-quirky-retro-funk-236124.mp3"),
                LoadAndOptimizeBgm($"{BGM_DIR}/moodmode-the-typo-281337.mp3"),
                LoadAndOptimizeBgm($"{BGM_DIR}/moodmode-wild-splatter-179329.mp3")
            };
            lib.lobbyPlaylist = new[] { lib.lobbyBgm, LoadAndOptimizeBgm($"{BGM_DIR}/nhac_sanh.ogg") };

            // 2. Optimize & Wire SFX Clips (DecompressOnLoad + Mono = instant playback, 50% smaller RAM!)
            lib.clickSfx = LoadAndOptimizeSfx($"{SFX_DIR}/click.wav");
            lib.coinSfx = LoadAndOptimizeSfx($"{SFX_DIR}/coin.wav");
            lib.jumpSfx = LoadAndOptimizeSfx($"{SFX_DIR}/jump.wav");
            lib.hijackSfx = LoadAndOptimizeSfx($"{SFX_DIR}/hijack.wav");
            lib.crashSfx = LoadAndOptimizeSfx($"{SFX_DIR}/crash.wav");
            lib.sirenSfx = LoadAndOptimizeSfx($"{SFX_DIR}/siren.wav");

            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[AudioLibrarySetupEditor] Optimized and wired all BGM (2 lobby + 5 run tracks) + 6 SFX clips into Resources/Audio/AudioLibraryConfig.asset!");
        }

        private static AudioClip LoadAndOptimizeBgm(string assetPath)
        {
            if (!File.Exists(assetPath)) return null;

            var importer = AssetImporter.GetAtPath(assetPath) as AudioImporter;
            if (importer != null)
            {
                AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                bool dirty = false;

                if (settings.loadType != AudioClipLoadType.Streaming)
                {
                    settings.loadType = AudioClipLoadType.Streaming;
                    dirty = true;
                }
                if (settings.compressionFormat != AudioCompressionFormat.Vorbis)
                {
                    settings.compressionFormat = AudioCompressionFormat.Vorbis;
                    dirty = true;
                }
                if (Mathf.Abs(settings.quality - 0.6f) > 0.05f)
                {
                    settings.quality = 0.6f;
                    dirty = true;
                }

                if (dirty)
                {
                    importer.defaultSampleSettings = settings;
                    importer.loadInBackground = true;
                    importer.SaveAndReimport();
                }
            }

            return AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
        }

        private static AudioClip LoadAndOptimizeSfx(string assetPath)
        {
            if (!File.Exists(assetPath)) return null;

            var importer = AssetImporter.GetAtPath(assetPath) as AudioImporter;
            if (importer != null)
            {
                AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                bool dirty = false;

                if (!importer.forceToMono)
                {
                    importer.forceToMono = true;
                    dirty = true;
                }
                if (settings.loadType != AudioClipLoadType.DecompressOnLoad)
                {
                    settings.loadType = AudioClipLoadType.DecompressOnLoad;
                    dirty = true;
                }
                if (settings.compressionFormat != AudioCompressionFormat.Vorbis)
                {
                    settings.compressionFormat = AudioCompressionFormat.Vorbis;
                    dirty = true;
                }
                if (Mathf.Abs(settings.quality - 0.72f) > 0.05f)
                {
                    settings.quality = 0.72f;
                    dirty = true;
                }

                if (dirty)
                {
                    importer.defaultSampleSettings = settings;
                    importer.SaveAndReimport();
                }
            }

            return AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
        }
    }
}
#endif
