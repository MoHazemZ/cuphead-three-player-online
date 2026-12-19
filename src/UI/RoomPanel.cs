// C# 7.3, Cuphead.exe GOG 1.3.4 x64, BepInEx 5, Unity 2017.4.9f1.
using BepInEx.Configuration;
using CupheadOnline.Net;
using UnityEngine;

namespace CupheadOnline.UI
{
    internal static class RoomPanel
    {
        private static ConfigEntry<bool> countdown,protect;
        private static string entered="";
        private static bool editing,focus,submit;
        private static int cancelled=-1;
        private static GUIStyle numeral,banner;
        internal static bool Modal {get {return editing || RoomAccess.Prompt || RoomAccess.Waiting || cancelled==Time.frameCount;}}
        internal static void Init()
        {
            var cfg=Plugin.Instance.Config;
            countdown=cfg.Bind("Lobby","ResumeCountdown",false,"Give everyone three seconds before a fight resumes.");
            protect=cfg.Bind("Lobby","DisconnectProtection",false,"Hold a fight during a sustained loss of contact and reserve the missing player.");
            Intermission.Count=countdown.Value;Intermission.Protect=protect.Value;
        }
        internal static void ShowOptions(){Overlay.Visible=true;editing=true;entered="";focus=true;submit=false;}
        // Keep the native Host page mounted behind the dialog. Back and Done
        // then return to the same menu item without opening a second lobby.
        internal static void ShowFromTitle(){ShowOptions();Overlay.Visible=false;}
        private static void Dismiss()
        {
            entered="";editing=false;focus=submit=false;cancelled=Time.frameCount;
        }
        internal static bool HandleKeys()
        {
            if(!Modal) {
                if(entered.Length!=0)entered="";
                focus=true;submit=false;
                return false;
            }
            if(cancelled==Time.frameCount)return true;
            if(LocalSettings.EscapeDown) {
                if(!editing)Session.Stop("join cancelled");
                Dismiss();
            } else if(Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))submit=true;
            return true;
        }
        private static bool Pending(int slot){return RoomAccess.Pending(slot,Time.realtimeSinceStartup)!=null;}
        internal static bool HasRequest {get {return Session.Role==Role.Host && (Pending(2) || Pending(3));}}
        private static void Requests()
        {
            if(Session.Role!=Role.Host)return;
            for(int slot=2;slot<=3;slot++) {
                float now=Time.realtimeSinceStartup;
                string name=RoomAccess.Pending(slot,now);
                if(name==null)continue;
                GUILayout.BeginHorizontal();
                GUILayout.Label("P"+Session.Number(slot)+"   "+name+" wants to join");
                if(GUILayout.Button("Approve",GUILayout.Width(104)))RoomAccess.Decide(slot,true,now);
                if(GUILayout.Button("Decline",GUILayout.Width(100)))RoomAccess.Decide(slot,false,now);
                GUILayout.EndHorizontal();
            }
        }
        internal static void Controls()
        {
            if(Session.Role==Role.Client)return;
            Requests();
            string state=RoomAccess.Locked?"Locked":RoomAccess.PasswordSet?"Password":"Open";
            if(RoomAccess.Approval)state+="  /  Approval";
            if(GUILayout.Button("Room options   ·   "+state))ShowOptions();
            if(Session.Role==Role.Host && Intermission.Missing!=0 && GUILayout.Button("Continue without the missing player"))
                Intermission.ContinueWithoutGuest();
        }
        private static void Editor(int id)
        {
            GUILayout.Space(12);
            if(editing) {
                GUILayout.Label("HOST SETTINGS");
                Intermission.Count=countdown.Value=GUILayout.Toggle(countdown.Value,"3–2–1 before a fight resumes");
                Intermission.Protect=protect.Value=GUILayout.Toggle(protect.Value,"Pause a fight if a guest loses connection");
                GUILayout.Space(10);
                GUILayout.Label("THIS ROOM   /   Trusted networks only");
                bool approval=GUILayout.Toggle(RoomAccess.Approval,"Approve each new guest");
                bool locked=GUILayout.Toggle(RoomAccess.Locked,"Lock room and hide from search");
                if(approval!=RoomAccess.Approval || locked!=RoomAccess.Locked)RoomAccess.Configure(null,approval,locked);
                GUILayout.Label("Existing guests can reconnect while locked.");
                GUILayout.Label(RoomAccess.PasswordSet?"Password set. Enter a replacement below.":"Optional room password");
            } else if(RoomAccess.Waiting) {
                GUILayout.Label("Waiting for the host to approve your request.");
                if(GUILayout.Button("Cancel")){Session.Stop("join cancelled");Dismiss();}
                return;
            } else GUILayout.Label("Enter the host's room password.");
            GUI.SetNextControlName("room-secret");
            entered=GUILayout.PasswordField(entered,'*',RoomAccess.MaxPassword,GUILayout.Height(31));
            if(focus && Event.current.type==EventType.Repaint){GUI.FocusControl("room-secret");focus=false;}
            GUILayout.BeginHorizontal();
            bool previous=GUI.enabled;
            GUI.enabled=previous && entered.Length>0;
            bool choose=GUILayout.Button(editing?"Set password":"Join");
            GUI.enabled=previous;
            if(editing && RoomAccess.PasswordSet && GUILayout.Button("Remove password")) {
                RoomAccess.Configure("",RoomAccess.Approval,RoomAccess.Locked);entered="";
            }
            if(GUILayout.Button(editing?"Done":"Cancel")) {
                if(!editing)Session.Stop("join cancelled");
                else if(entered.Length>0)RoomAccess.Configure(entered,RoomAccess.Approval,RoomAccess.Locked);
                Dismiss();
            } else if(choose || (submit && Event.current.type==EventType.Repaint)) {
                submit=false;
                if(entered.Length>0) {
                    if(editing){RoomAccess.Configure(entered,RoomAccess.Approval,RoomAccess.Locked);entered="";}
                    else if(Session.SubmitPassword(entered))Dismiss();
                }
            }
            GUILayout.EndHorizontal();
            if(editing)GUILayout.Label("Room access settings clear when you stop hosting.");
        }
        private static void Notice(string text,float y)
        {
            if(banner==null)banner=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,wordWrap=false,richText=false};
            float width=Mathf.Min(Screen.width-8,560);
            banner.fontSize=Mathf.Clamp((int)(width/29f),11,18);
            Rect box=new Rect(Mathf.Round((Screen.width-width)*.5f),y,width,36);
            var old=GUI.color;GUI.color=new Color(.085f,.047f,.064f,.92f);GUI.DrawTexture(box,Texture2D.whiteTexture);
            GUI.color=new Color(1,.79f,.33f);GUI.DrawTexture(new Rect(box.x,box.y,4,36),Texture2D.whiteTexture);
            GUI.color=Color.white;banner.normal.textColor=new Color(1,.94f,.8f);GUI.Label(box,text,banner);GUI.color=old;
        }
        internal static void Draw()
        {
            int old=GUI.depth;
            if(Modal && cancelled!=Time.frameCount) {
                var previous=GUI.skin;var matrix=GUI.matrix;
                float scale=Mathf.Min(1,Screen.width/552f,Screen.height/515f);
                GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));GUI.skin=MenuTheme.Skin;GUI.depth=-205;
                float h=editing?493:RoomAccess.Waiting?146:208;
                GUI.ModalWindow(0x0C0FFED,new Rect((Screen.width/scale-530)/2,(Screen.height/scale-h)/2,530,h),
                    Editor,editing?"ROOM OPTIONS":"JOIN GAME");
                GUI.skin=previous;GUI.matrix=matrix;
            } else if(!Overlay.Visible && !LocalSettings.Open && Event.current.type==EventType.Repaint) {
                GUI.depth=-42;
                if(HasRequest)Notice("Join request   ·   "+Plugin.OnlineKey+" to review",Screen.height*.17f);
                if(!PrivatePause.Open && Intermission.Missing!=0) {
                    int m=Intermission.Missing;
                    string who=m==6?"P2 and P3":"P"+Session.Number(m==2?2:3);
                    Notice("Waiting for "+who+" to reconnect"+(Session.Role==Role.Host?"   ·   "+Plugin.OnlineKey+" to continue":""),Screen.height*.25f);
                } else if(!PrivatePause.Open && Intermission.Counting) {
                    int seconds=Mathf.Clamp(Mathf.CeilToInt(Intermission.Remaining(Time.realtimeSinceStartup)),1,3);
                    if(numeral==null)numeral=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold};
                    numeral.fontSize=Mathf.Clamp(Screen.height/6,38,166);
                    float size=numeral.fontSize*1.7f;
                    Rect box=new Rect((Screen.width-size)*.5f,(Screen.height-size)*.5f,size,size);
                    var c=GUI.color;GUI.color=new Color(.08f,.035f,.06f,.83f);GUI.DrawTexture(box,Texture2D.whiteTexture);
                    GUI.color=Color.white;numeral.normal.textColor=new Color(1,.81f,.36f);GUI.Label(box,seconds.ToString(),numeral);
                    GUI.color=c;
                }
            }
            GUI.depth=old;
        }
    }
}
