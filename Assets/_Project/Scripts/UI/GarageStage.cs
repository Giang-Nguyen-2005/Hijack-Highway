using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using Object=UnityEngine.Object;

namespace HijackHighway.UI
{
    // Isolated preview with only the visual child of the vehicle prefab.
    internal sealed class GarageStage
    {
        const int Layer=30;
        readonly GameObject room=new GameObject("Garage | Hideout");
        readonly Transform turn;
        readonly Camera lens;
        readonly Light lamp;
        readonly RenderTexture frame;
        readonly Mesh mesh=new Mesh {name="Warehouse"};
        readonly Material paint;
        readonly Shader studio=Resources.Load<Shader>("HighwayUI/Showroom");
        readonly Dictionary<(Material source, bool runner),Material> finishes=new();
        Vector2 footprint=new Vector2(1,2.55f);
        readonly bool stageLighting;
        static readonly int Contact=Shader.PropertyToID("_Contact"), Axis=Shader.PropertyToID("_Axis");

        void Dress(GameObject root,bool runner)
        {
            if (!studio || !studio.isSupported) return;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!(renderer is MeshRenderer || renderer is SkinnedMeshRenderer)) continue;
                var slots=renderer.sharedMaterials;
                for(int j=0;j<slots.Length;j++)
                {
                    var sourceMat=slots[j];
                    if(!sourceMat || sourceMat.renderQueue>=2450) continue;
                    if(!finishes.TryGetValue((sourceMat,runner),out var finish))
                    {
                        string id=sourceMat.name.ToLowerInvariant();
                        int part=runner ? 6 : id.Contains("window") || id.Contains("glass") ? 1 :
                            id.Contains("tire") || id.Contains("tyre") ? 2 :
                            id.Contains("wheel") || id.Contains("chrome") ? 3 :
                            id.Contains("headlight") ? 4 : id.Contains("rear_light") ? 5 : 0;
                        finish=new Material(studio) {name="Stage "+sourceMat.name};
                        finish.SetFloat("_Part",part);
                        finish.SetFloat(Dusk,finishWarmth);
                        string map=sourceMat.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
                        if (sourceMat.HasProperty(map))
                        {
                            finish.SetTexture("_BaseMap",sourceMat.GetTexture(map));
                            finish.SetTextureScale("_BaseMap",sourceMat.GetTextureScale(map));
                            finish.SetTextureOffset("_BaseMap",sourceMat.GetTextureOffset(map));
                        }
                        finish.SetColor("_BaseColor",sourceMat.HasProperty("_BaseColor") ? sourceMat.GetColor("_BaseColor")
                            : sourceMat.HasProperty("_Color") ? sourceMat.GetColor("_Color") : Color.white);
                        finishes.Add((sourceMat,runner),finish);
                    }
                    slots[j]=finish;
                }
                renderer.sharedMaterials=slots;
            }
        }

        void ContactPatch()
        {
            if(!stageLighting) return;
            var at=turn.localPosition;
            var x=turn.right;
            var z=turn.forward;
            var size=fitting ? new Vector2(.39f,.26f) : footprint;
            // Skyfang flies in from far off: the patch stays under her and fades with her height.
            if(fitting && tide!=null) at+=tide.Ground(turn.position,ref size);
            paint.SetVector(Contact,new Vector4(at.x,at.z,1/size.x,1/size.y));
            paint.SetVector(Axis,fitting ? new Vector4(1,0,0,1) : new Vector4(x.x,x.z,z.x,z.z));
        }
        readonly List<Vector3> points=new List<Vector3>();
        readonly List<Color32> colors=new List<Color32>();
        readonly List<int> tris=new List<int>();
        GameObject car,source;
        float angle,velocity,idle,flash;
        float pitch=15f, targetPitch=15f, zoom, revealStart, revealTravel;
        Color revealColor;
        bool dragging;
        internal bool Zoomed { get; private set; }
        const float RevealDuration = 1.28f;
        readonly bool rooftop;
        float clock;
        MenuPerformer performer;
        readonly LobbyStreet street;                         // the lobby only; the skin shop keeps the roof at dusk
        KitsuneFlames fire;
        SkyfangTide tide;
        GraffitiWash wash;
        GameObject patrol;
        GraffitiChase chase;
        SkyfangHeist heist;
        KitsuneDecoy decoy;
        KitsuneSleeves sleeves;
        GameObject officer;
        Transform officerShade;
        bool chased;
        Transform anchor, bagGrip;
        int look = -1;
        bool fitting, shopPose;
        float spin;
        internal void RotateLook(float degrees) => spin += degrees;
        internal void PreviewLook(int index, bool preview)
        {
            // PinRider can run before the next Tick. Never bind the intro to the parked car.
            if (preview) turn.localPosition=RoofSpot;
            fitting = preview;
            RefreshFinishLight();
            spin = 0;
            if (preview && bagGrip) bagGrip.gameObject.SetActive(false);
            turn.gameObject.SetActive(!preview);
            if (look == index && anchor && shopPose == preview) return;
            if (!Gameplay.Player.RunnerLooks.Prefab(index)) return;
            look = index;
            shopPose = preview;
            fire?.Dispose();
            fire = null;
            tide?.Dispose();
            tide = null;
            wash?.Dispose();
            wash = null;
            chase?.Dispose();
            chase = null;
            heist?.Dispose();
            heist = null;
            decoy?.Dispose();
            decoy = null;
            sleeves?.Dispose();
            sleeves = null;
            performer?.Dispose();
            performer = null;
            if (anchor) { anchor.gameObject.SetActive(false); Object.Destroy(anchor.gameObject); }
            var thief=Gameplay.Player.RunnerLooks.Prefab(index);
            if(thief!=null)
            {
                // A separate parent owns placement; animation tracks can only move the child.
                anchor = Node("Scout placement");
                var actor=Object.Instantiate(thief,anchor,false);
                SetLayer(actor);
                Dress(actor,true);
                if (!preview) street?.Outline(actor,4.6f);
                actor.transform.localRotation=Quaternion.Euler(0,rooftop ? 167f : 202f,0);
                actor.transform.localPosition=rooftop ? Vector3.zero : new Vector3(3.04f,.008f,-.4f);
                // The keyed idle stands cleanly on its own; the Mixamo idle needed SettleIdle, which bent the legs.
                performer=new MenuPerformer(actor,anchor,Gameplay.Player.RunnerLooks.ShopIdle(index) ?? MenuPerformer.ShopIdle);
                if (bagGrip) performer.AttachBag(bagGrip);
                if (preview) performer.Play(Gameplay.Player.RunnerLooks.ShopIntro(index) ?? Gameplay.Player.RunnerLooks.ShopCheer(index) ?? MenuPerformer.Swap);
                if (rooftop && IsKitsune && performer.Ready)
                {
                    fire=KitsuneFlames.Create(actor,Layer);
                    Burn();                                  // hides him before the first picture of the entrance
                    if (preview) nextAction=3f;
                }
                if (rooftop && IsSkyfang && performer.Ready)
                {
                    tide=SkyfangTide.Create(actor,Layer);
                    Flow();
                }
                if (!performer.Ready)
                {
                    var animator=actor.GetComponentInChildren<Animator>();
                    if (animator!=null) animator.SetBool("IsRiding",true);
                    actor.transform.localPosition=new Vector3(3.25f,0,-.6f);
                    Debug.LogWarning("ScoutMenu idle or humanoid rig missing. Using the original pose.");
                }
            }
            if (!preview) ArrangeLobby();
        }

        // Built once, then only shown while it drives past.
        GameObject PoliceCar()
        {
            if (patrol) return patrol;
            var prefab=Resources.Load<GameObject>("Vehicles/PoliceCar_Vehicle");
            var body=prefab ? prefab.transform.Find("VisualModel") : null;
            if (!body) return null;
            patrol=Node("Police car").gameObject;
            var model=Object.Instantiate(body.gameObject,patrol.transform,false);
            SetLayer(model);
            Fit(model.transform,Vector3.zero,4.7f,2.3f);
            Dress(model,false);
            street.Outline(model,4.6f);
            street.PoolUnder(patrol.transform,new Vector2(1.38f,2.46f));
            patrol.SetActive(false);
            return patrol;
        }

        // The policeman and the money of the chase, built once as well.
        GameObject Officer()
        {
            if (officer) return officer;
            var prefab=Resources.Load<GameObject>(GraffitiChase.Officer);
            if (!prefab || !studio || !studio.isSupported) return null;
            officer=Node("Officer").gameObject;
            officerShade=street.PoolForAnother();
            var model=Object.Instantiate(prefab,officer.transform,false);
            SetLayer(model);
            // GraffitiChase, SkyfangHeist and KitsuneDecoy sample a clip at the time of the rider's, so none plays by itself.
            foreach (var player in model.GetComponentsInChildren<Animation>(true)) player.enabled=false;
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                bool money=skin.name.Contains("Money");
                var finish=new Material(studio) {name=money ? "Stage Money" : "Stage Officer"};
                finish.SetFloat("_Part",6f);
                finish.SetFloat(Dusk,finishWarmth);
                finish.SetTexture("_BaseMap",Resources.Load<Texture2D>(GraffitiChase.Officer+(money ? "_Money" : "_Color")));
                finishes.Add((finish,true),finish);
                skin.sharedMaterial=finish;
                skin.updateWhenOffscreen=true;           // the clip takes him far from where the file has him
                if (!money || skin.name.Contains("MoneyBag")) street.Outline(skin.gameObject,4.6f);   // loose bills are too thin for a line
            }
            return officer;
        }

        // In the lobby the fire, the officer, the lanterns and nobody take turns.
        int kitsuneAct;
        string KitsuneAct()
        {
            kitsuneAct=(kitsuneAct+1)%4;
            return kitsuneAct switch
            {
                1 when sleeves!=null => KitsuneFlames.Warmth,
                2 when decoy!=null => KitsuneDecoy.Clip,
                3 when sleeves!=null => KitsuneFlames.Lanterns,
                _ => null
            };
        }
        // Acts with the police: two take turns, and some riders have only one.
        string PoliceAct()
        {
            if (IsSkyfang && !fitting) return SharkAct();
            if (IsKitsune) return KitsuneAct();
            if (chase==null) return wash?.Clip;
            chased=!chased;
            return chased || wash==null ? chase.Clip : wash.Clip;
        }

        // Skyfang's acts come in any order, never the same one twice in a row.
        string sharkAct;
        string SharkAct()
        {
            if (tide==null) return null;
            string next;
            do next=SkyfangTide.Acts[choices.Next(SkyfangTide.Acts.Length)];
            while (next==sharkAct || next==SkyfangHeist.Clip && heist==null);
            return sharkAct=next;
        }

        // The rider runs from the police, or runs back to the car and washes it.
        void ArrangeLobby()
        {
            if (street==null) return;
            wash?.Dispose();
            wash=null;
            chase?.Dispose();
            chase=null;
            heist?.Dispose();
            heist=null;
            decoy?.Dispose();
            decoy=null;
            sleeves?.Dispose();
            sleeves=null;
            if (!fitting && car && source && performer!=null && Gameplay.Player.RunnerLooks.PoliceActs(look) is string rider)
            {
                string washing=rider+GraffitiWash.Take, running=rider+GraffitiChase.Take;
                if (performer.Has(washing)) wash=GraffitiWash.Create(washing,anchor.gameObject,car,source.name,PoliceCar(),Layer);
                if (performer.Has(running)) chase=GraffitiChase.Create(running,anchor.gameObject,Officer(),officerShade,Layer);
            }
            // Skyfang calls her shark when he comes for her.
            if (!fitting && tide!=null && performer!=null && performer.Ready)
                heist=SkyfangHeist.Create(anchor.gameObject,Officer(),officerShade,Layer);
            // Kitsune lets him catch a flame.
            if (!fitting && IsKitsune && fire!=null && performer!=null && performer.Ready)
            {
                decoy=KitsuneDecoy.Create(Officer(),officerShade,fire);
                // He warms his hands at a flame, and hangs lanterns.
                sleeves=KitsuneSleeves.Create(anchor.gameObject);
            }
            street.Shade(footprint);
            street.Follow(street.ThiefPoint);
        }
        Vector3 RiderPoint => street.ThiefPoint+(wash?.Shift ?? Vector3.zero);
        readonly System.Random choices = new System.Random();
        internal bool ShowingBag => bagGrip && bagGrip.gameObject.activeInHierarchy;
        float nextAction = 1.95f;
        Vector2 homeSize=new Vector2(1040,1720);
        Vector2 homeFocus;
        internal void FrameHome(Vector2 size,Vector2 focus)
        {
            homeSize=size;
            homeFocus=focus;
            lens.aspect=size.x/size.y;
        }
        int previousAct = -1;
        bool nods;
        bool queuedTap;

        internal Vector2 ActorUV => performer != null && performer.Ready
            ? (Vector2)lens.WorldToViewportPoint(performer.Center) : new Vector2(.5f,.52f);
        internal void Taunt()
        {
            if (performer == null || !performer.Ready) return;
            if (performer.Busy) { queuedTap = true; return; }
            nextAction = 7f;
            performer.Play(PoliceAct() is string police ? police : IsKitsune ? KitsuneActs[1] : Stance is string own ? own+"_LobbyLook" : MenuPerformer.Look);
        }
        // Pixel Rogue (and Ember, on the rogue pair) stays in her select idle when bought or equipped; other looks cheer.
        internal void Cheer() { if (look<0 || look>=Gameplay.Player.RunnerLooks.All.Length || Gameplay.Player.RunnerLooks.All[look].id is not ("rogue" or "ember" or "kitsune" or "skyfang")) performer?.Play(Gameplay.Player.RunnerLooks.ShopCheer(look) ??
            (fitting ? MenuPerformer.Equip : MenuPerformer.Unlock)); }
        internal void Shrug() { if (fitting) performer?.Play(MenuPerformer.Shrug); }

        internal RenderTexture Output => frame;
        internal void SetVisible(bool visible)
        {
            if(room!=null && room.activeSelf!=visible) room.SetActive(visible);
        }

        // Kitsune Striker fidgets with his own acts, in the lobby and in the shop. In the lobby three flames of four become one of his acts there (KitsuneAct).
        static readonly string[] KitsuneActs = { KitsuneFlames.Foxfire, "Kitsune_IdleMask", "Kitsune_IdlePuppets" };
        string Stance => Gameplay.Player.RunnerLooks.Stance(look);
        bool IsKitsune => look>=0 && look<Gameplay.Player.RunnerLooks.All.Length && Gameplay.Player.RunnerLooks.All[look].id=="kitsune";
        bool IsEmber => look>=0 && look<Gameplay.Player.RunnerLooks.All.Length && Gameplay.Player.RunnerLooks.All[look].id=="ember";
        bool IsSkyfang => look>=0 && look<Gameplay.Player.RunnerLooks.All.Length && Gameplay.Player.RunnerLooks.All[look].id=="skyfang";
        void Flow()
        {
            heist?.Tick(performer.Playing,performer.Elapsed,street.ThiefPoint,LobbyStreet.Facing,lens.transform.rotation,tide);
            if (tide!=null && SkyfangTide.Plays(performer.Playing) && performer.Playing!=SkyfangHeist.Clip)
            {
                var turn=Quaternion.Euler(0,LobbyStreet.Facing,0);
                tide.Lay(street.ThiefPoint-turn*GraffitiChase.Soles*GraffitiChase.Scale,turn,GraffitiChase.Scale);
            }
            tide?.Tick(performer.Playing,performer.Elapsed,performer.IdleTime,lens.transform,fitting);
        }
        void Burn()
        {
            if (street!=null) decoy?.Tick(performer.Playing,performer.Elapsed,street.ThiefPoint,LobbyStreet.Facing);
            fire?.Tick(performer.Playing,performer.Elapsed,lens.transform);
            sleeves?.Tick(performer.Playing,performer.Elapsed);
            // His pool on the road goes and comes with him.
            if (street!=null && decoy!=null) street.Follow(street.ThiefPoint+(fire.Hidden ? new Vector3(0,-5,0) : Vector3.zero));
        }

        void Animate(float dt)
        {
            if (performer == null || !performer.Ready) return;
            performer.Tick(dt);
            Burn();
            Flow();
            if (wash!=null)
            {
                wash.Tick(performer.Playing,performer.Elapsed,street.ThiefPoint,lens.transform.rotation);
                street.Follow(wash.Under);
            }
            if (chase!=null)
            {
                chase.Tick(performer.Playing,performer.Elapsed,street.ThiefPoint,LobbyStreet.Facing,lens.transform.rotation);
                if (performer.Playing==chase.Clip) street.Follow(chase.Under);
            }
            if (tide!=null && street!=null) street.Follow(performer.Playing==SkyfangTide.Surf ? tide.Under(street.ThiefPoint) : street.ThiefPoint);
            Fidget(dt);
        }

        void Fidget(float dt)
        {
            if (performer.Busy || !rooftop || dt <= 0) return;
            if (queuedTap)
            {
                queuedTap = false;
                Taunt();
                return;
            }
            nextAction -= dt;
            if (IsSkyfang)                                   // her fidgets are part of her 20 s idle, an act waits for a quiet moment in it
            {
                if (nextAction > 0 || !SkyfangHeist.Calm(performer.IdleTime)) return;
                nextAction = choices.Next(14,24);
                if (choices.Next(4)==0) return;              // now and then she just idles on
                if (SharkAct() is string shark) performer.Play(shark);
                return;
            }
            if (nextAction > 0) return;
            // Ember folds her hands for a moment in her idle; an act begins from her open stance.
            if (IsEmber && performer.IdleTime is > .8f and < 2.9f) return;
            int act = previousAct < 0 ? 0 : choices.Next(3);
            if (act == previousAct) act = (act+1)%3;
            previousAct = act;
            nextAction = choices.Next(6,11);
            if (act == 0 && PoliceAct() is string police) performer.Play(police);
            else if (IsKitsune) performer.Play(KitsuneActs[act]);
            else if (Stance is string own) performer.Play(own+((nods = !nods) ? "_LobbyNod" : "_LobbyLook"));
            else if (act == 0) performer.Play(MenuPerformer.Toss);
            else if (act == 1) performer.Play(MenuPerformer.Look);
            else performer.Play(choices.Next(2)==0 ? MenuPerformer.Cardio : MenuPerformer.Groove);
        }

        Transform Node(string name)
        {
            var child=new GameObject(name);
            child.layer=Layer;
            child.transform.SetParent(room.transform,false);
            return child.transform;
        }

        public GarageStage(RawImage output,Shader shader,bool rooftop=false)
        {
            this.rooftop=rooftop;
            if(rooftop) room.name="Lobby | Skyline";
            room.layer=Layer;
            room.transform.position=Vector3.down*350;
            int profile=HijackHighway.Core.MobileGraphics.Level;
            float scale=profile==0 ? .625f : profile==1 ? .8f : 1f;
            // The lobby fills the screen, so its picture has the shape of the screen.
            float across=Mathf.Clamp(Screen.width,480,1080)*(profile==0 ? .7f : profile==1 ? .85f : 1f);
            frame=new RenderTexture(Mathf.RoundToInt(rooftop ? across : 880*scale),
                Mathf.RoundToInt(rooftop ? across*Mathf.Clamp((float)Screen.height/Mathf.Max(1,Screen.width),1.5f,2.3f) : 500*scale),
                24,RenderTextureFormat.ARGB32){name="Hideout preview",antiAliasing=rooftop && profile>0 ? 2 : 1};
            lens=Node("Garage camera").gameObject.AddComponent<Camera>();
            lens.targetTexture=frame;
            output.texture=frame;
            lens.cullingMask=1<<Layer;
            lens.orthographic=true;
            lens.orthographicSize=2.9f;
            lens.aspect=rooftop ? 864f/810f : 1.76f;
            lens.farClipPlane=32;
            lens.allowHDR=false;
            lens.allowMSAA=frame.antiAliasing>1;
            lens.clearFlags=CameraClearFlags.SolidColor;
            lens.backgroundColor=new Color(.04f,.07f,.12f);
            lens.transform.localRotation=Quaternion.Euler(21,0,0);
            lens.transform.localPosition=Vector3.up*1.15f-lens.transform.forward*14;
            turn=Node("Turntable");
            turn.localPosition=new Vector3(-.48f,.24f,0);
            var stageShader=Resources.Load<Shader>("HighwayUI/Stage");
            stageLighting=stageShader && stageShader.isSupported;
            paint=new Material(stageLighting ? stageShader : shader);
            if(stageLighting) paint.SetFloat("_Dusk",rooftop ? 1 : 0);
            if(rooftop)
            {
                lens.backgroundColor=new Color(.125f,.117f,.32f);
                turn.localPosition=RoofSpot;
                BuildRoof();
                street=new LobbyStreet(room.transform,Layer,shader);
            }
            else BuildRoom();
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris,0,true);
            room.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=walls=room.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=paint;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            lamp=Node("Overhead").gameObject.AddComponent<Light>();
            lamp.type=LightType.Spot;
            lamp.cullingMask=1<<Layer;
            lamp.transform.localPosition=new Vector3(-1,5,-2);
            lamp.transform.localRotation=Quaternion.Euler(68,0,0);
            lamp.range=10;
            lamp.spotAngle=78;
            lamp.color=new Color(1,.89f,.71f);
            PreviewLook(Gameplay.Player.RunnerLooks.Selected,false);
            var bag=Resources.Load<GameObject>("Heist/MoneyBag");
            var cloth=Resources.Load<Material>("Heist/MoneyBagSurface");
            if(bag!=null && cloth!=null)
            {
                var loot=Object.Instantiate(bag,room.transform,false);
                SetLayer(loot);
                foreach(var r in loot.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial=cloth;
                if (rooftop && performer != null && performer.Ready)
                {
                    var grip = bagGrip = Node("Bag grip");
                    loot.transform.SetParent(grip,false);
                    Fit(loot.transform,new Vector3(0,-.41f,0),.48f,.48f);
                    performer.AttachBag(grip);
                }
                else Fit(loot.transform,new Vector3(4,0,-1.38f),.84f,.86f);
            }
        }

        static readonly Vector3 RoofSpot=new Vector3(0,.01f,0);
        readonly MeshRenderer walls;
        static readonly int Dusk=Shader.PropertyToID("_Dusk");
        float districtWarmth, finishWarmth;

        internal void ShowMap(int theme)
        {
            street?.Build(theme);
            // Showroom interpolates between a blue rim and sunset orange.
            var light=Gameplay.Environment.HighwayZoneDirector.LobbyLight(theme);
            districtWarmth=Mathf.Clamp01(.24f+.95f*(light.r-light.b));
            RefreshFinishLight();
        }

        void RefreshFinishLight()
        {
            float next=rooftop ? (fitting ? 1f : districtWarmth) : 0f;
            if(Mathf.Approximately(finishWarmth,next)) return;
            finishWarmth=next;
            foreach(var finish in finishes.Values)
                if(finish) finish.SetFloat(Dusk,next);
        }

        static void SetLayer(GameObject obj)
        {
            foreach(var t in obj.GetComponentsInChildren<Transform>(true)) t.gameObject.layer=Layer;
            foreach(var r in obj.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static void Fit(Transform model,Vector3 floor,float length,float height)
        {
            var parts=model.GetComponentsInChildren<MeshRenderer>();
            if(parts.Length==0) return;
            var bounds=parts[0].bounds;
            foreach(var part in parts) bounds.Encapsulate(part.bounds);
            var foot=bounds.center-Vector3.up*bounds.extents.y;
            float factor=Mathf.Min(length/Mathf.Max(.01f,bounds.size.x,bounds.size.z),height/Mathf.Max(.01f,bounds.size.y));
            Vector3 delta=model.position-foot;
            model.localScale*=factor;
            model.localPosition=floor+delta*factor;
        }

        internal bool Display(GameObject prefab)
        {
            if(prefab==source && car!=null) return true;
            if(car!=null){car.SetActive(false); Object.Destroy(car);}
            car=null;
            source=prefab;
            var model=prefab!=null ? prefab.transform.Find("VisualModel") : null;
            if(model==null) return false;
            turn.localRotation=Quaternion.identity;
            car=Object.Instantiate(model.gameObject,turn,false);
            SetLayer(car);
            Fit(car.transform,Vector3.zero,rooftop ? 4.7f : 5.15f,rooftop ? 2.3f : 2.48f);
            Dress(car,false);
            var panels=car.GetComponentsInChildren<MeshRenderer>();
            if(panels.Length>0)
            {
                var bounds=panels[0].bounds;
                foreach(var panel in panels) bounds.Encapsulate(panel.bounds);
                footprint=new Vector2(Mathf.Max(.2f,bounds.extents.x*1.09f),Mathf.Max(.3f,bounds.extents.z*1.045f));
            }
            if (rooftop)
            {
                street.Outline(car,4.6f);
                ArrangeLobby();
            }
            else if (performer != null)
            {
                performer.Play(MenuPerformer.Approve);
            }
            angle=125; velocity=flash=zoom=0; idle=2;
            pitch=targetPitch=15f;
            dragging=Zoomed=false;
            Tick(0);
            return true;
        }

        internal void PinRider()
        {
            if (fitting) { if(room.activeInHierarchy && performer != null && performer.Ready) performer.Place(turn.position); return; }
            if (rooftop && room.activeInHierarchy && performer != null && performer.Ready) performer.Place(RiderPoint);
        }

        // A short turn into the usual garage pose, using the existing drag inertia.
        // BeginInspect and ToggleZoom both cancel the coast immediately.
        internal void SelectPose(int direction)
        {
            if(rooftop || !car || dragging || flash>0f) return;
            float offset=direction*17f;
            angle=125f+offset;
            velocity=-6f*offset;
            idle=2f;
        }

        internal void BeginInspect()
        {
            dragging=true;
            flash=velocity=0;
            idle=4;
        }

        internal void Drag(Vector2 fraction)
        {
            float yaw = -360f*fraction.x;
            angle += yaw;
            targetPitch = Mathf.Clamp(targetPitch - 32f*fraction.y,13f,32f);
            float dt = Mathf.Max(.008f,Time.unscaledDeltaTime);
            velocity = Mathf.Lerp(velocity,Mathf.Clamp(yaw/dt,-310f,310f),1f-Mathf.Exp(-dt*24f));
        }

        internal void EndInspect(bool coast)
        {
            dragging=false;
            if (!coast) velocity=0;
            idle=4;
        }

        internal void ToggleZoom()
        {
            Zoomed=!Zoomed;
            if (!Zoomed) targetPitch=15f;
            velocity=flash=0;
            idle=4;
        }

        internal void Unlock(Color accent)
        {
            if (rooftop || car == null) return;
            revealStart=angle;
            revealTravel=360f+Mathf.DeltaAngle(angle,139f);
            revealColor=accent;
            velocity=0;
            dragging=Zoomed=false;
            targetPitch=15f;
            flash=RevealDuration;
            idle=3.8f;
            Cheer();
        }

        internal void Tick(float dt)
        {
            if(rooftop)
            {
                clock+=dt;
                if(walls.enabled!=fitting) walls.enabled=fitting;
                street.Show(!fitting);
                turn.localPosition=fitting ? RoofSpot : LobbyStreet.Park;
                if(fitting)
                {
                    lens.ResetProjectionMatrix();
                    lens.nearClipPlane=.3f;
                    lens.farClipPlane=32;
                    lens.clearFlags=CameraClearFlags.SolidColor;
                    lens.orthographic=tide==null;
                    if(tide==null) ContactPatch();
                    // Keep the feet anchored while leaving room for the rabbit victory jump.
                    float jumpRoom=look>=0 && Gameplay.Player.RunnerLooks.All[look].id=="rabbit" ? .24f : 0f;
                    lens.orthographicSize=1.41f+jumpRoom+.16f*(fire?.Wide ?? 0);
                    lens.transform.localRotation=Quaternion.Euler(6,0,0);
                    lens.transform.localPosition=Vector3.up*(.9f+jumpRoom+.17f*(fire?.Wide ?? 0))-lens.transform.forward*14;
                    lamp.intensity=10;
                    if (performer != null && performer.Ready)
                    {
                        performer.StandOn(turn.position,Quaternion.Euler(0,(tide!=null ? SkyfangTide.Facing : 166)+spin,0));
                        performer.Tick(dt);
                        tide?.Shoot(lens,turn.position,performer.Playing,performer.Elapsed);
                        Burn();
                        Flow();
                        if (tide!=null) ContactPatch();
                        if (IsKitsune) Fidget(dt);
                    }
                    return;
                }
                street.Aim(lens,homeSize,homeFocus,clock);
                turn.localRotation=Quaternion.Euler(0,LobbyStreet.Parked,0);
                if (performer != null && performer.Ready)
                    performer.StandOn(RiderPoint,Quaternion.Euler(0,LobbyStreet.Facing,0));
                Animate(dt);
                return;
            }
            Animate(dt);
            idle-=dt;
            float envelope=0f;
            if (flash>0)
            {
                flash=Mathf.Max(0,flash-dt);
                float t=1f-flash/RevealDuration;
                angle=revealStart+revealTravel*Mathf.SmoothStep(0f,1f,t);
                envelope=Mathf.Sin(Mathf.PI*t);
            }
            else if (!dragging)
            {
                float decay=Mathf.Exp(-6f*dt);
                angle+=velocity*(1f-decay)/6f;
                velocity*=decay;
                if (idle<0 && !Zoomed) angle+=dt*11f;
            }
            angle=Mathf.Repeat(angle,360f);
            turn.localRotation=Quaternion.Euler(0,angle,0);
            ContactPatch();
            float ease=1f-Mathf.Exp(-12f*dt);
            pitch=Mathf.Lerp(pitch,targetPitch,ease);
            zoom=Mathf.Lerp(zoom,Zoomed ? 1f : 0f,ease);
            lens.transform.localRotation=Quaternion.Euler(pitch+4f*envelope,0,0);
            lens.transform.localPosition=new Vector3(-.48f*zoom,1.27f+.05f*zoom,0)-lens.transform.forward*14;
            lens.orthographicSize=2.42f-.64f*zoom-.14f*envelope;
            lamp.color=Color.Lerp(new Color(1,.89f,.71f),revealColor,envelope*.72f);
            lamp.intensity=8+envelope*16;
        }
        internal void Dispose()
        {
            fire?.Dispose();
            tide?.Dispose();
            wash?.Dispose();
            chase?.Dispose();
            heist?.Dispose();
            sleeves?.Dispose();
            decoy?.Dispose();
            performer?.Dispose();
            street?.Dispose();
            if(room!=null) room.SetActive(false);
            if(lens!=null) lens.targetTexture=null;
            frame.Release();
            Object.Destroy(frame);
            Object.Destroy(room);
            foreach(var finish in finishes.Values) Object.Destroy(finish);
            finishes.Clear();
            Object.Destroy(paint);
            Object.Destroy(mesh);
        }

        // One vertex-coloured mesh for the floor, steel shutter, cases and plinth.
        void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int rgb,float shade=1)
        {
            int n=points.Count;
            points.Add(a);points.Add(b);points.Add(c);points.Add(d);
            var col=new Color32((byte)(((rgb>>16)&255)*shade),(byte)(((rgb>>8)&255)*shade),(byte)((rgb&255)*shade),0);
            for(int i=0;i<4;i++) colors.Add(col);
            tris.Add(n);tris.Add(n+1);tris.Add(n+2);
            tris.Add(n);tris.Add(n+2);tris.Add(n+3);
        }
        void Box(float x,float y,float z,float w,float h,float depth,int color,float tilt=0)
        {
            var p=new Vector3(x,y,z);
            var q=Quaternion.Euler(0,0,tilt);
            var a=q*Vector3.right*(w*.5f);
            var b=q*Vector3.up*(h*.5f);
            var c=Vector3.forward*(depth*.5f);
            Face(p-a-b-c,p+a-b-c,p+a+b-c,p-a+b-c,color,.86f);
            Face(p-a+b-c,p+a+b-c,p+a+b+c,p-a+b+c,color);
            for(int i=-1;i<=1;i+=2) Face(p+i*a-b-c,p+i*a+b-c,p+i*a+b+c,p+i*a-b+c,color,.62f);
        }
        void Crate(float x,float y,float z)
        {
            Box(x,y+.55f,z,1.18f,1.1f,1,0xB57B48);
            for(int i=-1;i<=1;i+=2)
            {
                Box(x+i*.52f,y+.55f,z-.52f,.12f,1.1f,.08f,0xF2AE5F);
                Box(x,y+.55f+i*.49f,z-.53f,1.1f,.12f,.08f,0xEDAB60);
            }
            Box(x,y+.55f,z-.55f,1.28f,.12f,.06f,0xE0A058,43);
        }
        void BuildRoof()
        {
            // Dusk sky behind two layers of towers. Local seed leaves traffic RNG alone.
            var rng=new System.Random(614);
            Face(new Vector3(-15,-6,12),new Vector3(15,-6,12),new Vector3(15,12,12),new Vector3(-15,12,12),0xFA664B);
            for(int layer=0;layer<2;layer++)
            {
                float z=9-layer*3.2f;
                for(int i=-6;i<=6;i++)
                {
                    float x=i*1.1f+.43f*layer;
                    float h=-.36f+(float)rng.NextDouble()*1.43f+Mathf.Abs(x)*.245f;
                    if(layer==0 && Mathf.Abs(x+1.83f)<1.1f) h*=.36f;
                    Box(x,h*.5f-1,z,1.02f,h+2,.74f,layer==0?0xA04367:0x352744);
                    if(i%3==0)
                    {
                        Box(x,h+.35f,z,.045f,.78f,.06f,0x191F3D);
                        Box(x,h+.75f,z,.09f,.1f,.09f,0xFF456A);
                    }
                    for(int row=0;row<10;row++)
                    for(int col=-1;col<=1;col++)
                    {
                        if(rng.Next(4)==0) continue;
                        var p=new Vector3(x+col*.265f,h-.21f-row*.285f,z-.39f);
                        var dx=Vector3.right*.136f;
                        var dy=Vector3.up*.109f;
                        Face(p,p+dx,p+dx+dy,p+dy,rng.Next(4)==0 ? 0xFFE2A0 : layer==0 ? 0xDC6374 : 0x8475AB);
                    }
                }
            }
            Box(0,-.16f,-10,26,.3f,28.6f,0x31304A);
            Box(0,.18f,3.76f,14,.4f,.31f,0x161F3A);
            Box(0,.98f,3.76f,14,.07f,.08f,0x111630);
            Box(0,.35f,3.55f,14,.052f,.05f,0xFF9F50);
            for(int i=-6;i<=6;i++) Box(i,.55f,3.76f,.075f,1,.08f,0x141D37);
            for(int i=-4;i<=4;i++) Box(i*1.46f,0,0,.018f,.006f,8,0x212E4A);
            for(int i=-1;i<=1;i++)
            {
                Box(i*5,.003f,0,.075f,.012f,6.4f,0xEBA451);
                Box(i*5+2.45f,.004f,2.98f,4.99f,.011f,.09f,0xEBA451);
            }
            for(int side=-1;side<=1;side+=2)
            {
                Box(side*4.07f,1.62f,2.85f,.09f,3.26f,.12f,0x141831);
                Box(side*3.86f,3.18f,2.85f,.58f,.16f,.27f,0x12172B);
                Box(side*3.86f,3.15f,2.7f,.49f,.09f,.06f,0xFFF8D2);
            }
            Crate(-3.16f,0,1.95f);
            Crate(3.21f,0,1.41f);
            // Painted diagonal loading-zone marks embedded in the deck.
            for(int i=-5;i<=5;i++)
            {
                Vector3 p=new Vector3(i*.88f,.009f,-2.65f);
                Vector3 edge=Vector3.right*.34f;
                Vector3 span=new Vector3(.55f,0,1.06f);
                Face(p,p+edge,p+span+edge,p+span,0xF2B446);
            }
        }

        void BuildRoom()
        {
            Box(0,-.12f,0,15,.22f,16,0x28374A);
            Box(0,3,4.6f,14,6,.25f,0x18243C);
            for(int i=-5;i<=5;i++)
            {
                Box(i,0,0,.018f,.01f,14,0x121C30);
                Box(0,0,i,14,.01f,.018f,0x121C30);
            }
            for(int i=0;i<14;i++) Box(0,.16f+.29f*i,4.4f,6.9f,.25f,.16f,0x22334B);
            for(int i=-1;i<=1;i+=2)
            {
                Box(i*3.58f,2.3f,4.2f,.27f,5,.32f,0x0E1625);
                Box(i*3.58f,1.55f,4.02f,.07f,2.8f,.05f,0xFFB042);
                Box(i*4.5f,2.5f,4.1f,1.5f,1.6f,.14f,0x396A87);
                Box(i*4.5f,2.5f,4,.08f,1.65f,.15f,0x141E31);
                Box(i*4.5f,2.5f,4,1.55f,.08f,.15f,0x141E31);
                Box(i*1.68f,2.26f,3.7f,2.7f,.19f,.42f,0x101626);
                Box(i*1.68f,2.22f,3.47f,2.53f,.11f,.08f,0xFFF4BC);
            }
            // Hanging fixtures and a red rolling tool cabinet.
            for(int i=-1;i<=1;i+=2)
            {
                for(int j=-1;j<=1;j+=2)
                    Box(i*1.68f+j*.98f,3.45f,3.65f,.04f,2.4f,.04f,0x0C1928);
                Box(i*1.68f,2.21f,3.41f,2.27f,.036f,.025f,0xFFFFFF);
            }
            Box(-3.28f,.58f,2.18f,1.13f,1.15f,.75f,0xC53638);
            Box(-3.28f,1.18f,2.18f,1.21f,.09f,.85f,0x141E30);
            for(int k=0;k<4;k++)
            {
                Box(-3.28f,.21f+k*.235f,1.79f,1,.19f,.035f,0xEC533D);
                Box(-3.28f,.25f+k*.235f,1.76f,.61f,.038f,.03f,0xFFDFA2);
            }
            Crate(-4.38f,0,2);Crate(-4.38f,1.1f,2);Crate(-3.9f,0,.65f);Crate(4.26f,0,2.15f);
            for(int i=0;i<7;i++)
            {
                float x=-4.45f+.46f*(i%3), y=.08f+.15f*(i/3);
                Box(x,y,-1.6f,.42f,.14f,.72f,0x74CF8E);
                Box(x,y+.005f,-1.6f,.12f,.15f,.74f,0xFFE7A7);
            }
            Vector3 center=new Vector3(-.48f,.22f,0);
            for(int i=0;i<64;i++)
            {
                var a=Quaternion.Euler(0,i*360f/64,0)*Vector3.forward;
                var b=Quaternion.Euler(0,(i+1)*360f/64,0)*Vector3.forward;
                Vector3 p=center+a*3.05f,q=center+b*3.05f;
                Face(p,q,q-Vector3.up*.23f,p-Vector3.up*.23f,0x0E172A);
                Face(p,q,center+b*2.96f,center+a*2.96f,i%8==0 ? 0x1D3042 : 0x91A9AD);
                Face(center+a*2.96f,center+b*2.96f,center+b*2.7f,center+a*2.7f,(i/2)%2==0 ? 0xFFC042 : 0x182434);
                Face(center+a*2.7f,center+b*2.7f,center,center,0x46566A);
            }
        }
    }
}
