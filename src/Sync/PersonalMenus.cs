// C# 7.3, Cuphead.exe GOG 1.3.4 x64, BepInEx 5 / Unity 2017.4.9f1
using System;
using CupheadOnline.Net;
using CupheadOnline.UI;
using HarmonyLib;
using UnityEngine;

namespace CupheadOnline.Sync
{
    // Only the host opens a shop, from the player's actual map interaction.
    // The guest owns its cursor. No selection, artwork or item text goes to the other guest.
    internal static class PersonalMenus
    {
        internal enum Page : byte { Map, Equip, Shop, DlcShop }
        internal enum Result : byte { Open, Applied, Bought, Invalid, Paused, Closed }
        private sealed class Visit
        {
            internal Page Kind;
            internal uint Token;
            internal readonly MapInventory Data=new MapInventory();
            internal int Release;
        }
        private static readonly Visit[] visits={new Visit(),new Visit(),new Visit()};
        private static readonly int[] loaded={-1,-1,-1};
        internal static void Ready(int seat,ushort serial) {
            if(serial!=HostSync.CurrentSerial)return;
            loaded[seat-1]=serial;
            lastSent=255;
        }
        private static bool Arrived(int seat){return seat==1 || loaded[seat-1]==HostSync.CurrentSerial;}
        private static readonly VirtualPad empty=new VirtualPad();
        private static byte presence,lastSent=255;
        private static uint counter;
        private static int mapHandle=-1;
        private static ushort guestScene;
        private static float lastRefresh;
        internal static int Seat {get {return Session.Role==Role.Client?Session.NativeSlot:1;}}
        internal static bool LocalOpen {get {return PersonalCard.Kind!=Page.Map;}}
        internal static bool OwnsBack {get {return LocalOpen && !LocalSettings.OtherPause;}}
        internal static bool IsMap {get {return Session.Role!=Role.None && !ClientMirror.Loading && !SceneLoader.CurrentlyLoading &&
            NativeMenus.DisplayScene.StartsWith("scene_map",StringComparison.Ordinal);}}
        internal static Page Activity(int seat) {return (Page)((presence>>((seat-1)*2))&3);}
        private static bool Joined(int seat) {return seat==1 || seat==2 && Session.SecondConnected || seat==3 && Session.ThirdConnected;}
        internal static bool Block(int index) {
            if(Session.Role!=Role.Host || index<0 || index>=3)return false;
            Visit visit=visits[index];
            return visit.Kind!=Page.Map || (visit.Release>0 && Time.frameCount<=visit.Release);
        }
        internal static VirtualPad EmptyPad {get {return empty;}}
        internal static void Reset() {
            foreach(var v in visits){v.Kind=Page.Map;v.Release=0;v.Token=0;}
            presence=0;lastSent=255;mapHandle=-1;guestScene=0;PersonalCard.Clear();
        }
        internal static void ResetSeat(int seat) {
            loaded[seat-1]=-1;
            Visit v=visits[seat-1];v.Kind=Page.Map;v.Token=0;v.Release=0;lastSent=255;
        }
        private static void Publish() {
            presence=(byte)((int)visits[0].Kind | ((int)visits[1].Kind<<2) | ((int)visits[2].Kind<<4));
            if(lastSent==presence && (presence==0 || Time.unscaledTime-lastRefresh<2f))return;
            var link=Session.BroadcastConnection;
            if(link==null)return;
            var w=new NetWriter(3);w.U16(HostSync.CurrentSerial);w.U8(presence);
            link.SendReliable(MsgType.MapActivity,w);lastSent=presence;lastRefresh=Time.unscaledTime;
        }
        internal static void ReceiveActivity(NetReader r) {
            if(r.Remaining!=3 || r.U16()!=ClientMirror.LoadedSerial || !IsMap)return;
            guestScene=ClientMirror.LoadedSerial;presence=r.U8();
        }
        private static bool HostMap {
            get {return Session.Role==Role.Host && Map.Current!=null && IsMap;}
        }
        internal static void Tick() {
            if(Session.Role==Role.Client) {
                if(!IsMap || guestScene!=ClientMirror.LoadedSerial){presence=0;PersonalCard.Clear();guestScene=ClientMirror.LoadedSerial;}
                if(IsMap)PersonalCard.Tick();
                return;
            }
            if(!HostMap){if(mapHandle!=-1 || LocalOpen || presence!=0)Reset();return;}
            int handle=Map.Current.GetInstanceID();
            if(mapHandle!=handle){Reset();mapHandle=handle;}
            bool available=NativeMenus.CanOpenLocalPause && PauseManager.state==PauseManager.State.Unpaused && Rewired.ReInput.isReady;
            for(int i=0;i<3;i++) {
                Visit v=visits[i];
                if(!Joined(i+1)){if(v.Kind!=Page.Map)ResetSeat(i+1);continue;}
                if(v.Kind!=Page.Map)continue;
                if(!available || !Arrived(i+1) || Block(i) || (i==0 && !LocalSettings.CanUseMenu))continue;
                var pad=Rewired.ReInput.players.GetPlayer(i);
                if(pad!=null && pad.GetButtonDown((int)CupheadButton.EquipMenu))Open(i+1,Page.Equip);
            }
            Publish();
            PersonalCard.Tick();
        }
        [HarmonyPatch(typeof(MapShopLoader),"Activate",new[]{typeof(MapPlayerController)})]
        private static class OpenAtShop
        {
            private static readonly System.Reflection.FieldInfo dlc=AccessTools.Field(typeof(MapShopLoader),"isDLCShop");
            private static bool Prefix(MapShopLoader __instance,MapPlayerController __0) {
                if(Session.Role==Role.None)return true;
                if(!HostMap || Map.Current.GetInstanceID()!=mapHandle || __0==null || PauseManager.state!=PauseManager.State.Unpaused || !NativeMenus.CanOpenLocalPause)return false;
                int owner=(int)__0.id;
                Page page=(bool)dlc.GetValue(__instance)?Page.DlcShop:Page.Shop;
                if(owner>=0 && owner<3 && Joined(owner+1) && !Block(owner))Open(owner+1,page);
                // The stock interaction loop stops after the first press. Accept same-frame
                // visitors too, but only if the game's own distance check passes for them.
                for(int i=0;i<3;i++) {
                    if(i==owner || !Joined(i+1) || Block(i))continue;
                    var pad=Rewired.ReInput.players.GetPlayer(i);
                    if(pad!=null && pad.GetButtonDown((int)CupheadButton.Accept) && __instance.PlayerWithinDistance(i))Open(i+1,page);
                }
                return false;
            }
        }
        private static void Open(int seat,Page kind) {
            if(!Arrived(seat))return;
            Visit v=visits[seat-1];
            if(v.Kind!=Page.Map)return;
            if(kind==Page.Equip)PlayerData.Data.ResetHasNewPurchase((PlayerId)(seat-1));
            v.Data.ReadHost((PlayerId)(seat-1),kind==Page.DlcShop,kind==Page.Equip);
            v.Kind=kind;
            Respond(seat,v,Result.Open);
            Publish();
        }
        private static void Respond(int seat,Visit v,Result result) {
            v.Token=++counter;
            if(seat==1){PersonalCard.Show(v.Kind,v.Token,v.Data,result);return;}
            var connection=seat==2?Session.Connection:Session.ThirdConnection;
            if(connection==null || !Joined(seat))return;
            var w=new NetWriter(8+MapInventory.WireSize);w.U16(HostSync.CurrentSerial);w.U8((byte)v.Kind);w.U32(v.Token);w.U8((byte)result);
            if(v.Kind!=Page.Map)v.Data.Write(w);
            connection.SendReliable(MsgType.PersonalCard,w);
        }
        internal static void ReceiveCard(NetReader r) {
            if(r.Remaining<8 || r.U16()!=ClientMirror.LoadedSerial || !IsMap)return;
            Page page=(Page)r.U8();uint token=r.U32();Result result=(Result)r.U8();
            if((int)page>3 || (int)result>(int)Result.Closed)return;
            var data=new MapInventory();
            if(page!=Page.Map && (r.Remaining!=MapInventory.WireSize || !data.Read(r,page==Page.DlcShop)))return;
            if(r.Remaining!=0)return;
            guestScene=ClientMirror.LoadedSerial;
            PersonalCard.Show(page,token,data,result);
        }
        internal static void Submit(uint token,int slot,int id) {
            if(Session.Role==Role.Host){Apply(1,token,slot,id);return;}
            if(!Session.IsClient || Session.Connection==null)return;
            var w=new NetWriter(6);w.U32(token);w.U8((byte)slot);w.U8((byte)id);
            Session.Connection.SendReliable(MsgType.CardAction,w);
        }
        internal static void ReceiveAction(int seat,NetReader r) {
            if(r.Remaining==6 && seat>=2 && seat<=3)Apply(seat,r.U32(),r.U8(),r.U8());
        }
        // The transport seat, not a player number from the payload, owns
        // every change. Each response invalidates the previous request including retries.
        private static void Apply(int seat,uint token,int slot,int id) {
            Visit v=visits[seat-1];
            if(!HostMap || !Joined(seat) || v.Kind==Page.Map || token!=v.Token || mapHandle!=Map.Current.GetInstanceID())return;
            if(slot==255) {
                v.Kind=Page.Map;v.Release=Time.frameCount+2;
                if(seat==2)RemoteInput.Remote.SyncPresses();
                if(seat==3)RemoteInput.RemoteThree.SyncPresses();
                Respond(seat,v,Result.Closed);Publish();return;
            }
            if(PauseManager.state!=PauseManager.State.Unpaused){Respond(seat,v,Result.Paused);return;}
            var player=(PlayerId)(seat-1);
            bool shop=v.Kind!=Page.Equip,dlc=v.Kind==Page.DlcShop;
            v.Data.ReadHost(player,dlc,false);
            bool ok=shop ? slot==4 && v.Data.Purchase(player,id) : v.Data.Equip(player,slot,id);
            v.Data.ReadHost(player,dlc,false);
            Respond(seat,v,!ok?Result.Invalid:shop?Result.Bought:Result.Applied);
        }
    }
}
