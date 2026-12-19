// C# 7.3; Cuphead GOG 1.3.4 x64; BepInEx 5 / Unity 2017.4.9.
using System;
using System.Collections.Generic;
using System.Reflection;
using CupheadOnline.Net;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CupheadOnline.Sync
{
    internal static class NativeMenus
    {
        private static byte remote_context;
        private static readonly FieldInfo pause_field=AccessTools.Field(typeof(MapUI),"pauseUI");
        private static readonly FieldInfo shopper_field=AccessTools.Field(typeof(ShopScene),"activeShopper");
        private static readonly FieldInfo equipmentSeat=AccessTools.Field(typeof(AbstractEquipUI),"activeEquipmentPlayer");
        private static int lastTurn;
        private static byte turnContext,turnSeat;
        private static GUIStyle turnStyle;
        private static GUISkin turnSkin;
        private static string turnLabel;
        private static readonly FieldInfo players_field=AccessTools.Field(typeof(ShopScene),"eightPlayers");
        private static readonly MethodInfo item_getter=AccessTools.PropertyGetter(typeof(ShopScenePlayer),"CurrentItem");
        private static readonly string[] text_fields={"displayNameText","subText","descriptionText"};
        private static readonly FieldInfo[] text_members={AccessTools.Field(typeof(ShopScenePlayer),"displayNameText"),AccessTools.Field(typeof(ShopScenePlayer),"subText"),AccessTools.Field(typeof(ShopScenePlayer),"descriptionText")};
        private static readonly Dictionary<TMPro.TextMeshProUGUI,Text> shop_texts=new Dictionary<TMPro.TextMeshProUGUI,Text>();
        private static string shopName,shopSub,shopPrice,shopDescription,shopHeading;
        private static ShopScenePlayer displayedShopper;
        private static ShopSceneItem displayedItem;
        private static bool displayedPurchased;
        private static int displayedLanguage=-1;
        private static GUIStyle titleStyle,subStyle,descStyle,priceStyle;
        private static GUISkin shopSkin;

        // P1's sliding door can hide all or part of the canvas. Read the live selection
        // even before the first world snapshot, and independently of UI masks, join order or N.
        private static void ReadSelection(ShopScenePlayer player)
        {
            var item=player.items!=null && player.items.Count>0?(ShopSceneItem)item_getter.Invoke(player,null):null;
            bool purchased=item!=null && item.Purchased;
            if(player==displayedShopper && ReferenceEquals(item,displayedItem) && displayedPurchased==purchased &&
                displayedLanguage==(int)Localization.language && !string.IsNullOrEmpty(shopName))return;
            displayedShopper=player;displayedItem=item;displayedPurchased=purchased;displayedLanguage=(int)Localization.language;
            shopPrice="";
            if(item==null || purchased) {
                string key=item==null?"out_of_stock_":"item_purchased_";
                shopName=Localization.Translate(key+"name").text;
                shopSub=Localization.Translate(key+"subtext").text;
                shopDescription=Localization.Translate(key+"description").text;
            } else {
                shopPrice=item.Value+" "+(item.Value==1?"COIN":"COINS");
                if(item.charm==Charm.charm_curse) {
                    shopName=Localization.Translate("charm_broken_name").text;
                    shopSub=Localization.Translate("charm_broken_subtext").text;
                    shopDescription=Localization.Translate("charm_broken_description").text;
                } else {
                    shopName=item.DisplayName;shopSub=item.Subtext;shopDescription=item.Description;
                }
            }
            shopName=(shopName??"").ToUpper().Replace("\n"," ");
            shopSub=(shopSub??"").Replace("\\n","\n");
            shopDescription=(shopDescription??"").Replace("\\n","\n");
            shopHeading=shopName+"\n"+shopPrice+"\n"+shopSub;
        }
        private static void ReadableShop(ShopScenePlayer player)
        {
            for(int i=0;i<text_fields.Length;i++) {
                string field=text_fields[i];
                var source=(TMPro.TextMeshProUGUI)text_members[i].GetValue(player);
                if(source==null || source.font==null)continue;
                Text text;
                if(!shop_texts.TryGetValue(source,out text) || text==null) {
                    var go=new GameObject("Readable "+field,typeof(RectTransform));
                    go.layer=source.gameObject.layer;
                    var rect=(RectTransform)go.transform;rect.SetParent(source.transform,false);
                    rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;
                    rect.offsetMin=rect.offsetMax=Vector2.zero;
                    text=go.AddComponent<Text>();text.raycastTarget=false;
                    text.horizontalOverflow=HorizontalWrapMode.Overflow;text.verticalOverflow=VerticalWrapMode.Overflow;
                    shop_texts[source]=text;
                }
                source.enabled=false;
                text.font=ClientMirror.FontForSdf(source.font.name);
                text.fontSize=Mathf.Max(1,Mathf.RoundToInt(source.fontSize));
                text.text=source.text.Replace("\\n","\n");
                text.supportRichText=source.richText;
                int align=(int)source.alignment,row=align/4,col=align%4;
                text.alignment=(TextAnchor)((row==0?0:row==2?2:1)*3+Mathf.Min(col,2));
                Color color=source.color;
                if(source.fontSharedMaterial!=null && source.fontSharedMaterial.HasProperty("_FaceColor"))color*=source.fontSharedMaterial.GetColor("_FaceColor");
                text.color=color;text.lineSpacing=1f;
            }
        }
        private static string last_title, last_description, item_title="", item_description="";
        private static byte last_context;
        private static float last_sent;
        private static bool previousBackPage;
        internal static string DisplayScene {get {
            return Session.Role==Role.Client && ClientMirror.Mirroring && !string.IsNullOrEmpty(ClientMirror.LoadedScene)
                ? ClientMirror.LoadedScene : SceneManager.GetActiveScene().name;
        }}
        private static bool MenuScene {get {
            string scene=DisplayScene;
            return scene.StartsWith("scene_map",StringComparison.Ordinal) || scene.StartsWith("scene_shop",StringComparison.Ordinal) ||
                scene=="scene_slot_select" || scene=="scene_title" || scene=="scene_start";
        }}
        internal static bool Equipment {get {return Session.Role==Role.Client ? remote_context==2 :
            AbstractEquipUI.Current!=null && (AbstractEquipUI.Current.CurrentState==AbstractEquipUI.ActiveState.Active ||
                AbstractEquipUI.Current.AlternativeEquipmentOpen || AbstractEquipUI.Current.state!=AbstractPauseGUI.State.Unpaused);}}
        private static bool NativePage {get {
            if(Session.Role==Role.Client)return remote_context!=0;
            if(Level.Current!=null && PauseManager.state==PauseManager.State.Paused && !UI.LocalSettings.BlocksNativePause)return true;
            if(ShopScene.Current!=null || Equipment)return true;
            if(Map.Current!=null) {
                if(Map.Current.CurrentState!=Map.State.Ready)return true;
                if(MapDifficultySelectStartUI.Current!=null && MapDifficultySelectStartUI.Current.CurrentState!=AbstractMapSceneStartUI.State.Inactive)return true;
                if(MapConfirmStartUI.Current!=null && MapConfirmStartUI.Current.CurrentState!=AbstractMapSceneStartUI.State.Inactive)return true;
                if(MapBasicStartUI.Current!=null && MapBasicStartUI.Current.CurrentState!=AbstractMapSceneStartUI.State.Inactive)return true;
                if(SpeechBubble.Instance!=null && SpeechBubble.Instance.displayState==SpeechBubble.DisplayState.WaitForSelection)return true;
                if(MapUI.Current!=null) {
                    var pause=pause_field.GetValue(MapUI.Current) as MapPauseUI;
                    if(pause!=null && pause.state!=AbstractPauseGUI.State.Unpaused && !UI.PrivatePause.Open)return true;
                }
            }
            return false;
        }}
        internal static bool BackContext {get {return MenuScene || NativePage || previousBackPage;}}
        internal static bool CanOpenLocalPause {get {
            if(SceneLoader.CurrentlyLoading || ClientMirror.Loading || NativePage || previousBackPage)return false;
            if(DisplayScene.StartsWith("scene_map",StringComparison.Ordinal))return Map.Current!=null;
            return InLevel && (Session.Role==Role.Client || (Level.Current.Started && !Level.Current.Ending));
        }}
        internal static bool InLevel {get {return Session.Role==Role.Client
            ? ClientMirror.Mirroring && !ClientMirror.Loading && DisplayScene.StartsWith("scene_level",StringComparison.Ordinal)
            : Level.Current!=null && CupheadLevelCamera.Current!=null;}}
        internal static bool AllowPause {get {
            if(!InLevel)return AllowMapPause;
            return !UI.LocalSettings.BlocksNativePause && !UI.Overlay.Visible && !UI.NativeOnlineMenu.IsOpen &&
                !SceneLoader.CurrentlyLoading && !ClientMirror.Loading;
        }}
        internal static bool AllowMapPause {get {
            return DisplayScene.StartsWith("scene_map",StringComparison.Ordinal) && !NativePage && !previousBackPage &&
                !UI.LocalSettings.BlocksNativePause && !UI.Overlay.Visible && !UI.NativeOnlineMenu.IsOpen && !SceneLoader.CurrentlyLoading;
        }}
        // Retain ownership for the closing frame, so one Esc cannot close a card and reopen pause underneath it.
        internal static void RememberBackPage() {previousBackPage=NativePage;}
        internal static void Send(Connection connection)
        {
            byte context=(byte)(Equipment?2:NativePage?1:0);
            int turn=context==2 && AbstractEquipUI.Current!=null?(int)equipmentSeat.GetValue(AbstractEquipUI.Current)+1:0;
            string title="", description="";
            ShopScene shop=ShopScene.Current;
            if(shop!=null) {
                int seat=(int)shopper_field.GetValue(shop);
                turn=seat+1;
                var players=(ShopScenePlayer[])players_field.GetValue(shop);
                if(seat>=0 && seat<3 && players!=null && seat<players.Length && players[seat]!=null && players[seat].items!=null) {
                    ReadSelection(players[seat]);
                    ReadableShop(players[seat]);
                    title=shopHeading;description=shopDescription;
                }
            }
            if(shop==null && displayedShopper is object){shop_texts.Clear();displayedShopper=null;displayedItem=null;}
            item_title=title;item_description=description;
            if(turn<1 || turn>3)turn=0;
            bool refresh=Time.unscaledTime-last_sent>=1f;
            if(turn==lastTurn && context==last_context && title==last_title && description==last_description && !refresh)return;
            // The original host draws its turn banner with OnGUI. It never appears in the captured canvas.
            // Keep the old NativeMenu packet intact so earlier readers still handle Back.
            if(turn!=lastTurn || (turn!=0 && (context!=last_context || refresh))) {
                var owner=new NetWriter(2);owner.U8(context);owner.U8((byte)turn);
                connection.SendReliable(MsgType.MenuTurn,owner);
                lastTurn=turn;
            }
            last_context=context;last_title=title;last_description=description;last_sent=Time.unscaledTime;
            var w=new NetWriter();w.U8(context);
            w.Str(NetWriter.UiLabel(title,8192));w.Str(NetWriter.UiLabel(description,8192));
            connection.SendUi(MsgType.NativeMenu,w);
        }
        internal static void Receive(NetReader r)
        {
            byte context=r.U8();string title=r.Str(),description=r.Str();
            if(r.Remaining!=0 || context>2)return;
            remote_context=context;item_title=title;item_description=description;
            // Three lines keep the wire shape of the existing heading and description intact.
            // Older hosts send a single line, so leave their original card visible.
            int first=title.IndexOf('\n'),second=title.IndexOf('\n',first+1);
            shopName=null;
            if(context==1 && first>0 && second>first) {
                shopName=title.Substring(0,first);
                shopPrice=title.Substring(first+1,second-first-1);
                shopSub=title.Substring(second+1);
                shopDescription=description;
            }
        }
        internal static void ReceiveTurn(NetReader r)
        {
            if(r.Remaining!=2)return;
            byte context=r.U8(),seat=r.U8();
            if(context>2 || seat>3)return;
            turnContext=context;turnSeat=seat;
            if(seat==0 || context==0){turnLabel=null;return;}
            turnLabel=(seat==Session.NativeSlot?"YOUR TURN    |    ":"")+CharacterSelection.SeatLabel(seat)+
                (context==2?"    EQUIPMENT":"    SHOP");
        }
        internal static void Reset()
        {
            previousBackPage=false;remote_context=turnContext=turnSeat=0;lastTurn=0;turnLabel=null;
            last_title=last_description=null;item_title=item_description="";
            shopName=null;displayedItem=null;displayedShopper=null;shop_texts.Clear();
        }
        private static void DrawGuestTurn()
        {
            if(turnLabel==null || turnContext!=remote_context || ClientMirror.Loading || !ClientMirror.Mirroring ||
                UI.LocalSettings.BlocksNativePause || UI.Overlay.Visible || Event.current.type!=EventType.Repaint)return;
            if(!DisplayScene.StartsWith(turnContext==2?"scene_map":"scene_shop",StringComparison.Ordinal))return;
            if(turnStyle==null || turnSkin!=GUI.skin) {
                turnSkin=GUI.skin;
                turnStyle=new GUIStyle(GUI.skin.box) {alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold};
            }
            turnStyle.fontSize=Mathf.Clamp(Screen.height/55,12,20);
            turnStyle.normal.textColor=turnSeat==Session.NativeSlot?new Color(1f,.86f,.36f):Color.white;
            float width=Mathf.Min(Screen.width-16,turnStyle.fontSize*23),height=turnStyle.fontSize+13;
            GUI.Box(new Rect((Screen.width-width)*.5f,4,width,height),turnLabel,turnStyle);
        }
        internal static void Draw()
        {
            if(Session.Role==Role.Client) {
                if(Event.current.type!=EventType.Repaint || UI.LocalSettings.Open || UI.Overlay.Visible || ClientMirror.Loading || !ClientMirror.Mirroring)return;
                DrawGuestTurn();
                if(remote_context==1 && DisplayScene.StartsWith("scene_shop",StringComparison.Ordinal))DrawShopPanel();
                return;
            }
            if(Event.current.type!=EventType.Repaint || UI.LocalSettings.Open || UI.Overlay.Visible || SceneLoader.CurrentlyLoading)return;
            ShopScene shop=ShopScene.Current;
            if(shop==null)return;
            int seat=(int)shopper_field.GetValue(shop);
            var players=(ShopScenePlayer[])players_field.GetValue(shop);
            if(seat<0 || seat>=3 || players==null || seat>=players.Length)return;
            var player=players[seat];
            if(player==null || !player.gameObject.activeInHierarchy || player.items==null)return;
            ReadSelection(player);
            DrawShopPanel();
        }
        private static void DrawShopPanel()
        {
            if(string.IsNullOrEmpty(shopName))return;
            Rect box=Letterbox.Pixels();
            float x=box.x+box.width*.047f, y=Screen.height-box.y-box.height*.316f;
            float w=box.width*.425f,h=box.height*.236f;
            if(w<1 || h<1)return;
            if(shopSkin!=GUI.skin || titleStyle==null || titleStyle.font==null || descStyle.font==null) {
                shopSkin=GUI.skin;
                titleStyle=Chalk("CupheadVogue-ExtraBold",new Color(1f,.94f,.77f));
                subStyle=Chalk("CupheadVogue-ExtraBold",Color.white);
                descStyle=Chalk("CupheadMemphis-Medium",new Color(.97f,.96f,.9f));
                priceStyle=Chalk("CupheadMemphis-Medium",new Color(1f,.81f,.32f));
            }
            var before=GUI.color;
            GUI.color=new Color(.36f,.25f,.18f,1);GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);
            GUI.color=new Color(.122f,.135f,.134f,1);GUI.DrawTexture(new Rect(x+2,y+2,w-4,h-4),Texture2D.whiteTexture);
            GUI.color=Color.white;
            ChalkLine(new Rect(x+w*.04f,y+h*.04f,w*.69f,h*.23f),shopName,titleStyle,h*.2f);
            ChalkLine(new Rect(x+w*.73f,y+h*.04f,w*.24f,h*.23f),shopPrice,priceStyle,h*.15f);
            ChalkLine(new Rect(x+w*.035f,y+h*.27f,w*.93f,h*.2f),shopSub,subStyle,h*.164f);
            ChalkLine(new Rect(x+w*.03f,y+h*.48f,w*.94f,h*.475f),shopDescription,descStyle,h*.148f);
            GUI.color=before;
        }
        private static GUIStyle Chalk(string face,Color color)
        {
            var style=new GUIStyle(GUI.skin.label){font=ClientMirror.FontForSdf(face+"-merged"),alignment=TextAnchor.MiddleCenter,
                padding=new RectOffset(),wordWrap=true,richText=true,clipping=TextClipping.Clip};
            style.normal.textColor=color;
            return style;
        }
        private static readonly GUIContent shopLine=new GUIContent();
        private static void ChalkLine(Rect rect,string value,GUIStyle style,float size)
        {
            if(string.IsNullOrEmpty(value))return;
            style.fontSize=Mathf.Max(9,Mathf.RoundToInt(size));
            shopLine.text=value;
            while(style.fontSize>9 && style.CalcHeight(shopLine,rect.width)>rect.height)style.fontSize--;
            GUI.Label(rect,shopLine,style);
        }
    }

    // Native cards remember only their opener. Online, the host must also be able to navigate or back out.
    [HarmonyPatch(typeof(AbstractMapSceneStartUI),"GetButtonDown")]
    internal static class OnlineMapCardInput
    {
        private static readonly FieldInfo opener=AccessTools.Field(typeof(AbstractMapSceneStartUI),"player");
        private static readonly MethodInfo able=AccessTools.PropertyGetter(typeof(AbstractMapSceneStartUI),"Able");
        private static bool Prefix(AbstractMapSceneStartUI __instance,CupheadButton button,ref bool __result)
        {
            if(Session.Role!=Role.Host)return true;
            __result=false;
            if(UI.LocalSettings.BlocksNativePause || UI.Overlay.Visible || !Rewired.ReInput.isReady || !(bool)able.Invoke(__instance,null))return false;
            var host=Rewired.ReInput.players.GetPlayer(0);
            if((host!=null && host.GetButtonDown((int)button)) || UI.LocalSettings.NativeMenuDirection((int)button,true)){__result=true;return false;}
            if(button==CupheadButton.Accept && !CharacterSelection.RequiresReady)return false;
            var owner=opener.GetValue(__instance) as Rewired.Player;
            __result=owner!=null && owner.id!=0 && owner.GetButtonDown((int)button);
            return false;
        }
    }

    // Keep the three-player implementation and DLC paths; remove its inherited eight-player controls.
    [HarmonyPatch]
    internal static class RemoveEightPlayerPanels
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(Cuphead8Mod),"EnsureDebugOverlay");
            yield return AccessTools.Method(typeof(Cuphead8Debug),"Update");
            yield return AccessTools.Method(typeof(Cuphead8Debug),"OnGUI");
            yield return AccessTools.Method(typeof(OptionsGUI),"AddDifficultyOption");
            yield return AccessTools.Method(typeof(OptionsGUI),"AddKeyboardPlayerOption");
        }
        private static bool Prefix() {return false;}
    }
    // ShopScene subscribes to the fade event in Awake. Unity still calls its delegate
    // after Freeze disables the component, revealing the guest's own stock over the host's.
    [HarmonyPatch(typeof(ShopScene),"OnLoaded")]
    internal static class MirrorShopStock
    {
        private static bool Prefix() { return !ClientMirror.Mirroring; }
    }

    [HarmonyPatch(typeof(Cuphead8Mod),"IsPlayable")]
    internal static class ThreeSeats
    {
        private static bool Prefix(PlayerId id,ref bool __result) {__result=(int)id>=0 && (int)id<3;return false;}
    }
    [HarmonyPatch(typeof(MapUICoins),"Update")]
    internal static class ThreeCoinCounters
    {
        private static bool Prefix(MapUICoins __instance)
        {
            if((int)__instance.playerId<3)return true;
            __instance.gameObject.SetActive(false);return false;
        }
    }
    [HarmonyPatch(typeof(PlayerManager),"SetPlayerCanJoin")]
    internal static class ThreeJoinSlots
    {
        private static void Postfix()
        {
            var slots=AccessTools.Field(typeof(PlayerManager),"playerSlots").GetValue(null) as Array;
            if(slots==null)return;
            for(int i=3;i<slots.Length;i++) {
                object slot=slots.GetValue(i);
                AccessTools.Field(slot.GetType(),"canJoin").SetValue(slot,false);
            }
        }
    }
}
