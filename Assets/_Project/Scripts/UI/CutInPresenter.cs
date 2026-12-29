using HijackHighway.Core;
using HijackHighway.Gameplay.Environment;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Player;
using HijackHighway.Systems.Audio;
using UnityEngine;
using UnityEngine.UI;

namespace HijackHighway.UI
{
    // Order matches the pose blocks in Motion.bytes, not the numeric filename prefixes.
    internal enum CutIn { None = -1, Fever, Rush, Wings, Cash, Escape, Record, Police }

    internal sealed class CutInPresenter
    {
        private const float Cooldown = 22f;
        private const float MinimumGap = 4f;
        private readonly RectTransform safeHudContainer;
        private static int Bit(CutIn kind) => 1 << (int)kind;
        private static bool Has(int mask, CutIn kind) => (mask & Bit(kind)) != 0;

        private RectTransform panel;
        private const float CutDuration = 1.30f;
        private float length = CutDuration;
        private float elapsed=-1f, sharedCooldown, pendingEscape;
        private bool airSeen, manualCut, pendingRush, recordDue;
        private float feverCooldown, cutGap, pendingFever, pendingWings;
        private int cutKind, escapeCount, previousCutFlags;
        private const string CutPath="HighwayUI/CutinsV3/";
        // Gameplay indices predate the art pack. Police is slot 6, not slot 3.
        private static readonly string[] CutIds={"01_fever","02_bounce_rush","03_wingsuit",
            "05_cash_spill","06_perfect_escape","07_new_record","04_police_air_support"};
        private static readonly string[] LayerIds={"Background","Subject","Foreground","Accent","Title"};
        private readonly RawImage[] layers=new RawImage[LayerIds.Length];
        private readonly ResourceRequest[,] cutLoads=new ResourceRequest[CutIds.Length,LayerIds.Length];
        private readonly Vector4[][] poses=new Vector4[CutIds.Length][];
        private readonly float[] durations=new float[CutIds.Length];

        // Strips put together from two sheets (Tools/UI/shouts.py) on the ground and motion of a painted one:
        // Plates 0 to 7 are the letterings of the maps (Tools/UI/map_names.py), pictures 0 to 7 their streets, picture 8 is the truck.
        // Picture 9 and up are the cells of Resources/UI/Cars.png, see CarHunt.Picture.
        internal const int NewCarPlate = 10, CarPictures = 9;
        private const int Maps = 8;
        // The closing events in the order of the map themes: name plate, plate of the win, picture and ground.
        private static readonly int[] ShowPlate = { 8, 11, 12, 13, 14, 15, 16, 17 }, WonPlate = { 9, 18, 19, 20, 21, 18, 18, 18 },
            ShowPicture = { 8, CarPictures + 4, CarPictures, CarPictures + 11, CarPictures + 12, CarPictures + 8, CarPictures + 9, CarPictures + 6 };
        private static readonly CutIn[] ShowGround = { CutIn.Cash, CutIn.Rush, CutIn.Police, CutIn.Police, CutIn.Escape, CutIn.Fever, CutIn.Wings, CutIn.Rush };

        // A closing event can have a painted strip of its own in CutPath (Tools/UI/CutinBrief/BRIEF.md): the five layers,
        // _TitleWon for the win and, if it moves in its own way, _Motion. Without one the strip is put together from the sheets.
        private static readonly string[] ShowIds = { "08_cash_truck", "09_supercars", "10_police_block", "11_gunship",
            "12_rival_thief", "13_firework_truck", "14_snow_truck", "15_army_truck" };
        private const int WonTitle = 5, OwnMotion = 6;
        private readonly ResourceRequest[,] showLoads = new ResourceRequest[ShowIds.Length, 7];
        private readonly Vector4[][] showPoses = new Vector4[ShowIds.Length][];
        private readonly float[] showDurations = new float[ShowIds.Length];
        private int show = -1;
        private bool won;

        internal void StartShow(int theme)
        {
            Announce(ShowPlate[theme], ShowPicture[theme], ShowGround[theme], 2.1f);
            LoadShow(theme, false);
        }

        internal void WinShow(int theme, string prize)
        {
            Announce(WonPlate[theme], ShowPicture[theme], ShowGround[theme], 1.8f, prize);
            LoadShow(theme, true);
        }

        private void LoadShow(int theme, bool win)
        {
            show = theme;
            won = win;
            for (int i = 0; i <= OwnMotion; i++)
                showLoads[theme, i] ??= i == OwnMotion ? Resources.LoadAsync<TextAsset>($"{CutPath}{ShowIds[theme]}_Motion") :
                    Resources.LoadAsync<Texture2D>($"{CutPath}{ShowIds[theme]}_{(i == WonTitle ? "TitleWon" : LayerIds[i])}");
        }

        private Texture2D Painted(int layer) => showLoads[show, layer == 4 && won ? WonTitle : layer].asset as Texture2D;

        /// False while the painted strip is still loading. One that lacks a main layer is not used at all.
        private bool ShowReady()
        {
            if (show < 0) return true;
            for (int i = 0; i <= OwnMotion; i++)
                if (!showLoads[show, i].isDone) return false;
            if (!Painted(0) || !Painted(1) || !Painted(4)) { show = -1; return true; }
            if (showPoses[show] == null && showLoads[show, OwnMotion].asset is TextAsset data)
            {
                byte[] bytes = data.bytes;
                int frames = bytes.Length < 8 ? 0 : System.BitConverter.ToInt32(bytes, 4);
                if (frames < 2 || bytes.Length != 8 + frames * layers.Length * 16)
                {
                    Debug.LogWarning($"{ShowIds[show]}_Motion has the wrong size, the strip moves like the old ones.");
                    showPoses[show] = System.Array.Empty<Vector4>();
                }
                else
                {
                    using var reader = new System.IO.BinaryReader(new System.IO.MemoryStream(bytes));
                    showPoses[show] = ReadPoses(reader, out showDurations[show]);
                }
            }
            return true;
        }

        private Vector4[] ReadPoses(System.IO.BinaryReader reader, out float duration)
        {
            duration = reader.ReadSingle();
            var keys = new Vector4[reader.ReadInt32() * layers.Length];
            for (int i = 0; i < keys.Length; i++)
                keys[i] = new Vector4(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            return keys;
        }

        private static readonly CutIn[] MapGround = { CutIn.Escape, CutIn.Fever, CutIn.Rush, CutIn.Police,
            CutIn.Cash, CutIn.Rush, CutIn.Wings, CutIn.Fever };
        private readonly Vector2[] home = new Vector2[LayerIds.Length];
        private Texture2D titles, names, places, cars;
        private readonly TMPro.TextMeshProUGUI sum;
        private int plate = -1, shot;

        internal CutInPresenter(RectTransform container, UIManager ui)
        {
            safeHudContainer = container;
            var data=Resources.Load<TextAsset>(CutPath+"Motion");
            if(!data) return;
            using(var reader=new System.IO.BinaryReader(new System.IO.MemoryStream(data.bytes)))
            {
                for(int k=0;k<CutIds.Length;k++) poses[k]=ReadPoses(reader,out durations[k]);
            }
            panel=(RectTransform)new GameObject("Street cut-ins",typeof(RectTransform)).transform;
            panel.SetParent(safeHudContainer,false);
            panel.anchorMin=panel.anchorMax=new Vector2(.5f,1);
            panel.gameObject.SetActive(false);
            for(int i=0;i<layers.Length;i++)
            {
                var image=layers[i]=new GameObject(LayerIds[i],typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
                image.rectTransform.SetParent(panel,false);
                image.raycastTarget=false;
                image.rectTransform.sizeDelta=new Vector2(1024,344);      // 342 plus a spare row on each side: compression needs a multiple of four
            }
            titles = Resources.Load<Texture2D>("UI/Titles");
            names = Resources.Load<Texture2D>("UI/MapNames");
            places = Resources.Load<Texture2D>("UI/Places");
            cars = Resources.Load<Texture2D>("UI/Cars");
            sum = new GameObject("Sum", typeof(RectTransform)).AddComponent<TMPro.TextMeshProUGUI>();
            sum.transform.SetParent(panel, false);
            sum.rectTransform.sizeDelta = new Vector2(520f, 190f);
            sum.alignment = TMPro.TextAlignmentOptions.Center;
            sum.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            sum.fontSize = 170f;
            sum.raycastTarget = false;
            if (ui) ui.SetHudFont(sum);
            sum.color = UIManager.Gold;
            if (sum.fontSharedMaterial && sum.fontSharedMaterial.HasProperty("_OutlineWidth"))
            {
                sumInk = new Material(sum.fontSharedMaterial);
                sumInk.SetColor("_OutlineColor", UIManager.Ink);
                sumInk.SetFloat("_OutlineWidth", .3f);
                sumInk.SetFloat("_FaceDilate", .22f);
                sumInk.EnableKeyword("OUTLINE_ON");
                sum.fontSharedMaterial = sumInk;
                sum.extraPadding = true;
                sum.UpdateMeshPadding();
            }
            var sheet = Resources.Load<Texture2D>("UI/Words");
            if (sheet) tagPlate = Sprite.Create(sheet, new Rect(9, 8, 367, 95), Vector2.one * .5f, 100f, 0, SpriteMeshType.FullRect, new Vector4(60f, 0f, 60f, 0f));
            tag = new GameObject("Tag", typeof(RectTransform)).AddComponent<Image>();
            tag.rectTransform.SetParent(panel, false);
            tag.rectTransform.sizeDelta = new Vector2(360f, 95f);
            tag.sprite = tagPlate;
            tag.type = Image.Type.Sliced;
            tag.raycastTarget = false;
            var tagWords = new GameObject("Words", typeof(RectTransform)).AddComponent<TMPro.TextMeshProUGUI>();
            tagWords.transform.SetParent(tag.transform, false);
            tagWords.rectTransform.sizeDelta = new Vector2(330f, 90f);
            tagWords.alignment = TMPro.TextAlignmentOptions.Center;
            tagWords.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            tagWords.fontSize = 56f;
            tagWords.raycastTarget = false;
            tagWords.text = "SPEED UP";
            if (ui) ui.SetHudFont(tagWords);
            tagWords.color = UIManager.Ink;
            // Defer rare event textures until needed on the low-memory profile.
            if (MobileGraphics.Level > 0)
                for(int k=0;k<CutIds.Length;k++) LoadStrip(k);
        }

        private readonly Material sumInk;
        private readonly Image tag;
        private readonly Sprite tagPlate;

        internal void Dispose()
        {
            if (sumInk) Object.Destroy(sumInk);
            if (tagPlate) Object.Destroy(tagPlate);
        }

        /// The picture of the place slides in with its name.
        internal bool Showing => elapsed >= 0f && panel && panel.gameObject.activeSelf;
        internal void EnterMap(int theme) => Announce(theme, theme, MapGround[theme], 1.9f);

        internal void Announce(int title, int picture, CutIn ground, float seconds, string amount = null)
        {
            if (!Application.isPlaying || !panel || !titles || !places) return;
            Begin((int)ground, true, title);
            shot = picture;
            length = seconds;
            sum.text = amount ?? "";
            // An amount means a closing event was won.
            if (amount == null) AudioService.Comic("Title", .7f);
            else AudioService.Comic("Win", .8f, 1f, 1.8f);
        }

        private bool Built(int layer) => plate >= 0 && show < 0 && (layer == 1 || layer == 4);

        private void LoadStrip(int kind)
        {
            for(int i=0;i<layers.Length;i++)
                if (cutLoads[kind,i] == null && !Built(i))
                    cutLoads[kind,i]=Resources.LoadAsync<Texture2D>(CutPath+CutIds[kind]+"_"+LayerIds[i]);
        }

        internal void PlayStrip(CutIn effect, bool preview = false)
        {
            if(Application.isPlaying && panel) Begin((int)effect, preview, -1);
        }

        private void Begin(int kind, bool preview, int title)
        {
            plate = title;
            show = -1;
            length = CutDuration;
            LoadStrip(kind);
            cutKind=kind;
            manualCut=preview;
            elapsed=0;
            panel.gameObject.SetActive(false);
        }

        private void Animate(float dt)
        {
            if(!panel.gameObject.activeSelf)
            {
                if(!ShowReady()) return;
                for(int i=0;i<layers.Length;i++)
                {
                    bool built=Built(i);
                    home[i]=!built ? Vector2.zero : i==1 ? new Vector2(268f,14f) : plate<Maps ? new Vector2(-166f,26f) : new Vector2(-166f,4f);
                    layers[i].rectTransform.sizeDelta=!built ? new Vector2(1024,344) : i==1 ? new Vector2(486f,367f) : plate<Maps ? new Vector2(612f,287f) : new Vector2(700f,232f);
                    layers[i].uvRect=!built ? new Rect(0,0,1,1) : i==1 ? new Rect(shot%3/3f,1f-(shot/3+1)/3f,1/3f,1/3f) :
                        plate<Maps ? UIManager.NameCut(plate) : new Rect(plate%2*.5f,1f-((plate-Maps)/2+1)/8f,.5f,1/8f);
                    if(built)
                    {
                        bool car=i==1 && shot>=CarPictures;
                        layers[i].texture=car ? cars : i==1 ? places : plate<Maps ? names : titles;
                        if(car) { layers[i].uvRect=HuntCard.Cut(shot-CarPictures); layers[i].rectTransform.sizeDelta=new Vector2(520f,357f); }
                        continue;
                    }
                    if(show>=0 && Painted(i)) { layers[i].texture=Painted(i); continue; }
                    var request=cutLoads[cutKind,i];
                    if(!request.isDone) return;
                    if(!request.asset) { elapsed=-1; return; }
                    layers[i].texture=(Texture2D)request.asset;
                }
                panel.gameObject.SetActive(true);
                sum.enabled=plate>=0 && sum.text.Length>0;
                tag.gameObject.SetActive(plate>=0 && plate<Maps);
            }
            // Stretch only the middle so the entrance and exit stay snappy.
            const float enter = .30f, exit = .20f;
            bool own = show >= 0 && showPoses[show] is { Length: > 0 };
            float duration = own ? showDurations[show] : durations[cutKind];
            float push = Mathf.InverseLerp(enter, length - exit, elapsed);
            float sampleTime = elapsed < enter ? elapsed :
                elapsed >= length - exit ? duration - (length - elapsed) :
                Mathf.Lerp(enter, duration - exit, push);
            Vector2 area=safeHudContainer.rect.size;
            float width=Mathf.Min(area.x*.82f,area.y*.55f);
            float scale=width/1024f*(1+.025f*Mathf.Sin(push*Mathf.PI*.5f));
            panel.localScale=new Vector3(scale,scale,1);
            panel.anchoredPosition=new Vector2(0,-(135f+width*.175f));
            Vector4[] keys=own ? showPoses[show] : poses[cutKind];
            float frame=Mathf.Clamp01(sampleTime/duration)*(keys.Length/layers.Length-1);
            int frameIndex=Mathf.FloorToInt(frame);
            int a=frameIndex*layers.Length;
            int b=Mathf.Min(a+layers.Length,keys.Length-layers.Length);
            for(int i=0;i<layers.Length;i++)
            {
                var key=Vector4.LerpUnclamped(keys[a+i],keys[b+i],frame-frameIndex);
                var image=layers[i];
                image.rectTransform.anchoredPosition=new Vector2(1024*key.x,-342*key.y)+home[i]*key.z;
                image.rectTransform.localScale=Vector3.one*key.z;
                image.color=new Color(1,1,1,key.w);
                if(i!=4 || plate<0) continue;
                // The money, or the word about the speed, drops in after the name.
                float drop=Mathf.Clamp01((elapsed-.32f)/.16f);
                var from=new Vector2(1024*key.x,-342*key.y);
                var size=Vector3.one*(key.z*(1f+1.1f*(1f-drop)*(1f-drop)));
                sum.rectTransform.anchoredPosition=from+new Vector2(262f,-74f);
                sum.rectTransform.localScale=size;
                sum.alpha=key.w*drop;
                tag.rectTransform.anchoredPosition=from+new Vector2(-172f,-148f);
                tag.rectTransform.localScale=size*.86f;
                tag.canvasRenderer.SetAlpha(key.w*drop);
                tag.transform.GetChild(0).GetComponent<CanvasRenderer>().SetAlpha(key.w*drop);
            }
            elapsed+=dt;
        }

        internal void Tick(HighwayActionDirector director, PlayerController playerController,
            ScoreManager scoreManager, bool tutorial, float dt)
        {
            sharedCooldown=Mathf.Max(0,sharedCooldown-dt);
            feverCooldown=Mathf.Max(0,feverCooldown-dt);
            cutGap=Mathf.Max(0,cutGap-dt);
            bool airActive=director && director.AirEvent;
            if(!airActive) airSeen=false;
            bool jumping=playerController && playerController.CurrentState==playerController.JumpingState;
            bool rush=jumping && playerController.JumpingState.IsRush;
            bool busy=tutorial || (director && (director.JunctionLive || director.ShowingTurn ||
                director.Prompt || director.EscapeOpen)) || (jumping && !rush);
            if(director && escapeCount!=director.EscapeCount)
            {
                escapeCount=director.EscapeCount;
                pendingEscape=6f;
            }
            pendingEscape=Mathf.Max(0,pendingEscape-dt);
            int flags=(CasualUpgradeHelper.ActiveFeverPowerupTimer>0 ? Bit(CutIn.Fever) : 0) |
                (rush ? Bit(CutIn.Rush) : 0) | (playerController && playerController.Traffic?.WingsActive==true ? Bit(CutIn.Wings) : 0) |
                (director && director.CashSpilling ? Bit(CutIn.Cash) : 0) |
                (scoreManager && scoreManager.PreviousBest>0 && scoreManager.CurrentDistanceScore>scoreManager.PreviousBest ? Bit(CutIn.Record) : 0);
            int edge=flags & ~previousCutFlags;
            previousCutFlags=flags;
            // Keep short activation windows across landing and competing HUD cues.
            pendingWings=!Has(flags, CutIn.Wings) ? 0f : Has(edge, CutIn.Wings) ? 4f : Mathf.Max(0,pendingWings-dt);
            pendingFever=!Has(flags, CutIn.Fever) ? 0f : Has(edge, CutIn.Fever) ? 3f : Mathf.Max(0,pendingFever-dt);
            bool wingsReady=pendingWings>0;
            bool feverReady=pendingFever>0 && feverCooldown<=0;
            // Milestones are latched: a one-frame edge used to be lost whenever the player was
            // mid-jump, another strip was on screen, or the shared 22s cooldown was running.
            if(Has(edge, CutIn.Rush)) pendingRush=true;
            if(!rush) pendingRush=false;
            if(Has(edge, CutIn.Record)) recordDue=true;
            // Rush only lasts a few hops, so it may follow another strip without the 4s gap.
            if(!busy && elapsed<0 && (cutGap<=0 || pendingRush) && playerController &&
                (rush || playerController.CurrentState==playerController.RidingState))
            {
                CutIn selected = CutIn.None;
                if (pendingRush) selected = CutIn.Rush;
                else if (wingsReady) selected = CutIn.Wings;
                else if (pendingEscape > 0) selected = CutIn.Escape;
                else if (recordDue) selected = CutIn.Record;
                else if (sharedCooldown <= 0)
                {
                    if (airActive && !airSeen && director.AirSeconds > 10) selected = CutIn.Police;
                    else if (Has(edge, CutIn.Cash)) selected = CutIn.Cash;
                }
                if (selected == CutIn.None && feverReady) selected = CutIn.Fever;
                if (selected != CutIn.None)
                {
                    if (selected == CutIn.Fever) { pendingFever = 0; feverCooldown = Cooldown; }
                    if (selected == CutIn.Wings) pendingWings = 0;
                    if (selected == CutIn.Police) airSeen = true;
                    if (selected == CutIn.Rush) pendingRush = false;
                    if (selected == CutIn.Escape) pendingEscape = 0;
                    if (selected == CutIn.Record) recordDue = false;
                    cutGap = MinimumGap;
                    sharedCooldown = Cooldown;
                    PlayStrip(selected);
                }
            }
            if(elapsed<0) return;
            if((busy && !manualCut) || elapsed>=length || (plate>=0 && director && director.Prompt))
            {
                elapsed=-1;
                panel.gameObject.SetActive(false);
                return;
            }
            Animate(dt);
        }

        internal void Hide(bool paused)
        {
            if (!paused)
            {
                sharedCooldown=pendingEscape=0;
                airSeen=pendingRush=recordDue=false;
                pendingFever=pendingWings=feverCooldown=cutGap=0f;
                previousCutFlags=0;
                escapeCount=HighwayActionDirector.Instance?.EscapeCount ?? 0;
            }
            elapsed=-1;
            if(panel) panel.gameObject.SetActive(false);
        }
    }
}
