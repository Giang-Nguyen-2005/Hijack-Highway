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
            new("scout","Street Thief","ORIGINAL",0,0xffb13b),            // the first look is the one every player starts with
            new("graffiti","Graffiti Kid","CLASSIC",1500,0x50e3f8),
            new("chicken","Chicken Champion","RARE",35000,0xff4b2b),
            new("rabbit","Rabbit Runner","RARE",40000,0xd6213f),
            new("rogue","Pixel Rogue","EPIC",70000,0x1fa3a0),
            new("ember","Ember Gearheart","EPIC",75000,0xf26a2e),
            new("kitsune","Kitsune Striker","LEGENDARY",120000,0xf3e3d0),
            new("skyfang","Skyfang Striker","LEGENDARY",125000,0x46a8d8)
        };
        // Shop clip played when the look is previewed or bought (Resources/Characters/RabbitShop.fbx, RogueShop.fbx, EmberShop.fbx).
        internal static string ShopCheer(int i) => i<0 || i>=All.Length ? null :
            All[i].id=="rabbit" ? "Rabbit_Victory" : All[i].id=="rogue" ? "Rogue_Victory" : All[i].id=="ember" || All[i].id=="kitsune" ? "Rogue_Victory" : null;
        // Character-select pair: the intro plays once and ends on the first frame of the looping idle.
        internal static string ShopIntro(int i) => SelectPair(i) is string s ? s+"_SelectIntro" : null;
        internal static string ShopIdle(int i) => SelectPair(i) is string s ? s+"_SelectIdle" : Stance(i) is string own ? own+"_LobbyIdle" : null;
        // Looks without a select pair have a stance, a look around and a nod of their own (GraffitiLobby.fbx, ThiefLobby.fbx, RabbitLobby.fbx).
        internal static string Stance(int i) => i<0 || i>=All.Length ? null :
            All[i].id=="graffiti" ? "Graffiti" : All[i].id=="scout" ? "Thief" : All[i].id=="rabbit" ? "Rabbit" : null;
        // Clip prefix of the looks that have acts with the police in the lobby: <prefix>_LobbyChase, <prefix>_LobbyCarWash or both
        // (GraffitiLobby.fbx, ThiefActs.fbx, RabbitActs.fbx, ChickenActs.fbx, EmberActs.fbx, RogueActs.fbx).
        internal static string PoliceActs(int i) => HasNineTails(i) || HasSkyfangWings(i) ? null : Stance(i) ?? SelectPair(i);
        // Clip prefix of the looks with a select pair (RogueShop.fbx, ChickenShop.fbx, KitsuneShop.fbx, SkyfangShop.fbx).
        static string SelectPair(int i) => i<0 || i>=All.Length ? null :
            All[i].id=="rogue" ? "Rogue" : All[i].id=="kitsune" ? "Kitsune" : All[i].id=="skyfang" ? "Skyfang" : All[i].id=="ember" ? "Ember" : All[i].id=="chicken" ? "Chicken" : null;
        // Looks with the Nine Tails rope-swing skill (SlowMoJumpingState.Kitsune.cs).
        internal static bool HasNineTails(int i) => i>=0 && i<All.Length && All[i].id=="kitsune";
        // Looks with the Tidal Swoop / Shark Breach wingsuit skill (SlowMoJumpingState.Skyfang.cs).
        internal static bool HasSkyfangWings(int i) => i>=0 && i<All.Length && All[i].id=="skyfang";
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
        // The Street Thief has a large head on a short neck: 1.44 against 1.31 of Graffiti Kid.
        internal static float MenuFit(GameObject model) => IsChicken(model) ? ChickenMenuFit : model && model.name.StartsWith("Thief_Visual") ? .91f : 1f;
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
        // Skyfang Striker: the fin on her helmet rises ~.08 m over the crown, same correction.
        internal const float SkyfangRideFit = 1.05f;
        internal static float RideFit(int i) =>
            All[i].id=="chicken" ? ChickenRideFit : All[i].id=="rabbit" ? RabbitRideFit :
            All[i].id=="rogue" ? RogueRideFit : All[i].id=="ember" ? EmberRideFit :
            All[i].id=="skyfang" ? SkyfangRideFit : 1f;

        internal static GameObject Prefab(int i) =>
            Resources.Load<GameObject>(All[i].id=="scout" ? "Characters/Thief_Visual" :
                All[i].id=="chicken" ? "Characters/Chicken_Visual" :
                All[i].id=="rabbit" ? "Characters/Rabbit_Visual" :
                All[i].id=="rogue" ? "Characters/Rogue_Visual" :
                All[i].id=="ember" ? "Characters/Ember_Visual" :
                All[i].id=="kitsune" ? "Characters/Kitsune_Visual" :
                All[i].id=="skyfang" ? "Characters/Skyfang_Visual" : "Characters/StreetDive");
    }
}
