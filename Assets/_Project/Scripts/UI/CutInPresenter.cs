using HijackHighway.Core;
using HijackHighway.Gameplay.Environment;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Player;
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

        internal CutInPresenter(RectTransform container)
        {
            safeHudContainer = container;
            var data=Resources.Load<TextAsset>(CutPath+"Motion");
            if(!data) return;
            using(var reader=new System.IO.BinaryReader(new System.IO.MemoryStream(data.bytes)))
            {
                for(int k=0;k<CutIds.Length;k++)
                {
                    durations[k]=reader.ReadSingle();
                    var keys=poses[k]=new Vector4[reader.ReadInt32()*layers.Length];
                    for(int i=0;i<keys.Length;i++)
                        keys[i]=new Vector4(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                }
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
            // Defer rare event textures until needed on the low-memory profile.
            if (MobileGraphics.Level > 0)
                for(int k=0;k<CutIds.Length;k++) LoadStrip(k);
        }

        private void LoadStrip(int kind)
        {
            for(int i=0;i<layers.Length;i++)
                if (cutLoads[kind,i] == null)
                    cutLoads[kind,i]=Resources.LoadAsync<Texture2D>(CutPath+CutIds[kind]+"_"+LayerIds[i]);
        }

        internal void PlayStrip(CutIn effect, bool preview = false)
        {
            int kind = (int)effect;
            if(!Application.isPlaying || !panel) return;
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
                for(int i=0;i<layers.Length;i++)
                {
                    var request=cutLoads[cutKind,i];
                    if(!request.isDone) return;
                    if(!request.asset) { elapsed=-1; return; }
                    layers[i].texture=(Texture2D)request.asset;
                }
                panel.gameObject.SetActive(true);
            }
            // Stretch only the middle so the entrance and exit stay snappy.
            const float enter = .30f, exit = .20f;
            float duration = durations[cutKind];
            float push = Mathf.InverseLerp(enter, CutDuration - exit, elapsed);
            float sampleTime = elapsed < enter ? elapsed :
                elapsed >= CutDuration - exit ? duration - (CutDuration - elapsed) :
                Mathf.Lerp(enter, duration - exit, push);
            Vector2 area=safeHudContainer.rect.size;
            float width=Mathf.Min(area.x*.82f,area.y*.55f);
            float scale=width/1024f*(1+.025f*Mathf.Sin(push*Mathf.PI*.5f));
            panel.localScale=new Vector3(scale,scale,1);
            panel.anchoredPosition=new Vector2(0,-(135f+width*.175f));
            Vector4[] keys=poses[cutKind];
            float frame=Mathf.Clamp01(sampleTime/duration)*(keys.Length/layers.Length-1);
            int frameIndex=Mathf.FloorToInt(frame);
            int a=frameIndex*layers.Length;
            int b=Mathf.Min(a+layers.Length,keys.Length-layers.Length);
            for(int i=0;i<layers.Length;i++)
            {
                var key=Vector4.LerpUnclamped(keys[a+i],keys[b+i],frame-frameIndex);
                var image=layers[i];
                image.rectTransform.anchoredPosition=new Vector2(1024*key.x,-342*key.y);
                image.rectTransform.localScale=Vector3.one*key.z;
                image.color=new Color(1,1,1,key.w);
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
            if((busy && !manualCut) || elapsed>=CutDuration)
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
