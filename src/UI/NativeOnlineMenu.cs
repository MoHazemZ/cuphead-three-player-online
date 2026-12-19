// C# 7.3; Cuphead GOG 1.3.4 x64, BepInEx 5 / Unity 2017.4.9.
// Native Text cloning and virtual menu entry adapted from Xillo23/CupheadOnlineCoop (MIT; see licenses).
using System;
using System.Collections.Generic;
using System.Reflection;
using CupheadOnline.Net;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace CupheadOnline.UI
{
    internal static class NativeOnlineMenu
    {
        private enum Page { Closed, Root, Host, Join, Address, Guest, Search }
        internal static bool Browsing {get {return IsOpen && page==Page.Search;}}
        private static RoomDiscovery.Room room;
        private sealed class Entry
        {
            internal string Label; internal Action Action; internal bool Small;
            internal Entry(string label, Action action, bool small = false) { Label=label; Action=action; Small=small; }
        }
        private static readonly FieldInfo items = AccessTools.Field(typeof(SlotSelectScreen),"mainMenuItems");
        private static readonly FieldInfo selection = AccessTools.Field(typeof(SlotSelectScreen),"_mainMenuSelection");
        private static readonly FieldInfo state = AccessTools.Field(typeof(SlotSelectScreen),"state");
        private static readonly FieldInfo selectedColor = AccessTools.Field(typeof(SlotSelectScreen),"mainMenuSelectedColor");
        private static readonly FieldInfo normalColor = AccessTools.Field(typeof(SlotSelectScreen),"mainMenuUnselectedColor");
        private static readonly FieldInfo elapsed = AccessTools.Field(typeof(SlotSelectScreen),"timeSinceStart");
        private static readonly MethodInfo button = AccessTools.Method(typeof(SlotSelectScreen),"GetButtonDown");
        private static readonly MethodInfo setState = AccessTools.Method(typeof(SlotSelectScreen),"SetState");
        private static SlotSelectScreen screen;
        private static Text template, online, header;
        private static readonly List<Text> rows = new List<Text>();
        private static readonly List<Entry> entries = new List<Entry>();
        private static Vector2 first, step, mouse;
        private static Vector2[] nativePositions;
        private static bool layout, measured, onOnline, editing;
        private static Page page;
        private static int selected, joinSlot=2;
        private static string address="", error="";
        private static float copiedUntil;
        internal static bool Available { get { return screen != null && online != null; } }
        internal static bool IsOpen { get { return Available && page != Page.Closed && Main; } }
        internal static bool TypingAddress { get { return editing && IsOpen && !string.IsNullOrEmpty(Input.inputString); } }
        private static bool Main { get { return (SlotSelectScreen.State)state.GetValue(screen)==SlotSelectScreen.State.MainMenu; } }
        private static Text[] Native { get { return (Text[])items.GetValue(screen); } }
        private static bool Press(CupheadButton action) { return (bool)button.Invoke(screen,new object[]{action}); }
        private static void Sound(bool accept) { AudioManager.Play(accept?"level_menu_select":"level_menu_move"); }

        internal static void Attach(SlotSelectScreen instance)
        {
            screen=instance; rows.Clear(); entries.Clear(); page=Page.Closed; onOnline=false; measured=false;
            Text[] native=Native;
            template=native[native.Length-1];
            layout=template.transform.parent.GetComponent<LayoutGroup>()!=null;
            online=Clone("ONLINE CO-OP");
            online.transform.SetSiblingIndex(native[0].transform.GetSiblingIndex()+1);
            online.gameObject.SetActive(Main);
            address=Plugin.LastAddress.Value ?? "";
            header=Clone("");
            header.transform.SetParent(template.canvas.transform,false);
            RectTransform rect=header.rectTransform;
            rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,1);
            rect.anchoredPosition=new Vector2(0,-18);
            rect.sizeDelta=new Vector2(1600,190);
            header.alignment=TextAnchor.UpperCenter;
            header.fontSize=Mathf.Max(14,Mathf.RoundToInt(template.fontSize*.55f));
            header.lineSpacing=1.15f;
            header.gameObject.SetActive(false);
        }
        private static Text Clone(string label)
        {
            Text result=UnityEngine.Object.Instantiate(template);
            result.name="OnlineCoop "+label;
            // Remove native localization/input helpers so they cannot overwrite custom labels.
            foreach(Component component in result.GetComponents<Component>())
                if(!(component is Transform) && !(component is CanvasRenderer) && !(component is Graphic) && !(component is BaseMeshEffect))
                    UnityEngine.Object.DestroyImmediate(component);
            result.transform.SetParent(template.transform.parent,false);
            result.horizontalOverflow=HorizontalWrapMode.Overflow;
            result.verticalOverflow=VerticalWrapMode.Overflow;
            result.supportRichText=false; result.raycastTarget=false; result.text=label;
            return result;
        }
        private static void Measure()
        {
            if(measured)return;
            Text[] native=Native;
            nativePositions=new Vector2[native.Length];
            for(int i=0;i<native.Length;i++)nativePositions[i]=native[i].rectTransform.anchoredPosition;
            first=nativePositions[0]; step=native.Length>1?nativePositions[1]-first:new Vector2(0,-90);
            if(step.sqrMagnitude<1)step=new Vector2(0,-template.rectTransform.rect.height*1.15f);
            if(!layout)for(int i=1;i<native.Length;i++)native[i].rectTransform.anchoredPosition=nativePositions[i]+step;
            if(!layout)online.rectTransform.anchoredPosition=first+step;
            measured=true;
        }
        internal static bool Shortcut()
        {
            if(!Available || !Main || SceneLoader.CurrentlyLoading)return false;
            if(IsOpen)Close(); else Open(Page.Root);
            return true;
        }
        internal static void StateChanged(SlotSelectScreen instance)
        {
            if(instance!=screen || !Available)return;
            if(!Main)Close();
            online.gameObject.SetActive(Main && page==Page.Closed);
        }
        internal static void Tick()
        {
            if(!Available || RoomPanel.Modal)return;
            if(template.font!=null) {
                online.font=template.font; header.font=template.font;
                foreach(Text row in rows)row.font=template.font;
            }
            var nativeState=(SlotSelectScreen.State)state.GetValue(screen);
            bool waiting=Session.Role==Role.Host && (nativeState==SlotSelectScreen.State.SlotSelect || nativeState==SlotSelectScreen.State.PlayerSelect);
            header.gameObject.SetActive(waiting);
            if(waiting) {
                header.text=(Session.ThirdMode?"3 PLAYERS":"2 PLAYERS")+"   "+RoomBrowser.HostStatus+"\n"+
                    Session.Status+"\nLAN / VPN: "+Overlay.HostEndpoint+"   "+(Time.unscaledTime<copiedUntil?"COPIED!":"[C] COPY IP")+"   ["+Plugin.OnlineKey+"] LOBBY";
                if(Application.isFocused && !Overlay.Visible && !LocalSettings.Open && Input.GetKeyDown(KeyCode.C)) {
                    Overlay.CopyHostEndpoint(); copiedUntil=Time.unscaledTime+2;
                }
            }
        }
        internal static bool UpdateMain(SlotSelectScreen instance)
        {
            if(instance!=screen || !Available)return true;
            if(Overlay.Visible || LocalSettings.Open || RoomPanel.Modal)return false;
            if((float)elapsed.GetValue(screen)<.75f)return true;
            Measure();
            if(!Application.isFocused)return false;
            if(page!=Page.Closed) { UpdatePage(); return false; }
            Text[] native=Native;
            bool moved=(Vector2)Input.mousePosition!=mouse; mouse=Input.mousePosition;
            if(Hover(online) && (moved || Input.GetMouseButtonDown(0)))onOnline=true;
            else if(moved || Input.GetMouseButtonDown(0))for(int i=0;i<native.Length;i++)if(Hover(native[i])) {
                onOnline=false; selection.SetValue(screen,i);
            }
            int current=(int)selection.GetValue(screen);
            if(!onOnline) {
                if((current==0 && Press(CupheadButton.MenuDown)) || (current==1 && Press(CupheadButton.MenuUp))) { onOnline=true;Sound(false); }
                else { online.color=(Color)normalColor.GetValue(screen);return true; }
            } else if(Press(CupheadButton.MenuDown)) {onOnline=false;selection.SetValue(screen,Math.Min(1,native.Length-1));Sound(false);Paint();return false;}
            else if(Press(CupheadButton.MenuUp)) {onOnline=false;selection.SetValue(screen,0);Sound(false);Paint();return false;}
            else if(Press(CupheadButton.Accept) || (Hover(online)&&Input.GetMouseButtonDown(0))) {Sound(true);Open(Page.Root);return false;}
            Paint(); return false;
        }
        private static void Paint()
        {
            for(int i=0;i<Native.Length;i++)Native[i].color=(Color)(!onOnline && i==(int)selection.GetValue(screen)?selectedColor:normalColor).GetValue(screen);
            online.color=(Color)(onOnline?selectedColor:normalColor).GetValue(screen);
        }
        private static bool Hover(Text text)
        {
            if(!text.gameObject.activeInHierarchy)return false;
            Vector2 point;
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(text.rectTransform,Input.mousePosition,text.canvas.worldCamera,out point))return false;
            // Native menu RectTransforms can span the canvas; only the visible lettering is clickable.
            Rect rect=text.rectTransform.rect;
            float width=text.preferredWidth,height=text.preferredHeight;
            int horizontal=(int)text.alignment%3,vertical=(int)text.alignment/3;
            float x=horizontal==0?rect.xMin:horizontal==2?rect.xMax-width:rect.center.x-width/2;
            float y=vertical==0?rect.yMax-height:vertical==2?rect.yMin:rect.center.y-height/2;
            return new Rect(x-8,y-4,width+16,height+8).Contains(point);
        }
        private static void Open(Page next)
        {
            if(next==Page.Address || page==Page.Address)PathProbe.Clear();
            if(next==Page.Search){room=null;RoomBrowser.Search();}
            else RoomBrowser.EndSearch();
            Measure(); page=next; selected=0; editing=false; error="";
            foreach(Text text in Native)text.gameObject.SetActive(false);
            online.gameObject.SetActive(false); Overlay.Visible=false;
            Build(); Render(); mouse=Input.mousePosition;
        }
        private static void Close()
        {
            if(page==Page.Address)PathProbe.Clear();
            RoomBrowser.EndSearch();
            page=Page.Closed;editing=false;
            foreach(Text row in rows)row.gameObject.SetActive(false);
            foreach(Text text in Native)text.gameObject.SetActive(true);
            online.gameObject.SetActive(Main); Paint();
        }
        private static void Add(string label,Action action,bool small=false) {entries.Add(new Entry(label,action,small));}
        private static void Build()
        {
            entries.Clear();
            if(page==Page.Root) {
                if(Session.Role==Role.None) {Add("HOST GAME",()=>Open(Page.Host));Add("JOIN GAME",()=>Open(Page.Join));}
                else {Add("LOBBY / CHARACTERS",()=>{Close();Overlay.Visible=true;});Add(Session.Role==Role.Host?"STOP HOSTING":"DISCONNECT",()=>{Session.Stop("you disconnected");SteamSupport.EndHosting();Open(Page.Root);});}
                Add("MORE ONLINE OPTIONS",()=>{Close();Overlay.Visible=true;},true);
                Add("BACK",Close);
            } else if(page==Page.Host) {
                Add("HOST - 2 PLAYERS",()=>Host(false));Add("HOST - 3 PLAYERS",()=>Host(true));
                Add("",()=>{if(RoomAccess.Locked)RoomPanel.ShowFromTitle();else Plugin.ListRoom.Value=!Plugin.ListRoom.Value;},true);
                Add("ROOM OPTIONS",RoomPanel.ShowFromTitle,true);
                Add("BACK",()=>Open(Page.Root));
            } else if(page==Page.Join) {
                Add("FIND SESSIONS",()=>Open(Page.Search));
                if(QuickReconnect.Available)Add(QuickReconnect.Label,()=>{QuickReconnect.Join();Open(Page.Guest);},true);
                Add("IP - PLAYER 2",()=>{joinSlot=2;Open(Page.Address);});
                Add("IP - PLAYER 3",()=>{joinSlot=3;Open(Page.Address);});Add("BACK",()=>Open(Page.Root));
            } else if(page==Page.Search) {
                Add("",CycleRoom,true);
                Add("",JoinSecond);Add("",JoinThird);
                Add("REFRESH",()=>{room=null;RoomBrowser.Search();},true);
                Add("BACK",()=>Open(Page.Join),true);
            } else if(page==Page.Address) {
                Add("",()=>editing=!editing,true);
                Add("PASTE IP",()=>{string pasted=(GUIUtility.systemCopyBuffer??"").Trim();Overlay.ValidateEndpoint(pasted);PathProbe.Clear();address=pasted;});
                Add("CONNECT AS P"+joinSlot,()=>{Overlay.JoinEndpoint(address,joinSlot);Open(Page.Guest);});
                Add("TEST CONNECTION",()=>Overlay.Probe(address,joinSlot),true);
                Add("BACK",()=>Open(Page.Join),true);
                Add("",null,true);
            } else if(page==Page.Guest) {
                Add("",null,true);Add("LOBBY / CHARACTERS",()=>{Close();Overlay.Visible=true;});
                Add("CANCEL CONNECTION",()=>{Session.Stop("you disconnected");Open(Page.Join);});
            }
            while(selected<entries.Count-1 && entries[selected].Action==null)selected++;
            while(rows.Count<entries.Count+1) {
                Text row=Clone("");
                // The title artwork has bright highlights behind the bottom two rows.
                var outline=row.GetComponent<UnityEngine.UI.Outline>() ?? row.gameObject.AddComponent<UnityEngine.UI.Outline>();
                outline.effectColor=new Color(0,0,0,.9f);
                outline.effectDistance=new Vector2(2,-2);
                outline.useGraphicAlpha=false;
                rows.Add(row);
            }
            if(layout) {
                // Put connection feedback above the choices on the dark part of the backdrop.
                if(page==Page.Address)rows[5].transform.SetAsLastSibling();
                for(int i=0;i<rows.Count;i++)
                    if(page!=Page.Address || i!=5)rows[i].transform.SetAsLastSibling();
            }
        }
        private static int RoomIndex()
        {
            for(int i=0;i<RoomBrowser.Count;i++)if(RoomBrowser.At(i)==room)return i;
            return -1;
        }
        private static void CycleRoom()
        {
            int count=RoomBrowser.Count;
            if(count>0)room=RoomBrowser.At((RoomIndex()+1)%count);
        }
        private static void JoinRoom(int slot)
        {
            RoomBrowser.Join(room,slot);
            joinSlot=slot;Open(Page.Guest);
        }
        private static void JoinSecond(){JoinRoom(2);}
        private static void JoinThird(){JoinRoom(3);}
        private static void Render()
        {
            if(page==Page.Host)entries[2].Label=RoomAccess.Locked?"ROOM LOCKED - HIDDEN":"LIST ON LAN / RADMIN - "+(Plugin.ListRoom.Value?"ON":"OFF");
            if(page==Page.Search) {
                int index=RoomIndex();
                if(index<0) {
                    bool firstResult=room==null && RoomBrowser.Count>0;
                    room=RoomBrowser.At(0);index=0;
                    if(selected==1 || selected==2 || (firstResult && selected==3))selected=0;
                }
                int count=RoomBrowser.Count;
                if(count<=1)entries[0].Action=null;
                else if(entries[0].Action==null)entries[0].Action=CycleRoom;
                entries[0].Label=room==null?RoomBrowser.Status:room.Network+"  "+room.Code+
                    (count>1?"  "+(index+1)+"/"+count+"  NEXT >":"  "+(room.Three?"3P":"2P"));
                for(int i=1;i<=2;i++) {
                    bool show=room!=null && (i==1 || room.Three);
                    bool available=show && (room.Seats&i)!=0;
                    entries[i].Label=!show?"":available?"JOIN AS P"+(i+1):"P"+(i+1)+" UNAVAILABLE";
                    entries[i].Small=!available;
                    if(!available)entries[i].Action=null;
                    else if(entries[i].Action==null)entries[i].Action=i==1?(Action)JoinSecond:JoinThird;
                    if(!available && selected==i)selected=0;
                }
                if(entries[selected].Action==null)MoveSilently();
            }
            if(page==Page.Address)entries[5].Label=PathProbe.Result??"Host base IP:port - P3 uses the next UDP port";
            if(page==Page.Address)entries[0].Label=(editing?"> ":"IP: ")+(address.Length==0?"ENTER ADDRESS":address)+(editing && (Time.unscaledTime%1)<.5f?"_":"");
            if(page==Page.Guest)entries[0].Label=Session.Status;
            for(int i=0;i<rows.Count;i++) {
                Text row=rows[i]; bool feedback=i==entries.Count && error.Length>0;
                row.gameObject.SetActive(i<entries.Count || feedback);
                if(!row.gameObject.activeSelf)continue;
                bool small=feedback || entries[i].Small;
                bool status=page==Page.Address && i==5;
                row.fontSize=Mathf.Max(12,Mathf.RoundToInt(template.fontSize*(small?.72f:1)));
                row.text=feedback?error:entries[i].Label;
                row.color=feedback?new Color(1,.65f,.5f):status?new Color(1,.85f,.5f):
                    i==selected?(Color)selectedColor.GetValue(screen):new Color(.71f,.68f,.63f);
                if(!layout)row.rectTransform.anchoredPosition=first+step*(status?-1:i);
            }
        }
        private static void Back()
        {
            Sound(false);
            if(editing){editing=false;return;}
            if(page==Page.Root)Close();else if(page==Page.Address || page==Page.Search)Open(Page.Join);
            else if(page==Page.Guest){Session.Stop("you disconnected");Open(Page.Join);}else Open(Page.Root);
        }
        private static void UpdatePage()
        {
            // Printable keys belong to the address first. X and Z are also
            // native Cancel and Confirm, so processing those first loses text.
            string typed=editing ? Input.inputString : "";
            bool paste=editing && (Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl)) && Input.GetKeyDown(KeyCode.V);
            bool menuButtons=!paste && string.IsNullOrEmpty(typed);
            if(LocalSettings.NativeBackDown || (menuButtons && Press(CupheadButton.Cancel))) {Back();RenderIfOpen();return;}
            if(editing) {
                string previous=address;
                if(paste)
                    Try(()=>{string pasted=(GUIUtility.systemCopyBuffer??"").Trim();Overlay.ValidateEndpoint(pasted);address=pasted;});
                else foreach(char c in typed) {
                    if(c=='\b'){if(address.Length>0)address=address.Substring(0,address.Length-1);}
                    else if(c=='\n'||c=='\r'){editing=false;break;}
                    else if(address.Length<253 && (char.IsLetterOrDigit(c)||c=='.'||c==':'||c=='-'||c=='/'))address+=c;
                }
                if(address!=previous)PathProbe.Clear();
                if(menuButtons && Press(CupheadButton.Accept))editing=false;
                RenderIfOpen();return;
            }
            if(Press(CupheadButton.MenuDown))Move(1);
            else if(Press(CupheadButton.MenuUp))Move(-1);
            bool moved=(Vector2)Input.mousePosition!=mouse;mouse=Input.mousePosition;
            for(int i=0;i<entries.Count;i++)if(entries[i].Action!=null && Hover(rows[i]) && (moved || Input.GetMouseButtonDown(0)))selected=i;
            if(Press(CupheadButton.Accept) || (Input.GetMouseButtonDown(0)&&Hover(rows[selected]))) {
                Action action=entries[selected].Action;if(action!=null){Sound(true);Try(action);}
            }
            RenderIfOpen();
        }
        private static void RenderIfOpen() {if(page!=Page.Closed)Render();}
        private static void MoveSilently()
        {
            for(int i=0;i<entries.Count;i++)if(entries[i].Action!=null){selected=i;return;}
        }
        private static void Move(int direction)
        {
            for(int i=0;i<entries.Count;i++) {selected=(selected+direction+entries.Count)%entries.Count;if(entries[selected].Action!=null)break;}
            Sound(false);
        }
        private static void Try(Action action)
        {
            error="";try{action();}catch(Exception ex){error=ex.Message;Plugin.Log.LogWarning("Online menu: "+ex.Message);}
        }
        private static void Host(bool three)
        {
            int port=Plugin.Port.Value;
            if(port<1 || port>(three?65534:65535))throw new ArgumentException("Choose a valid UDP port in More online options.");
            if(three)Session.StartHostThree(()=>UdpTransport.Host(port),()=>UdpTransport.Host(port+1),Plugin.PlayerName.Value);
            else Session.StartHost(()=>UdpTransport.Host(port),Plugin.PlayerName.Value);
            Close();onOnline=false;selection.SetValue(screen,0);
            setState.Invoke(screen,new object[]{SlotSelectScreen.State.SlotSelect});
            var slots=(SlotSelectScreenSlot[])AccessTools.Field(typeof(SlotSelectScreen),"slots").GetValue(screen);
            for(int i=0;i<slots.Length;i++)slots[i].Init(i);
        }
    }
    [HarmonyPatch(typeof(SlotSelectScreen),"Awake")]
    internal static class NativeOnlineMenuAwake
    {
        private static void Postfix(SlotSelectScreen __instance) {NativeOnlineMenu.Attach(__instance);}
    }
    [HarmonyPatch(typeof(SlotSelectScreen),"UpdateMainMenu")]
    internal static class NativeOnlineMenuInput
    {
        private static bool Prefix(SlotSelectScreen __instance) {return NativeOnlineMenu.UpdateMain(__instance);}
    }
    [HarmonyPatch(typeof(SlotSelectScreen),"SetState")]
    internal static class NativeOnlineMenuState
    {
        private static void Postfix(SlotSelectScreen __instance) {NativeOnlineMenu.StateChanged(__instance);}
    }
}
