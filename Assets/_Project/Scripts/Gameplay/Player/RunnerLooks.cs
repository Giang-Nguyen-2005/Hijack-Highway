using UnityEngine;
using HijackHighway.Core;
using HijackHighway.Systems.Save;

namespace HijackHighway.Gameplay.Player
{
    internal static class RunnerLooks
    {
        internal readonly struct Look
        {
            internal readonly string id, title, tier;
            internal readonly int price;
            internal readonly Color accent;
            internal Look(string key, string name, string rarity, int coins, int rgb)
            {
                id=key; title=name; tier=rarity; price=coins;
                accent=new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
            }
        }
        internal static readonly Look[] All = {
            new("graffiti","Graffiti Kid","ORIGINAL",0,0x50e3f8),
            new("scout","Street Thief","CLASSIC",1500,0xffb13b),
            new("frost","Frostbyte","RARE",3500,0x58ddff),
            new("pulse","Night Pulse","EPIC",7500,0xff5496),
            new("gold","Gold Rush","LEGENDARY",15000,0xffc12a),
            new("chicken","Chicken Champion","MYTHIC",20000,0xff4b2b)
        };
        // Recolours of the Street Dive rig; other looks keep their own textures.
        internal static bool Dyed(int i) => i>=2 && All[i].id!="chicken";
        internal static JsonSaveService Save => ServiceLocator.TryGet<ISaveService>(out var save) ? save as JsonSaveService : null;
        internal static int Selected
        {
            get
            {
                var data=Save?.Data;
                for (int i=1;i<All.Length;i++)
                    if (data?.equippedLook==All[i].id && data.ownedLooks.Contains(All[i].id)) return i;
                return 0;
            }
        }
        internal static GameObject Prefab(int i) =>
            Resources.Load<GameObject>(i==1 ? "Characters/Thief_Visual" :
                All[i].id=="chicken" ? "Characters/Chicken_Visual" : "Characters/StreetDive");

        internal static void Style(GameObject actor,int index)
        {
            if(!Dyed(index)) return;
            var shader=Resources.Load<Shader>("HighwayUI/Duotone");
            if(!shader || !shader.isSupported) return;
            var lifetime=actor.AddComponent<LookMaterials>();
            foreach(var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var slots=skin.sharedMaterials;
                for(int j=0;j<slots.Length;j++)
                {
                    var src=slots[j];
                    if(!src) continue;
                    var m=new Material(shader);
                    m.SetTexture("_BaseMap",src.mainTexture);
                    m.SetColor("_Accent",All[index].accent);
                    m.SetColor("_Shadow",index==3 ? new Color(.15f,.04f,.38f) :
                        index==4 ? new Color(.18f,.072f,.023f) : new Color(.025f,.11f,.26f));
                    slots[j]=m;
                    lifetime.created.Add(m);
                }
                skin.sharedMaterials=slots;
            }
        }
    }
}
