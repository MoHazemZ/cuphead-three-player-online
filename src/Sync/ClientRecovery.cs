// C# 7.3, Cuphead.exe GOG 1.3.4 x64, BepInEx 5, Unity 2017.4.9f1.
using System.Collections.Generic;
using CupheadOnline.Net;
using UnityEngine;

namespace CupheadOnline.Sync
{
    public static partial class ClientMirror
    {
        private static bool waitingForScene;
        private static ushort loadingSerial;
        private static float retryAt,requestAt;
        private static int attempts,requests;
        private static readonly List<MirrorSprite> moving=new List<MirrorSprite>(12);
        private static void AwaitScene()
        {
            waitingForScene=true;loadPending=false;attempts=requests=0;
            targetScene=null;targetSerial=0;
            requestAt=Time.realtimeSinceStartup+5f;
        }
        private static void SceneWatch(Connection link)
        {
            float now=Time.realtimeSinceStartup;
            if((waitingForScene || Loading || previousView!=null) && now>=requestAt) {
                if(requests<4) {
                    link.SendReliable(MsgType.SceneRequest,new NetWriter(1));
                    requestAt=now+7f;requests++;
                } else if(waitingForScene || (!Loading && previousView!=null && !HasCamera())) {
                    // Loading can still refer to a scene from the lost connection.
                    // Only a new scene message confirms there is a current load.
                    // Pings alone do not mean the new scene can be rendered.
                    // Let the player retry instead of trapping them behind a still picture.
                    Session.Stop("The host scene did not arrive. Check the connection and reconnect.");
                    return;
                }
            }
            if(waitingForScene || !Loading || SceneLoader.CurrentlyLoading || AssetBundleLoader.loadCounter!=0 || now<retryAt)return;
            if(attempts>=3) {
                Session.Stop("Could not load the host scene. Check game and DLC versions, then reconnect.");
                return;
            }
            StartLoad();
        }
        private static void SendReady()
        {
            if(!Session.IsClient || Session.Connection==null || LoadedSerial==0 || LoadedSerial!=targetSerial)return;
            var ready=new NetWriter(2);ready.U16(LoadedSerial);Session.Connection.SendReliable(MsgType.SceneReady,ready);
        }
        private static void AdvancePlayers()
        {
            float now=Time.unscaledTime;
            for(int i=moving.Count-1;i>=0;i--) {
                var s=moving[i];
                if(s.Moving && s.Shown && s.Go!=null && s.Duration>0) {
                    float amount=UI.LocalSettings.SmoothFriends.Value && !UI.LocalSettings.PartyPaused?
                        (now-s.Begin)/s.Duration:1;
                    s.Go.transform.position=Vector3.Lerp(s.Start,s.Goal,amount);
                    if(amount<1)continue;
                }
                s.Moving=false;moving.RemoveAt(i);
            }
        }
        private static void Position(MirrorSprite s,Transform tr,SpriteState st,bool fresh)
        {
            Vector3 dest=new Vector3(st.X,st.Y,st.Z);
            // Skip timing work for the full scene and when smoothing is off.
            if(st.Owner<1 || st.Owner>3 || st.Owner==Session.NativeSlot || st.Presentation!=0 ||
                s.Sr==null || !UI.LocalSettings.SmoothFriends.Value) {
                s.Duration=s.LastMove=0;tr.position=dest;return;
            }
            float now=Time.unscaledTime,elapsed=now-s.LastMove;s.LastMove=now;
            // Only small changes to other players' bodies can ease. Shots,
            // ghosts, local aim, hazards and teleports stay exact.
            if(!fresh && !UI.LocalSettings.PartyPaused &&
                !Loading && previousView==null && elapsed>=0 && elapsed<.19f &&
                (elapsed>.024f || s.Moving || (Session.Connection!=null && Session.Connection.JitterMs>15)) &&
                (dest-tr.position).sqrMagnitude<72f*72f) {
                if(!s.Moving){moving.Add(s);s.Moving=true;}
                s.Start=tr.position;s.Goal=dest;s.Duration=Mathf.Clamp(elapsed*.74f,.014f,.044f);
                s.Begin=now-.25f*s.Duration;
            } else {s.Duration=0;tr.position=dest;}
        }
    }
}
