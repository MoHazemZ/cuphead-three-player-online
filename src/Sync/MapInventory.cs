// C# 7.3, Cuphead.exe GOG 1.3.4 x64, BepInEx 5 / Unity 2017.4.9f1
using System;
using CupheadOnline.Net;
using UnityEngine;

namespace CupheadOnline.Sync
{
    // Item IDs are the one-based indexes of the native Equip grids. Zero is an empty slot.
    internal sealed class MapInventory
    {
        internal const int Cookie = 19, Relic = 20;
        internal static readonly Weapon[] Weapons = {
            Weapon.level_weapon_peashot,Weapon.level_weapon_spreadshot,Weapon.level_weapon_homing,
            Weapon.level_weapon_bouncer,Weapon.level_weapon_charge,Weapon.level_weapon_boomerang,
            Weapon.level_weapon_crackshot,Weapon.level_weapon_wide_shot,Weapon.level_weapon_upshot
        };
        internal static readonly Super[] Supers = {Super.level_super_beam,Super.level_super_invincible,Super.level_super_ghost};
        internal static readonly Super[] Chalice = {Super.level_super_chalice_vert_beam,Super.level_super_chalice_shield,Super.level_super_chalice_iii};
        internal static readonly Charm[] Charms = {
            Charm.charm_health_up_1,Charm.charm_super_builder,Charm.charm_smoke_dash,
            Charm.charm_parry_plus,Charm.charm_health_up_2,Charm.charm_parry_attack,
            Charm.charm_chalice,Charm.charm_curse,Charm.charm_healer
        };
        // ShopScenePlayer prefab order measured in scene_shop and scene_shop_DLC.
        private static readonly int[][] Guns = {new[]{3,2,6,4,5,8,7,9},new[]{7,8,9,5,4,6,2,3}};
        private static readonly int[][] Trinkets = {new[]{13,15,16,14,18,17,21,20},new[]{21,20,17,18,14,16,15,13}};
        private static readonly int[] First = {1,1,10,13}, Count = {9,9,3,9};
        internal static readonly Levels[][] Islands = {
            new[]{Levels.Veggies,Levels.Slime,Levels.FlyingBlimp,Levels.Flower,Levels.Frogs,Levels.Platforming_Level_1_1,Levels.Platforming_Level_1_2},
            new[]{Levels.Baroness,Levels.Clown,Levels.FlyingGenie,Levels.Dragon,Levels.FlyingBird,Levels.Platforming_Level_2_1,Levels.Platforming_Level_2_2},
            new[]{Levels.Bee,Levels.Pirate,Levels.SallyStagePlay,Levels.Mouse,Levels.Robot,Levels.FlyingMermaid,Levels.Train,Levels.Platforming_Level_3_1,Levels.Platforming_Level_3_2},
            new[]{Levels.DicePalaceBooze,Levels.DicePalaceChips,Levels.DicePalaceCigar,Levels.DicePalaceDomino,Levels.DicePalaceEightBall,Levels.DicePalaceFlyingHorse,Levels.DicePalaceFlyingMemory,Levels.DicePalaceRabbit,Levels.DicePalaceRoulette,Levels.DicePalaceMain,Levels.Devil},
            new[]{Levels.OldMan,Levels.RumRunners,Levels.Airplane,Levels.SnowCult,Levels.FlyingCowboy,Levels.Saltbaker}
        };
        internal int Coins, RelicStage;
        internal uint Owned;
        internal bool Dlc, DlcMap;
        internal readonly int[] Slots = new int[4];
        internal readonly int[] Stock = new int[5];
        internal readonly byte[] Difficulty = new byte[40];
        internal readonly ushort[] Scores = new ushort[40];
        internal int StockCount;

        internal static int Start(int slot) {return First[slot];}
        internal int Length(int slot) {return Count[slot]-(!Dlc && slot!=2?3:0);}
        internal static bool Expansion(int id) {return id>=7 && id<=9 || id>=Cookie;}
        internal bool Has(int id) {return id>=1 && id<=21 && (Owned & (1u<<id))!=0;}
        internal static int Cost(int id) {
            if(id>=1 && id<=9)return WeaponProperties.GetValue(Weapons[id-1]);
            if(id>=13 && id<=21)return WeaponProperties.GetValue(Charms[id-13]);
            return 0;
        }
        private int Next(int[] order,ref int n) {
            while(n<order.Length) {
                int id=order[n++];
                if(!Has(id) && (Dlc || !Expansion(id)))return id;
            }
            return 0;
        }
        internal void Refill(bool dlcShop) {
            int index=dlcShop?1:0,g=0,c=0;
            StockCount=0;
            for(int i=0;i<5;i++) {
                int id=(i%2==0)?Next(Guns[index],ref g):Next(Trinkets[index],ref c);
                if(id>0)Stock[StockCount++]=id;
            }
        }
        internal void ReadHost(PlayerId player,bool dlcShop,bool includeScores) {
            var data=PlayerData.Data;
            var gear=data.Loadouts.GetPlayerLoadout(player);
            Coins=data.GetCurrency(player);
            Dlc=DLCManager.DLCEnabled();
            DlcMap=Dlc && data.GetMapData(Scenes.scene_map_world_DLC).sessionStarted;
            Owned=0;
            for(int id=1;id<=21;id++) {
                if(!Dlc && Expansion(id))continue;
                if(id<=9?data.IsUnlocked(player,Weapons[id-1]):id<=12?data.IsUnlocked(player,Supers[id-10]):data.IsUnlocked(player,Charms[id-13]))
                    Owned|=1u<<id;
            }
            RelicStage=!Has(Relic)?0:CharmCurse.CalculateLevel(player)+1;
            Slots[0]=Array.IndexOf(Weapons,gear.primaryWeapon)+1;
            Slots[1]=Array.IndexOf(Weapons,gear.secondaryWeapon)+1;
            int super=Array.IndexOf(Supers,gear.super),charm=Array.IndexOf(Charms,gear.charm);
            if(super<0)super=Array.IndexOf(Chalice,gear.super);
            Slots[2]=super<0?0:10+super;
            Slots[3]=charm<0?0:13+charm;
            Refill(dlcShop);
            if(!includeScores)return;
            int k=0;
            foreach(var island in Islands)foreach(var level in island) {
                if(k>=34 && !DlcMap){Scores[k++]=0;continue;}
                var record=data.GetLevelData(level);
                int seconds=record.completed && record.bestTime<4095?Mathf.Max(0,(int)record.bestTime):0;
                Difficulty[k]=(byte)record.difficultyBeaten;
                Scores[k++]=(ushort)(record.completed?((seconds<<4)+Mathf.Clamp((int)record.grade+2,2,15)):record.played?1:0);
            }
        }
        internal void Write(NetWriter w) {
            w.I32(Coins);w.U32(Owned);w.U8((byte)RelicStage);w.Bool(Dlc);w.Bool(DlcMap);
            foreach(int slot in Slots)w.U8((byte)slot);
            foreach(ushort score in Scores)w.U16(score);
            foreach(byte mode in Difficulty)w.U8(mode);
        }
        internal const int WireSize=135;
        internal bool Read(NetReader r,bool dlcShop) {
            Coins=r.I32();Owned=r.U32();RelicStage=r.U8();Dlc=r.Bool();DlcMap=r.Bool();
            for(int i=0;i<4;i++) {
                Slots[i]=r.U8();
                if(Slots[i]!=0 && (Slots[i]<First[i] || Slots[i]>=First[i]+Count[i]))return false;
            }
            for(int i=0;i<Scores.Length;i++)Scores[i]=r.U16();
            for(int i=0;i<Difficulty.Length;i++)Difficulty[i]=r.U8();
            Refill(dlcShop);
            return true;
        }
        internal bool Purchase(PlayerId player,int id) {
            if(Array.IndexOf(Stock,id,0,StockCount)<0 || Has(id) || Cost(id)<=0 || Cost(id)>Coins)return false;
            var data=PlayerData.Data;
            if(!(id<=9?data.Buy(player,Weapons[id-1]):data.Buy(player,Charms[id-13])))return false;
            Owned|=1u<<id;
            if(!data.hasMadeFirstPurchase){data.shouldShowShopkeepTooltip=true;data.hasMadeFirstPurchase=true;}
            PlayerData.SaveCurrentFile();
            foreach(var row in new[]{Guns[0],Trinkets[0]})foreach(int item in row)
                if(!Expansion(item) && !Has(item))return true;
            try {OnlineManager.Instance.Interface.UnlockAchievement(player,"BoughtAllItems");}
            catch(Exception ex){Plugin.Log.LogWarning("Shop achievement unavailable: "+ex.Message);}
            return true;
        }
        internal bool Equip(PlayerId player,int slot,int id) {
            if(slot<0 || slot>3 || (id==0 && slot==0))return false;
            if(id!=0 && (!Has(id) || id<First[slot] || id>=First[slot]+Length(slot)))return false;
            if(id==Slots[slot])return true;
            var gear=PlayerData.Data.Loadouts.GetPlayerLoadout(player);
            if(slot==0) {
                if(Slots[1]==id)gear.secondaryWeapon=gear.primaryWeapon;
                gear.primaryWeapon=Weapons[id-1];
            } else if(slot==1) {
                if(id!=0 && Slots[0]==id) {
                    if(Slots[1]==0)return false;
                    gear.primaryWeapon=gear.secondaryWeapon;
                }
                gear.secondaryWeapon=id==0?Weapon.None:Weapons[id-1];
                if(id!=0) {
                    if(!gear.HasEquippedSecondaryRegularWeapon)gear.MustNotifySwitchRegularWeapon=true;
                    gear.HasEquippedSecondaryRegularWeapon=true;
                } else if(gear.MustNotifySwitchRegularWeapon) {
                    gear.HasEquippedSecondaryRegularWeapon=false;gear.MustNotifySwitchRegularWeapon=false;
                }
            } else if(slot==2)gear.super=id==0?Super.None:Supers[id-10];
            else {
                if(gear.charm==Charm.charm_chalice && id!=Cookie)PlayerManager.OnChaliceCharmUnequipped(player);
                gear.charm=id==0?Charm.None:Charms[id-13];
            }
            PlayerData.SaveCurrentFile();
            return true;
        }
    }
}
