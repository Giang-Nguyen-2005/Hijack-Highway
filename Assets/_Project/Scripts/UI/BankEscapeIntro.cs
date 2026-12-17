using HijackHighway.Core;
using HijackHighway.Gameplay.Environment;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Mechanics;
using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Vehicles;
using HijackHighway.Systems.Save;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HijackHighway.UI
{
    // Only move the rendered thief. The vehicle, score origin and traffic stay at
    // their normal starting positions until StartRun enables gameplay.
    [DefaultExecutionOrder(800)]
    public sealed class BankEscapeIntro : MonoBehaviour
    {
        private const float Takeoff=1.85f, Touchdown=2.76f, End=3.38f;
        private Transform visual, footL, footR;
        private CameraController cameraRig;
        private Animator actor;
        private BaseVehicle car;
        private Vector3 door, curb, home, localHome;
        private Quaternion homeRotation, localRotation;
        private bool playing, jumped, landed, skip, cameraEnabled;
        private float clock;
        private GameObject overlay, effects;
        private Material palette;
        private Mesh note;
        private readonly Transform[] bills=new Transform[19];
        private Light alarm;
        private Transform interceptor;
        private TextMeshProUGUI cue;
        private RawImage tapCue;
        private bool guided, requested;
        private float approach;

        public bool Begin(TMP_FontAsset font)
        {
            if(playing) return true;
            var player=FindFirstObjectByType<PlayerController>();
            cameraRig=CameraController.Instance;
            if(player==null || cameraRig==null || ScoreManager.Instance==null ||
                !HighwayScenery.BankAvailable || player.CurrentVehicle==null) return false;
            car=player.CurrentVehicle;
            visual=player.transform.Find("Thief_Visual_Runtime");
            if(visual==null) return false;
            actor=visual.GetComponentInChildren<Animator>();
            if(actor==null || actor.runtimeAnimatorController==null ||
                !actor.HasState(0,Animator.StringToHash("Base Layer.IntroRun"))) return false;
            foreach(var bone in visual.GetComponentsInChildren<Transform>())
            {
                if(bone.name=="mixamorig:LeftFoot" || bone.name=="LeftFoot") footL=bone;
                if(bone.name=="mixamorig:RightFoot" || bone.name=="RightFoot") footR=bone;
            }
            var origin=ScoreManager.Instance.DistanceOriginZ;
            door=new Vector3(-12.15f,.46f,origin+10);
            curb=new Vector3(-8.85f,.24f,origin+3.5f);
            home=cameraRig.transform.position;
            homeRotation=cameraRig.transform.rotation;
            cameraEnabled=cameraRig.enabled;
            localHome=visual.localPosition;
            localRotation=visual.localRotation;
            cameraRig.enabled=false;
            actor.SetBool("IsRiding",false);
            actor.Play("Base Layer.IntroRun",0,0);
            playing=true;
            skip=jumped=landed=false;
            clock=0;
            overlay=new GameObject("Skip opening",typeof(RectTransform),typeof(Image),typeof(Button));
            var r=(RectTransform)overlay.transform;
            r.SetParent(transform,false);
            r.anchorMin=Vector2.zero;
            r.anchorMax=Vector2.one;
            r.offsetMin=r.offsetMax=Vector2.zero;
            var surface=overlay.GetComponent<Image>();
            surface.color=Color.clear;
            var button=overlay.GetComponent<Button>();
            button.targetGraphic=surface;
            guided = ServiceLocator.TryGet<ISaveService>(out var save) && save is JsonSaveService js &&
                !js.Data.tutorialCompleted;
            requested = false;
            approach = 0;
            button.onClick.AddListener(()=>
            {
                if (!guided) skip=true;
                else if (!jumped) requested=true;
            });
            var label=UIStyleHelper.CreateArcadeLabel(r,"Skip","TAP TO SKIP",29,Color.white,
                Vector2.zero,new Vector2(410,65),font);
            label.rectTransform.anchorMin=label.rectTransform.anchorMax=new Vector2(.5f,0);
            label.rectTransform.anchoredPosition=new Vector2(0,120);
            label.raycastTarget=false;
            MakeEffects();
            cue = label;
            if (guided)
            {
                label.text = "TAP TO HIJACK";
                label.fontSize = 49;
                label.rectTransform.sizeDelta = new Vector2(760,100);
                label.rectTransform.anchoredPosition = new Vector2(0,155);
                var sheet = Resources.Load<Texture2D>("UI/Tutorial/Tap");
                if (sheet != null)
                {
                    tapCue = new GameObject("First tap",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
                    tapCue.transform.SetParent(r,false);
                    tapCue.texture = sheet;
                    tapCue.uvRect = HUDView.TutorialFrame(0f);
                    tapCue.raycastTarget = false;
                    var hand = tapCue.rectTransform;
                    hand.anchorMin = hand.anchorMax = new Vector2(.5f,0);
                    hand.anchoredPosition = new Vector2(0,344);
                    hand.sizeDelta = Vector2.one*238f;
                }
                var prefab = Resources.Load<GameObject>("Vehicles/PoliceCar_Vehicle");
                var body = prefab != null ? prefab.transform.Find("VisualModel") : null;
                if (body != null)
                {
                    interceptor = Instantiate(body,effects.transform,false);
                    foreach (var c in interceptor.GetComponentsInChildren<Collider>()) c.enabled=false;
                }
            }
            return true;
        }

        private void LateUpdate()
        {
            if(!playing) return;
            float dt = Time.unscaledDeltaTime;
            approach += dt;
            // Let a tap launch the jump at the curb. Idle players still get a seamless start.
            if (guided && !requested && clock < Takeoff && approach < Takeoff+1.5f)
                clock += dt * Takeoff / (Takeoff+1.5f);
            else clock+=dt;
            if (guided && cue != null)
            {
                cue.enabled = !requested && clock < Takeoff;
                if (tapCue != null)
                {
                    tapCue.enabled = cue.enabled;
                    tapCue.uvRect = HUDView.TutorialFrame(approach);
                }
                cue.color = Color.white;
                if (interceptor != null && car != null)
                    interceptor.position = new Vector3(5.7f,0,car.transform.position.z+
                        Mathf.Lerp(-17f,-5f,Mathf.Clamp01(approach/3f)));
            }
            if(skip || clock>=End || car==null || actor==null || cameraRig==null)
            {
                Finish(true);
                return;
            }
            float run=Mathf.Clamp01((clock-.22f)/(Takeoff-.22f));
            if (guided && !jumped) actor.speed=requested ? 1f : Takeoff/(Takeoff+1.5f);
            float air=Mathf.Clamp01((clock-Takeoff)/(Touchdown-Takeoff));
            float blend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.22f,End,clock));
            Vector3 control=door+new Vector3(3.15f,0,-.12f);
            Vector3 a=Vector3.Lerp(door,control,run), b=Vector3.Lerp(control,curb,run);
            Vector3 pos=Vector3.Lerp(a,b,run);
            Vector3 forward=b-a;
            if(clock>=Takeoff)
            {
                if(!jumped)
                {
                    actor.speed=1f;
                    actor.CrossFadeInFixedTime("Base Layer.Jumping",.07f,0);
                    jumped=true;
                }
                pos=Vector3.Lerp(curb,car.RiderPosition,air)+Vector3.up*(9.6f*air*(1-air));
                forward=Vector3.Slerp(car.RiderPosition-curb,Vector3.forward,Mathf.SmoothStep(0,1,air));
            }
            if(clock>=Touchdown && !landed)
            {
                actor.CrossFadeInFixedTime("Base Layer.Landing",.045f,0);
                car.PlayCatchLanding(.8f);
                landed=true;
            }
            forward.y=0;
            visual.SetPositionAndRotation(pos,Quaternion.LookRotation(forward));
            if(footL!=null && footR!=null)
            {
                var feet=(footL.position+footR.position)*.5f;
                feet.y=Mathf.Min(footL.position.y,footR.position.y);
                visual.position+=pos+Vector3.up*.13f-feet;
            }
            if(landed)
            {
                float settle=Mathf.SmoothStep(0,1,Mathf.InverseLerp(Touchdown,End,clock));
                visual.localPosition=Vector3.Lerp(visual.localPosition,localHome,settle);
                visual.localRotation=Quaternion.Slerp(visual.localRotation,localRotation,settle);
            }
            var focus=pos+Vector3.up*Mathf.Lerp(2.55f,1.05f,run);
            var eye=focus+Vector3.Lerp(new Vector3(10.6f,2.9f,-1.3f),new Vector3(6.7f,4.7f,-5.8f),run);
            var cameraPos=Vector3.Lerp(eye,home,blend);
            var look=Quaternion.LookRotation(focus-cameraPos);
            cameraRig.transform.SetPositionAndRotation(cameraPos,Quaternion.Slerp(look,homeRotation,blend*blend));
            AnimateEffects();
        }

        private void MakeEffects()
        {
            effects=new GameObject("Bank alarm and loose cash");
            alarm=effects.AddComponent<Light>();
            alarm.transform.position=door+new Vector3(1,2.4f,0);
            alarm.color=new Color(1,.045f,.012f);
            alarm.range=5;
            alarm.shadows=LightShadows.None;
            var shader=Resources.Load<Shader>("VFX/HighwayPalette");
            if(shader==null) return;
            palette=new Material(shader);
            note=new Mesh { name="Loose banknote" };
            var light=new Color32(179,255,149,0);
            var dark=new Color32(38,145,82,0);
            note.vertices=new [] { new Vector3(-.2f,-.09f,0),new Vector3(.2f,-.09f,0),
                new Vector3(.2f,.09f,0),new Vector3(-.2f,.09f,0),new Vector3(0,0,.045f) };
            note.colors32=new []{light,dark,light,dark,dark};
            note.triangles=new []{0,1,4,1,2,4,2,3,4,3,0,4};
            for(int i=0;i<bills.Length;i++)
            {
                var bill=new GameObject("Cash",typeof(MeshFilter),typeof(MeshRenderer));
                bill.GetComponent<MeshFilter>().sharedMesh=note;
                bill.GetComponent<MeshRenderer>().sharedMaterial=palette;
                bills[i]=bill.transform;
                bills[i].SetParent(effects.transform,false);
            }
        }

        private void AnimateEffects()
        {
            alarm.intensity=clock<2 ? 4+3*Mathf.Sin(clock*18) : 0;
            if(note==null) return;
            for(int i=0;i<bills.Length;i++)
            {
                var bill=bills[i];
                float age=clock-.22f-i*.062f;
                if(age<0 || age>1.6f) { bill.localScale=Vector3.zero; continue; }
                if(age<=Time.unscaledDeltaTime+.0001f) bill.position=visual.position+Vector3.up*1.12f;
                bill.position+=new Vector3(Mathf.Sin(i*3.8f),2.9f-6.1f*age,1+Mathf.Cos(i*2f))*Time.unscaledDeltaTime;
                bill.rotation=Quaternion.Euler(age*265+i*84,age*160+i*28,i*37+age*74);
                bill.localScale=Vector3.one*Mathf.Clamp01((1.6f-age)*3);
            }
        }

        private void OnDisable() { if(playing) Finish(false); }

        private void Finish(bool start)
        {
            playing=false;
            if(visual!=null) { visual.localPosition=localHome; visual.localRotation=localRotation; }
            if(actor!=null) { actor.speed=1f; actor.SetBool("IsRiding",true); actor.Play("Base Layer.Riding",0,0); }
            if(cameraRig!=null)
            {
                cameraRig.transform.SetPositionAndRotation(home,homeRotation);
                cameraRig.enabled=cameraEnabled;
            }
            Destroy(overlay);
            Destroy(effects);
            if(note!=null) Destroy(note);
            if(palette!=null) Destroy(palette);
            if(start && GameSessionManager.Instance!=null) GameSessionManager.Instance.StartRun();
        }
    }
}
