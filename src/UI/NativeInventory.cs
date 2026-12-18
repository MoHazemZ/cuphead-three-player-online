// C# 7.3, Cuphead.exe GOG 1.3.4 x64, BepInEx 5 / Unity 2017.4.9f1
using System;
using CupheadOnline.Net;
using CupheadOnline.Sync;
using HarmonyLib;
using Loadout = PlayerData.PlayerLoadouts.PlayerLoadout;

namespace CupheadOnline.UI
{
    // Only native display calls inside the scope read the visiting player's snapshot.
    // Never swap PlayerData.Data, even for one frame. The host always uses its real save.
    internal static class NativeInventory
    {
        [ThreadStatic] private static MapInventory view;
        internal static bool Active {get {return view!=null;}}
        internal struct Scope : IDisposable
        {
            private readonly MapInventory before;
            internal Scope(MapInventory data) {before=view;if(Session.Role==Role.Client)view=data;}
            public void Dispose(){view=before;}
        }
        [HarmonyPatch(typeof(PlayerData.PlayerLoadouts),"GetPlayerLoadout")]
        private static class Gear
        {
            private static bool Prefix(ref Loadout __result) {
                if(view==null)return true;
                var s=view.Slots;
                __result=new Loadout {
                    primaryWeapon=s[0]==0?Weapon.None:MapInventory.Weapons[s[0]-1],
                    secondaryWeapon=s[1]==0?Weapon.None:MapInventory.Weapons[s[1]-1],
                    super=s[2]==0?Super.None:MapInventory.Supers[s[2]-10],
                    charm=s[3]==0?Charm.None:MapInventory.Charms[s[3]-13]
                };
                return false;
            }
        }
        private static bool Owned<T>(T[] values,T item,int start,ref bool result) {
            int i=Array.IndexOf(values,item);
            result=i>=0 && view.Has(start+i);return false;
        }
        [HarmonyPatch(typeof(PlayerData),"IsUnlocked",new[]{typeof(PlayerId),typeof(Weapon)})]
        private static class Guns {
            private static bool Prefix(Weapon __1,ref bool __result){return view==null || Owned(MapInventory.Weapons,__1,1,ref __result);}
        }
        [HarmonyPatch(typeof(PlayerData),"IsUnlocked",new[]{typeof(PlayerId),typeof(Charm)})]
        private static class Charms {
            private static bool Prefix(Charm __1,ref bool __result){return view==null || Owned(MapInventory.Charms,__1,13,ref __result);}
        }
        [HarmonyPatch(typeof(PlayerData),"IsUnlocked",new[]{typeof(PlayerId),typeof(Super)})]
        private static class Supers {
            private static bool Prefix(Super __1,ref bool __result){return view==null || Owned(MapInventory.Supers,__1,10,ref __result);}
        }
        [HarmonyPatch(typeof(CharmCurse),"CalculateLevel")]
        private static class Relic {
            private static bool Prefix(ref int __result) {
                if(view==null)return true;
                __result=view.RelicStage-1;return false;
            }
        }
        [HarmonyPatch(typeof(PlayerData),"GetMapData",new[]{typeof(Scenes)})]
        private static class Island {
            private static bool Prefix(Scenes __0,ref PlayerData.MapData __result) {
                if(view==null || __0!=Scenes.scene_map_world_DLC)return true;
                __result=new PlayerData.MapData{sessionStarted=view.DlcMap};return false;
            }
        }
        [HarmonyPatch(typeof(PlayerData),"GetLevelData",new[]{typeof(Levels)})]
        private static class Scores {
            private static bool Prefix(Levels __0,ref PlayerData.PlayerLevelDataObject __result) {
                if(view==null)return true;
                int i=0;
                foreach(var group in MapInventory.Islands)foreach(var level in group) {
                    int record=view.Scores[i++];
                    if(level!=__0)continue;
                    __result=new PlayerData.PlayerLevelDataObject(level) {
                        played=record!=0,completed=(record&15)>=2,
                        grade=(LevelScoringData.Grade)Math.Max(0,(record&15)-2),
                        bestTime=record>>4,difficultyBeaten=(Level.Mode)view.Difficulty[i-1]
                    };
                    return false;
                }
                return true;
            }
        }
    }
}
