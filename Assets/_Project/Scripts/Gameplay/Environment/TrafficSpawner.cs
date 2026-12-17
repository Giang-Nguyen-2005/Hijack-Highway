using System.Collections.Generic;
using HijackHighway.Core;
using HijackHighway.Data;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Vehicles;
using HijackHighway.Systems.Pool;
using HijackHighway.Systems.Save;
using UnityEngine;

namespace HijackHighway.Gameplay.Environment
{
    /// <summary>
    /// Balanced 4-Lane Hybrid Highway Traffic Spawner:
    /// - Civilian Traffic (Taxi, Sedan, Hatchback, SUV, Pickup, Van, Bus, Truck) spawns freely
    /// - Rodeo Capture Vehicles (Police Car, Rescue Van) spawn rarely after 160m with a "NEW!" badge (hold 4.5s to unlock free!)
    /// - Shop Exclusive Vehicles (Monster Truck, Fire Truck, Hyper Bolid, VIP Limo, Armored Military) NEVER spawn until purchased in Shop
    /// - Spacious longitudinal spacing & anti-bunching guaranteeing at least 2 open lanes
    /// </summary>
    public class TrafficSpawner : MonoBehaviour
    {
        [Header("Vehicle Prefabs (Auto-Populated from Resources)")]
        [SerializeField] private List<GameObject> vehiclePrefabs = new List<GameObject>();

        [Header("Pacing & Spacing Settings")]
        [SerializeField] private float minSpawnAheadDistance = 24.0f;
        [SerializeField] private float maxSpawnAheadDistance = 68.0f;
        [SerializeField] private float recycleBehindDistance = 30.0f;
        [SerializeField] private float checkIntervalSeconds = 0.85f;

        [Header("Hybrid Rodeo Capture Settings")]
        [SerializeField] private float rodeoSpawnMinDistance = 160.0f;
        [SerializeField] private float rodeoSpawnChancePerWave = 0.16f;

        [Header("Target Tracking")]
        [SerializeField] private Transform playerTransform;

        internal IReadOnlyList<BaseVehicle> Vehicles => activeVehicles;
        private readonly List<BaseVehicle> activeVehicles = new List<BaseVehicle>();
        private readonly Dictionary<GameObject, GameObject> instanceToPrefabMap = new Dictionary<GameObject, GameObject>();
        private readonly Dictionary<string, GameObject> vehicleByNameLookup = new Dictionary<string, GameObject>();

        private readonly List<GameObject> civilianTrafficPrefabs = new List<GameObject>();
        private readonly List<VehicleDataSO> lockedRodeo = new List<VehicleDataSO>(16);
        private readonly List<GameObject> unlockedSpecials = new List<GameObject>(16);
        private readonly List<VehicleDataSO> allCatalogData = new List<VehicleDataSO>();

        private ObjectPooler pooler;
        private PlayerController playerController;
        private JsonSaveService saveService;
        private float checkTimer;
        private float nextWaveSpawnZ;
        private ExitCrash exitCrash;
        private void LateUpdate() => exitCrash?.Tick();
        private void OnDestroy()
        {
            HijackHighway.UI.ShopView.OnVehicleEquippedChanged -= OnGarageEquipped;
            exitCrash?.Dispose();
            PlayerController.OnCatchLanded -= CheckRareRide;
            PlayerController.OnPlayerDiedGlobal -= ClearRareRide;
        }

        private void Start()
        {
            ServiceLocator.TryGet<ObjectPooler>(out pooler);
            if (ServiceLocator.TryGet<ISaveService>(out var save) && save is JsonSaveService js)
            {
                saveService = js;
            }

            playerController = FindFirstObjectByType<PlayerController>();
            if (playerTransform == null && playerController != null)
            {
                playerTransform = playerController.transform;
            }

            BuildCompleteVehicleRoster();
            ApplyEquippedStartingVehicleIfNeeded();
            HijackHighway.UI.ShopView.OnVehicleEquippedChanged += OnGarageEquipped;
            props=FindFirstObjectByType<HighwayPropSpawner>();
            InitialTrafficSpawn();
            // Seed before the first rendered frame, including the far stretch on portrait cameras.
            if(playerTransform && civilianTrafficPrefabs.Count>0)
                while(nextWaveSpawnZ<playerTransform.position.z+121f)
                {
                    SpawnTrafficRow(nextWaveSpawnZ,0);
                    nextWaveSpawnZ+=21f;
                }
            liveTraffic=true;
            if (playerController != null)
            {
                playerController.Traffic = this;
                PlayerController.OnCatchLanded += CheckRareRide;
                PlayerController.OnPlayerDiedGlobal += ClearRareRide;
            }
            if(playerController!=null) exitCrash=new ExitCrash(this,playerController);
        }

        private GameObject learnerSedan, learnerHatch, learnerSports;
        private int nextSportsAt = 300;

        private void BuildCompleteVehicleRoster()
        {
            civilianTrafficPrefabs.Clear();
            learnerSedan = Resources.Load<GameObject>("Vehicles/Traffic/Traffic_Sedan");
            learnerHatch = Resources.Load<GameObject>("Vehicles/Traffic/Traffic_Hatchback");
            learnerSports = Resources.Load<GameObject>("Vehicles/SportsBolid_Vehicle");
            allCatalogData.Clear();
            vehicleByNameLookup.Clear();

            // 1. Load all Playable / Shop VehicleDataSO assets
            var catalogData = Resources.LoadAll<VehicleDataSO>("Data");
            foreach (var data in catalogData)
            {
                if (data == null || data.VehiclePrefab == null) continue;
                allCatalogData.Add(data);
                vehicleByNameLookup[data.VehicleName] = data.VehiclePrefab;

                if (data.UnlockTier == VehicleUnlockTier.StarterFree || data.UnlockTier == VehicleUnlockTier.CivilianTraffic)
                {
                    if (!civilianTrafficPrefabs.Contains(data.VehiclePrefab))
                    {
                        civilianTrafficPrefabs.Add(data.VehiclePrefab);
                    }
                }
            }

            // 2. Load all dedicated Civilian Low-Poly Traffic prefabs (Sedan, Hatchback, SUV, Pickup, Van, Bus, Truck)
            var trafficPrefabs = Resources.LoadAll<GameObject>("Vehicles/Traffic");
            foreach (var prefab in trafficPrefabs)
            {
                if (prefab != null && prefab.GetComponent<BaseVehicle>() != null && !civilianTrafficPrefabs.Contains(prefab))
                {
                    civilianTrafficPrefabs.Add(prefab);
                }
            }

            // Fallback to inspector-assigned prefabs if Resources/Vehicles/Traffic is empty
            if (civilianTrafficPrefabs.Count == 0 && vehiclePrefabs != null)
            {
                foreach (var p in vehiclePrefabs)
                {
                    if (p != null && !civilianTrafficPrefabs.Contains(p))
                    {
                        civilianTrafficPrefabs.Add(p);
                    }
                }
            }
        }

        private GameObject garageStart;
        private void OnGarageEquipped(string id)
        {
            if(GameSessionManager.Instance!=null && GameSessionManager.Instance.CurrentState==SessionState.WaitingToStart)
                ApplyEquippedStartingVehicleIfNeeded();
        }

        private void ApplyEquippedStartingVehicleIfNeeded()
        {
            if (playerController == null) return;

            string equippedId = "Taxi";
            if (saveService != null && !string.IsNullOrEmpty(saveService.Data.equippedVehicleId))
            {
                equippedId = saveService.Data.equippedVehicleId;
            }

            if (!vehicleByNameLookup.TryGetValue(equippedId, out var equippedPrefab) || equippedPrefab == null)
            {
                vehicleByNameLookup.TryGetValue("Taxi", out equippedPrefab);
            }

            if (equippedPrefab != null)
            {
                BaseVehicle oldStart = playerController.CurrentVehicle;
                Vector3 spawnPos = oldStart != null ? oldStart.transform.position : new Vector3(-1.9f, 0.0f, 15f);
                spawnPos.y = 0.0f; // New low-poly prefabs sit cleanly on Y = 0

                GameObject newStartObj = Instantiate(equippedPrefab, spawnPos, Quaternion.identity);
                if (newStartObj.TryGetComponent<BaseVehicle>(out var newStartVehicle))
                {
                    if (oldStart != null && oldStart != newStartVehicle)
                    {
                        oldStart.gameObject.SetActive(false);
                    }
                    playerController.SwapStartingVehicle(newStartVehicle);
                    if(garageStart!=null && oldStart!=null && garageStart==oldStart.gameObject) Destroy(garageStart);
                    garageStart=newStartObj;
                }
            }
        }

        private HighwayPropSpawner props;
        private float nextAvoid;
        internal void LaunchTraffic(Vector3 point)
        {
            for(int i=0;i<activeVehicles.Count;i++)
            {
                var v=activeVehicles[i];
                if(!v || !v.isActiveAndEnabled || v.IsPlayerHijacked || v.IsRampAirborne) continue;
                Vector3 delta=point-v.transform.position;
                if(Mathf.Abs(delta.x)<1.8f) v.TrafficRamp(v.IsOncomingTraffic ? -delta.z : delta.z);
            }
        }

        private bool ShiftClear(BaseVehicle v,Vector3 p)
        {
            foreach(float x in GameConstants.LANE_X_POSITIONS)
            {
                float dx=Mathf.Abs(x-p.x);
                if(dx<3 || dx>4.2f || !HasGap(x,p.z,v) || !props.ClearForTruck(x,p.z)) continue;
                if(HighwayActionDirector.Instance?.FeatureLane(x,p.z)==true) continue;
                bool clear=true;
                foreach(var other in activeVehicles)
                {
                    if(!other || other==v || !other.isActiveAndEnabled) continue;
                    var gap=other.transform.position-p;
                    if(Mathf.Abs(gap.z)<18 && (other.Shifting ||
                        (Mathf.Abs(other.transform.position.x-x)<2.6f && other.IsOncomingTraffic)))
                    { clear=false; break; }
                }
                if(clear) { v.ChangeLane(x); return true; }
            }
            return false;
        }

        private void AvoidObstacles(float playerZ)
        {
            if(!props || Time.time<nextAvoid || BaseVehicle.GlobalSpeedScale<=.05f) return;
            nextAvoid=Time.time+.12f;
            foreach(var v in activeVehicles)
            {
                if(!v || !v.isActiveAndEnabled || !v.CanBeHijacked || v.IsPlayerHijacked ||
                    v.Shifting || v.Passing || v.IsRampAirborne || v==MarkedRide) continue;
                var p=v.transform.position;
                if(p.z<playerZ+9 || p.z>playerZ+95) continue;
                bool blocked=props.TrafficObstacle(p,v.HeavyTraffic,out float gap);
                foreach(var other in activeVehicles)
                {
                    if(!other || other==v || !other.isActiveAndEnabled || other.IsOncomingTraffic ||
                        other.IsRampAirborne || other.IsPlayerHijacked) continue;
                    var delta=other.transform.position-p;
                    if(delta.z>0 && delta.z<gap && Mathf.Abs(delta.x)<2 && delta.z<9)
                    { blocked=true; gap=delta.z; }
                }
                if(!blocked) continue;
                if((gap>=9 || v.CurrentForwardSpeed<3) && ShiftClear(v,p)) continue;
                if(gap<8 && !v.HeavyTraffic) v.YieldTraffic();
            }
        }

        private Camera roadCamera;
        private readonly Plane[] viewPlanes=new Plane[6];
        private bool liveTraffic;
        private int boundaryFrame=-1;
        private float boundaryZ;
        internal float EntryZ
        {
            get
            {
                if(boundaryFrame==Time.frameCount) return boundaryZ;
                boundaryFrame=Time.frameCount;
                if(!roadCamera || !roadCamera.isActiveAndEnabled) roadCamera=Camera.main;
                float z=playerTransform.position.z;
                boundaryZ=z+Mathf.Max(60f,maxSpawnAheadDistance);
                if(!roadCamera) return boundaryZ=z+130f;
                GeometryUtility.CalculateFrustumPlanes(roadCamera,viewPlanes);
                // Solve for the last visible point across the entire road, allowing for camera bank.
                float end=float.PositiveInfinity;
                foreach(var plane in viewPlanes)
                {
                    var n=plane.normal;
                    if(n.z>=-.0001f) continue;
                    float extent=10f*Mathf.Abs(n.x)+Mathf.Max(-n.y,5f*n.y);
                    end=Mathf.Min(end,(plane.distance+extent)/-n.z);
                }
                // During wide FOV boosts the road can reach the horizon. Linear fog hides it first.
                if(RenderSettings.fog && RenderSettings.fogMode==FogMode.Linear)
                {
                    var f=roadCamera.transform.forward;
                    var p=roadCamera.transform.position;
                    if(f.z>.5f)
                        end=Mathf.Min(end,(RenderSettings.fogEndDistance+Vector3.Dot(p,f)+
                            10f*Mathf.Abs(f.x)+Mathf.Max(f.y,-5f*f.y))/f.z);
                }
                return boundaryZ=Mathf.Max(boundaryZ,end+9f);
            }
        }

        private void Update()
        {
            if (playerTransform == null || civilianTrafficPrefabs.Count == 0 || Time.timeScale <= 0f) return;

            RecyclePassedVehicles();
            UpdateRareRide();

            float playerZ = playerTransform.position.z;
            var junction=HighwayActionDirector.Instance;
            if(junction!=null && junction.ShowingTurn) playerZ=junction.TrackZ;
            float metres = ScoreManager.Instance != null ? ScoreManager.Instance.CurrentDistanceScore : 0f;
            if(junction!=null && junction.ShowingTurn) return;
            AvoidObstacles(playerZ);
            float entry=EntryZ;
            // Advance the queue with traffic, so row spacing depends on closing speed.
            float cruise=9f;
            if(playerController && playerController.CurrentVehicle)
                cruise=Mathf.Min(cruise,playerController.CurrentVehicle.RoadPace*.60f);
            nextWaveSpawnZ=Mathf.Max(entry,nextWaveSpawnZ+cruise*Time.deltaTime*BaseVehicle.GlobalSpeedScale);
            float spacing=Mathf.Lerp(19f,14f,Mathf.InverseLerp(200f,1000f,metres));
            if(nextWaveSpawnZ<entry+spacing)
            {
                if(junction?.Reserved(nextWaveSpawnZ)!=true)
                    SpawnTrafficRow(nextWaveSpawnZ,metres);
                nextWaveSpawnZ+=spacing;
            }
            foreach(var v in activeVehicles)
                if(v && v.isActiveAndEnabled && !v.Passing) v.MatchTrafficPace(cruise);

            checkTimer += Time.deltaTime;
            float checkEvery = metres < 200f ? Mathf.Min(.5f, checkIntervalSeconds) : checkIntervalSeconds;
            if (checkTimer >= checkEvery)
            {
                checkTimer = 0.0f;
                if(HighwayActionDirector.Instance?.Reserved(playerZ+20)!=true)
                    EnforceTrafficGuarantee();
            }
        }

        private enum Reward { None, Wings, Rush }
        private Reward reward;
        private BaseVehicle marked;
        private int version, perfectRow;
        private float cooldownUntil, announceAt, wingsUntil, rushAt;
        internal bool WingsActive => Time.time < wingsUntil;
        internal bool RushOffer => reward == Reward.Rush;
        internal BaseVehicle MarkedRide => marked != null && marked.isActiveAndEnabled &&
            marked.SpawnVersion == version && marked.CanBeHijacked ? marked : null;
        internal bool ReservedRide => marked != null || rushAt > 0 || (playerController != null && playerController.JumpingState.IsRush);

        private void ClearRareRide()
        {
            reward = Reward.None;
            marked = null;
            perfectRow = 0;
            wingsUntil = rushAt = cooldownUntil = 0;
        }

        private bool CanOffer => !ScoreManager.IntroRoute && reward == Reward.None && Time.time >= cooldownUntil && rushAt <= 0;
        internal void PerfectEscapeReward()
        {
            if (CanOffer) Offer(Reward.Rush);
        }

        private void Offer(Reward kind)
        {
            reward = kind;
            perfectRow = 0;
            announceAt = Time.time + 1.2f;
        }

        private void CheckRareRide(CatchFeedback result)
        {
            if (result.Vehicle == MarkedRide && result.Vehicle != null)
            {
                bool wings = reward == Reward.Wings;
                marked = null;
                reward = Reward.None;
                cooldownUntil = Time.time + 35f;
                if (wings) wingsUntil = Time.time + 8f;
                else rushAt = Time.time + .22f;
                HighwayActionDirector.RareMessage(wings ? "WINGSUIT 8s / DRAG & RELEASE" : "BOUNCE RUSH!",wings ? Color.cyan : Color.yellow);
                return;
            }
            if (!CanOffer) { perfectRow = 0; return; }
            perfectRow = result.Perfect ? perfectRow+1 : 0;
            if (result.Combo == 8) Offer(Reward.Rush);
            else if (perfectRow >= 3) Offer(Reward.Wings);
        }

        private void UpdateRareRide()
        {
            if (playerController == null || Time.deltaTime <= 0 || GameSessionManager.Instance == null ||
                GameSessionManager.Instance.CurrentState != SessionState.Playing) return;
            var road = HighwayActionDirector.Instance;
            bool riding = playerController.CurrentState == playerController.RidingState &&
                playerController.CurrentVehicle != null && !playerController.CurrentVehicle.IsRampAirborne;
            if (rushAt > 0 && Time.time >= rushAt && riding && road?.TurnInputActive != true)
            {
                var first = NextStuntCar(playerTransform.position,false);
                if (first == null) return;
                rushAt = 0;
                playerController.JumpingState.StartRush(first);
                return;
            }
            if (reward == Reward.None || Time.time < announceAt) return;
            if (marked != null)
            {
                if (MarkedRide == null || marked.transform.position.z < playerTransform.position.z - 5f)
                {
                    marked = null;
                    reward = Reward.None;
                    cooldownUntil = Time.time + 35f;
                }
                return;
            }
            if (!riding || road?.RareRoadBusy == true) return;
            marked = NextStuntCar(playerTransform.position,true);
            if (marked == null) { announceAt = Time.time + .3f; return; }
            version = marked.SpawnVersion;
            HighwayActionDirector.RareMessage(RushOffer ? "CATCH THE GOLD BOLT!" : "CATCH THE BLUE WINGS!", RushOffer ? Color.yellow : Color.cyan);
        }

        // Only target visible, existing traffic. Never materialize a car under a jump.
        internal BaseVehicle NextStuntCar(Vector3 from, bool offer)
        {
            BaseVehicle best = null;
            float cost = float.MaxValue;
            float goal = offer ? 25f : 12f;
            var road = HighwayActionDirector.Instance;
            foreach (var v in activeVehicles)
            {
                if (v == null || !v.isActiveAndEnabled || !v.CanBeHijacked || v.IsPlayerHijacked ||
                    v == playerController.CurrentVehicle || road?.Reserved(v.transform.position.z) == true) continue;
                Vector3 delta = v.transform.position - from;
                if (delta.z < (offer ? 19 : 6) || delta.z > (offer ? 34 : 28)) continue;
                if (v.TryGetComponent<RodeoCaptureTag>(out var tag) && tag.IsActiveCaptureTarget) continue;
                if(offer && RushOffer && NextStuntCar(v.transform.position,false)==null) continue;
                float weight = Mathf.Abs(delta.z-goal) + Mathf.Abs(delta.x)*1.25f;
                if (weight < cost) { best = v; cost = weight; }
            }
            return best;
        }

        private void InitialTrafficSpawn()
        {
            if (playerTransform == null) return;

            float startCarZ = Mathf.Max(playerTransform.position.z, 15.0f);
            if (saveService != null && !saveService.Data.tutorialCompleted)
            {
                // A predictable opening lane. The normal traffic guarantee remains active.
                float near = playerTransform.position.x < 0 ? -1.9f : 1.9f;
                vehicleByNameLookup.TryGetValue("Taxi",out var taxi);
                for (int i=0; i<3; i++)
                {
                    float z = startCarZ + 27f + i*23f;
                    var target = SpawnVehicleAtLane(i==2 ? -near : near,z,false,false,i==0 ? taxi : null);
                    if (target != null) target.ConfigureAsTraffic(9f,false);
                }
                nextWaveSpawnZ = startCarZ + 96f;
                return;
            }
            float baseZ = startCarZ + minSpawnAheadDistance;
            float[] lanes = GameConstants.LANE_X_POSITIONS;

            for (int i = 0; i < 3; i++)
            {
                float spawnZ = baseZ + (i * 24.0f);
                float laneX = lanes[(i + 1) % lanes.Length];
                SpawnVehicleAtLane(laneX, spawnZ, oncoming: false, allowRodeoSpecial: false);
            }

            nextWaveSpawnZ = baseZ + 72.0f;
        }

        private void SpawnTrafficRow(float spawnZ, float currentPlayerZ)
        {
            float[] lanes = GameConstants.LANE_X_POSITIONS;
            int firstLane = Random.Range(0, lanes.Length);

            bool allowRodeo = !ScoreManager.IntroRoute && currentPlayerZ >= rodeoSpawnMinDistance;
            for(int i=0;i<lanes.Length;i++)
            {
                int lane=(firstLane+i)%lanes.Length;
                if(!SpawnVehicleAtLane(lanes[lane],spawnZ,false,allowRodeo)) continue;
                firstLane=lane;
                break;
            }

            if (!ScoreManager.LearningSkills && currentPlayerZ >= 200f)
            {
                float difficulty = Mathf.InverseLerp(200f, 1000f, currentPlayerZ);
                if (Random.value < 0.15f + difficulty * 0.25f)
                {
                    int secondLane = (firstLane + 2) % lanes.Length;
                    bool makeOncoming = !ScoreManager.IntroRoute && currentPlayerZ >= 500f && (secondLane == 0 || secondLane == lanes.Length - 1) && Random.value < 0.22f;
                    SpawnVehicleAtLane(lanes[secondLane], spawnZ + Random.Range(7.5f, 11.5f), makeOncoming, allowRodeoSpecial: false);
                }
            }
        }

        private void EnforceTrafficGuarantee()
        {
            float playerZ = playerTransform.position.z;
            if (playerController == null || playerController.CurrentState != playerController.RidingState ||
                BaseVehicle.GlobalSpeedScale <= .05f || HighwayActionDirector.Instance?.ShowingTurn == true) return;
            float playerX = playerTransform.position.x;
            float zoneMinZ = EntryZ-12f;
            float zoneMaxZ = EntryZ+22f;

            for (int i = 0; i < activeVehicles.Count; i++)
            {
                BaseVehicle v = activeVehicles[i];
                if (v != null && v.CanBeHijacked && !v.IsPlayerHijacked &&
                    v.isActiveAndEnabled && !v.IsRampAirborne && Mathf.Abs(v.transform.position.x - playerX) <= 4.6f &&
                    v.transform.position.z >= zoneMinZ && v.transform.position.z <= zoneMaxZ)
                {
                    return;
                }
            }

            // Search near lanes first. Respect the normal truck, junction and traffic gaps.
            var road = HighwayActionDirector.Instance;
            for (int ahead = 0; ahead <= 24; ahead += 12)
            {
                float z = EntryZ + ahead;
                if (road != null && road.Reserved(z)) continue;
                float best = float.PositiveInfinity, lane = 0f;
                foreach (float x in GameConstants.LANE_X_POSITIONS)
                {
                    float dx = Mathf.Abs(x - playerX);
                    if (dx > 4.6f || dx >= best || !HasGap(x,z) || (road != null && road.FeatureLane(x,z))) continue;
                    best = dx;
                    lane = x;
                }
                if (!float.IsInfinity(best) && SpawnVehicleAtLane(lane,z,false,false) != null) return;
            }
        }

        internal bool ClearForTruck(float x,float z)
        {
            foreach(var v in activeVehicles)
            {
                if(v==null || !v.isActiveAndEnabled || !v.IsOperational) continue;
                var pos=v.transform.position;
                if(Mathf.Abs(x-pos.x)<2.7f && pos.z>z-37 && pos.z<z+(v.IsOncomingTraffic ? 60 : 17))
                    return false;
            }
            return true;
        }

        private readonly float[] convoyLane=new float[3], convoyZ=new float[3];

        internal bool TryWrongWay(float firstZ, float edge, BaseVehicle[] group)
        {
            // Stagger the two outer lanes, leaving both centre lanes for hijacks.
            for (int i=0; i<3; i++)
            {
                float x = i == 1 ? -edge : edge;
                float z = firstZ + 24f*i;
                if (!HasGap(x,z) || !ClearForTruck(x,z)) return false;
            }
            for (int i=0; i<3; i++)
            {
                var v = SpawnVehicleAtLane(i == 1 ? -edge : edge,firstZ+24f*i,true,false);
                if (v == null)
                {
                    for (int j=i;j<3;j++) group[j]=null;
                    return i>0;
                }
                v.ConfigureAsTraffic(11f,true);
                group[i]=v;
            }
            return true;
        }

        internal int RacePair(GameObject model,BaseVehicle[] cars,float z)
        {
            if(!model || !roadCamera || !props) return 0;
            GeometryUtility.CalculateFrustumPlanes(roadCamera,viewPlanes);
            int count=0;
            for(int s=-1;s<=1;s+=2)
            {
                float x=5.7f*s, at=z-19-count*6;
                if(GeometryUtility.TestPlanesAABB(viewPlanes,new Bounds(new Vector3(x,2,at),new Vector3(5,5,10))) ||
                    !props.ClearForTruck(x,z) || !ClearForTruck(x,z+12)) continue;
                var v=SpawnVehicleAtLane(x,at,false,false,model,true);
                if(!v) continue;
                v.RacePace(32);
                cars[count++]=v;
            }
            return count;
        }

        internal bool Scatter(float z)
        {
            if(!props) return false;
            foreach(var v in activeVehicles)
            {
                if(!v || !v.isActiveAndEnabled || !v.CanBeHijacked || v.IsPlayerHijacked || v.IsRampAirborne ||
                    v.Shifting || v==MarkedRide || v.Passing) continue;
                var p=v.transform.position;
                if(p.z-z<38 || p.z-z>60 || Mathf.Abs(p.x)<3) continue;
                v.RoadAccident();
                foreach(var nearby in activeVehicles)
                {
                    if(!nearby || nearby==v || !nearby.CanBeHijacked || nearby.IsPlayerHijacked ||
                        nearby.IsRampAirborne || nearby.Shifting || nearby==MarkedRide) continue;
                    var q=nearby.transform.position;
                    if(q.z-z>22 && Mathf.Abs(q.z-p.z)<19 && !ShiftClear(nearby,q)) nearby.YieldTraffic();
                }
                return true;
            }
            return false;
        }

        internal bool TryConvoy(GameObject model,float firstZ,BaseVehicle[] output)
        {
            if(model.GetComponent<BaseVehicle>()==null) return false;
            var lanes=GameConstants.LANE_X_POSITIONS;
            // Reserve all three gaps before instantiating anything. Stagger by at
            // least 12 metres so the same lane is never occupied twice.
            int count=0;
            int start=Random.Range(0,lanes.Length);
            for(int row=0;row<6 && count<3;row++)
            {
                float z=firstZ+row*12;
                for(int j=0;j<lanes.Length;j++)
                {
                    float x=lanes[(start+row+j)%lanes.Length];
                    if((count>0 && x==convoyLane[0]) || (count>1 && x==convoyLane[1])) continue;
                    if(!HasGap(x,z)) continue;
                    convoyLane[count]=x;
                    convoyZ[count++]=z;
                    break;
                }
            }
            if(count<3) return false;
            for(int i=0;i<3;i++)
            {
                var car=SpawnVehicleAtLane(convoyLane[i],convoyZ[i],false,false,model);
                if(car==null) return false;
                output[i]=car;
                car.ConfigureAsTraffic(9f,false);
                var paint=car.GetComponent<ConvoyPaint>();
                if(paint==null) paint=car.gameObject.AddComponent<ConvoyPaint>();
                paint.Apply(i);
            }
            return true;
        }

        private bool HasGap(float laneX,float spawnZ,BaseVehicle ignore=null)
        {
            for (int i = 0; i < activeVehicles.Count; i++)
            {
                var existing = activeVehicles[i];
                if (existing == null || existing==ignore || !existing.gameObject.activeSelf) continue;

                float dx = Mathf.Abs(existing.transform.position.x - laneX);
                float dz = Mathf.Abs(existing.transform.position.z - spawnZ);

                if (dx < 1.5f && dz < 20.0f) return false;
                if (dx < 4.2f && dz < 9.0f) return false;
            }
            return true;
        }

        private BaseVehicle SpawnVehicleAtLane(float laneX, float spawnZ, bool oncoming, bool allowRodeoSpecial, GameObject eventModel=null,bool rearEntry=false)
        {
            if(liveTraffic && spawnZ<EntryZ && !rearEntry) return null;
            if(!HasGap(laneX,spawnZ) || HighwayActionDirector.Instance?.FeatureLane(laneX,spawnZ)==true) return null;
            VehicleDataSO rodeoCaptureData = null;
            GameObject selectedPrefab = eventModel!=null ? eventModel : PickVehiclePrefab(oncoming, allowRodeoSpecial, out rodeoCaptureData);
            if (selectedPrefab == null) return null;

            Vector3 spawnPos = new Vector3(laneX, 0.0f, spawnZ);
            Quaternion rot = oncoming ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;

            GameObject vehicleObj = pooler != null
                ? pooler.SpawnGameObject(selectedPrefab, spawnPos, rot)
                : Instantiate(selectedPrefab, spawnPos, rot);

            if (vehicleObj != null && vehicleObj.TryGetComponent<BaseVehicle>(out var vehicle))
            {
                float cruiseSpeed = oncoming
                    ? Random.Range(9.5f, 12.5f)
                    : Random.Range(8.5f, 9.5f);
                vehicle.ConfigureAsTraffic(cruiseSpeed, oncoming);

                // Attach / clear Rodeo "NEW!" capture tag
                RodeoCaptureTag existingTag = vehicleObj.GetComponent<RodeoCaptureTag>();
                if (rodeoCaptureData != null)
                {
                    if (existingTag == null) existingTag = vehicleObj.AddComponent<RodeoCaptureTag>();
                    existingTag.Activate(rodeoCaptureData.VehicleName, rodeoCaptureData.CaptureHoldSeconds);
                }
                else if (existingTag != null)
                {
                    existingTag.ClearTag();
                }

                activeVehicles.Add(vehicle);
                instanceToPrefabMap[vehicleObj] = selectedPrefab;
                return vehicle;
            }

            return null;
        }

        private GameObject PickVehiclePrefab(bool oncoming, bool allowRodeoSpecial, out VehicleDataSO rodeoCaptureData)
        {
            rodeoCaptureData = null;
            if (ScoreManager.IntroRoute && !oncoming)
            {
                if (!ScoreManager.LearningControls && learnerSports != null &&
                    ScoreManager.DiscoveryMetres >= nextSportsAt)
                {
                    nextSportsAt = ScoreManager.DiscoveryMetres + 100;
                    return learnerSports;
                }
                var basic = Random.value < .5f ? learnerSedan : learnerHatch;
                if (basic != null) return basic;
            }
            if (civilianTrafficPrefabs.Count == 0) return null;

            if (oncoming)
            {
                return civilianTrafficPrefabs[Random.Range(0, civilianTrafficPrefabs.Count)];
            }

            // 1. Occasionally spawn a locked Rodeo Capture vehicle with "NEW!" badge (max 1 active at a time)
            if (allowRodeoSpecial && Random.value < rodeoSpawnChancePerWave && !HasActiveRodeoCaptureOnRoad())
            {
                lockedRodeo.Clear();
                for (int i = 0; i < allCatalogData.Count; i++)
                {
                    var d = allCatalogData[i];
                    if (d.UnlockTier == VehicleUnlockTier.RodeoCapture && !IsVehicleUnlocked(d))
                    {
                        lockedRodeo.Add(d);
                    }
                }

                if (lockedRodeo.Count > 0)
                {
                    rodeoCaptureData = lockedRodeo[Random.Range(0, lockedRodeo.Count)];
                    return rodeoCaptureData.VehiclePrefab;
                }
            }

            // 2. 20% chance to spawn one of the player's ALREADY-UNLOCKED special vehicles (rewards buying/capturing!)
            if (Random.value < 0.20f)
            {
                unlockedSpecials.Clear();
                for (int i = 0; i < allCatalogData.Count; i++)
                {
                    var d = allCatalogData[i];
                    if ((d.UnlockTier == VehicleUnlockTier.RodeoCapture || d.UnlockTier == VehicleUnlockTier.ShopExclusive)
                        && IsVehicleUnlocked(d))
                    {
                        unlockedSpecials.Add(d.VehiclePrefab);
                    }
                }

                if (unlockedSpecials.Count > 0)
                {
                    return unlockedSpecials[Random.Range(0, unlockedSpecials.Count)];
                }
            }

            // 3. Default: Civilian low-poly traffic (Taxi, Sedan, Hatchback, SUV, Pickup, Van, Bus, Truck)
            return civilianTrafficPrefabs[Random.Range(0, civilianTrafficPrefabs.Count)];
        }

        private bool IsVehicleUnlocked(VehicleDataSO data)
        {
            if (data == null) return false;
            if (data.UnlockTier == VehicleUnlockTier.StarterFree || data.UnlockPriceCoins <= 0) return true;
            return saveService != null && saveService.Data.unlockedVehicleIds.Contains(data.VehicleName);
        }

        private bool HasActiveRodeoCaptureOnRoad()
        {
            for (int i = 0; i < activeVehicles.Count; i++)
            {
                var v = activeVehicles[i];
                if (v == null || !v.gameObject.activeSelf) continue;
                var tag = v.GetComponent<RodeoCaptureTag>();
                if (tag != null && tag.IsActiveCaptureTarget) return true;
            }
            return false;
        }

        public BaseVehicle SpawnEmergencyReviveVehicle(Vector3 position)
        {
            // The world is frozen. Prefer a nearby ride, then try free lanes
            // at the crash and a short way back, never ahead for free distance.
            var road = HighwayActionDirector.Instance;
            if (road != null && road.Reserved(position.z)) return null;
            BaseVehicle nearby = null;
            float nearest = float.PositiveInfinity;
            foreach (var v in activeVehicles)
            {
                if (v == null || !v.isActiveAndEnabled || v.IsPlayerHijacked || !v.CanBeHijacked || v.IsRampAirborne) continue;
                Vector3 offset = v.transform.position - position;
                if (offset.z > 0f || offset.z < -3f || Mathf.Abs(offset.x) > 2.4f || offset.sqrMagnitude >= nearest) continue;
                nearby = v;
                nearest = offset.sqrMagnitude;
            }
            if (nearby != null) return nearby;

            float best = float.PositiveInfinity;
            Vector3 spawnPos = default;
            for (int back = 0; back <= 16 && float.IsInfinity(best); back += 4)
            {
                float z = position.z - back;
                if (road != null && road.Reserved(z)) continue;
                foreach (float x in GameConstants.LANE_X_POSITIONS)
                {
                    if (road != null && road.FeatureLane(x,z)) continue;
                    float cost = Mathf.Abs(x - position.x);
                    if (cost >= best) continue;
                    bool blocked = false;
                    foreach (var v in activeVehicles)
                    {
                        if (v == null || !v.isActiveAndEnabled || v.Wrecked) continue;
                        Vector3 p = v.transform.position;
                        if (Mathf.Abs(p.x - x) < 2.6f && Mathf.Abs(p.z - z) < 7f)
                        {
                            blocked = true;
                            break;
                        }
                    }
                    if (blocked) continue;
                    best = cost;
                    spawnPos = new Vector3(x, 0f, z);
                }
            }
            if (float.IsInfinity(best)) return null;
            GameObject prefab = civilianTrafficPrefabs.Find(p=>p!=null && p.GetComponent<BaseVehicle>()!=null);
            if (prefab == null) return null;
            GameObject obj = pooler != null
                ? pooler.SpawnGameObject(prefab, spawnPos, Quaternion.identity)
                : Instantiate(prefab, spawnPos, Quaternion.identity);
            if (obj == null) return null;
            if (!obj.TryGetComponent<BaseVehicle>(out var vehicle) || !vehicle.isActiveAndEnabled)
            {
                if (pooler != null) pooler.DespawnGameObject(obj,prefab);
                else Destroy(obj);
                return null;
            }
            vehicle.ConfigureAsTraffic(14f,false);
            if (obj.TryGetComponent<RodeoCaptureTag>(out var tag)) tag.ClearTag();
            activeVehicles.Add(vehicle);
            instanceToPrefabMap[obj]=prefab;
            return vehicle;
        }

        private void RecyclePassedVehicles()
        {
            float playerZ = playerTransform.position.z;

            for (int i = activeVehicles.Count - 1; i >= 0; i--)
            {
                BaseVehicle vehicle = activeVehicles[i];

                if (vehicle == null || !vehicle.gameObject.activeSelf)
                {
                    activeVehicles.RemoveAt(i);
                    continue;
                }

                bool farBehind = playerZ - vehicle.transform.position.z > recycleBehindDistance;
                bool fellBelowWorld = vehicle.transform.position.y < -12.0f;

                if (!vehicle.IsPlayerHijacked && (farBehind || fellBelowWorld ||
                    HighwayActionDirector.Instance?.Reserved(vehicle.transform.position.z)==true))
                {
                    activeVehicles.RemoveAt(i);
                    GameObject vehicleObj = vehicle.gameObject;

                    if (pooler != null && instanceToPrefabMap.TryGetValue(vehicleObj, out var originalPrefab))
                    {
                        pooler.DespawnGameObject(vehicleObj, originalPrefab);
                    }
                    else
                    {
                        Destroy(vehicleObj);
                    }

                    instanceToPrefabMap.Remove(vehicleObj);
                }
            }
        }


    }
}
