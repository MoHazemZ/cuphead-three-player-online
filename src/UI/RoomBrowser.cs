// C# 7.3, Cuphead GOG 1.3.4 x64, BepInEx 5 / Unity 2017.4.9.
using System;
using CupheadOnline.Net;
using UnityEngine;

namespace CupheadOnline.UI
{
    internal static class RoomBrowser
    {
        private static RoomDiscovery service;
        private static bool searching,hosting;
        private static float started,nextPoll;
        private static string failure;
        private static int basePort;
        internal static string HostStatus
        {
            get {
                if(RoomAccess.Locked)return "ROOM LOCKED";
                if(!Plugin.ListRoom.Value)return "DIRECT IP ONLY";
                if(failure!=null)return failure;
                return hosting && service!=null?"ROOM "+service.Code+(service.HasRadmin?" - LAN / RADMIN":" - LAN"):"";
            }
        }
        internal static int Count { get {return searching && service!=null?service.Rooms.Count:0;} }
        internal static RoomDiscovery.Room At(int index) {return index>=0 && index<Count?service.Rooms[index]:null;}
        internal static string Status
        {
            get {
                if(failure!=null)return failure;
                if(Count>0)return Count+" ROOM"+(Count==1?"":"S")+" FOUND";
                if(Time.realtimeSinceStartup-started>4.5f)return "NO ROOMS YET - TRY DIRECT IP";
                return service!=null && service.HasRadmin?"SEARCHING LAN / RADMIN...":"SEARCHING LAN...";
            }
        }
        internal static void Stop()
        {
            if(service!=null)service.Dispose();
            service=null;searching=hosting=false;failure=null;nextPoll=0;basePort=0;
        }
        private static void Start(bool host,int port)
        {
            Stop();
            started=Time.realtimeSinceStartup;hosting=host;searching=!host;basePort=port;
            try {service=new RoomDiscovery(host);}
            catch(Exception e){Fail(e);}
        }
        private static void Fail(Exception e)
        {
            if(service!=null)service.Dispose();
            service=null;
            failure="SEARCH UNAVAILABLE - USE IP";
            Plugin.Log.LogWarning("LAN / Radmin discovery unavailable: "+e.Message);
        }
        internal static void Search() {if(Session.Role==Role.None)Start(false,0);}
        internal static void EndSearch() {if(searching)Stop();}
        internal static void Tick()
        {
            var listener=Session.Role==Role.Host && !RoomAccess.Locked && Plugin.ListRoom.Value && Session.Connection!=null?
                Session.GuestLink(2).Transport as UdpTransport:null;
            if(listener!=null) {
                if(!hosting || listener.LocalPort!=basePort)Start(true,listener.LocalPort);
            } else if(hosting || (searching && (Session.Role!=Role.None || (!NativeOnlineMenu.Browsing && !Overlay.Visible))))Stop();
            if(service==null)return;
            float now=Time.realtimeSinceStartup;
            if(now<nextPoll)return;
            nextPoll=now+.08f;
            int seats=(Session.GuestConnected(2) || Session.Reserved(2)?0:1) |
                (Session.ThirdMode && !Session.GuestConnected(3) && !Session.Reserved(3)?2:0);
            try {service.Tick(now,basePort,Session.ThirdMode,seats);}
            catch(Exception e){Fail(e);}
        }
        internal static void ToggleListing()
        {
            if(RoomAccess.Locked){GUILayout.Label("Room locked. Hidden from LAN / Radmin search.");return;}
            bool list=GUILayout.Toggle(Plugin.ListRoom.Value,"List IP game on LAN / Radmin");
            if(list!=Plugin.ListRoom.Value)Plugin.ListRoom.Value=list;
        }
        internal static void Join(RoomDiscovery.Room room,int slot)
        {
            if(room==null || service==null || !service.Rooms.Contains(room) || Time.realtimeSinceStartup-room.Seen>4.5f ||
                (room.Seats&(slot==2?1:2))==0)throw new InvalidOperationException("Seat unavailable. Refresh the list.");
            Overlay.JoinEndpoint(room.Endpoint.ToString(),slot);
            EndSearch();
        }
        private static void TryJoin(RoomDiscovery.Room room,int slot)
        {
            try {Join(room,slot);Overlay.Visible=false;}
            catch(Exception ex){failure="CANNOT JOIN - TRY DIRECT IP";Plugin.Log.LogWarning(ex.Message);}
        }
        internal static void DrawSearch()
        {
            GUILayout.BeginHorizontal();
            if(GUILayout.Button(searching?"Refresh sessions":"Find sessions - LAN / Radmin"))Search();
            if(searching && GUILayout.Button("Stop search",GUILayout.Width(110)))EndSearch();
            GUILayout.EndHorizontal();
            if(!searching)return;
            GUILayout.Label(Status);
            for(int i=0;i<Count;i++) {
                var room=At(i);
                GUILayout.BeginHorizontal();
                GUILayout.Label(room.Network+"   "+room.Code+"   "+room.Endpoint);
                if(room.Seats==0)GUILayout.Label("Full");
                if((room.Seats&1)!=0 && GUILayout.Button("Join P2",GUILayout.Width(80)))TryJoin(room,2);
                if((room.Seats&2)!=0 && GUILayout.Button("Join P3",GUILayout.Width(80)))TryJoin(room,3);
                GUILayout.EndHorizontal();
            }
        }
    }
}
