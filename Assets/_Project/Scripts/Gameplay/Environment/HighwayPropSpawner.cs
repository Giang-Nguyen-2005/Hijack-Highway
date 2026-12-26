using System.Collections.Generic;
using HijackHighway.Core;
using HijackHighway.Data;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Vehicles;
using HijackHighway.Systems.Pool;
using HijackHighway.Systems.Save;
using UnityEngine;
using UnityEngine.Rendering;

namespace HijackHighway.Gameplay.Environment
{
    /// <summary>
    /// Action-Packed Highway Prop Spawner (zero CreatePrimitive boxes/cylinders!):
    /// - Roadblocks built from real SimplePoly City Props_Traffic Control Barrier Fence + Props_Traffic cone
    /// - Launch Ramps built from real Road Concrete Tile + Traffic Cones (or custom MapPropLibrarySO.rampPrefab)
    /// - Turbo Boost Pads drawn with sleek glowing LineRenderer chevron arrows (>>>) on asphalt
    /// - Power-ups powered by real Polygonal Particles aura + glowing ring (or custom MapPropLibrarySO.powerupPrefab)
    /// - Gold Coins using custom MapPropLibrarySO.coinPrefab or a procedural 10-sided coin mesh
    /// </summary>
    public class HighwayPropSpawner : MonoBehaviour
    {
        private const string MAP_PROP_LIBRARY_PATH = "Config/MapPropLibrary";

        [Header("Spawning Intervals")]
        [SerializeField] private float segmentStepMeters = 36.0f;
        [SerializeField] private float spawnAheadMeters = 76.0f;
        [SerializeField] private float recycleBehindMeters = 26.0f;

        private PlayerController playerController;
        private ObjectPooler pooler;
        private MapPropLibrarySO propLib;

        private GameObject coinTemplatePrefab;
        private GameObject hazardTemplatePrefab;
        private GameObject powerupTemplatePrefab;
        private GameObject rampTemplatePrefab;
        private GameObject boostPadTemplatePrefab;

        private readonly List<GameObject> activeCoins = new List<GameObject>(80);
        private readonly List<GameObject> activeHazards = new List<GameObject>(16);
        private readonly List<GameObject> activePowerups = new List<GameObject>(8);
        private readonly List<GameObject> activeRamps = new List<GameObject>(8);
        private readonly List<GameObject> activeBoostPads = new List<GameObject>(8);
        private static readonly Collider[] propCheckBuffer = new Collider[8];

        private float nextSpawnZ = 30.0f;
        private int segmentCounter;
        private float guideEndZ, guideLane;

        private void Start()
        {
            ServiceLocator.TryGet<ObjectPooler>(out pooler);
            playerController = FindFirstObjectByType<PlayerController>();
            propLib = Resources.Load<MapPropLibrarySO>(MAP_PROP_LIBRARY_PATH);

            BuildRuntimeTemplates();
#if UNITY_WEBGL && !UNITY_EDITOR
            PrimeRoadLighting();
#endif
#if !UNITY_EDITOR
            StartCoroutine(PrimeEffects());
#endif
            // Prepare the common coin rows before the first driving frame.
            if (pooler != null) pooler.CreatePool(coinTemplatePrefab, 24);

            if (playerController != null)
            {
                nextSpawnZ = Mathf.Max(playerController.transform.position.z, 15f) + 28.0f;
                if (ServiceLocator.TryGet<ISaveService>(out var save) && save is JsonSaveService js &&
                    js.Data.GuidedOpening)
                {
                    guideEndZ = nextSpawnZ + 80f;
                    guideLane = playerController.transform.position.x < 0 ? -1.9f : 1.9f;
                }
            }
        }

        private void Update()
        {
            if (playerController == null)
            {
                playerController = FindFirstObjectByType<PlayerController>();
                if (playerController == null) return;
            }

            float playerZ = playerController.transform.position.z;
            var junction=HighwayActionDirector.Instance;
            if(junction!=null && junction.ShowingTurn) playerZ=junction.TrackZ;

            while (nextSpawnZ < playerZ + spawnAheadMeters)
            {
                if(HighwayActionDirector.Instance?.Reserved(nextSpawnZ)!=true)
                    SpawnSegmentProps(nextSpawnZ);
                nextSpawnZ += segmentStepMeters;
            }

            RecycleOldProps(playerZ);
        }

        private void SpawnSegmentProps(float baseZ)
        {
            if (FirstDrive.Active)
            {
                // An unbroken line of coins, one lane over, up to the first car.
                for (int i = 0; i < 9; i++)
                    SpawnSingleCoin(new Vector3(FirstDrive.Live.Lane, 1.05f, baseZ + i * 4f));
                return;
            }
            if (baseZ >= guideEndZ && !ScoreManager.RampsOpen)
            {
                var easyLanes = GameConstants.LANE_X_POSITIONS;
                float x = easyLanes[Random.Range(1, easyLanes.Length - 1)];
                for (int i = 0; i < 4; i++)
                    SpawnSingleCoin(new Vector3(x, 1.05f, baseZ + i * 2.7f));
                return;
            }
            if (baseZ < guideEndZ)
            {
                for (int i=0;i<7;i++)
                    SpawnSingleCoin(new Vector3(guideLane,1.05f,baseZ+i*2.7f));
                return;
            }
            var director=HighwayActionDirector.Instance;
            // The truck of the closing event brings its own coins and its own trouble.
            if(director!=null && director.FinaleOn) return;
            if(director!=null)
                foreach(float lane in GameConstants.LANE_X_POSITIONS)
                    if(director.FeatureLane(lane,baseZ+12) || director.FeatureLane(lane,baseZ))
                        return;
            segmentCounter++;
            float[] lanes = GameConstants.LANE_X_POSITIONS;
            int primaryLane = Random.Range(0, lanes.Length);

            int pattern = segmentCounter % 4;

            if (pattern == 1)
            {
                float rampLaneX = lanes[primaryLane];
                SpawnRampWithSkyCoinArc(rampLaneX, baseZ + 6f);
                if (ScoreManager.PickupsOpen && segmentCounter % 12 == 9)
                    SpawnPowerupOrb(rampLaneX, baseZ + 13f, CasualPowerupType.CoinMagnet, true);
            }
            else if (pattern == 2)
            {
                float padLaneX = lanes[primaryLane];
                SpawnBoostPad(new Vector3(padLaneX, 0.08f, baseZ + 4f));
                for (int i = 0; i < 6; i++)
                {
                    SpawnSingleCoin(new Vector3(padLaneX, 1.05f, baseZ + 10f + i * 2.8f));
                }
            }
            else if (pattern == 3)
            {
                int powerLane = (primaryLane + 1) % lanes.Length;
                // Alternate a road pickup and a ramp reward every six eligible segments.
                if (ScoreManager.PickupsOpen && segmentCounter % 12 == 3)
                    SpawnPowerupOrb(lanes[powerLane], baseZ + 12f,
                        segmentCounter % 24 == 3 ? CasualPowerupType.Shield : CasualPowerupType.Shockwave);
                for (int i = 0; i < 5; i++)
                {
                    SpawnSingleCoin(new Vector3(lanes[primaryLane], 1.05f, baseZ + i * 2.8f));
                    SpawnSingleCoin(new Vector3(lanes[powerLane], 1.05f, baseZ + 16f + i * 2.6f));
                }
            }
            else
            {
                for (int i = 0; i < 5; i++)
                {
                    SpawnSingleCoin(new Vector3(lanes[primaryLane], 1.05f, baseZ + i * 2.8f));
                }
            }

            // Roadblock Barrier in a separate clear lane after 140m
            if (!ScoreManager.LearningSkills && baseZ > 140.0f && segmentCounter % 2 == 0)
            {
                int hazardLane = (primaryLane + 2) % lanes.Length;
                Vector3 hPos = new Vector3(lanes[hazardLane], 0.0f, baseZ + Random.Range(8f, 16f));

                if (!IsVehicleNear(hPos, 5.5f))
                {
                    GameObject hazardObj = pooler != null
                        ? pooler.SpawnGameObject(hazardTemplatePrefab, hPos, Quaternion.identity)
                        : Instantiate(hazardTemplatePrefab, hPos, Quaternion.identity);

                    if (hazardObj.TryGetComponent<RoadHazard>(out var hazard))
                    {
                        hazard.Initialize(playerController);
                    }
                    activeHazards.Add(hazardObj);
                }
            }
        }

        private void SpawnRampWithSkyCoinArc(float laneX, float rampZ)
        {
            Vector3 rampPos = new Vector3(laneX, 0.0f, rampZ);
            GameObject rampObj = pooler != null
                ? pooler.SpawnGameObject(rampTemplatePrefab, rampPos, Quaternion.identity)
                : Instantiate(rampTemplatePrefab, rampPos, Quaternion.identity);

            if (rampObj != null && rampObj.TryGetComponent<HighwayRamp>(out var ramp))
            {
                ramp.Initialize(playerController);
            }
            activeRamps.Add(rampObj);

            for (int i = 0; i < 7; i++)
            {
                float t = (i + 1) / 8.0f;
                float arcY = 1.4f + 4.0f * 5.2f * t * (1.0f - t);
                if (segmentCounter % 12 == 9 && i < 3) continue;
                float coinZ = rampZ + 4.0f + i * 3.8f;
                SpawnSingleCoin(new Vector3(laneX, arcY, coinZ));
            }
        }

        private void SpawnBoostPad(Vector3 pos)
        {
            GameObject padObj = pooler != null
                ? pooler.SpawnGameObject(boostPadTemplatePrefab, pos, Quaternion.identity)
                : Instantiate(boostPadTemplatePrefab, pos, Quaternion.identity);

            if (padObj != null && padObj.TryGetComponent<TurboBoostPad>(out var pad))
            {
                pad.Initialize(playerController);
            }
            activeBoostPads.Add(padObj);
        }

        private void SpawnPowerupOrb(float laneX, float zPos, CasualPowerupType type, bool rampOnly = false)
        {
            Vector3 pPos = new Vector3(laneX, 1.25f, zPos);
            GameObject pObj = pooler != null
                ? pooler.SpawnGameObject(powerupTemplatePrefab, pPos, Quaternion.identity)
                : Instantiate(powerupTemplatePrefab, pPos, Quaternion.identity);

            if (pObj != null && pObj.TryGetComponent<HighwayPowerup>(out var powerup))
            {
                powerup.Setup(type, playerController, rampOnly, pickupModels.For(type));
            }
            activePowerups.Add(pObj);
        }

        internal bool TrafficObstacle(Vector3 p,bool heavy,out float gap)
        {
            gap=16;
            bool found=false;
            for(int j=0;j<(heavy ? 2 : 1);j++)
            {
                var list=j==0 ? activeHazards : activeRamps;
                for(int i=0;i<list.Count;i++)
                {
                    if(!list[i] || !list[i].activeInHierarchy) continue;
                    var delta=list[i].transform.position-p;
                    if(delta.z<=0 || delta.z>=gap || Mathf.Abs(delta.x)>1.85f) continue;
                    gap=delta.z;
                    found=true;
                }
            }
            return found;
        }

        internal bool ClearForTruck(float x,float z)
        {
            return !Blocked(activeHazards,x,z) && !Blocked(activeRamps,x,z) && !Blocked(activeBoostPads,x,z);
        }

        /// Skyfang's shark pushes the ramps and roadblocks in its way under the water, so nothing sticks through its body.
        internal void SinkProps(float x, float from, float to, float half)
        {
            Sink(activeRamps, x, from - 3f, to + 3f, half + 1f);      // a ramp is six metres long
            Sink(activeHazards, x, from, to + .5f, half + 1f);
        }

        private static void Sink(List<GameObject> objects, float x, float from, float to, float half)
        {
            foreach (var obj in objects)
            {
                if (obj == null || !obj.activeSelf) continue;
                var p = obj.transform.position;
                if (Mathf.Abs(p.x - x) > half || p.z < from || p.z > to) continue;
                p.y -= 20f * Time.deltaTime;
                obj.transform.position = p;
                if (p.y < -2.4f) obj.SetActive(false);               // the next recycling takes it back to the pool
            }
        }

        private static bool Blocked(List<GameObject> objects,float x,float z)
        {
            foreach(var obj in objects)
            {
                if(obj==null || !obj.activeSelf) continue;
                var p=obj.transform.position;
                if(Mathf.Abs(x-p.x)<2.8f && p.z>z-23 && p.z<z+19) return true;
            }
            return false;
        }

        internal void SpillTrafficCoins(float x,float z)
        {
            for(int i=-1;i<=1;i++)
                SpawnSingleCoin(new Vector3(x,1.05f,z+i*2.7f));
        }

        internal void RainWave(float z, int side)
        {
            // Two ribbons fold across the centre. Use existing coin collection and recycling.
            for (int i = 0; i < 6; i++)
            {
                float x = Mathf.Lerp(-3.8f,3.8f,i/5f)*side;
                for (int j = -1; j <= 1; j += 2)
                {
                    var end = new Vector3(x+j*1.9f,1.1f,z+3f*i);
                    var coin = SpawnSingleCoin(end + new Vector3(.9f*j,5f+.4f*i,0));
                    if (coin != null) coin.ScatterTo(end,.42f+.055f*i);
                }
            }
        }

        /// The load of a robbed cash truck bursts out ahead of the driver, over all four lanes.
        internal void Jackpot(Vector3 origin)
        {
            for(int i=0;i<32;i++)
            {
                float t=i/31f;
                var end=new Vector3(-5.7f+3.8f*(i%4)+.5f*Mathf.Sin(i*2.3f),1.12f,origin.z+15f+34f*t);
                var coin=SpawnSingleCoin(origin);
                if(coin!=null) coin.ScatterTo(end,.34f+.4f*t);
            }
        }

        internal void SpillCash(Vector3 origin,int side)
        {
            for(int i=0;i<24;i++)
            {
                float t=i/23f;
                float lane=i%2==0 ? 1.9f : 5.7f;
                var end=new Vector3(side*lane+.56f*Mathf.Sin(i*2.1f),1.12f,origin.z-14+34*t);
                var coin=SpawnSingleCoin(origin);
                if(coin!=null) coin.ScatterTo(end,.28f+.29f*t);
            }
        }

        internal void SkyTrail(Vector3 start,float distance)
        {
            for(int i=1;i<=11;i++)
            {
                float t=i/12f;
                SpawnSingleCoin(start+new Vector3(0,1.75f+23.2f*t*(1-t),distance*t));
            }
        }

        private HighwayCoin SpawnSingleCoin(Vector3 pos)
        {
            GameObject coinObj = pooler != null
                ? pooler.SpawnGameObject(coinTemplatePrefab, pos, Quaternion.identity)
                : Instantiate(coinTemplatePrefab, pos, Quaternion.identity);

            if (coinObj == null) return null;
            activeCoins.Add(coinObj);
            if (!coinObj.TryGetComponent<HighwayCoin>(out var coin)) return null;
            coin.BindPlayer(playerController);
            return coin;
        }

        private bool IsVehicleNear(Vector3 pos, float radius)
        {
            int hitCount = Physics.OverlapSphereNonAlloc(pos + Vector3.up * 1.0f, radius, propCheckBuffer);
            for (int c = 0; c < hitCount; c++)
            {
                if (propCheckBuffer[c] != null && propCheckBuffer[c].GetComponentInParent<BaseVehicle>() != null)
                {
                    return true;
                }
            }
            return false;
        }

        internal void ProjectJunction(PoliceJunction road)
        {
            road.ProjectProps(activeCoins);
            road.ProjectProps(activeHazards);
            road.ProjectProps(activePowerups);
            road.ProjectProps(activeRamps);
            road.ProjectProps(activeBoostPads);
        }

        private void RecycleOldProps(float playerZ)
        {
            RecycleList(activeCoins, coinTemplatePrefab, playerZ);
            RecycleList(activeHazards, hazardTemplatePrefab, playerZ);
            RecycleList(activePowerups, powerupTemplatePrefab, playerZ);
            RecycleList(activeRamps, rampTemplatePrefab, playerZ);
            RecycleList(activeBoostPads, boostPadTemplatePrefab, playerZ);
        }

        private void RecycleList(List<GameObject> list, GameObject template, float playerZ)
        {
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var obj = list[i];
                if (obj == null)
                {
                    list.RemoveAt(i);
                    continue;
                }

                if (!obj.activeSelf || playerZ - obj.transform.position.z > recycleBehindMeters ||
                    HighwayActionDirector.Instance?.Reserved(obj.transform.position.z)==true)
                {
                    list.RemoveAt(i);
                    if (pooler != null) pooler.DespawnGameObject(obj, template);
                    else Destroy(obj);
                }
            }
        }

        // One dynamic mesh for the procedural coins. Custom prefabs keep their own renderers.
        private Mesh trailMesh;
        private MeshRenderer trailRenderer;
        private Vector3[] coinPositions;
        private Vector2[] coinUV;
        private int[] coinIndices;
        private readonly List<Vector3> trailPositions = new(1600);
        private readonly List<Vector2> trailUV = new(1600);
        private readonly List<int> trailIndices = new(8640);

        private void CreateTrail()
        {
            coinPositions = coinMesh.vertices;
            coinUV = coinMesh.uv;
            coinIndices = coinMesh.triangles;
            var root = new GameObject("Coin trails", typeof(MeshFilter), typeof(MeshRenderer));
            root.transform.SetParent(transform, false);
            trailMesh = new Mesh { name = "Pooled gold" };
            trailMesh.MarkDynamic();
            root.GetComponent<MeshFilter>().sharedMesh = trailMesh;
            trailRenderer = root.GetComponent<MeshRenderer>();
            trailRenderer.sharedMaterial = coinGold;
            trailRenderer.shadowCastingMode = ShadowCastingMode.Off;
            trailRenderer.enabled = false;
        }

        private void LateUpdate()
        {
            if (!trailRenderer) return;
            trailPositions.Clear();
            var inverse = trailRenderer.transform.worldToLocalMatrix;
            foreach (var obj in activeCoins)
            {
                if (!obj || !obj.activeInHierarchy) continue;
                var matrix = inverse * obj.transform.localToWorldMatrix;
                // The rear ring is a translation of the front ring, even under magnet scaling.
                int ring = coinPositions.Length / 2;
                int start = trailPositions.Count;
                Vector3 depth = matrix.MultiplyVector(coinPositions[ring] - coinPositions[0]);
                for (int i = 0; i < ring; i++)
                    trailPositions.Add(matrix.MultiplyPoint3x4(coinPositions[i]));
                for (int i = 0; i < ring; i++)
                    trailPositions.Add(trailPositions[start + i] + depth);
            }
            trailRenderer.enabled = trailPositions.Count != 0;
            if (!trailRenderer.enabled) return;

            // All coins share topology. Only positions change while the count is stable.
            if (trailMesh.vertexCount != trailPositions.Count)
            {
                trailUV.Clear();
                trailIndices.Clear();
                for (int offset = 0; offset < trailPositions.Count; offset += coinPositions.Length)
                {
                    trailUV.AddRange(coinUV);
                    foreach (int index in coinIndices) trailIndices.Add(offset + index);
                }
                trailMesh.Clear();
                trailMesh.SetVertices(trailPositions);
                trailMesh.SetUVs(0, trailUV);
                trailMesh.SetTriangles(trailIndices, 0);
            }
            else
            {
                trailMesh.SetVertices(trailPositions);
                trailMesh.RecalculateBounds();
            }
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        // Submit a zero-area triangle to compile the lit forward pass before traffic appears.
        private static void PrimeRoadLighting()
        {
            var camera = Camera.main;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!camera || !shader || !shader.isSupported) return;
            var mesh = new Mesh { vertices = new Vector3[3], triangles = new[] { 0, 1, 2 } };
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one);
            var material = new Material(shader);
            var pos = camera.transform.position + camera.transform.forward * (camera.nearClipPlane + 1);
            Graphics.RenderMesh(new RenderParams(material) { camera = camera,
                shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true },
                mesh, 0, Matrix4x4.Translate(pos));
            Destroy(mesh, 1f);
            Destroy(material, 1f);
        }
#endif

#if !UNITY_EDITOR
        // Effects first seen in the middle of a run. Each shader costs 10 to 40 ms the first time it draws, so they are
        // drawn once here, one per frame, while the lobby is on screen. The list keeps them loaded.
        private static readonly string[] EffectShaders =
        {
            "VFX/CatchInk", "VFX/BuffShell", "VFX/VehicleWreck", "VFX/HighwayV1/Flipbook", "VFX/HighwayPalette", "VFX/HighwayContact",
            "VFX/HeistCoinGold", "VFX/GrappleRope", "Grapple/V2/HookFlash", "Grapple/PaperRing/PaperRingFlipbook",
            "Grapple/AeroRing/AeroRingCel", "Grapple/AeroRing/AeroRingRibbon", "Grapple/AeroRing/AeroStarFlare", "Grapple/Skyline/Skyline",
            "Grapple/Comic/GrappleComic", "Grapple/Comic/GrappleComicScreen", "VFX/AirPatrolPaint", "VFX/AirPool", "VFX/PatrolBeam"
        };
        private static readonly List<Shader> readyShaders = new();

        private static System.Collections.IEnumerator PrimeEffects()
        {
            if (readyShaders.Count > 0) yield break;
            var mesh = new Mesh { vertices = new Vector3[3], triangles = new[] { 0, 1, 2 }, bounds = new Bounds(Vector3.zero, Vector3.one) };
            readyShaders.Add(Shader.Find("Sprites/Default"));
            foreach (var path in EffectShaders) readyShaders.Add(Resources.Load<Shader>(path));
            foreach (var shader in readyShaders)
            {
                yield return null;
                var camera = Camera.main;
                if (!camera || !shader || !shader.isSupported) continue;
                var material = new Material(shader);
                Graphics.RenderMesh(new RenderParams(material) { camera = camera, shadowCastingMode = ShadowCastingMode.Off },
                    mesh, 0, Matrix4x4.Translate(camera.transform.position + camera.transform.forward * (camera.nearClipPlane + 1)));
                Destroy(material, 1f);
            }
            Destroy(mesh, 1f);
        }
#endif

        private Material propLines, coinGold;
        private Mesh coinMesh;
        private PickupModels pickupModels;

        private void OnDestroy()
        {
            if (trailMesh) Destroy(trailMesh);
            pickupModels?.Release();
            if (propLines != null) Destroy(propLines);
            if (coinGold != null) Destroy(coinGold);
            if (coinMesh != null) Destroy(coinMesh);
        }

        private void BuildRuntimeTemplates()
        {
            Transform templateRoot = new GameObject("[PropTemplates]").transform;
            templateRoot.SetParent(transform);
            templateRoot.gameObject.SetActive(false);

            var lineShader = Shader.Find("Sprites/Default");
            if (lineShader != null) propLines = new Material(lineShader);

            // Custom prefab or batched stamped gold.
            coinTemplatePrefab = new GameObject("GoldCoin_Template");
            coinTemplatePrefab.transform.SetParent(templateRoot);
            if (propLib != null && propLib.coinPrefab != null)
            {
                AttachCleanPrefab(propLib.coinPrefab, coinTemplatePrefab.transform, Vector3.zero, Quaternion.identity, 1f);
            }
            else
            {
                coinMesh = BuildLowPolyCoinMesh(.46f, .12f);
                coinGold = CreateCoinMaterial();
                CreateTrail();
            }
            coinTemplatePrefab.AddComponent<HighwayCoin>();

            // 2. Roadblock Barrier (Real SimplePoly Props_Traffic Control Barrier Fence + 2 Traffic Cones!)
            hazardTemplatePrefab = new GameObject("RoadBarrier_Template");
            hazardTemplatePrefab.transform.SetParent(templateRoot);
            if (propLib != null && propLib.trafficBarrierPrefab != null)
            {
                AttachCleanPrefab(propLib.trafficBarrierPrefab, hazardTemplatePrefab.transform, Vector3.zero, Quaternion.identity, 1.35f);
            }
            if (propLib != null && propLib.trafficConePrefab != null)
            {
                AttachCleanPrefab(propLib.trafficConePrefab, hazardTemplatePrefab.transform, new Vector3(-1.1f, 0f, -0.35f), Quaternion.identity, 1.25f);
                AttachCleanPrefab(propLib.trafficConePrefab, hazardTemplatePrefab.transform, new Vector3(1.1f, 0f, -0.35f), Quaternion.identity, 1.25f);
            }
            hazardTemplatePrefab.AddComponent<RoadHazard>();

            // Shared pickup geometry, independent of the pool size.
            pickupModels = new PickupModels();
            powerupTemplatePrefab = new GameObject("RoadPickup", typeof(MeshFilter), typeof(MeshRenderer));
            powerupTemplatePrefab.transform.SetParent(templateRoot, false);
            var pickupRenderer = powerupTemplatePrefab.GetComponent<MeshRenderer>();
            pickupRenderer.sharedMaterial = pickupModels.Paint;
            pickupRenderer.shadowCastingMode = ShadowCastingMode.Off;
            pickupRenderer.receiveShadows = false;
            powerupTemplatePrefab.AddComponent<HighwayPowerup>();

            // 4. Highway Launch Ramp (Custom Prefab OR tilted real Road Concrete Tile + Traffic Cones + glowing arrow!)
            rampTemplatePrefab = new GameObject("HighwayRamp_Template");
            rampTemplatePrefab.transform.SetParent(templateRoot);
            if (propLib != null && propLib.rampPrefab != null)
            {
                AttachCleanPrefab(propLib.rampPrefab, rampTemplatePrefab.transform, Vector3.zero, Quaternion.identity, 1f);
            }
            else
            {
                if (propLib != null && propLib.roadConcreteTilePrefab != null)
                {
                    GameObject deck = AttachCleanPrefab(propLib.roadConcreteTilePrefab, rampTemplatePrefab.transform, new Vector3(0f, 0.55f, 0f), Quaternion.Euler(-16f, 0f, 0f), 1.0f);
                    deck.transform.localScale = new Vector3(0.42f, 0.25f, 0.72f);
                }
                if (propLib != null && propLib.trafficConePrefab != null)
                {
                    AttachCleanPrefab(propLib.trafficConePrefab, rampTemplatePrefab.transform, new Vector3(-1.35f, 0f, -2.0f), Quaternion.identity, 1.15f);
                    AttachCleanPrefab(propLib.trafficConePrefab, rampTemplatePrefab.transform, new Vector3(1.35f, 0f, -2.0f), Quaternion.identity, 1.15f);
                }
                BuildChevronStrip(rampTemplatePrefab.transform, new Color(1.0f, 0.82f, 0.12f, 0.95f), 2, 1.8f, 0.85f);
            }
            rampTemplatePrefab.AddComponent<HighwayRamp>();

            // 5. Turbo Boost Pad (Custom Prefab OR crisp glowing cyan chevron arrows >>> directly on asphalt!)
            boostPadTemplatePrefab = new GameObject("TurboBoostPad_Template");
            boostPadTemplatePrefab.transform.SetParent(templateRoot);
            if (propLib != null && propLib.boostPadPrefab != null)
            {
                AttachCleanPrefab(propLib.boostPadPrefab, boostPadTemplatePrefab.transform, Vector3.zero, Quaternion.identity, 1f);
            }
            else
            {
                BuildChevronStrip(boostPadTemplatePrefab.transform, new Color(0.18f, 0.94f, 1.0f, 0.92f), 3, 1.7f, 0.06f);
            }
            boostPadTemplatePrefab.AddComponent<TurboBoostPad>();
        }

        private GameObject AttachCleanPrefab(GameObject prefab, Transform parent, Vector3 localPos, Quaternion localRot, float scale)
        {
            GameObject inst = Instantiate(prefab, parent);
            inst.transform.localPosition = localPos;
            inst.transform.localRotation = localRot;
            inst.transform.localScale = Vector3.one * scale;
            foreach (Collider col in inst.GetComponentsInChildren<Collider>(true)) Destroy(col);
            foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (r != null) r.shadowCastingMode = ShadowCastingMode.Off;
            }
            return inst;
        }

        private void BuildChevronStrip(Transform parent, Color col, int count, float spacing, float yOffset)
        {


            for (int i = 0; i < count; i++)
            {
                GameObject go = new GameObject($"Chevron_{i}");
                go.transform.SetParent(parent, false);
                LineRenderer lr = go.AddComponent<LineRenderer>();
                if (propLines != null) lr.sharedMaterial = propLines;
                lr.useWorldSpace = false;
                lr.positionCount = 3;
                lr.startWidth = 0.24f;
                lr.endWidth = 0.24f;
                lr.startColor = col;
                lr.endColor = col;
                lr.shadowCastingMode = ShadowCastingMode.Off;

                float z = (i - (count - 1) * 0.5f) * spacing;
                lr.SetPosition(0, new Vector3(-1.15f, yOffset, z - 0.55f));
                lr.SetPosition(1, new Vector3(0.0f, yOffset, z + 0.55f));
                lr.SetPosition(2, new Vector3(1.15f, yOffset, z - 0.55f));
            }
        }

        internal static Material CreateCoinMaterial()
        {
            return new Material(Resources.Load<Shader>("VFX/HeistCoinGold"))
            {
                name = "Heist gold",
                mainTexture = Resources.Load<Texture2D>("VFX/HeistCoin")
            };
        }

        internal static Mesh BuildLowPolyCoinMesh(float radius, float halfThickness)
        {
            const int sides = 10;
            var verts = new List<Vector3>(2 * sides);
            var uv = new List<Vector2>(2 * sides);
            var tris = new List<int>(108);

            // Two flat faces with a mirrored stamp and a solid amber edge.
            for (int side = -1; side <= 1; side += 2)
            {
                int start = verts.Count;
                for (int i = 0; i < sides; i++)
                {
                    float angle = i * (2f * Mathf.PI / sides);
                    float x = Mathf.Cos(angle), y = Mathf.Sin(angle);
                    verts.Add(new Vector3(radius * x, radius * y, side * halfThickness));
                    // Store the face sign in U. The shader decodes it before interpolation.
                    uv.Add(new Vector2(side * .5f - x * .4f, .5f + y * .4f));
                }
                for (int i = 1; i < sides - 1; i++)
                {
                    int a = start + i;
                    if (side < 0) Triangle(start, a + 1, a);
                    else Triangle(start, a, a + 1);
                }
            }

            for (int a = 0; a < sides; a++)
            {
                int b = (a + 1) % sides;
                Triangle(a, b, b + sides);
                Triangle(a, b + sides, a + sides);
            }

            var mesh = new Mesh { name = "Heist gold" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tris, 0);
            return mesh;

            void Triangle(int a, int b, int c)
            {
                tris.Add(a);
                tris.Add(b);
                tris.Add(c);
            }
        }
    }
}
