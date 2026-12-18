// C# 7.3, Cuphead.exe GOG 1.3.4 x64, BepInEx 5 / Unity 2017.4.9f1
using System;
using CupheadOnline.Net;
using CupheadOnline.Sync;
using UnityEngine;
using Page = CupheadOnline.Sync.PersonalMenus.Page;
using Result = CupheadOnline.Sync.PersonalMenus.Result;

namespace CupheadOnline.UI
{
    internal static class PersonalCard
    {
        internal static Page Kind {get;private set;}
        private static MapInventory data;
        private static uint token;
        private static int slot,index,opened;
        private static bool choosing,pending;
        private static string note="";
        private static float noteUntil;
        private static bool Shop {get {return Kind==Page.Shop || Kind==Page.DlcShop;}}
        private static int Seat {get {return PersonalMenus.Seat;}}
        private static int Selected {get {return Shop?(data.StockCount==0?0:data.Stock[index]):slot==4?0:choosing?MapInventory.Start(slot)+index:data.Slots[slot];}}

        internal static void Clear() {
            if(Kind!=Page.Map){NativeShop.Close();NativeEquip.Close();}
            Kind=Page.Map;data=null;token=0;pending=choosing=false;
            slot=index=0;note="";noteUntil=0;
        }
        internal static void Show(Page page,uint ticket,MapInventory snapshot,Result result) {
            if(page==Page.Map){Clear();return;}
            bool fresh=result==Result.Open || Kind!=page;
            if(fresh) {Clear();opened=Time.frameCount;refreshKeys=0;}
            Kind=page;token=ticket;data=snapshot;pending=false;
            if(Shop)index=Mathf.Clamp(index,0,Mathf.Max(0,data.StockCount-1));
            try {
                if(Shop) {
                    if(fresh)NativeShop.Open(Kind==Page.DlcShop);
                    else NativeShop.Refresh(data,index,result==Result.Bought);
                } else if(fresh)NativeEquip.Open(data);
                else if(result==Result.Applied){choosing=false;NativeEquip.Front(data,slot,true);Notice("EQUIPMENT SAVED");}
            } catch(Exception error){Failed(error);return;}
            if(result==Result.Bought)Notice("PURCHASED");
            if(result==Result.Invalid)Notice(Shop?"ITEM UNAVAILABLE":"CANNOT EQUIP THIS ITEM");
            if(result==Result.Paused)Notice("PAUSED");
        }
        private static void Notice(string value) {note=value;noteUntil=Time.unscaledTime+1.6f;}
        private static void Send(int section,int item) {
            if(pending)return;
            pending=true;
            PersonalMenus.Submit(token,section,item);
        }
        private static bool Down(CupheadButton b) {return LocalSettings.MenuButton(b,true);}
        internal static void ShopLoaded(){if(Shop)NativeShop.Refresh(data,index,false);}
        internal static void Failed(Exception error) {
            Plugin.Log.LogError("Opening native map menu failed: "+error);
            if(Kind!=Page.Map && !pending)Send(255,0);
        }
        internal static void Tick() {
            NativeEquip.Visible(!LocalSettings.PartyPaused && !Overlay.Visible);
            if(Kind==Page.Map || pending || opened==Time.frameCount || LocalSettings.PartyPaused ||
                !LocalSettings.CanUseMenu || !Application.isFocused)return;
            try{InputStep();}catch(Exception error){Failed(error);}
        }
        private static void InputStep() {
            if(Down(CupheadButton.Cancel)) {
                noteUntil=0;
                if(choosing){choosing=false;index=0;NativeEquip.Front(data,slot,true);}
                else Send(255,0);
                return;
            }
            int x=Down(CupheadButton.MenuRight)?1:Down(CupheadButton.MenuLeft)?-1:0;
            int y=Down(CupheadButton.MenuDown)?1:Down(CupheadButton.MenuUp)?-1:0;
            bool accept=Down(CupheadButton.Accept);
            if(x!=0 || y!=0)noteUntil=0;
            if(Shop) {
                if(!NativeShop.Ready || data.StockCount==0)return;
                if(x!=0) {
                    index=Mathf.Clamp(index+x,0,data.StockCount-1);
                    NativeShop.Select(data,index);
                } else if(accept) {
                    if(MapInventory.Cost(Selected)>data.Coins)Notice("NOT ENOUGH COINS");
                    else Send(4,Selected);
                }
                return;
            }
            if(!choosing) {
                if(x!=0){slot=Mathf.Clamp(slot+x,0,4);NativeEquip.Front(data,slot,false);}
                if(accept){choosing=true;index=NativeEquip.Turn(data,slot);}
                else if(slot>0 && slot<4 && LocalSettings.ClearEquipmentDown && data.Slots[slot]!=0)Send(slot,0);
                return;
            }
            if(x!=0 || y!=0)index=NativeEquip.Move(data,slot,x,y);
            if(slot==4)return;
            int page=Down(CupheadButton.NextPage)?1:Down(CupheadButton.PreviousPage)?-1:0;
            if(page!=0){slot=(slot+page+4)%4;index=NativeEquip.ChangeSlot(data,page);return;}
            if(LocalSettings.ClearEquipmentDown) {
                if(slot==0)Notice("SHOT A IS REQUIRED");
                else if(data.Slots[slot]!=0)Send(slot,0);
            } else if(accept) {
                if(!data.Has(Selected))Notice("LOCKED");
                else Send(slot,Selected);
            }
        }

        private static readonly Color gold=new Color32(255,202,84,255),chalk=new Color32(255,248,221,255);
        private static GUIStyle heading,body;
        private static void Fonts() {
            if(heading!=null && heading.font!=null && body.font!=null)return;
            heading=new GUIStyle(GUI.skin.label){font=ClientMirror.FontForSdf("CupheadVogue-ExtraBold-merged"),
                padding=new RectOffset(),alignment=TextAnchor.MiddleCenter,clipping=TextClipping.Clip,wordWrap=true};
            body=new GUIStyle(heading){font=ClientMirror.FontForSdf("CupheadMemphis-Medium-merged")};
        }
        private static void Fill(float x,float y,float w,float h,Color c) {
            GUI.color=c;GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);GUI.color=Color.white;
        }
        private static void Text(float x,float y,float w,float h,string s,int size,Color color,bool bold=false) {
            if(string.IsNullOrEmpty(s))return;
            var style=bold?heading:body;style.fontSize=size;style.normal.textColor=color;
            var content=new GUIContent(s.Replace("\\n"," ").Replace("\n"," "));
            while(style.fontSize>13 && style.CalcHeight(content,w)>h)style.fontSize--;
            GUI.Label(new Rect(x,y,w,h),content,style);
        }
        private static void ActivityLabels() {
            int n=0;
            for(int s=1;s<=3;s++) {
                Page page=PersonalMenus.Activity(s);
                if(s==Seat || page==Page.Map)continue;
                float y=89+46*n++;
                Fill(18,y,236,39,new Color(.07f,.045f,.05f,.89f));Fill(18,y,5,39,gold);
                Text(29,y,216,39,"P"+Session.Number(s)+(page==Page.Equip?" IS EQUIPPING":" IS SHOPPING"),18,chalk,true);
            }
        }
        internal static void Draw() {
            if(Event.current.type!=EventType.Repaint || !PersonalMenus.IsMap || Overlay.Visible || LocalSettings.PartyPaused)return;
            if(Kind==Page.Map && PersonalMenus.Activity(1)==Page.Map && PersonalMenus.Activity(2)==Page.Map && PersonalMenus.Activity(3)==Page.Map)return;
            var before=GUI.matrix;var color=GUI.color;int depth=GUI.depth;
            try {
                GUI.depth=-100;GUI.color=Color.white;Fonts();
                if(Shop)NativeShop.Draw();
                float scale=Mathf.Min(Screen.width/1280f,Screen.height/720f);
                GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-1280*scale)/2,(Screen.height-720*scale)/2,0),Quaternion.identity,new Vector3(scale,scale,1));
                ActivityLabels();
                if(Kind==Page.Map)return;
                float bottom=(Screen.height/scale+720)*.5f;
                float y=bottom-45;
                if(Time.unscaledTime>=refreshKeys) {
                    confirmKey=LocalSettings.PromptKey(CupheadButton.Accept);
                    cancelKey=LocalSettings.PromptKey(CupheadButton.Cancel);
                    removeKey=LocalSettings.PromptKey(CupheadButton.EquipMenu);
                    refreshKeys=Time.unscaledTime+.35f;
                }
                if(!Shop || LocalSettings.CustomKeys) {
                    Fill(0,y,1280,45,Color.black);
                    float right=1260;
                    if(!Shop && slot>0 && slot<4 && data.Slots[slot]!=0)
                        right=Prompt(right,y,"UNEQUIP",removeKey);
                    right=Prompt(right,y,"BACK",cancelKey);
                    if(Shop?NativeShop.Ready && data.StockCount>0:!choosing || slot!=4)
                        Prompt(right,y,Shop?"BUY":"CONFIRM",confirmKey);
                }
                string status=pending?"SAVING...":Shop && !NativeShop.Ready?"ENTERING SHOP...":Time.unscaledTime<noteUntil?note:null;
                if(status!=null) {
                    Fill(395,5,490,40,new Color(0,0,0,.91f));
                    Text(400,5,480,40,status,21,gold,true);
                }
            } finally {GUI.matrix=before;GUI.color=color;GUI.depth=depth;}
        }
        private static float refreshKeys;
        private static string confirmKey,cancelKey,removeKey;
        private static float Prompt(float right,float y,string label,string key) {
            heading.fontSize=21;
            float width=Mathf.Clamp(heading.CalcSize(new GUIContent(key)).x+16,36,172);
            right-=width;
            Fill(right,y+6,width,33,chalk);
            Text(right+2,y+6,width-4,33,key,21,Color.black,true);
            heading.fontSize=22;
            width=heading.CalcSize(new GUIContent(label)).x+6;
            right-=width+5;
            Text(right,y,width,45,label,22,chalk,true);
            return right-25;
        }
    }
}
