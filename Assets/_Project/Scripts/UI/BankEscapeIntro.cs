using HijackHighway.Core;
using HijackHighway.Gameplay.Environment;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Mechanics;
using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Vehicles;
using HijackHighway.Systems.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HijackHighway.UI
{
    // The opening of a run is a comic page. The bank door bursts open, the thief runs with the police behind, then the leap
    // onto the car, and that last panel grows until it is the game. One camera draws one panel at a time through a hole in
    // the page. A panel that is over stays there as a picture.
    // Only the rendered thief moves. The vehicle, score origin and traffic stay at
    // their normal starting positions until StartRun enables gameplay.
    [DefaultExecutionOrder(800)]
    public sealed class BankEscapeIntro : MonoBehaviour
    {
        private const float Burst=.12f, Chase=.98f, Leap=1.86f, Takeoff=1.98f, Touchdown=2.76f, Grow=2.40f, End=3.38f;

        /// Camera at the start and the end of a panel, what it looks at, the angle of view over the panel's height, the tilt.
        private struct Shot { public Vector3 EyeA, EyeB, AtA, AtB; public float Fov, Roll; }

        // The first two are metres from the start of the run, the third from the car.
        private static readonly Shot[] shots=
        {
            new Shot { EyeA=new Vector3(-9.0f,1.15f,11.3f), EyeB=new Vector3(-8.2f,.95f,11.5f),
                AtA=new Vector3(-14.8f,2.45f,10f), AtB=new Vector3(-12f,1.55f,9.95f), Fov=38f, Roll=5f },
            new Shot { EyeA=new Vector3(-8.5f,.8f,5.2f), EyeB=new Vector3(-8.4f,.7f,.3f),
                AtA=new Vector3(-9.0f,1.35f,8.6f), AtB=new Vector3(-8.8f,1.3f,3.4f), Fov=42f, Roll=-5f },
            new Shot { EyeA=new Vector3(2.4f,.9f,-7.2f), EyeB=new Vector3(2.0f,1.5f,-7.8f),
                AtA=new Vector3(-3.4f,2.2f,-.5f), AtB=new Vector3(-.6f,2.6f,.4f), Fov=50f, Roll=4f }
        };

        // Corners in parts of the screen from the bottom left: top left, top right, bottom right, bottom left.
        private static readonly Vector2[][] panels=
        {
            new []{ new Vector2(.03f,.985f),new Vector2(.97f,.985f),new Vector2(.97f,.727f),new Vector2(.03f,.695f) },
            new []{ new Vector2(.03f,.671f),new Vector2(.97f,.703f),new Vector2(.97f,.403f),new Vector2(.03f,.435f) },
            new []{ new Vector2(.03f,.411f),new Vector2(.97f,.379f),new Vector2(.97f,.015f),new Vector2(.03f,.015f) }
        };
        private static readonly float[] starts={ 0f,Chase,Leap };

        private Transform visual, footL, footR;
        private CameraController cameraRig;
        private Camera lens;
        private Animator actor;
        private BaseVehicle car;
        private Vector3 start, home, localHome;
        private Quaternion homeRotation, localRotation;
        private bool playing, jumped, landed, skip, cameraEnabled;
        private float clock, homeFov;
        private int panel;

        private GameObject overlay, effects;
        private Material palette;
        private Mesh note, leaf, dark;
        private AudioClip noise;
        private readonly Transform[] bills=new Transform[24], doors=new Transform[2], police=new Transform[2];
        private Light alarm;

        private RectTransform page;
        private Layer paper;
        private readonly Layer[] prints=new Layer[2];
        private readonly RenderTexture[] photos=new RenderTexture[2];
        private readonly Image[] words=new Image[3];
        private readonly Sprite[] cuts=new Sprite[3];
        private readonly Vector2[] sirens=new Vector2[2];
        private RectTransform hint;

        public bool Begin(TMP_FontAsset font)
        {
            if(playing) return true;
            var player=FindFirstObjectByType<PlayerController>();
            cameraRig=CameraController.Instance;
            if(player==null || cameraRig==null || ScoreManager.Instance==null ||
                !HighwayScenery.BankAvailable || player.CurrentVehicle==null) return false;
            car=player.CurrentVehicle;
            lens=cameraRig.GetComponent<Camera>();
            visual=player.transform.Find("Thief_Visual_Runtime");
            if(visual==null || lens==null) return false;
            actor=visual.GetComponentInChildren<Animator>();
            if(actor==null || actor.runtimeAnimatorController==null ||
                !actor.HasState(0,Animator.StringToHash("Base Layer.IntroRun"))) return false;
            foreach(var bone in visual.GetComponentsInChildren<Transform>())
            {
                if(bone.name=="mixamorig:LeftFoot" || bone.name=="LeftFoot") footL=bone;
                if(bone.name=="mixamorig:RightFoot" || bone.name=="RightFoot") footR=bone;
            }
            start=new Vector3(0,0,ScoreManager.Instance.DistanceOriginZ);
            home=cameraRig.transform.position;
            homeRotation=cameraRig.transform.rotation;
            homeFov=lens.fieldOfView;
            cameraEnabled=cameraRig.enabled;
            localHome=visual.localPosition;
            localRotation=visual.localRotation;
            cameraRig.enabled=false;
            actor.SetBool("IsRiding",false);
            actor.Play("Base Layer.IntroRun",0,0);
            playing=true;
            skip=jumped=landed=false;
            clock=0;
            panel=0;
            MakeStage();
            MakePage(font);
            return true;
        }

        private void LateUpdate()
        {
            if(!playing) return;
            // The first frame after the lobby can be a long one. It must not eat the first panel.
            clock+=Mathf.Min(Time.unscaledDeltaTime,.05f);
            if(skip || clock>=End || car==null || actor==null || cameraRig==null)
            {
                Finish(true);
                return;
            }
            while(panel<2 && clock>=starts[panel+1])
            {
                Pose(panel,starts[panel+1]);
                Print();
                panel++;
            }
            Pose(panel,clock);
            Letters();
            paper.SetVerticesDirty();
            if(clock>Grow) foreach(var print in prints) print.SetVerticesDirty();
        }

        // ---------------------------------------------------------------- the scene

        private void Pose(int shot, float t)
        {
            Vector3 pos, forward;
            if(shot==0)
            {
                // Out of the dark and over the steps in one stride.
                float run=Mathf.Clamp01((t-Burst)/(Chase-Burst)), x=Mathf.Lerp(-16.1f,-10.7f,run);
                float over=Mathf.Clamp01(Mathf.InverseLerp(-13.3f,-11.5f,x));
                pos=new Vector3(x,Mathf.Lerp(1.045f,.215f,over)+1.3f*over*(1-over),Mathf.Lerp(10f,9.8f,run));
                forward=new Vector3(1,0,-.06f);
            }
            else if(shot==1)
            {
                pos=new Vector3(-9.35f,.215f,Mathf.Lerp(8.4f,3.3f,Mathf.InverseLerp(Chase,Leap,t)));
                forward=new Vector3(.1f,0,-1);
            }
            else
            {
                var from=car.transform.position-start;
                from=new Vector3(-8.0f,.215f,from.z-2.4f);
                var roof=car.RiderPosition-start;
                float air=Mathf.Clamp01((t-Takeoff)/(Touchdown-Takeoff));
                forward=roof-from;
                forward.y=0;
                pos=t<Takeoff ? from-forward.normalized*((Takeoff-t)*6f) :
                    Vector3.Lerp(from,roof,air)+Vector3.up*(9.6f*air*(1-air));
                forward=Vector3.Slerp(forward,Vector3.forward,Mathf.SmoothStep(0,1,air));
                if(t>=Takeoff && !jumped)
                {
                    actor.CrossFadeInFixedTime("Base Layer.Jumping",.07f,0);
                    jumped=true;
                }
                if(t>=Touchdown && !landed)
                {
                    actor.CrossFadeInFixedTime("Base Layer.Landing",.045f,0);
                    car.PlayCatchLanding(.8f);
                    landed=true;
                }
            }
            pos+=start;
            visual.SetPositionAndRotation(pos,Quaternion.LookRotation(forward));
            if(footL!=null && footR!=null)
            {
                var feet=(footL.position+footR.position)*.5f;
                feet.y=Mathf.Min(footL.position.y,footR.position.y);
                visual.position+=pos+Vector3.up*.13f-feet;
            }
            if(landed)
            {
                float settle=Mathf.SmoothStep(0,1,Mathf.InverseLerp(Touchdown,End,t));
                visual.localPosition=Vector3.Lerp(visual.localPosition,localHome,settle);
                visual.localRotation=Quaternion.Slerp(visual.localRotation,localRotation,settle);
            }
            Aim(shot,t);
            MoveStage(shot,t);
        }

        private float Growth(float t) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(Grow,End-.14f,t));

        private void Aim(int shot, float t)
        {
            var s=shots[shot];
            var from=shot<2 ? start : car.transform.position;
            float k=Mathf.InverseLerp(starts[shot],shot<2 ? starts[shot+1] : Touchdown,t);
            var eye=from+Vector3.Lerp(s.EyeA,s.EyeB,k);
            var turn=Quaternion.LookRotation(from+Vector3.Lerp(s.AtA,s.AtB,k)-eye)*Quaternion.Euler(0,0,s.Roll);
            var window=Window(Frame(shot),s.Fov);
            if(shot==2)
            {
                // The car glides straight to its place in the game while the camera climbs.
                float open=Mathf.SmoothStep(0,1,Mathf.InverseLerp(Grow,End,t));
                var body=from+Vector3.up*.8f;
                var game=Window(new Rect(0,0,1,1),homeFov);
                var place=Vector2.Lerp(Seen(body,eye,turn,window),Seen(body,home,homeRotation,game),open);
                eye=Vector3.Lerp(eye,home,open);
                turn=Quaternion.Slerp(turn,homeRotation,open);
                window=Vector4.Lerp(window,game,open);
                var off=Seen(body,eye,turn,window)-place;
                off.x*=window.y-window.x;
                off.y*=window.w-window.z;
                window+=new Vector4(off.x,off.x,off.y,off.y);
            }
            cameraRig.transform.SetPositionAndRotation(eye,turn);
            View(window);
        }

        /// What the whole screen shows one metre ahead (left, right, bottom, top) when a part of it has this angle of view.
        /// The middle of the lens lies in the middle of that part, so nothing leans at the edge of the page.
        private Vector4 Window(Rect part, float fov)
        {
            float h=Mathf.Tan(fov*.5f*Mathf.Deg2Rad), w=h*lens.aspect*part.width/part.height;
            return new Vector4(-w-2*w*part.xMin/part.width, w+2*w*(1-part.xMax)/part.width,
                -h-2*h*part.yMin/part.height, h+2*h*(1-part.yMax)/part.height);
        }

        /// Where a point lies on the screen, in parts of it.
        private static Vector2 Seen(Vector3 point, Vector3 eye, Quaternion turn, Vector4 v)
        {
            var p=Quaternion.Inverse(turn)*(point-eye);
            return new Vector2((p.x/p.z-v.x)/(v.y-v.x),(p.y/p.z-v.z)/(v.w-v.z));
        }

        private void View(Vector4 v)
        {
            float n=lens.nearClipPlane;
            lens.projectionMatrix=Matrix4x4.Frustum(v.x*n,v.y*n,v.z*n,v.w*n,n,lens.farClipPlane);
        }

        /// The upright box round a panel, in parts of the screen.
        private static Rect Frame(int id)
        {
            var c=panels[id];
            return Rect.MinMaxRect(c[0].x,Mathf.Min(c[2].y,c[3].y),c[1].x,Mathf.Max(c[0].y,c[1].y));
        }

        /// Keeps the panel that is over as a picture.
        private void Print()
        {
            var frame=Frame(panel);
            float h=Mathf.Tan(shots[panel].Fov*.5f*Mathf.Deg2Rad), w=h*lens.aspect*frame.width/frame.height;
            View(new Vector4(-w,w,-h,h));
            var photo=RenderTexture.GetTemporary(Mathf.Max(64,Mathf.RoundToInt(Screen.width*frame.width)),
                Mathf.Max(64,Mathf.RoundToInt(Screen.height*frame.height)),24);
            lens.targetTexture=photo;
            try { lens.Render(); }
            finally { lens.targetTexture=null; }
            photos[panel]=photo;
            prints[panel].Picture=photo;
            prints[panel].enabled=true;
            prints[panel].SetAllDirty();
        }

        private void MakeStage()
        {
            effects=new GameObject("Bank alarm, police and loose cash");
            alarm=effects.AddComponent<Light>();
            alarm.transform.position=start+new Vector3(-11.2f,3.3f,11.6f);
            alarm.color=new Color(1,.46f,.28f);
            alarm.range=11;
            alarm.shadows=LightShadows.None;

            var prefab=Resources.Load<GameObject>("Vehicles/PoliceCar_Vehicle");
            var body=prefab!=null ? prefab.transform.Find("VisualModel") : null;
            for(int i=0;i<police.Length && body!=null;i++)
            {
                police[i]=Instantiate(body,effects.transform,false);
                foreach(var c in police[i].GetComponentsInChildren<Collider>()) c.enabled=false;
            }

            var shader=Resources.Load<Shader>("VFX/HighwayPalette");
            if(shader==null) return;
            palette=new Material(shader);
            // The bank is one solid model. Its closed doors go behind a dark opening, and two leaves of their own swing.
            dark=Blocks("Doorway",new Color32(18,20,46,0),new Vector3(0,1.31f,0),new Vector3(.01f,2.62f,2.66f));
            Thing("Doorway",dark).position=start+new Vector3(-14.83f,1.05f,10f);
            var gold=new Color32(196,158,84,0);
            var glass=new Color32(104,160,192,0);
            leaf=Blocks("Bank door",
                (gold,new Vector3(0,.085f,.665f),new Vector3(.08f,.17f,1.33f)),(gold,new Vector3(0,2.54f,.665f),new Vector3(.08f,.16f,1.33f)),
                (gold,new Vector3(0,1.31f,.06f),new Vector3(.08f,2.62f,.12f)),(gold,new Vector3(0,1.31f,1.27f),new Vector3(.08f,2.62f,.12f)),
                (glass,new Vector3(0,1.31f,.665f),new Vector3(.03f,2.3f,1.1f)),
                (new Color32(150,152,164,0),new Vector3(.08f,1.24f,1.1f),new Vector3(.07f,.56f,.07f)));
            for(int i=0;i<2;i++)
            {
                doors[i]=Thing("Bank door",leaf);
                doors[i].position=start+new Vector3(-14.78f,1.05f,i==0 ? 8.67f : 11.33f);
                doors[i].localScale=new Vector3(1,1,i==0 ? 1 : -1);
            }

            note=new Mesh { name="Loose banknote" };
            var light=new Color32(179,255,149,0);
            var shade=new Color32(38,145,82,0);
            note.vertices=new [] { new Vector3(-.2f,-.09f,0),new Vector3(.2f,-.09f,0),
                new Vector3(.2f,.09f,0),new Vector3(-.2f,.09f,0),new Vector3(0,0,.045f) };
            note.colors32=new []{light,shade,light,shade,shade};
            note.triangles=new []{0,1,4,1,2,4,2,3,4,3,0,4};
            for(int i=0;i<bills.Length;i++) bills[i]=Thing("Cash",note);

            noise=Racket();
            if(ServiceLocator.TryGet<IAudioService>(out var sound)) sound.PlaySFX(noise,.5f);
        }

        private Transform Thing(string id, Mesh mesh)
        {
            var go=new GameObject(id,typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(effects.transform,false);
            go.GetComponent<MeshFilter>().sharedMesh=mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial=palette;
            return go.transform;
        }

        private static Mesh Blocks(string id, Color32 paint, Vector3 at, Vector3 size) => Blocks(id,(paint,at,size));

        private static Mesh Blocks(string id, params (Color32 paint, Vector3 at, Vector3 size)[] parts)
        {
            var points=new Vector3[parts.Length*8];
            var paints=new Color32[points.Length];
            var sides=new []{0,1,3,2, 4,6,7,5, 0,4,5,1, 2,3,7,6, 0,2,6,4, 1,5,7,3};
            var faces=new int[parts.Length*36];
            for(int i=0;i<parts.Length;i++)
            {
                for(int k=0;k<8;k++)
                {
                    points[i*8+k]=parts[i].at+Vector3.Scale(parts[i].size*.5f,
                        new Vector3((k&4)==0 ? -1 : 1,(k&2)==0 ? -1 : 1,(k&1)==0 ? -1 : 1));
                    paints[i*8+k]=parts[i].paint;
                }
                for(int f=0;f<6;f++)
                    for(int k=0;k<6;k++) faces[i*36+f*6+k]=i*8+sides[f*4+(k<3 ? k : (k-1)&3)];
            }
            return new Mesh { name=id,vertices=points,colors32=paints,triangles=faces };
        }

        private void MoveStage(int shot, float t)
        {
            alarm.intensity=shot==0 ? 9+5*Mathf.Cos((Chase-t)*22) : 0;       // bright when the picture is taken
            // The leaves fly open, hit the wall and shiver.
            float swing=t<Burst ? 0 : 112*(1-Mathf.Exp(-(t-Burst)*26)*Mathf.Cos((t-Burst)*34));
            for(int i=0;i<2 && doors[i]!=null;i++) doors[i].localRotation=Quaternion.Euler(0,i==0 ? swing : -swing,0);

            float near=Mathf.InverseLerp(Chase,Leap,t), brake=1-(1-near)*(1-near);
            for(int i=0;i<2 && police[i]!=null;i++)
            {
                if(police[i].gameObject.activeSelf!=(shot==1)) police[i].gameObject.SetActive(shot==1);
                police[i].SetPositionAndRotation(start+new Vector3(i==0 ? -5.9f : -2.6f,0,Mathf.Lerp(24,i==0 ? 9.6f : 14.5f,brake)+i*3),
                    Quaternion.Euler(0,180+(i==0 ? 24 : -16)*brake*brake,0));
                if(shot==1) sirens[i]=lens.WorldToViewportPoint(police[i].position+Vector3.up*1.75f);
            }

            for(int i=0;i<bills.Length && bills[i]!=null;i++)
            {
                var bill=bills[i];
                // A burst from the door, then a trail.
                float age=t-(i<10 ? Burst+.05f+i*.012f : .36f+(i-10)*.11f);
                if(age<0 || age>1.5f) { bill.localScale=Vector3.zero; continue; }
                if(bill.localScale.x<=0)
                    bill.position=i<10 ? start+new Vector3(-14.6f,1.6f+.16f*(i%5),9.3f+.15f*i) : visual.position+Vector3.up*1.2f;
                float side=Mathf.Sin(i*3.8f);
                var speed=i<10 ? new Vector3(4.6f+1.9f*Mathf.Cos(i*2.3f),3.1f-5.4f*age+side,3.1f*side) :
                    new Vector3(side,2.9f-6.1f*age,1.6f+Mathf.Cos(i*2f));
                bill.position+=speed*Mathf.Min(Time.unscaledDeltaTime,.05f);
                bill.rotation=Quaternion.Euler(age*265+i*84,age*160+i*28,i*37+age*74);
                bill.localScale=Vector3.one*Mathf.Clamp01((1.5f-age)*3+.01f);
            }
        }

        /// Door bang and alarm bell under the first panel, a police siren under the second.
        private static AudioClip Racket()
        {
            const int rate=22050;
            var wave=new float[(int)(rate*(Leap+.25f))];
            float phase=0;
            uint seed=9;
            for(int i=0;i<wave.Length;i++)
            {
                float t=(float)i/rate, s=0;
                seed=seed*1664525+1013904223;
                if(t>Burst && t<Burst+.35f)
                {
                    float a=t-Burst;
                    s+=Mathf.Exp(-a*22)*(.8f*Mathf.Sin(2*Mathf.PI*(92-90*a)*a)+.5f*((seed>>16)/32768f-1));
                }
                if(t<Chase)
                {
                    float hit=Mathf.Repeat(t*19,1);
                    s+=.30f*Mathf.Exp(-hit*2.2f)*(Mathf.Sin(2*Mathf.PI*2140*t)+.6f*Mathf.Sin(2*Mathf.PI*3310*t))*Mathf.Clamp01((Chase-t)*14);
                }
                else
                {
                    float a=t-Chase;
                    phase+=2*Mathf.PI*(760-250*Mathf.Cos(2*Mathf.PI*a*2.3f))/rate;
                    s+=(.42f*Mathf.Sin(phase)+.10f*Mathf.Sin(2*phase))*Mathf.Clamp01(a*18)*Mathf.Clamp01((Leap+.25f-t)*4);
                }
                wave[i]=Mathf.Clamp(s,-1,1);
            }
            var clip=AudioClip.Create("Bank alarm",wave.Length,1,rate,false);
            clip.SetData(wave,0);
            return clip;
        }

        // ---------------------------------------------------------------- the page

        private sealed class Layer : MaskableGraphic
        {
            internal Texture Picture;
            internal System.Action<VertexHelper> Draw;
            public override Texture mainTexture => Picture ? Picture : s_WhiteTexture;
            protected override void OnPopulateMesh(VertexHelper vh)
            {
                vh.Clear();
                Draw?.Invoke(vh);
            }
        }

        private static readonly Color32 Sheet=new Color32(252,236,206,255), Ink=new Color32(20,24,54,255), Pencil=new Color32(226,205,168,255);

        private void MakePage(TMP_FontAsset font)
        {
            overlay=new GameObject("Opening page",typeof(RectTransform),typeof(Image),typeof(Button));
            page=(RectTransform)overlay.transform;
            Fill(page,transform);
            var surface=overlay.GetComponent<Image>();
            surface.color=Color.clear;
            var button=overlay.GetComponent<Button>();
            button.targetGraphic=surface;
            button.onClick.AddListener(()=>skip=true);
            for(int i=0;i<prints.Length;i++)
            {
                int id=i;
                prints[i]=MakeLayer("Print "+i,vh=>DrawPrint(vh,id));
                prints[i].enabled=false;
            }
            paper=MakeLayer("Paper",DrawPage);

            hint=TryGetComponent<UIManager>(out var ui) ? ui.SkipChip(page) :
                UIStyleHelper.CreateArcadeLabel(page,"Skip","TAP TO SKIP",32,Ink,
                    Vector2.zero,new Vector2(410,65),font).rectTransform;
            hint.anchorMin=hint.anchorMax=new Vector2(.5f,.2f);
            hint.anchoredPosition=Vector2.zero;

            var sheet=Resources.Load<Texture2D>("UI/IntroWords");
            if(!sheet) return;
            var cut=new []{ new Rect(30,314,522,180),new Rect(28,103,578,168),new Rect(630,215,382,180) };
            var spot=new []{ new Vector2(.725f,.925f),new Vector2(.70f,.655f),new Vector2(.75f,.345f) };
            for(int i=0;i<words.Length;i++)
            {
                cuts[i]=Sprite.Create(sheet,cut[i],Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
                words[i]=new GameObject("Word",typeof(RectTransform)).AddComponent<Image>();
                words[i].sprite=cuts[i];
                words[i].raycastTarget=false;
                words[i].enabled=false;
                var r=words[i].rectTransform;
                r.SetParent(page,false);
                r.anchorMin=r.anchorMax=spot[i];
                r.anchoredPosition=Vector2.zero;
                r.sizeDelta=cut[i].size*.92f;
            }
        }

        private Layer MakeLayer(string id, System.Action<VertexHelper> draw)
        {
            var layer=new GameObject(id,typeof(RectTransform)).AddComponent<Layer>();
            Fill(layer.rectTransform,page);
            layer.raycastTarget=false;
            layer.Draw=draw;
            return layer;
        }

        private static void Fill(RectTransform r, Transform parent)
        {
            r.SetParent(parent,false);
            r.anchorMin=Vector2.zero;
            r.anchorMax=Vector2.one;
            r.offsetMin=r.offsetMax=Vector2.zero;
        }

        /// From parts of the screen to a place on the page.
        private Vector2 On(Vector2 part) => Rect.NormalizedToPoint(page.rect,Vector2.zero)+Vector2.Scale(part,page.rect.size);

        private readonly Vector2[] now=new Vector2[4];

        /// The corners of a panel at this moment. It opens like an eye, and the last one grows over the page.
        private void Shape(int id)
        {
            float grow=Growth(clock), age=clock-starts[id];
            float open=Mathf.Clamp01(age/.13f);
            open=1-(1-open)*(1-open)+.05f*Mathf.Sin(open*Mathf.PI);
            for(int i=0;i<4;i++)
            {
                var c=panels[id][i];
                float middle=(panels[id][3-i].y+c.y)*.5f;
                c.y=Mathf.LerpUnclamped(middle,c.y,open);
                if(id<2) c.y+=.64f*grow;
                else c=Vector2.Lerp(c,new Vector2(i==0 || i==3 ? -.03f : 1.03f,i<2 ? 1.02f : -.02f),grow);
                now[i]=c;
            }
        }

        private void DrawPrint(VertexHelper vh, int id)
        {
            Shape(id);
            var frame=Frame(id);
            frame.y+=.64f*Growth(clock);
            for(int i=0;i<4;i++)
                vh.AddVert(On(now[i]),new Color32(255,248,234,255),new Vector2((now[i].x-frame.x)/frame.width,(now[i].y-frame.y)/frame.height));
            vh.AddTriangle(0,1,2);
            vh.AddTriangle(2,3,0);
        }

        private static void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 ab, Color32 cd)
        {
            int n=vh.currentVertCount;
            vh.AddVert(a,ab,Vector2.zero); vh.AddVert(b,ab,Vector2.zero);
            vh.AddVert(c,cd,Vector2.zero); vh.AddVert(d,cd,Vector2.zero);
            vh.AddTriangle(n,n+1,n+2); vh.AddTriangle(n+2,n+3,n);
        }

        private static void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 paint) => Quad(vh,a,b,c,d,paint,paint);

        private static void Line(VertexHelper vh, Vector2 a, Vector2 b, float half, Color32 paint)
        {
            var along=(b-a).normalized*half;
            var side=new Vector2(-along.y,along.x);
            a-=along; b+=along;
            Quad(vh,a-side,b-side,b+side,a+side,paint);
            // A soft pixel on both sides, the canvas has no smoothing of its own.
            var clear=paint;
            clear.a=0;
            var soft=side*(1+1.6f/half);
            Quad(vh,a+side,b+side,b+soft,a+soft,paint,clear);
            Quad(vh,a-side,b-side,b-soft,a-soft,paint,clear);
        }

        /// The frame of a panel: a light line inside, and four strokes of a brush that cross a little at the corners.
        private static void Frame(VertexHelper vh, int id, Vector2 p, Vector2 q, Vector2 r, Vector2 s)
        {
            const float inside=16f;
            Vector2 In(Vector2 at, Vector2 a, Vector2 b) => at+((a-at).normalized+(b-at).normalized)*inside;
            Vector2 tl=In(p,q,s), tr=In(q,p,r), br=In(r,q,s), bl=In(s,r,p);
            Line(vh,tl,tr,2.6f,Sheet); Line(vh,tr,br,2.6f,Sheet); Line(vh,br,bl,2.6f,Sheet); Line(vh,bl,tl,2.6f,Sheet);
            Stroke(vh,p,q,id*4); Stroke(vh,q,r,id*4+1); Stroke(vh,r,s,id*4+2); Stroke(vh,s,p,id*4+3);
        }

        /// One stroke of ink. It is never the same width twice and runs thin at both ends.
        private static void Stroke(VertexHelper vh, Vector2 a, Vector2 b, int seed)
        {
            const int parts=12;
            const float half=10.5f, over=20f;
            Vector2 along=(b-a).normalized, side=new Vector2(-along.y,along.x);
            a-=along*over; b+=along*over;
            var clear=Ink;
            clear.a=0;
            Vector2 up=default, down=default;
            for(int i=0;i<=parts;i++)
            {
                float t=(float)i/parts, end=Mathf.Clamp01(Mathf.Min(t,1-t)*parts);
                float High(float n) => half*(.84f+.34f*Mathf.Repeat(Mathf.Sin((i+seed*17)*n)*913.7f,1f))*(.35f+.65f*end);
                var at=Vector2.Lerp(a,b,t);
                Vector2 u=at+side*High(12.9f), d=at-side*High(78.2f);
                if(i>0)
                {
                    Quad(vh,down,d,u,up,Ink);
                    Quad(vh,up,u,u+side*1.6f,up+side*1.6f,Ink,clear);
                    Quad(vh,down,d,d-side*1.6f,down-side*1.6f,Ink,clear);
                }
                up=u; down=d;
            }
        }

        private void DrawPage(VertexHelper vh)
        {
            float grow=Growth(clock);
            for(int id=0;id<3;id++)
            {
                // The band of the page this panel lies in, edge to edge.
                Vector2 tl=new Vector2(-.02f,1.02f), tr=new Vector2(1.02f,1.02f), br=new Vector2(1.02f,-.02f), bl=new Vector2(-.02f,-.02f);
                if(id>0) { tl.y=Seam(id-1,true)+.64f*grow; tr.y=Seam(id-1,false)+.64f*grow; }
                else tl.y=tr.y=1.02f+.64f*grow;
                if(id<2) { bl.y=Seam(id,true)+.64f*grow; br.y=Seam(id,false)+.64f*grow; }
                Vector2 a=On(tl), b=On(tr), c=On(br), d=On(bl);
                if(clock<starts[id])
                {
                    Quad(vh,a,b,c,d,Sheet);
                    var to=panels[id];
                    for(int i=0;i<4;i++) Line(vh,On(to[i]),On(to[(i+1)&3]),2.5f,Pencil);
                    continue;
                }
                Shape(id);
                Vector2 p=On(now[0]), q=On(now[1]), r=On(now[2]), s=On(now[3]);
                Quad(vh,a,b,q,p,Sheet);
                Quad(vh,b,c,r,q,Sheet);
                Quad(vh,c,d,s,r,Sheet);
                Quad(vh,d,a,p,s,Sheet);
                Inside(vh,id,p,q,r,s);
                Frame(vh,id,p,q,r,s);
            }
        }

        private static float Seam(int id, bool left)
        {
            var c=panels[id];
            var d=panels[id+1];
            // Carried on from the panel's edge to the edge of the screen.
            float a=(c[3].y+d[0].y)*.5f, b=(c[2].y+d[1].y)*.5f, step=(b-a)/(c[2].x-c[3].x);
            return left ? a-step*(c[3].x+.02f) : b+step*(1.02f-c[2].x);
        }

        /// Focus lines, the flash of a new panel and the police lights.
        private void Inside(VertexHelper vh, int id, Vector2 p, Vector2 q, Vector2 r, Vector2 s)
        {
            float age=clock-starts[id];
            bool live=panel==id;
            float shake=live ? Mathf.Floor(clock*14) : Mathf.Floor(starts[Mathf.Min(2,id+1)]*14);
            if(id==0)
            {
                float t=live ? clock : Chase;
                if(t>Burst) Rays(vh,p,q,r,s,new Vector2(.5f,.47f),34,.36f,shake,1f);
            }
            if(id==1)
            {
                float t=live ? clock : Leap;
                bool red=Mathf.Repeat(t*6,1)<.5f;
                Color32 hot=red ? new Color32(255,40,46,58) : new Color32(40,110,255,58), none=hot;
                none.a=0;
                Quad(vh,q,r,Vector2.Lerp(r,s,.62f),Vector2.Lerp(q,p,.62f),hot,none);
                for(int i=0;i<2 && police[i]!=null;i++)
                {
                    var at=On(sirens[i]+Vector2.up*(.64f*Growth(clock)));
                    float size=(i==0 ? 1f : .72f)*(26+22*Mathf.InverseLerp(Chase,Leap,t));
                    Star(vh,at+Vector2.left*size*.7f,size*(red ? 1.5f : .7f),new Color32(255,58,56,255),t*3);
                    Star(vh,at+Vector2.right*size*.7f,size*(red ? .7f : 1.5f),new Color32(70,150,255,255),-t*3);
                }
                Rays(vh,p,q,r,s,new Vector2(.42f,.5f),30,.34f,shake,1f);
            }
            if(id==2) Rays(vh,p,q,r,s,new Vector2(.5f,.55f),36,.30f,shake,1-Mathf.InverseLerp(Grow,Grow+.25f,clock));
            float flash=1-age/.12f;
            if(flash>0) Quad(vh,p,q,r,s,new Color32(255,255,255,(byte)(235*flash)));
        }

        /// Ink wedges from the edge of a panel towards one point.
        private static void Rays(VertexHelper vh, Vector2 p, Vector2 q, Vector2 r, Vector2 s, Vector2 focus, int count, float reach, float seed, float alpha)
        {
            if(alpha<=0) return;
            var middle=Vector2.Lerp(Vector2.Lerp(s,r,focus.x),Vector2.Lerp(p,q,focus.x),focus.y);
            var paint=Ink;
            paint.a=(byte)(190*alpha);
            for(int i=0;i<count;i++)
            {
                float h=Mathf.Repeat(Mathf.Sin(i*91.7f+seed*13.1f)*437.5f,1), g=Mathf.Repeat(Mathf.Sin(i*47.3f+seed*7.7f)*913.1f,1);
                float along=(i+h*.8f)/count*4, half=.012f+.022f*g;
                Vector2 a=Edge(p,q,r,s,along-half), b=Edge(p,q,r,s,along+half);
                int n=vh.currentVertCount;
                vh.AddVert(a,paint,Vector2.zero);
                vh.AddVert(b,paint,Vector2.zero);
                vh.AddVert(Vector2.Lerp((a+b)*.5f,middle,reach*(.45f+.75f*h)),paint,Vector2.zero);
                vh.AddTriangle(n,n+1,n+2);
            }
        }

        private static Vector2 Edge(Vector2 p, Vector2 q, Vector2 r, Vector2 s, float at)
        {
            at=Mathf.Repeat(at,4);
            float f=at-Mathf.Floor(at);
            return at<1 ? Vector2.Lerp(p,q,f) : at<2 ? Vector2.Lerp(q,r,f) : at<3 ? Vector2.Lerp(r,s,f) : Vector2.Lerp(s,p,f);
        }

        /// A comic spark: coloured points round a white heart.
        private static void Star(VertexHelper vh, Vector2 at, float size, Color32 paint, float turn)
        {
            for(int pass=0;pass<2;pass++)
            {
                int n=vh.currentVertCount;
                Color32 c=pass==0 ? paint : new Color32(255,255,255,255);
                vh.AddVert(at,c,Vector2.zero);
                for(int i=0;i<16;i++)
                {
                    float a=turn+i*Mathf.PI/8, far=size*(pass==0 ? 1f : .5f)*(i%2==0 ? 1f : .48f);
                    vh.AddVert(at+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*far,c,Vector2.zero);
                }
                for(int i=0;i<16;i++) vh.AddTriangle(n,n+1+i,n+1+(i+1)%16);
            }
        }

        private void Letters()
        {
            float grow=Growth(clock);
            for(int i=0;i<words.Length;i++)
            {
                if(words[i]==null) continue;
                float age=clock-starts[i]-(i==0 ? Burst : i==1 ? .06f : Takeoff-Leap);
                float left=i<2 ? 1 : 1-Mathf.Clamp01((clock-Grow)/.14f);
                bool show=age>0 && left>0;
                if(words[i].enabled!=show) words[i].enabled=show;
                if(!show) continue;
                float pop=Mathf.Clamp01(age/.16f)-1;
                bool rings=panel==i;
                var r=words[i].rectTransform;
                r.localScale=Vector3.one*(1+2.7f*pop*pop*pop+1.7f*pop*pop)*left;
                r.localRotation=Quaternion.Euler(0,0,(i==1 ? -4 : 5)+(rings ? 2.4f*Mathf.Sin(clock*58) : 0));
                r.anchoredPosition=Vector2.up*(i<2 ? .64f*grow*page.rect.height : 0);
            }
            bool wait=clock<Leap;
            if(hint.gameObject.activeSelf!=wait) hint.gameObject.SetActive(wait);
        }

        // ---------------------------------------------------------------- the end

        private void OnDisable() { if(playing) Finish(false); }

        private void Finish(bool begin)
        {
            playing=false;
            if(visual!=null) { visual.localPosition=localHome; visual.localRotation=localRotation; }
            if(actor!=null) { actor.speed=1f; actor.SetBool("IsRiding",true); actor.Play("Base Layer.Riding",0,0); }
            if(lens!=null) { lens.targetTexture=null; lens.ResetProjectionMatrix(); }
            if(cameraRig!=null)
            {
                cameraRig.transform.SetPositionAndRotation(home,homeRotation);
                cameraRig.enabled=cameraEnabled;
            }
            Destroy(overlay);
            Destroy(effects);
            foreach(var thing in new Object[]{ note,leaf,dark,palette,cuts[0],cuts[1],cuts[2] }) if(thing!=null) Destroy(thing);
            if(noise!=null) Destroy(noise,1f);
            for(int i=0;i<photos.Length;i++)
            {
                if(photos[i]!=null) RenderTexture.ReleaseTemporary(photos[i]);
                photos[i]=null;
            }
            if(begin && GameSessionManager.Instance!=null) GameSessionManager.Instance.StartRun();
        }
    }
}
