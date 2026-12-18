// C# 7.3, Cuphead.exe GOG 1.3.4 x64, BepInEx 5, Unity 2017.4.9f1.
using System;
using BepInEx.Configuration;
using CupheadOnline.Net;
using UnityEngine;

namespace CupheadOnline.UI
{
    internal static class QuickReconnect
    {
        private static ConfigEntry<string> last;
        private static Connection observed;
        private static int seat;
        internal static void Bind(ConfigFile config)
        {
            last=config.Bind("Network","LastJoinedRoom","","Last successful UDP seat and endpoint. Used only for manual quick reconnect.");
        }
        internal static void Track()
        {
            if(!Session.IsClient){observed=null;return;}
            if(observed==Session.Connection && seat==Session.ClientSlot)return;
            observed=Session.Connection;seat=Session.ClientSlot;
            var link=observed.Transport as UdpTransport;
            if(link==null || !link.HasPeer)return;
            // Keep the exact port that succeeded. P3 endpoints already include the extra port.
            last.Value=seat+"/"+link.PeerDescription;
        }
        internal static bool Available {get {return Session.Role==Role.None && last!=null &&
            (last.Value.StartsWith("2/",StringComparison.Ordinal) || last.Value.StartsWith("3/",StringComparison.Ordinal));}}
        internal static string Label {get {return "RECONNECT AS P"+last.Value[0];}}
        internal static void Join()
        {
            if(!Available)return;
            int slot=last.Value[0]-'0';
            Overlay.JoinEndpoint((slot==3?"p3://":"")+last.Value.Substring(2),slot);
        }
        internal static void Draw()
        {
            if(!Available)return;
            GUILayout.BeginHorizontal();
            if(GUILayout.Button(Label))Overlay.Guard(Join);
            if(GUILayout.Button("Clear shortcut",GUILayout.Width(160)))last.Value="";
            GUILayout.EndHorizontal();
        }
    }
}
