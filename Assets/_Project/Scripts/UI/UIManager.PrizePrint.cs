using HijackHighway.Core;
using HijackHighway.Systems.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HijackHighway.UI
{
    public partial class UIManager
    {
        // Presentation only. All callers finish granting/saving their rewards first.
        private PrizePrint prize;
        private bool graffitiShown;
        private string missionLookShown;

        internal void ShowPrize(string caption, string title, string detail, bool chest = false)
        {
            prize ??= new PrizePrint(this);
            prize.Show(caption, title, detail, chest);
        }

        private void ShowEarnedLooks()
        {
            if (!scoreManager) scoreManager = HijackHighway.Gameplay.Managers.ScoreManager.Instance;
            if (!scoreManager) return;
            string look = scoreManager.MissionLook;
            bool contract = look != null && look != missionLookShown;
            bool graffiti = scoreManager.GraffitiUnlocked && !graffitiShown;
            if (!contract && !graffiti) return;
            if (contract) missionLookShown = look;
            if (graffiti) graffitiShown = true;
            ShowPrize(contract && graffiti ? "2 SKINS UNLOCKED" : "SKIN UNLOCKED",
                contract ? look : "GRAFFITI KID",
                contract && graffiti ? "AND GRAFFITI KID" : contract ? "MISSION REWARD" : "1,000 M RECORD");
        }

        private static void StampReward()
        {
            if (ServiceLocator.TryGet<IAudioService>(out var audio)) audio.PlayStampImpact();
        }

        // Reuse one safe-area layout for all pages. Only the overlay catches taps.
        private sealed class PrizePrint
        {
            readonly RectTransform screen, safe, card, badge, strip;
            readonly CanvasGroup group;
            readonly TextMeshProUGUI caption, title, detail;
            readonly Image hood;
            readonly RawImage box;
            readonly Texture closedChest, openChest, flip;
            readonly RectTransform[] loot = new RectTransform[6];
            const float RockStart=.17f, LidStart=.59f, LidLength=.32f;
            const float StampAt=LidStart+LidLength+.03f;
            int lastFrame;
            bool lidSound;
            readonly RectTransform[] sparks = new RectTransform[6];
            float age, hold;
            bool struck, isChest, settled;
            Vector2 previousSize;
            internal bool Visible => screen.gameObject.activeSelf;

            internal PrizePrint(UIManager ui)
            {
                var shade = ui.Art(ui.transform, "Prize print", 0, 0, 0, 0, new Color32(6,10,24,204), null);
                screen = shade.rectTransform;
                screen.anchorMin = Vector2.zero;
                screen.anchorMax = Vector2.one;
                screen.offsetMin = screen.offsetMax = Vector2.zero;
                shade.raycastTarget = true;
                group = screen.gameObject.AddComponent<CanvasGroup>();
                var skip = screen.gameObject.AddComponent<Button>();
                skip.transition = Selectable.Transition.None;
                skip.navigation = new Navigation { mode = Navigation.Mode.None };
                skip.onClick.AddListener(Hide);

                safe = ui.Box(screen, "Safe", 0, 0, 0, 0);
                safe.gameObject.AddComponent<SafeAreaFitter>();
                card = ui.Box(safe, "Prize", 0, 12, 980, 1040);
                ui.Print(card, "TagIvory", 0, 16, 670, 800, true);
                ui.Print(card, "EquippedStroke", 0, 238, 674, 106, true).color = Ink;
                caption = ui.Copy(card, "", 0, 238, 502, 76, 53, Gold, true);
                badge = ui.Box(card, "Sticker", 0, 50, 294, 254);
                hood = ui.Print(badge, "Shop", 0, 0, 290, 248);
                box = ui.Box(badge, "Chest", 0, 0, 242, 242).gameObject.AddComponent<RawImage>();
                box.raycastTarget = false;
                closedChest = Resources.Load<Texture2D>("Rewards/Chest");
                openChest = Resources.Load<Texture2D>("Rewards/Open");
                flip = Resources.Load<Texture2D>("Rewards/CaseFlip");
                var coin = Resources.Load<Texture2D>("Rewards/Coin");
                for(int i=0;i<loot.Length;i++)
                {
                    var token = loot[i] = ui.Box(card,"Loot",0,0,66,66);
                    token.SetSiblingIndex(badge.GetSiblingIndex());
                    var face = token.gameObject.AddComponent<RawImage>();
                    face.texture = coin;
                    face.raycastTarget = false;
                    token.gameObject.SetActive(false);
                }
                strip = ui.Box(card, "Stamp", 0, -164, 922, 180);
                strip.localRotation = Quaternion.Euler(0,0,3);
                ui.Print(strip, "EquippedStroke", 0, -7, 930, 194, true).color = Ink;
                ui.Print(strip, "MissionTicket", 0, 0, 852, 150, true);
                title = ui.Copy(strip, "", 0, 2, 682, 110, 82, Ink, true);
                detail = ui.Copy(card, "", 0, -302, 518, 68, 43, Ink, true);
                ui.Copy(card, "TAP TO CONTINUE", 0, -473, 780, 57, 34, Cream, true);
                var spark = Resources.Load<Texture2D>("Rewards/Spark");
                for (int i=0; i<sparks.Length; i++)
                {
                    var r = sparks[i] = ui.Box(card, "Glint", 0, 0, 78, 78);
                    var image = r.gameObject.AddComponent<RawImage>();
                    image.raycastTarget = false;
                    image.texture = spark;
                }
            }

            internal void Show(string label, string name, string source, bool chest)
            {
                isChest = chest;
                caption.text = label;
                title.text = name;
                detail.text = source;
                hood.enabled = !chest;
                box.enabled = chest;
                box.texture = closedChest;
                box.uvRect = new Rect(0,0,1,1);
                lastFrame = -1;
                lidSound = false;
                foreach(var token in loot) token.gameObject.SetActive(false);
                age = 0;
                hold = chest ? StampAt+.93f : 1.85f;
                struck = settled = false;
                screen.SetAsLastSibling();
                screen.gameObject.SetActive(true);
                Tick(0);
            }

            internal void Hide() => screen.gameObject.SetActive(false);

            internal void Tick(float dt)
            {
                if (!Visible) return;
                age += dt;
                if (age >= hold + .16f) { Hide(); return; }
                if (settled && age < hold && safe.rect.size == previousSize) return;
                previousSize = safe.rect.size;
                settled = age >= (isChest ? StampAt+.53f : .75f);
                float enter = Mathf.Clamp01(age / .23f);
                float ease = 1 - (1-enter)*(1-enter)*(1-enter);
                float exit = Mathf.Clamp01((age-hold)/.16f);
                float hit = Mathf.Clamp01((age-(isChest ? StampAt : .19f))/.28f);
                if (!struck && hit > 0)
                {
                    struck = true;
                    if (ServiceLocator.TryGet<IAudioService>(out var audio))
                    {
                        if (audio is AudioService sound && !isChest) sound.PlayGarageUnlock();
                        else audio.PlayStampImpact();
                    }
                }
                group.alpha = Mathf.Min(1-exit, age*9);
                float fit = Mathf.Min(safe.rect.width/1000f, safe.rect.height/1100f);
                card.localScale = Vector3.one * fit;
                card.anchoredPosition = new Vector2((-590*(1-ease)+520*exit*exit)*fit, 12*fit);
                card.localRotation = Quaternion.Euler(0,0,-2-9*(1-ease)+6*exit);
                badge.localScale = Vector3.one * (.7f+.3f*ease+.16f*Mathf.Sin(hit*Mathf.PI));
                strip.localScale = Vector3.one * (hit<=0 ? 0 : 1+.32f*Mathf.Pow(1-hit,3)-.075f*Mathf.Sin(hit*Mathf.PI));
                if (isChest) AnimateCase();
                else
                {
                    badge.anchoredPosition = new Vector2(0,50);
                    badge.localRotation = Quaternion.identity;
                    strip.localRotation = Quaternion.Euler(0,0,3);
                    detail.enabled = true;
                }
                for (int i=0; i<sparks.Length; i++)
                {
                    float t = Mathf.Clamp01((age-(isChest ? LidStart+.14f : .19f)-.036f*(i%3))/.46f);
                    var r = sparks[i];
                    r.anchoredPosition = new Vector2((i%2==0 ? -1 : 1)*(137+208*t), 50+(i/2-1)*(64+113*t));
                    r.localScale = t >= 1 ? Vector3.zero : Vector3.one * Mathf.Sin(t*Mathf.PI);
                    r.localRotation = Quaternion.Euler(0,0,75*t);
                }
            }

            void AnimateCase()
            {
                // Frames are row-major from the top edge. The lower shell stays put.
                float lid = Mathf.Clamp01((age-LidStart)/LidLength);
                int frame = Mathf.Min(11,(int)(lid*12));
                if(frame!=lastFrame)
                {
                    lastFrame=frame;
                    if(flip)
                    {
                        box.texture=flip;
                        box.uvRect=new Rect((frame%4)*.25f,(2-frame/4)/3f,.25f,1f/3f);
                    }
                    else box.texture=frame<4 ? closedChest : openChest;
                }
                if(!lidSound && frame>=4)
                {
                    lidSound=true;
                    if(ServiceLocator.TryGet<IAudioService>(out var audio) && audio is AudioService sound)
                        sound.PlayPaperSlide();
                }

                // Two rocks on the lower edge, tightening into the latch release.
                float t=Mathf.Clamp01((age-RockStart)/(LidStart-RockStart));
                float phase=2*Mathf.PI*(1.55f*t+.45f*t*t);
                float envelope=Mathf.SmoothStep(0,1,t*6)*Mathf.SmoothStep(1,0,(t-.79f)/.21f);
                float rock=Mathf.Sin(phase)*envelope;
                float tilt=rock*(8+5*t);
                float load=Mathf.SmoothStep(0,1,(age-LidStart+.12f)/.12f)*
                           Mathf.SmoothStep(1,0,(age-LidStart)/.08f);
                float flight=Mathf.Clamp01((age-LidStart-.04f)/(StampAt-LidStart-.04f));
                float release=4*flight*(1-flight);
                float settle=Mathf.Sin(Mathf.PI*Mathf.Clamp01((age-StampAt)/.18f));
                float bounce=Mathf.Sin(Mathf.PI*Mathf.Clamp01((age-StampAt-.11f)/.19f));
                float x=-90*Mathf.Sin(tilt*Mathf.Deg2Rad);
                float y=50+10*rock*rock-14*load+31*release-8*settle+6*bounce;
                badge.anchoredPosition=new Vector2(x,y);
                badge.localScale=new Vector3(1+.12f*load-.04f*release+.09f*settle,
                                             1-.15f*load+.11f*release-.10f*settle,1);
                badge.localRotation=Quaternion.Euler(0,0,tilt+5*release-3*settle+1.6f*bounce);
                // Bring the printed amount in before contact, then compress and spring back.
                float drop=Mathf.Clamp01((age-StampAt+.115f)/.115f);
                float spread=1-drop*drop;
                float stamp=(1+.31f*spread)*Mathf.Clamp01(drop*3);
                strip.localScale=new Vector3(stamp+.035f*settle,stamp-.105f*settle,1);
                strip.localRotation=Quaternion.Euler(0,0,3+10*spread);
                detail.enabled=age>=StampAt;
                for(int i=0;i<loot.Length;i++)
                {
                    int pair=i/2;
                    float u=Mathf.Clamp01((age-LidStart-.09f-.046f*pair)/.56f);
                    var token=loot[i];
                    bool visible=u>0 && u<1;
                    if(token.gameObject.activeSelf!=visible) token.gameObject.SetActive(visible);
                    if(!visible) continue;
                    float side=(i%2==0 ? -1 : 1);
                    float rise=4*u*(1-u);
                    token.anchoredPosition=new Vector2(side*(38+(290-54*pair)*u),78+(108-33*pair)*rise-135*u*u);
                    float radius=Mathf.Clamp01(6*Mathf.Min(u,1-u));
                    token.localScale=new Vector3(radius*(.32f+.68f*Mathf.Abs(Mathf.Cos(u*7+pair))),radius,1);
                    token.localRotation=Quaternion.Euler(0,0,side*(u*200-35));
                }
            }
        }
    }
}
