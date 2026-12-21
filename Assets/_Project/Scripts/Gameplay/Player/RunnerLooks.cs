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
            new("chicken","Chicken Champion","MYTHIC",20000,0xff4b2b),
            new("rabbit","Rabbit Runner","MYTHIC",25000,0xd6213f),
            new("rogue","Pixel Rogue","EPIC",9000,0x1fa3a0),
            new("ember","Ember Gearheart","LEGENDARY",12000,0xf26a2e)
        };
        // Recolours of the Street Dive rig; other looks keep their own textures.
        internal static bool Dyed(int i) => i>=2 && All[i].id!="chicken" && All[i].id!="rabbit" && All[i].id!="rogue" && All[i].id!="ember";
        // Shop clip played when the look is previewed or bought (Resources/Characters/RabbitShop.fbx, RogueShop.fbx, EmberShop.fbx).
        internal static string ShopCheer(int i) => i<0 || i>=All.Length ? null :
            All[i].id=="rabbit" ? "Rabbit_Victory" : All[i].id=="rogue" ? "Rogue_Victory" : All[i].id=="ember" ? "Rogue_Victory" : null;
        // Character-select pair: the intro plays once and ends on the first frame of the looping idle.
        internal static string ShopIntro(int i) => SelectPair(i) is string s ? s+"_SelectIntro" : null;
        internal static string ShopIdle(int i) => SelectPair(i) is string s ? s+"_SelectIdle" : null;
        // Clip prefix of the looks with a select pair (RogueShop.fbx, ChickenShop.fbx).
        static string SelectPair(int i) => i<0 || i>=All.Length ? null :
            All[i].id=="rogue" ? "Rogue" : All[i].id=="ember" ? "Ember" : All[i].id=="chicken" ? "Chicken" : null;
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
        // Menus size runners by head height. The chicken's head bone sits low under a tall comb,
        // so it came out ~16% taller than Street Dive. Bind-pose mesh height over head-to-ankle is
        // 1.52 for the chicken and 1.31 for Street Dive, hence .86 brings the full heights level.
        internal const float ChickenMenuFit = .86f;
        // In a run every non-Street Dive look is sized by its full mesh, which left the chicken
        // ~6% shorter than Street Dive. 1.08 levels it and adds a touch for readability.
        internal const float ChickenRideFit = 1.08f;
        internal static bool IsChicken(GameObject model) => model && model.name.StartsWith("Chicken_Visual");
        // The rabbit's mask ears add ~.13 m above the hair (1.70 m mesh, ~1.57 m body), so a
        // full-mesh fit left the body ~8% smaller than the other runners.
        internal const float RabbitRideFit = 1.08f;
        // Pixel Rogue's ponytail rises ~.1 m over the head (1.70 m mesh), same full-mesh shrink.
        internal const float RogueRideFit = 1.05f;
        // Ember Gearheart: goggles and pigtails sit ~.08 m over the crown (1.71 m mesh), like the rogue.
        internal const float EmberRideFit = 1.05f;
        internal static float RideFit(int i) =>
            All[i].id=="chicken" ? ChickenRideFit : All[i].id=="rabbit" ? RabbitRideFit :
            All[i].id=="rogue" ? RogueRideFit : All[i].id=="ember" ? EmberRideFit : 1f;

        internal static GameObject Prefab(int i) =>
            Resources.Load<GameObject>(i==1 ? "Characters/Thief_Visual" :
                All[i].id=="chicken" ? "Characters/Chicken_Visual" :
                All[i].id=="rabbit" ? "Characters/Rabbit_Visual" :
                All[i].id=="rogue" ? "Characters/Rogue_Visual" :
                All[i].id=="ember" ? "Characters/Ember_Visual" : "Characters/StreetDive");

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
