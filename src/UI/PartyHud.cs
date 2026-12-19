// C# 7.3, Cuphead.exe GOG 1.3.4 x64, BepInEx 5, Unity 2017.4.9f1.
using CupheadOnline.Net;
using CupheadOnline.Sync;
using UnityEngine;

namespace CupheadOnline.UI
{
    internal static class PartyHud
    {
        private struct Member
        {
            internal string name;
            internal int ping,missed;
            internal bool stalled;
        }
        private static readonly Member[] roster=new Member[3],pending=new Member[3];
        private static readonly NetWriter packet=new NetWriter(240);
        private static readonly string[] labels=new string[3];
        private static readonly Vector3[] positions=new Vector3[3];
        private static readonly bool[] located=new bool[3];
        // Reserve the boss meter, connection readout and two marker parts before names.
        private static readonly Rect[] bounds=new Rect[7];
        private static int occupied;
        internal static void BeginLayout(){occupied=0;}
        internal static void Reserve(Rect box){bounds[occupied++]=box;}
        private static GUIStyle style;
        private static float nextSend,refresh;
        private static uint stamp;
        private static Connection first,second;
        private static string badge;
        private static bool alert;
        internal static string Clean(string name)
        {
            string value=(name??"").Trim().Replace("\n"," ").Replace("\r"," ").Replace("\t"," ").Replace("<","").Replace(">","");
            if(value.Length<=16)return value;
            return value.Substring(0,char.IsHighSurrogate(value[14])?14:15)+"…";
        }
        internal static void Reset()
        {
            stamp=0;refresh=nextSend=0;badge=null;first=second=null;
            for(int i=0;i<3;i++){roster[i]=default(Member);labels[i]=null;}
        }
        private static Member ReadLink(Connection link,string name)
        {
            var m=new Member{name=name,ping=-1,missed=-1};
            if(link==null)return m;
            if(link.LatestRttSeconds>0)m.ping=Mathf.RoundToInt((float)link.RttSeconds*1000f);
            m.missed=link.MissedPercent;m.stalled=link.Silence>2;
            return m;
        }
        private static void Apply()
        {
            for(int i=0;i<3;i++) {
                roster[i]=pending[i];
                labels[i]=string.IsNullOrEmpty(roster[i].name)?null:"P"+Session.Number(i+1)+"  "+roster[i].name;
            }
        }
        internal static void Send(Connection link)
        {
            float now=Time.realtimeSinceStartup;
            if(now<nextSend && first==Session.Connection && second==Session.ThirdConnection)return;
            nextSend=now+1;first=Session.Connection;second=Session.ThirdConnection;
            packet.Reset();packet.U32((uint)Time.frameCount);
            for(int i=0;i<3;i++) {
                int publicSeat=Session.Number(i+1);
                bool present=i==0 || Session.GuestConnected(publicSeat);
                string name=present?Clean(i==0?Plugin.PlayerName.Value:Session.GuestName(publicSeat)):"";
                if(present && name=="")name="PLAYER";
                Member m=ReadLink(i==0 || !present?null:Session.GuestLink(publicSeat),name);
                pending[i]=m;
                packet.Str(name);packet.I16((short)m.ping);packet.I16((short)m.missed);packet.Bool(m.stalled);
            }
            Apply();link.SendUnreliable(MsgType.PartyInfo,packet);
        }
        internal static void Receive(NetReader r)
        {
            uint incoming=r.U32();
            if(stamp!=0 && (int)(incoming-stamp)<=0)return;
            for(int i=0;i<3;i++) {
                var m=new Member{name=Clean(r.Str()),ping=r.I16(),missed=r.I16(),stalled=r.Bool()};
                if(m.missed< -1 || m.missed>100 || m.ping< -1)return;
                pending[i]=m;
            }
            if(r.Remaining!=0)return;
            stamp=incoming;Apply();
        }
        private static string Summary(string player,Member m)
        {
            if(m.stalled){alert=true;return player+"  NO RESPONSE";}
            bool slow=m.ping>=180 || m.missed>=10;
            alert|=slow;
            return player+"  "+(m.ping<0?"…":m.ping+" ms")+(m.missed<0?"":"  "+m.missed+"% missed")+(slow?"  !":"");
        }
        internal static void DrawLink()
        {
            if(Event.current.type!=EventType.Repaint || Overlay.Visible || LocalSettings.Open || PrivatePause.Open)return;
            if(Time.realtimeSinceStartup>=refresh || badge==null) {
                refresh=Time.realtimeSinceStartup+.5f;badge="";alert=false;
                if(Session.IsClient)badge=Summary("HOST",ReadLink(Session.Connection,""));
                for(int seat=2;seat<=3;seat++) {
                    if(Session.IsClient && seat==Session.ClientSlot)continue;
                    var m=roster[Session.Number(seat)-1];
                    if(string.IsNullOrEmpty(m.name))continue;
                    badge+=(badge==""?"":"    |    ")+Summary("P"+seat,m);
                }
            }
            if(string.IsNullOrEmpty(badge))return;
            Prepare(Mathf.Clamp(Screen.height/60,12,20));
            float width=Mathf.Min(Screen.width-16,style.CalcSize(new GUIContent(badge)).x+24);
            var box=new Rect(8,Screen.height-style.fontSize-14,width,style.fontSize+8);
            Reserve(box);
            Render(box,badge,.92f,alert?new Color(1,.5f,.25f):new Color(.57f,.96f,.76f));
        }
        private static void Prepare(int size)
        {
            if(style==null)style=new GUIStyle(GUI.skin.label){wordWrap=false,richText=false,alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,padding=new RectOffset()};
            style.fontSize=size;
        }
        private static void Render(Rect box,string label,float alpha,Color accent)
        {
            Color original=GUI.color;
            GUI.color=new Color(.09f,.06f,.08f,.86f*alpha);GUI.DrawTexture(box,Texture2D.whiteTexture);
            GUI.color=new Color(accent.r,accent.g,accent.b,alpha);GUI.DrawTexture(new Rect(box.x,box.y,3,box.height),Texture2D.whiteTexture);
            GUI.color=new Color(1,1,1,alpha);style.normal.textColor=accent;GUI.Label(box,label,style);
            GUI.color=original;
        }
        internal static bool NamesVisible {get {
            return PartyOptions.Names.Value && (Session.IsHost || Session.IsClient) && !SceneLoader.CurrentlyLoading &&
                !ClientMirror.Loading && !PersonalMenus.LocalOpen && !Overlay.Visible && !LocalSettings.BlocksNativePause &&
                ((NativeMenus.InLevel && !NativeMenus.BackContext) || NativeMenus.AllowMapPause);
        }}
        internal static void BeginNames(){for(int i=0;i<3;i++)located[i]=false;}
        internal static void Locate(int owner,SpriteRenderer sprite,Camera camera)
        {
            int i=owner-1;
            if(i<0 || i>=3 || labels[i]==null || sprite.color.a<=.01f)return;
            var world=sprite.bounds;
            // The game's 560-unit idle and hit canvases include large transparent
            // margins. Keep the tag close to the head, including during jumps.
            float above=Mathf.Min(world.extents.y,95f);
            Vector3 pos=camera.WorldToScreenPoint(world.center+Vector3.up*above);
            if(float.IsNaN(pos.x) || float.IsNaN(pos.y) || pos.x<0 || pos.x>Screen.width || pos.y<0 || pos.y>Screen.height+32)return;
            if(!located[i] || positions[i].y<pos.y){positions[i]=pos;located[i]=true;}
        }
        // Move past the whole stack, including any earlier label we land on.
        // As the search moves in only one direction it crosses each obstacle at most once.
        private static bool Place(ref Rect box,int direction)
        {
            for(int pass=0;pass<=occupied;pass++) {
                bool moved=false;
                for(int n=0;n<occupied;n++) {
                    if(!box.Overlaps(bounds[n]))continue;
                    box.y=direction<0?bounds[n].y-box.height-3:bounds[n].yMax+3;
                    if(box.y<4 || box.yMax>Screen.height-4)return false;
                    moved=true;
                }
                if(!moved)return true;
            }
            return false;
        }
        internal static float Clearance(float x,float y,float width)
        {
            float bottom=Screen.height-2;
            for(int i=0;i<occupied;i++) {
                Rect box=bounds[i];
                if(y<box.yMax && x+width*.5f>box.x && x-width*.5f<box.xMax)
                    bottom=Mathf.Min(bottom,box.y-2);
            }
            return bottom-y;
        }
        // A user-positioned meter can cover the anchor itself. Only in that case
        // move the marker past it, preferring the space immediately below.
        internal static bool PlaceMarker(ref Rect box)
        {
            float preferred=box.y;
            if(!Place(ref box,1)) {
                box.y=preferred;
                if(!Place(ref box,-1))return false;
            }
            Reserve(box);
            return true;
        }
        internal static void DrawNames()
        {
            int font=PartyOptions.NameSize.Value;Prepare(font);
            for(int seat=1;seat<=3;seat++) {
                int i=Session.Number(seat)-1;
                if(!located[i] || labels[i]==null)continue;
                float width=Mathf.Min(Screen.width-12,style.CalcSize(new GUIContent(labels[i])).x+19);
                float y=Screen.height-positions[i].y-font-15;
                var rect=new Rect(Mathf.Round(Mathf.Clamp(positions[i].x-width/2,6,Screen.width-width-6)),
                    Mathf.Round(Mathf.Clamp(y,4,Screen.height-font-12)),width,font+8);
                float desired=rect.y;
                if(!Place(ref rect,-1)) {
                    rect.y=desired;
                    if(!Place(ref rect,1))continue;
                }
                Reserve(rect);
                Render(rect,labels[i],PartyOptions.NameAlpha.Value/100f,seat==1?new Color(1,.72f,.57f):seat==2?new Color(.6f,.88f,1):new Color(1,.83f,.45f));
            }
        }
    }
}
