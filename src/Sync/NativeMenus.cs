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
        private static readonly FieldInfo players_field=AccessTools.Field(typeof(ShopScene),"eightPlayers");
        private static readonly MethodInfo item_getter=AccessTools.PropertyGetter(typeof(ShopScenePlayer),"CurrentItem");
        private static readonly string[] text_fields={"displayNameText","subText","descriptionText"};
        private static readonly FieldInfo[] text_members={AccessTools.Field(typeof(ShopScenePlayer),"displayNameText"),AccessTools.Field(typeof(ShopScenePlayer),"subText"),AccessTools.Field(typeof(ShopScenePlayer),"descriptionText")};
        private static readonly Dictionary<TMPro.TextMeshProUGUI,Text> shop_texts=new Dictionary<TMPro.TextMeshProUGUI,Text>();
        private sealed class ShopLabel {public Text text;public UiState state;public int frame;}
        private static readonly Dictionary<int,ShopLabel> shop_labels=new Dictionary<int,ShopLabel>();
        internal static void RecordShopText(Graphic graphic,UiState state)
        {
            Text text=graphic as Text;if(text==null || ShopScene.Current==null)return;
            bool owned=false;foreach(var candidate in shop_texts.Values)if(candidate==text){owned=true;break;}
            if(!owned)return;
            ShopLabel label;int id=text.GetInstanceID();
            if(!shop_labels.TryGetValue(id,out label)){label=new ShopLabel();shop_labels[id]=label;}
            label.text=text;label.state=state;label.frame=Time.frameCount;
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
            if(Level.Current!=null && PauseManager.state==PauseManager.State.Paused)return true;
            if(ShopScene.Current!=null || Equipment)return true;
            if(Map.Current!=null) {
                if(Map.Current.CurrentState!=Map.State.Ready)return true;
                if(MapDifficultySelectStartUI.Current!=null && MapDifficultySelectStartUI.Current.CurrentState!=AbstractMapSceneStartUI.State.Inactive)return true;
                if(MapConfirmStartUI.Current!=null && MapConfirmStartUI.Current.CurrentState!=AbstractMapSceneStartUI.State.Inactive)return true;
                if(MapBasicStartUI.Current!=null && MapBasicStartUI.Current.CurrentState!=AbstractMapSceneStartUI.State.Inactive)return true;
                if(SpeechBubble.Instance!=null && SpeechBubble.Instance.displayState==SpeechBubble.DisplayState.WaitForSelection)return true;
                if(MapUI.Current!=null) {
                    var pause=pause_field.GetValue(MapUI.Current) as MapPauseUI;
                    if(pause!=null && pause.state!=AbstractPauseGUI.State.Unpaused)return true;
                }
            }
            return false;
        }}
        internal static bool BackContext {get {return MenuScene || NativePage || previousBackPage;}}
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
            string title="", description="";
            ShopScene shop=ShopScene.Current;
            if(shop!=null) {
                int seat=(int)shopper_field.GetValue(shop);
                var players=(ShopScenePlayer[])players_field.GetValue(shop);
                if(seat>=0 && seat<3 && players!=null && players[seat]!=null && players[seat].items!=null && players[seat].items.Count>0) {
                    ReadableShop(players[seat]);
                    var item=(ShopSceneItem)item_getter.Invoke(players[seat],null);
                    if(item!=null){title=item.DisplayName+" - "+item.Subtext;description=item.Description.Replace("\\n","\n");}
                }
            }
            if(shop==null && shop_texts.Count>0){shop_texts.Clear();shop_labels.Clear();}
            item_title=title;item_description=description;
            if(context==last_context && title==last_title && description==last_description && Time.unscaledTime-last_sent<1f)return;
            last_context=context;last_title=title;last_description=description;last_sent=Time.unscaledTime;
            var w=new NetWriter();w.U8(context);w.Str(title);w.Str(description);
            connection.SendReliable(MsgType.NativeMenu,w);
        }
        internal static void Receive(NetReader r)
        {
            byte context=r.U8();string title=r.Str(),description=r.Str();
            if(r.Remaining!=0 || context>2)return;
            remote_context=context;item_title=title;item_description=description;
        }
        internal static void Reset() {previousBackPage=false;remote_context=0;last_title=last_description=null;item_title=item_description="";}
        internal static void Draw()
        {
            if(Session.Role!=Role.Host || item_title.Length==0 ||
                !SceneManager.GetActiveScene().name.StartsWith("scene_shop") || UI.LocalSettings.Open || UI.Overlay.Visible)return;
            // Draw P1's shop lettering using the same screen-space rectangles sent to guests.
            // This bypasses the inherited shop canvas's alpha-mask occlusion without touching input.
            Rect box=Letterbox.Pixels();int drawn=0;
            foreach(var label in shop_labels.Values) {
                if(label.text==null || !label.text.gameObject.activeInHierarchy || Time.frameCount-label.frame>2)continue;
                UiState state=label.state;
                var label_style=new GUIStyle(GUI.skin.label) {font=label.text.font,
                    fontSize=Mathf.Max(1,Mathf.RoundToInt(state.FontSize*box.height)),
                    alignment=(TextAnchor)state.Alignment,wordWrap=false,richText=state.RichText};
                label_style.normal.textColor=state.Color;
                GUI.Label(new Rect(box.x+state.CX*box.width-state.W*box.width/2,
                    Screen.height-(box.y+state.CY*box.height)-state.H*box.height/2,
                    state.W*box.width,state.H*box.height),state.Text,label_style);
                drawn++;
            }
            if(drawn>0)return;
            float width=Mathf.Min(780,Screen.width-48),height=Mathf.Clamp(Screen.height*.13f,78,130);
            var style=new GUIStyle(GUI.skin.box) {wordWrap=true, alignment=TextAnchor.MiddleCenter,fontSize=Mathf.Clamp(Screen.height/45,14,24)};
            style.normal.textColor=Color.white;
            GUI.Box(new Rect((Screen.width-width)/2,Screen.height-height-70,width,height),item_title+"\n"+item_description,style);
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
