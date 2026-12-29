using System;
using HijackHighway.Gameplay.Managers;
using UnityEngine;

namespace HijackHighway.Gameplay.Environment
{
    /// <summary>
    /// Dynamic Casual Biome / Zone Progression Director.
    /// Smoothly evolves sky color, directional sunlight, and distance fog at district boundaries
    /// (Downtown first, then the other seven in a new order every run),
    /// giving players constant visual novelty and short-term milestone coin rewards!
    /// </summary>
    public class HighwayZoneDirector : MonoBehaviour
    {
        public static HighwayZoneDirector Instance { get; private set; }
        public static event Action<int, string, int> OnZoneEnteredGlobal; // (zoneNumber, zoneName, rewardCoins)

        private const int RewardInterval = 220;
        public const int METERS_PER_ZONE = 1500;      // a bit more than a minute, whole blocks of 20 m
        private int paidInterval;

        // Preserve the original mesh palette IDs independently of driving order.
        internal const int Port = 4, Blossom = 5, Snow = 6, Canyon = 7;
        // The map picked in the lobby comes first, Downtown for a new player. The rest is shuffled for every run.
        internal static readonly int[] Route = {0,Blossom,1,Snow,2,Canyon,Port,3};
        private static int opener = -1;

        private static void Shuffle(int first)
        {
            int at = Array.IndexOf(Route, first);
            (Route[0],Route[at]) = (Route[at],Route[0]);
            for (int attempt = 0; attempt < 24; attempt++)
            {
                for (int i = Route.Length-1; i > 1; i--)
                {
                    int k = UnityEngine.Random.Range(1,i+1);
                    (Route[i],Route[k]) = (Route[k],Route[i]);
                }
                // The two night maps never follow each other, and two runs do not open alike.
                bool nights = false;
                for (int i = 1; i < Route.Length; i++)
                    nights |= Darkness[Route[i]] > .7f && Darkness[Route[i-1]] > .7f;
                if (!nights && Route[1] != opener) break;
            }
            opener = Route[1];
        }

        /// The player picked another map to start in. The street, the sky and the light change at once.
        internal void StartIn(int theme)
        {
            if (CurrentZoneNumber != 1 || Route[0] == theme) return;
            Shuffle(theme);
            ApplyZoneTargets(1);
            HeadlightWeight = Darkness[theme];
            SnapAtmosphereImmediate();
            scenery?.Rebuild();
        }

        internal static string NameOf(int theme) => Themes[theme].Name;

        internal static int ThemeAt(int segment) => Route[Mathf.Max(0,segment)%Route.Length];
        internal int ActiveTheme => ThemeAt(CurrentZoneNumber-1);
        internal float HeadlightWeight { get; private set; }
        private static readonly float[] Darkness = {0f, .08f, 1f, .74f, .46f, .1f, .12f, 0f};
        private static readonly float[] Glare = {0f, 0f, 0f, 0f, 0f, .55f, .8f, .45f};
        private int glareId;
        private float glare;

        internal static Color LobbyLight(int theme) =>
            Themes[(uint)theme < (uint)Themes.Length ? theme : 0].LightColor;

        private struct ZoneTheme
        {
            public string Name;
            public Color SkyColor;
            public Color LightColor;
            public float LightIntensity;
            public Color FogColor;
        }

        private static readonly ZoneTheme[] Themes = new ZoneTheme[]
        {
            new ZoneTheme
            {
                Name = "SUNNY DOWNTOWN",
                SkyColor = new Color(0.42f, 0.78f, 1.0f),
                LightColor = new Color(1.0f, 0.96f, 0.88f),
                LightIntensity = 1.52f,
                FogColor = new Color(0.62f, 0.85f, 1.0f)
            },
            new ZoneTheme
            {
                Name = "SUNSET BEACH",
                SkyColor = new Color(0.98f, 0.46f, 0.32f),
                LightColor = new Color(1.0f, 0.68f, 0.42f),
                LightIntensity = 1.44f,
                FogColor = new Color(0.96f, 0.56f, 0.40f)
            },
            new ZoneTheme
            {
                Name = "NEON CITY",
                SkyColor = new Color(0.08f, 0.10f, 0.26f),
                LightColor = new Color(0.48f, 0.68f, 1.0f),
                LightIntensity = 1.18f,
                FogColor = new Color(0.14f, 0.18f, 0.42f)
            },
            new ZoneTheme
            {
                Name = "OVERDRIVE FEVER",
                SkyColor = new Color(0.48f, 0.14f, 0.38f),
                LightColor = new Color(1.0f, 0.82f, 0.48f),
                LightIntensity = 1.47f,
                FogColor = new Color(0.65f, 0.22f, 0.45f)
            },
            new ZoneTheme
            {
                Name = "INDUSTRIAL PORT",
                SkyColor = new Color(.19f,.31f,.51f),
                LightColor = new Color(1f,.79f,.58f),
                LightIntensity = 1.31f,
                FogColor = new Color(.78f,.52f,.43f)
            },
            new ZoneTheme
            {
                Name = "BLOSSOM STREET",
                SkyColor = new Color(.46f,.70f,.98f),
                LightColor = new Color(1f,.92f,.88f),
                LightIntensity = 1.48f,
                FogColor = new Color(1f,.83f,.89f)
            },
            new ZoneTheme
            {
                Name = "SNOW PASS",
                SkyColor = new Color(.36f,.62f,.94f),
                LightColor = new Color(.92f,.96f,1f),
                LightIntensity = 1.5f,
                FogColor = new Color(.86f,.94f,1f)
            },
            new ZoneTheme
            {
                Name = "RED CANYON",
                SkyColor = new Color(.20f,.66f,.84f),
                LightColor = new Color(1f,.88f,.70f),
                LightIntensity = 1.54f,
                FogColor = new Color(1f,.80f,.60f)
            }
        };

        public int CurrentZoneNumber { get; private set; } = 1;
        public string CurrentZoneName => Themes[ActiveTheme].Name;
        public float ZoneProgressNormalized { get; private set; }

        private HighwayScenery scenery;
        internal bool HasScenery => scenery != null;
        private Color targetAmbient;
        private static readonly Color[] Ambient = {
            new Color(.76f,.84f,.97f), new Color(.99f,.76f,.72f),
            new Color(.55f,.60f,.96f), new Color(.93f,.62f,.80f), new Color(.62f,.72f,.87f),
            new Color(.92f,.80f,.90f), new Color(.80f,.88f,1f), new Color(.98f,.82f,.70f)
        };

        private Material districtSky, previousSky;
        private CameraClearFlags originalClear;

        private void SyncSky()
        {
            if (districtSky == null || mainCamera == null) return;
            districtSky.SetFloat("_Dusk",HeadlightWeight);
            districtSky.SetColor("_Zenith", mainCamera.backgroundColor);
            districtSky.SetColor("_Horizon", RenderSettings.fogColor);
        }

        private void OnDestroy()
        {
            if (districtSky != null)
            {
                if (RenderSettings.skybox == districtSky) RenderSettings.skybox = previousSky;
                if (mainCamera != null) mainCamera.clearFlags = originalClear;
                Destroy(districtSky);
            }
            scenery?.Dispose();
            if (Instance == this) Instance = null;
        }

        private void LateUpdate()
        {
            if (scenery == null || scoreManager == null) return;
            scenery.Update(scoreManager.DistanceOriginZ, scoreManager.RoadMetres,
                scoreManager.PreviousBest>0 ? scoreManager.PreviousBest+scoreManager.RoadMetres-scoreManager.CurrentDistanceScore : 0);
        }

        private Camera mainCamera;
        private Light directionalLight;
        private ScoreManager scoreManager;

        private Color targetSkyColor;
        private Color targetLightColor;
        private float targetLightIntensity;
        private Color targetFogColor;

        private void Awake()
        {
            Instance = this;
            glareId = Shader.PropertyToID("_DistrictGlare");
        }

        private void Start()
        {
            mainCamera = Camera.main;
            scoreManager = FindFirstObjectByType<ScoreManager>();

            var lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null && lights[i].type == LightType.Directional)
                {
                    directionalLight = lights[i];
                    break;
                }
            }

            if (HighwayScenery.Available && scoreManager != null)
            {
                scenery = new HighwayScenery();
                // Chunks already in the scene can run Awake before the director exists.
                foreach (var chunk in FindObjectsByType<RoadChunk>(FindObjectsSortMode.None))
                    chunk.HideLegacyArt();
            }
            if (directionalLight != null)
            {
                directionalLight.transform.rotation = Quaternion.Euler(54f, -34f, 0f);
                directionalLight.shadowStrength = .64f;
                directionalLight.shadows = LightShadows.Soft;
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 45f;
            RenderSettings.fogEndDistance = 115f;

            var skyShader = Resources.Load<Shader>("VFX/DistrictSky");
            if (mainCamera != null && skyShader != null && skyShader.isSupported)
            {
                originalClear = mainCamera.clearFlags;
                previousSky = RenderSettings.skybox;
                districtSky = new Material(skyShader);
                RenderSettings.skybox = districtSky;
            }
            paidInterval = 0;
            Shuffle(CarHunt.StartMap(CarHunt.Save?.Data));
            ApplyZoneTargets(1);
            SnapAtmosphereImmediate();
        }

        private void Update()
        {
            if (scoreManager == null) scoreManager = ScoreManager.Instance;
            if (scoreManager != null)
            {
                int dist = scoreManager.RoadMetres;
                int calculatedZone = (dist / METERS_PER_ZONE) + 1;
                ZoneProgressNormalized = (dist % METERS_PER_ZONE) / (float)METERS_PER_ZONE;

                // Keep the original income milestones independent of scenery.
                int earned = 0;
                while (paidInterval < scoreManager.CurrentDistanceScore / RewardInterval)
                {
                    paidInterval++;
                    earned += scoreManager.AddCoinsWithMultiplier(20 + Mathf.Min(paidInterval, 4) * 15);
                }
                if (calculatedZone > CurrentZoneNumber)
                {
                    ApplyZoneTargets(calculatedZone);
                    var profile = CarHunt.Save?.Data;
                    if (profile != null) profile.seenMaps |= 1 << ActiveTheme;       // written with the next checkpoint
                    MapStars.Win(ThemeAt(calculatedZone - 2), MapStars.Finish);
                    OnZoneEnteredGlobal?.Invoke(calculatedZone, CurrentZoneName, earned);
                }
            }

            if (Time.timeScale <= 0f) return;
            // Begin the light change when the next street is visible, without
            // announcing it or paying the reward before the actual boundary.
            float blend = Mathf.SmoothStep(0,1,Mathf.InverseLerp(METERS_PER_ZONE-32,METERS_PER_ZONE,
                ZoneProgressNormalized*METERS_PER_ZONE));
            int next = ThemeAt(CurrentZoneNumber);
            int active = ActiveTheme;
            var a = Themes[active];
            var b = Themes[next];
            float lerpSpeed = 1f - Mathf.Exp(-Time.deltaTime*3.6f);
            HeadlightWeight = Mathf.Lerp(HeadlightWeight,Mathf.Lerp(Darkness[active],Darkness[next],blend),lerpSpeed);
            glare = Mathf.Lerp(glare,Mathf.Lerp(Glare[active],Glare[next],blend),lerpSpeed);
            Shader.SetGlobalFloat(glareId,glare);
            targetAmbient = Color.Lerp(Ambient[active],Ambient[next],blend);
            targetSkyColor = Color.Lerp(a.SkyColor,b.SkyColor,blend);
            targetFogColor = Color.Lerp(a.FogColor,b.FogColor,blend);
            targetLightColor = Color.Lerp(a.LightColor,b.LightColor,blend);
            targetLightIntensity = Mathf.Lerp(a.LightIntensity,b.LightIntensity,blend);
            ApplyAmbient(Color.Lerp(RenderSettings.ambientSkyColor, targetAmbient, lerpSpeed));
            if (mainCamera != null)
            {
                mainCamera.clearFlags = districtSky != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
                mainCamera.backgroundColor = Color.Lerp(mainCamera.backgroundColor, targetSkyColor, lerpSpeed);
            }

            if (directionalLight != null)
            {
                directionalLight.color = Color.Lerp(directionalLight.color, targetLightColor, lerpSpeed);
                directionalLight.intensity = Mathf.Lerp(directionalLight.intensity, targetLightIntensity, lerpSpeed);
            }

            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, targetFogColor, lerpSpeed);
            SyncSky();
        }

        private void ApplyZoneTargets(int zoneNum)
        {
            CurrentZoneNumber = zoneNum;
            ZoneTheme theme = Themes[ActiveTheme];

            targetAmbient = Ambient[ActiveTheme];
            targetSkyColor = theme.SkyColor;
            targetLightColor = theme.LightColor;
            targetLightIntensity = theme.LightIntensity;
            targetFogColor = theme.FogColor;
        }

        private static void ApplyAmbient(Color sky)
        {
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = sky * .82f;
            RenderSettings.ambientGroundColor = sky * .56f;
        }

        private void SnapAtmosphereImmediate()
        {
            ApplyAmbient(targetAmbient);
            if (mainCamera != null)
            {
                mainCamera.clearFlags = districtSky != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
                mainCamera.backgroundColor = targetSkyColor;
            }
            if (directionalLight != null)
            {
                directionalLight.color = targetLightColor;
                directionalLight.intensity = targetLightIntensity;
            }
            RenderSettings.fogColor = targetFogColor;
            glare = Glare[ActiveTheme];
            Shader.SetGlobalFloat(glareId,glare);
            SyncSky();
        }
    }
}
