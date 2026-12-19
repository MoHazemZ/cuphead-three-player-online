// C# 7.3, Cuphead.exe GOG 1.3.4 x64, BepInEx 5, Unity 2017.4.9f1.
using System;
using CupheadOnline.Net;
using CupheadOnline.Sync;
using HarmonyLib;
using UnityEngine;

namespace CupheadOnline.UI
{
    // The game tallies damage, parries, rescues and KOs on the host. Capture accuracy
    // separately and distribute one summary per win scene, including to reconnects.
    internal static class TeamResults
    {
        private static readonly int[] fired=new int[3],hits=new int[3];
        private static readonly string[] headers={"PLAYER","DAMAGE","BOSS %","ACCURACY","PARRIES","REVIVES","DEATHS"};
        private static readonly double[] boss=new double[3];
        [ThreadStatic] private static DamageDealer source;
        private static readonly string[,] rows=new string[3,7];
        private static readonly float[] columns={0,.21f,.344f,.46f,.616f,.744f,.872f,1};
        private static int count;
        private static ushort scene;
        private static Connection a,b;
        private static bool tracking;
        private static GUIStyle style;
        private static readonly DamageDealer.OnDealDamageHandler onHit=Hit;

        internal static void Reset()
        {
            count=0;scene=0;a=b=null;tracking=false;
            Array.Clear(fired,0,3);Array.Clear(hits,0,3);Array.Clear(boss,0,3);
        }
        [HarmonyPatch(typeof(Cuphead8LevelStats),"BeginLevel")]
        private static class StartLevel
        {
            private static void Postfix(){Reset();tracking=Session.Role==Role.Host;}
        }
        [HarmonyPatch(typeof(Cuphead8LevelStats),"CompleteLevel")]
        private static class EndLevel
        {
            private static void Postfix(){tracking=false;scene=0;}
        }
        // Tag the active damage call rather than crediting the last player to
        // fire. Only the boss timeline consumes boss HP. Adds contribute to the
        // existing damage counter but never inflate this percentage.
        [HarmonyPatch(typeof(DamageDealer),"DealDamage")]
        private static class DealerScope
        {
            private static void Prefix(DamageDealer __instance,out DamageDealer __state)
            {
                __state=source;source=tracking?__instance:null;
            }
            private static void Finalizer(DamageDealer __state){source=__state;}
        }
        [HarmonyPatch(typeof(Level.Timeline),"DealDamage")]
        private static class TimelineDamage
        {
            private static void Prefix(Level.Timeline __instance,float damage)
            {
                if(!tracking || source==null || !(damage>0) || !(__instance.health>0))return;
                int i=(int)source.PlayerId;
                var level=Level.Current;
                if(i<0 || i>=3 || level==null || level.timeline!=__instance ||
                    level.LevelType!=Level.Type.Battle || !BossScaling.IsBoss(level.CurrentLevel))return;
                float delta=Mathf.Min(damage,__instance.health-__instance.damage);
                if(delta>0 && !float.IsInfinity(delta))boss[i]+=delta;
            }
        }
        private static int Share(int slot)
        {
            double total=boss[0]+boss[1]+boss[2];
            if(total<=0)return 65535;
            // Largest remainders make the three displayed numbers total exactly 100.
            int points=100,rank=0;
            double own=boss[slot]*100/total;
            for(int i=0;i<3;i++) {
                double raw=boss[i]*100/total;
                points-=(int)raw;
                if(raw%1>own%1 || (raw%1==own%1 && i<slot))rank++;
            }
            return (int)own+(rank<points?1:0);
        }
        [HarmonyPatch(typeof(AbstractProjectile),"Start")]
        private static class Shot
        {
            private static void Postfix(AbstractProjectile __instance,DamageDealer ___damageDealer)
            {
                if(!tracking || Session.Role!=Role.Host || ___damageDealer==null)return;
                int i=(int)__instance.PlayerId;
                if(i<0 || i>2 || !__instance.GetDamagesType(DamageReceiver.Type.Enemy))return;
                fired[i]++;
                ___damageDealer.OnDealDamage+=onHit;
            }
        }
        private static void Hit(float damage,DamageReceiver target,DamageDealer dealer)
        {
            if(damage<=0 || target==null || target.type!=DamageReceiver.Type.Enemy)return;
            // A piercing or bouncing shot can damage several targets. Count just its first hit.
            dealer.OnDealDamage-=onHit;
            int i=(int)dealer.PlayerId;
            if(tracking && i>=0 && i<3 && hits[i]<fired[i])hits[i]++;
        }
        [HarmonyPatch(typeof(WinScreen),"OnGUI")]
        private static class NativeLeaderboard
        {
            private static bool Prefix(){return Session.Role==Role.None;}
        }
        private static void Row(int n,int seat,int pick,int damage,int shots,int landed,int parries,int revives,int deaths,int share)
        {
            rows[n,0]="P"+seat+(pick<3?"   "+CharacterSelection.DisplayName(pick).ToUpperInvariant():"");
            rows[n,1]=damage.ToString();
            rows[n,2]=share==65535?"—":share+"%";
            rows[n,3]=shots==0?"—":Mathf.RoundToInt(landed*100f/shots)+"%";
            rows[n,4]=parries.ToString();rows[n,5]=revives.ToString();rows[n,6]=deaths.ToString();
        }
        internal static void Send(Connection link,ushort serial,string name)
        {
            if(name!="scene_win" || Cuphead8LevelStats.ResultCount==0 || serial==0)return;
            if(scene==serial && a==Session.Connection && b==Session.ThirdConnection)return;
            var w=new NetWriter(88);
            w.U16(serial);count=0;
            // Sort by displayed player number rather than the game's damage ranking.
            for(int seat=1;seat<=3;seat++) {
                int native=Session.Number(seat),i=native-1;
                if(seat>1 && !Session.GuestConnected(seat))continue;
                for(int rank=0;rank<Cuphead8LevelStats.ResultCount;rank++) {
                    var entry=Cuphead8LevelStats.GetResult(rank);
                    if((int)entry.playerId!=i)continue;
                    int pick=CharacterSelection.Choice(native);if(pick<0)pick=3;
                    int damage=Mathf.Max(0,Mathf.RoundToInt(entry.damage));
                    w.U8((byte)seat);w.U8((byte)pick);w.I32(damage);w.I32(fired[i]);w.I32(hits[i]);
                    w.I32(entry.parries);w.I32(entry.revives);w.I32(entry.deaths);w.U16((ushort)Share(i));
                    Row(count++,seat,pick,damage,fired[i],hits[i],entry.parries,entry.revives,entry.deaths,Share(i));
                    break;
                }
            }
            scene=serial;a=Session.Connection;b=Session.ThirdConnection;
            link.SendReliable(MsgType.TeamSummary,w);
        }
        internal static void Receive(NetReader r)
        {
            if(r.Remaining<2 || r.Remaining>86 || (r.Remaining-2)%28!=0)return;
            ushort serial=r.U16();
            int total=r.Remaining/28;
            var values=new int[total,9];
            int last=0;
            for(int i=0;i<total;i++) {
                int seat=r.U8(),pick=r.U8();
                if(seat<=last || seat>3 || pick>3)return;
                values[i,0]=last=seat;values[i,1]=pick;
                for(int c=2;c<8;c++)if((values[i,c]=r.I32())<0)return;
                values[i,8]=r.U16();
                if(values[i,4]>values[i,3] || (values[i,8]>100 && values[i,8]!=65535))return;
            }
            for(int i=0;i<total;i++)Row(i,values[i,0],values[i,1],values[i,2],values[i,3],values[i,4],values[i,5],values[i,6],values[i,7],values[i,8]);
            scene=serial;count=total;
        }
        private static void Box(Rect rect,Color color)
        {
            GUI.color=color;GUI.DrawTexture(rect,Texture2D.whiteTexture);
        }
        internal static bool Visible {get {
            return PartyOptions.Stats.Value && count>0 && scene!=0 && Session.Role!=Role.None &&
                !Overlay.Visible && !LocalSettings.Open && NativeMenus.DisplayScene=="scene_win" &&
                scene==(Session.IsClient?ClientMirror.LoadedSerial:HostSync.CurrentSerial);
        }}
        internal static void Draw()
        {
            if(Event.current.type!=EventType.Repaint || !Visible)return;
            float scale=Mathf.Min(Screen.width/960f,Screen.height/560f);
            float w=Mathf.Round(766*scale),h=Mathf.Round(21*scale),x=Mathf.Round((Screen.width-w)*.5f);
            float y=Screen.height-h*(count+1)-Mathf.Round(9*scale);
            var old=GUI.color;int depth=GUI.depth;GUI.depth=-4;
            Color cream=new Color(1,.92f,.75f),gold=new Color(1,.78f,.37f);
            Box(new Rect(x-2,y-2,w+4,h*(count+1)+4),gold);
            Box(new Rect(x,y,w,h*(count+1)),new Color(.105f,.075f,.086f));
            Box(new Rect(x,y,w,h),new Color(.51f,.15f,.1f));
            if(style==null)style=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold,wordWrap=false,alignment=TextAnchor.MiddleCenter,padding=new RectOffset()};
            style.fontSize=Mathf.Max(9,Mathf.RoundToInt(13*scale));
            for(int row=0;row<=count;row++) {
                if(row==2)Box(new Rect(x,y+2*h,w,h),new Color(.185f,.14f,.13f));
                GUI.color=Color.white;
                for(int col=0;col<7;col++) {
                    style.normal.textColor=col==0 && row>0?gold:cream;
                    GUI.Label(new Rect(x+w*columns[col],y+h*row,w*(columns[col+1]-columns[col]),h),
                        row==0?headers[col]:rows[row-1,col],style);
                }
            }
            GUI.color=old;GUI.depth=depth;
        }
    }
}
