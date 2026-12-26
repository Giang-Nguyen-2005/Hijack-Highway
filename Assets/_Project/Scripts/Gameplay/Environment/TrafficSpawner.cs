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
        // Metres inside a map: the first wanted car, the road between two of them, and after one that got away.
        private const float WantedFrom = 280f, WantedGap = 430f, WantedAgain = 130f;
        private float wantedAt = -1f;
        private int wantedMap = -1, wantedTaken;
        private bool wantedOut;

        [Header("Target Tracking")]
        [SerializeField] private Transform playerTransform;

        internal IReadOnlyList<BaseVehicle> Vehicles => activeVehicles;
        private readonly List<BaseVehicle> activeVehicles = new List<BaseVehicle>(32);
        private readonly Dictionary<GameObject, GameObject> instanceToPrefabMap = new Dictionary<GameObject, GameObject>(32);
        private readonly Dictionary<string, GameObject> vehicleByNameLookup = new Dictionary<string, GameObject>();

        private readonly List<GameObject> civilianTrafficPrefabs = new List<GameObject>();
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
            if (saveService != null) saveService.VehicleEquipped -= OnGarageEquipped;
            lesson?.End();
            avoidance?.StopListening();
            exitCrash?.Dispose();
            if (skills != null) PlayerController.OnPlayerDiedGlobal -= skills.Reset;
            CarHunt.Hijacked -= OnWantedTaken;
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

            CarHunt.Hijacked += OnWantedTaken;
            BuildCompleteVehicleRoster();
            ApplyEquippedStartingVehicleIfNeeded();
            if (saveService != null) saveService.VehicleEquipped += OnGarageEquipped;
            props=FindFirstObjectByType<HighwayPropSpawner>();
            skills = new RoadSkills(playerController, playerTransform, transform, activeVehicles);
            avoidance = new TrafficAvoidance(activeVehicles, props, playerController, playerTransform, HasGap);
            signals = new TrafficSignals(activeVehicles, props, playerController, playerTransform, HasGap);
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
                avoidance.Listen();
                PlayerController.OnPlayerDiedGlobal += skills.Reset;
            }
            if(playerController!=null) exitCrash=new ExitCrash(this,playerController);
        }

        private GameObject learnerSedan, learnerHatch, learnerSports;
        private float nextSportsAt;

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
        private void OnGarageEquipped()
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
        private TrafficAvoidance avoidance;
        private TrafficSignals signals;
        private RoadSkills skills;
        private GameObject skillTruck;
        private FirstDrive lesson;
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
                if(!roadCamera) return boundaryZ=Mathf.Max(boundaryZ,z+130f);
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

            HighwayActionDirector.Instance?.GuideTraffic(activeVehicles);
            RecyclePassedVehicles();
            if (FirstDrive.Active)
            {
                lesson.Tick();
                return;
            }
            skills.Tick();

            float playerZ = playerTransform.position.z;
            var junction=HighwayActionDirector.Instance;
            if(junction!=null && junction.ShowingTurn) playerZ=junction.TrackZ;
            float metres = ScoreManager.Instance != null ? ScoreManager.Instance.CurrentDistanceScore : 0f;
            if(junction!=null && junction.ShowingTurn) return;
            avoidance.Tick(playerZ);
            signals.Tick(playerZ,metres);
            float entry=EntryZ;
            // Advance the queue with traffic, so row spacing depends on closing speed.
            float cruise=9f;
            if(playerController && playerController.CurrentVehicle)
                cruise=Mathf.Min(cruise,playerController.CurrentVehicle.RoadPace*.60f);
            nextWaveSpawnZ=Mathf.Max(entry,nextWaveSpawnZ+cruise*Time.deltaTime*BaseVehicle.GlobalSpeedScale);
            // Rows tighten up to 1000 m, then spread again so catches need longer jumps. The widest
            // late gap (17.5 m) stays below the 19 m opening gap, so a jump target is always in reach.
            float level=DifficultyCurve.Level(metres);
            float spacing=Mathf.Lerp(19f,14f,Mathf.Min(level,1f))+3.5f*DifficultyCurve.Late(metres);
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

        // Other systems ask for the armed skill through the spawner even before Start has run.
        internal RoadSkills Skills => skills;
        internal bool WingsActive => skills?.Armed == RoadSkills.Skill.Wings;
        internal void UseWings() => skills?.Spend();
        internal bool BounceActive => skills?.Armed == RoadSkills.Skill.Bounce;
        internal void UseBounce() => skills?.Spend();
        internal bool GrappleActive => skills?.Armed == RoadSkills.Skill.Hook;
        internal void UseGrapple() => skills?.Spend();
        internal void SinkProps(float x, float from, float to, float half) { if (props) props.SinkProps(x, from, to, half); }
        internal BaseVehicle SkyLanding(Vector3 from) => skills?.SkyLanding(from);

        // Seed the exit from outside the frustum while the player is still swinging.
        internal void PrepareSkyExit(float endZ, float secondsLeft)
        {
            float spawnZ = endZ + 16f - 9f * secondsLeft;
            if (spawnZ < EntryZ || HighwayActionDirector.Instance?.Reserved(spawnZ) == true) return;
            foreach (var v in activeVehicles)
                if (v != null && v.CanBeHijacked && !v.IsPlayerHijacked &&
                    Mathf.Abs(v.transform.position.z + v.CurrentForwardSpeed * secondsLeft - endZ - 16f) < 10f) return;
            foreach (float lane in GameConstants.LANE_X_POSITIONS)
                if (SpawnVehicleAtLane(lane, spawnZ, false, false) != null) break;
        }
        internal bool SkillBusy => skills?.Busy == true;
        internal void PerfectEscapeReward() => skills?.PerfectEscapeReward();
        internal BaseVehicle NextStuntCar(Vector3 from) => skills?.NextStuntCar(from);

        private void InitialTrafficSpawn()
        {
            if (playerTransform == null) return;

            float startCarZ = Mathf.Max(playerTransform.position.z, 15.0f);
            if (saveService != null && !saveService.Data.tutorialCompleted && playerController != null)
            {
                float lane = playerTransform.position.x < 0 ? 1.9f : -1.9f;
                var convoy = new List<BaseVehicle>();
                for (int i = 0; i < 5; i++)
                {
                    var car = SpawnVehicleAtLane(i % 2 == 0 ? lane : -lane, startCarZ + FirstDrive.Lead + FirstDrive.Spacing * i,
                        false, false, i == 0 ? learnerSedan : null);
                    if (car != null) convoy.Add(car);
                }
                if (convoy.Count > 0)
                {
                    lesson = new FirstDrive(playerController, convoy, lane);
                    nextWaveSpawnZ = startCarZ + 180f;
                    return;
                }
            }
            if (saveService != null && saveService.Data.GuidedOpening)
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

            bool allowRodeo = !ScoreManager.LearningControls && currentPlayerZ > 0f;
            for(int i=0;i<lanes.Length;i++)
            {
                int lane=(firstLane+i)%lanes.Length;
                // A pickup with a skill in its bed comes now and then.
                var load = currentPlayerZ > 0f && skills.Due ? skillTruck ??= civilianTrafficPrefabs.Find(p => p && p.name == "Traffic_Pickup") : null;
                var car = SpawnVehicleAtLane(lanes[lane],spawnZ,false,allowRodeo,load);
                if(!car) continue;
                if(load) skills.Load(car);
                firstLane=lane;
                break;
            }

            if (!ScoreManager.LearningSkills && currentPlayerZ >= 200f)
            {
                // Rows never hold more than two cars, so two of the four lanes stay open.
                float difficulty = Mathf.Min(DifficultyCurve.Level(currentPlayerZ), 1f);
                float late = DifficultyCurve.Late(currentPlayerZ);
                bool easy = DifficultyCurve.Breather(currentPlayerZ) > .5f;
                if (!easy && Random.value < Mathf.Min(.55f, 0.15f + difficulty * 0.25f + late * .15f))
                {
                    int secondLane = (firstLane + 2) % lanes.Length;
                    bool makeOncoming = !ScoreManager.IntroRoute && currentPlayerZ >= DifficultyCurve.OncomingFrom && (secondLane == 0 || secondLane == lanes.Length - 1) && Random.value < 0.22f + late * .13f;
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

        /// One car that comes from behind the camera, in the outer lane away from the player.
        internal BaseVehicle FromBehind(GameObject model,float z,float px)
        {
            if(!model || !roadCamera) return null;
            GeometryUtility.CalculateFrustumPlanes(roadCamera,viewPlanes);
            float x=px>0 ? -5.7f : 5.7f, at=z-19;
            if(GeometryUtility.TestPlanesAABB(viewPlanes,new Bounds(new Vector3(x,2,at),new Vector3(5,5,10)))) at-=9;
            var v=SpawnVehicleAtLane(x,at,false,false,model,true);
            if(v) v.RacePace(32);
            return v;
        }

        internal bool Scatter(float z) => avoidance?.Scatter(z) == true;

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
                car.TryGetComponent<ConvoyPaint>(out var paint);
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

                var position = existing.transform.position;
                float dx = Mathf.Abs(position.x - laneX);
                float dz = Mathf.Abs(position.z - spawnZ);

                if (dx < 1.5f && dz < 20.0f) return false;
                if (dx < 4.2f && dz < 9.0f) return false;
            }
            return true;
        }

        private BaseVehicle SpawnVehicleAtLane(float laneX, float spawnZ, bool oncoming, bool allowRodeoSpecial, GameObject eventModel=null,bool rearEntry=false)
        {
            if(liveTraffic && spawnZ<EntryZ && !rearEntry) return null;
            if(!HasGap(laneX,spawnZ) || HighwayActionDirector.Instance?.FeatureLane(laneX,spawnZ)==true) return null;
            int wanted = -1;
            GameObject selectedPrefab = eventModel!=null ? eventModel : PickVehiclePrefab(oncoming, allowRodeoSpecial, out wanted);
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
                vehicle.BindTrafficWheels(selectedPrefab, playerTransform);
                vehicle.ConfigureAsTraffic(cruiseSpeed, oncoming);

                // The wanted car of this map carries a sticker.
                vehicleObj.TryGetComponent<RodeoCaptureTag>(out var existingTag);
                if (wanted >= 0)
                {
                    if (existingTag == null) existingTag = vehicleObj.AddComponent<RodeoCaptureTag>();
                    existingTag.Activate(wanted);
                    wantedOut = true;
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

        /// The car to hunt in this map when it is time for one, otherwise -1.
        private int WantedCar()
        {
            var score = ScoreManager.Instance;
            if (!score || saveService == null || HighwayActionDirector.Instance?.FinaleOn == true) return -1;
            float metres = score.RoadMetres;
            int map = (int)(metres / HighwayZoneDirector.METERS_PER_ZONE);
            float inside = metres - map * HighwayZoneDirector.METERS_PER_ZONE;
            if (map != wantedMap)
            {
                wantedMap = map;
                wantedTaken = 0;
                wantedOut = false;
                wantedAt = metres - inside + WantedFrom + Random.Range(0f, 80f);
            }
            if (HasActiveRodeoCaptureOnRoad()) return -1;
            if (wantedOut)
            {
                // The last one is gone without being ridden.
                wantedOut = false;
                wantedAt = Mathf.Max(wantedAt, metres + WantedAgain);
            }
            if (metres < wantedAt || wantedTaken >= CarHunt.PerMap || inside > HighwayZoneDirector.METERS_PER_ZONE - 150f) return -1;
            int car = CarHunt.CarOf(saveService.Data, HighwayZoneDirector.ThemeAt(map));
            return car >= 0 && !CarHunt.Owned(saveService.Data, car) && vehicleByNameLookup.ContainsKey(CarHunt.Cars[car]) ? car : -1;
        }

        private void OnWantedTaken(int car, int times)
        {
            wantedOut = false;
            wantedTaken++;
            if (ScoreManager.Instance) wantedAt = ScoreManager.Instance.RoadMetres + WantedGap + Random.Range(0f, 90f);
        }

        private GameObject PickVehiclePrefab(bool oncoming, bool allowRodeoSpecial, out int wanted)
        {
            wanted = allowRodeoSpecial && !oncoming ? WantedCar() : -1;
            if (wanted >= 0) return vehicleByNameLookup[CarHunt.Cars[wanted]];
            if (ScoreManager.IntroRoute && !oncoming)
            {
                // Best distance can stay constant through an entire retry.
                // Space the learner cars by actual progress in this run.
                float progress = ScoreManager.Instance ? ScoreManager.Instance.CurrentDistanceScore : 0;
                if (ScoreManager.AutoSkillsOpen && learnerSports != null && progress >= nextSportsAt)
                {
                    nextSportsAt = progress + 100f;
                    return learnerSports;
                }
                var basic = Random.value < .5f ? learnerSedan : learnerHatch;
                if (basic != null) return basic;
            }
            if (civilianTrafficPrefabs.Count == 0) return null;

            if (Random.value < LocalShare && LocalCar(oncoming) is { } local) return local;
            if (oncoming)
            {
                return civilianTrafficPrefabs[Random.Range(0, civilianTrafficPrefabs.Count)];
            }

            // 1. 20% chance to spawn one of the player's ALREADY-UNLOCKED special vehicles (rewards buying/capturing!)
            if (Random.value < 0.20f)
            {
                unlockedSpecials.Clear();
                for (int i = 0; i < allCatalogData.Count; i++)
                {
                    var d = allCatalogData[i];
                    if ((d.UnlockTier == VehicleUnlockTier.RodeoCapture || d.UnlockTier == VehicleUnlockTier.ShopExclusive)
                        && !CarHunt.StaysHome(d.VehicleName) && IsVehicleUnlocked(d))
                    {
                        unlockedSpecials.Add(d.VehiclePrefab);
                    }
                }

                if (unlockedSpecials.Count > 0)
                {
                    return unlockedSpecials[Random.Range(0, unlockedSpecials.Count)];
                }
            }

            // 2. Default: Civilian low-poly traffic (Taxi, Sedan, Hatchback, SUV, Pickup, Van, Bus, Truck)
            return civilianTrafficPrefabs[Random.Range(0, civilianTrafficPrefabs.Count)];
        }

        private const float LocalShare = .16f;

        /// The car that belongs to the map ahead. While it is the one to hunt it comes only with its sticker, or towards you.
        private GameObject LocalCar(bool oncoming)
        {
            float metres = ScoreManager.Instance ? ScoreManager.Instance.RoadMetres + 110f : 0f;
            int theme = HighwayZoneDirector.ThemeAt((int)(metres / HighwayZoneDirector.METERS_PER_ZONE)), car = CarHunt.Local[theme];
            var data = saveService != null ? saveService.Data : null;
            if (!oncoming && !CarHunt.Owned(data, car) && CarHunt.CarOf(data, theme) == car) return null;
            return vehicleByNameLookup.TryGetValue(CarHunt.Cars[car], out var prefab) ? prefab : null;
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
                v.TryGetComponent<RodeoCaptureTag>(out var tag);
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
            vehicle.BindTrafficWheels(prefab, playerTransform);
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

                var position = vehicle.transform.position;
                bool farBehind = playerZ - position.z > recycleBehindDistance;
                bool fellBelowWorld = position.y < -12.0f;

                if (!vehicle.IsPlayerHijacked && (farBehind || fellBelowWorld ||
                    vehicle.IsOncomingTraffic && HighwayActionDirector.Instance?.ExitJustSet(position.z)==true))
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
