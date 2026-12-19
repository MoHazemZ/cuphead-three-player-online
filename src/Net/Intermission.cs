// C# 7.3, Cuphead.exe GOG 1.3.4 x64, BepInEx 5, Unity 2017.4.9f1.
using System;

namespace CupheadOnline.Net
{
    // One authoritative clock. Menus, link loss, and countdown have independent
    // lifetimes. A late SceneReady must never dismiss a player's pause menu.
    internal static class Intermission
    {
        internal const float Countdown=3f, SilenceLimit=2.5f;
        private static readonly float[] loadDeadline=new float[4];
        private static readonly Connection[] recipients=new Connection[4];
        private static int reserved,loading,retained,ignored,problems;
        private static bool battle,wasPaused;
        private static float resumeAt;
        private static ushort serial;
        private static int lastState=-1;
        internal static bool Protect,Count;
        internal static int Missing {get;private set;}
        internal static bool Counting {get;private set;}
        internal static bool Holding {get {return Missing!=0 || Counting;}}
        internal static float Remaining(float now){return Math.Max(0,resumeAt-now);}
        internal static void Reset()
        {
            serial=0;lastState=-1;Missing=reserved=loading=retained=ignored=problems=0;
            wasPaused=Counting=battle=false;resumeAt=0;
            Array.Clear(recipients,0,recipients.Length);
            Array.Clear(loadDeadline,0,loadDeadline.Length);
        }
        internal static bool Lost(int slot,bool unexpected)
        {
            int bit=1<<(slot-1);
            Forget(slot);
            if(unexpected)reserved|=bit;
            if(!unexpected || !Protect || !battle || (ignored&bit)!=0)return false;
            retained|=bit;Missing|=bit;
            return true;
        }
        internal static bool Forget(int slot)
        {
            int bit=1<<(slot-1);
            bool kept=(retained&bit)!=0;
            retained&=~bit;reserved&=~bit;loading&=~bit;Missing&=~bit;
            recipients[slot]=null;
            return kept;
        }
        internal static void Joined(int slot,bool returning,float now)
        {
            int bit=1<<(slot-1);
            Forget(slot);
            if(returning && Protect && battle && (ignored&bit)==0) {
                // Bound the wait even when the returning client cannot open a scene.
                loading|=bit;loadDeadline[slot]=now+18f;
            }
        }
        internal static void Ready(int slot,ushort scene)
        {
            if(serial==scene && scene!=0)loading&=~(1<<(slot-1));
        }
        internal static void ContinueWithoutGuest(){ignored|=problems;loading=0;}
        internal static bool Step(float now,int menus,bool live,ushort current,int silent)
        {
            if(!live || current!=serial) {
                wasPaused=Counting=false;resumeAt=0;loading=0;
                serial=current;
            }
            battle=live;
            for(int i=2;i<4;i++)if(now>=loadDeadline[i])loading&=~(1<<(i-1));
            problems=(silent|reserved|loading)&6;
            ignored&=problems;
            Missing=live && Protect?problems&~ignored:0;
            bool paused=menus!=0 || Missing!=0;
            if(!live || !Count || paused) {Counting=false;resumeAt=0;}
            else if(wasPaused){Counting=true;resumeAt=now+Countdown;}
            else if(Counting && now>=resumeAt){Counting=false;resumeAt=0;}
            wasPaused=paused && live;
            return paused || Counting;
        }
        internal static void Tick(float now,int menus,bool live,ushort scene)
        {
            int silent=(Session.SecondConnected && Session.Connection.Silence>SilenceLimit?2:0) |
                (Session.ThirdConnected && Session.ThirdConnection.Silence>SilenceLimit?4:0);
            Step(now,menus,live,scene,silent);
            // Host can continue early. Only release controllers actually retained
            // across a timeout. A returning guest always keeps the same controller.
            for(int i=2;i<=3;i++) {
                int bit=1<<(i-1);
                if((retained&bit)!=0 && (Missing&bit)==0) {
                    retained&=~bit;
                    if(i==2)Sync.HostSync.OnSecondDisconnected();else Sync.HostSync.OnThirdDisconnected();
                }
            }
            int state=Missing|(Counting?(8+(int)Math.Ceiling(Remaining(now))):0);
            for(int i=2;i<=3;i++) {
                Connection link=i==2?(Session.SecondConnected?Session.Connection:null):(Session.ThirdConnected?Session.ThirdConnection:null);
                if(link!=null && (state!=lastState || recipients[i]!=link)) {
                    var w=new NetWriter(5);w.U16(serial);w.U8((byte)Missing);
                    w.U16((ushort)(Counting?Math.Max(1,Math.Min(3000,(int)Math.Ceiling(Remaining(now)*1000))):0));
                    link.SendReliable(MsgType.Intermission,w);
                }
                recipients[i]=link;
            }
            lastState=state;
        }
        internal static void Receive(NetReader r,float now,double rtt)
        {
            if(r.Remaining!=5)return;
            ushort scene=r.U16();int miss=r.U8(),ms=r.U16();
            if((miss&~6)!=0 || ms>3000 || (ms>0 && miss!=0))return;
            serial=scene;Missing=miss;Counting=ms!=0;
            // The reliable host release remains authoritative at zero.
            resumeAt=Counting?now+Math.Max(0,ms*.001f-(float)Math.Min(.35,rtt*.5)):0;
        }
    }
}
