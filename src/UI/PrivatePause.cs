// C# 7.3, Cuphead GOG 1.3.4 x64, BepInEx 5 / Unity 2017.4.9.
using System;
using System.Reflection;
using CupheadOnline.Net;
using CupheadOnline.Sync;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace CupheadOnline.UI
{
    // Guests render a mirror with level Start disabled. Instantiate only the game's own menu and options prefabs.
    internal static class PrivatePause
    {
        private static readonly FieldInfo items=AccessTools.Field(typeof(LevelPauseGUI),"menuItems");
        private static readonly FieldInfo optionsField=AccessTools.Field(typeof(LevelPauseGUI),"options");
        private static readonly FieldInfo forceDisabled=AccessTools.Field(typeof(LevelPauseGUI),"forceDisablePause");
        private static readonly FieldInfo towerField=AccessTools.Field(typeof(LevelPauseGUI),"restartTowerConfirm");
        private static readonly MethodInfo setState=AccessTools.PropertySetter(typeof(AbstractPauseGUI),"state");
        private static readonly MethodInfo setSelection=AccessTools.PropertySetter(typeof(LevelPauseGUI),"selection");
        private static readonly MethodInfo getSelection=AccessTools.PropertyGetter(typeof(LevelPauseGUI),"selection");
        private static readonly MethodInfo show=AccessTools.Method(typeof(AbstractPauseGUI),"ShowImmediate");
        private static readonly MethodInfo hide=AccessTools.Method(typeof(AbstractPauseGUI),"HideImmediate");
        private static LevelPauseGUI menu;
        private static OptionsGUI options;
        private static Component tower;
        private static GameObject guestRoot;
        private static int openedFrame;
        private static bool active;
        internal static bool Open {get {return active;}}

        internal static bool IsPrivate(Transform t)
        {
            return active && ((Cuphead.Current!=null && Cuphead.Current.controlMapper!=null && t.IsChildOf(Cuphead.Current.controlMapper.transform)) ||
                (menu!=null && t.IsChildOf(menu.transform)) ||
                (options!=null && t.IsChildOf(options.transform)) || (tower!=null && t.IsChildOf(tower.transform)));
        }
        private static void PrepareGuest(bool map)
        {
            if(guestRoot!=null && menu!=null && options!=null)return;
            Component source=map?(Component)Map.Current.MapResources.mapUI:Level.Current.LevelResources.levelGUI;
            var pausePrefab=(LevelPauseGUI)AccessTools.Field(source.GetType(),map?"pauseUI":"pause").GetValue(source);
            var optionsPrefab=(OptionsGUI)AccessTools.Field(source.GetType(),"optionsPrefab").GetValue(source);
            guestRoot=new GameObject("Local game menu",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
            var canvas=guestRoot.GetComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.additionalShaderChannels=AdditionalCanvasShaderChannels.TexCoord1 |
                AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
            canvas.sortingOrder=32000;
            var scaler=guestRoot.GetComponent<CanvasScaler>();
            scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1280,720);
            scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            menu=Object.Instantiate(pausePrefab,guestRoot.transform,false);
            options=Object.Instantiate(optionsPrefab,guestRoot.transform,false);
            options.gameObject.SetActive(true);
            menu.gameObject.SetActive(true);
            menu.Init(false,options,null);
            var entries=(Text[])items.GetValue(menu);
            for(int i=0;i<entries.Length;i++)entries[i].gameObject.SetActive(i==0 || i==2 || i==3 || i==4);
            var localizer=entries[4].GetComponent<LocalizationHelper>();
            if(localizer!=null)localizer.enabled=false;
            entries[4].text="LEAVE GAME";
        }
        private static void Begin()
        {
            bool map=Map.Current!=null && !NativeMenus.InLevel;
            if(Session.Role==Role.Client)PrepareGuest(map);
            else {
                menu=map?(LevelPauseGUI)AccessTools.Field(typeof(MapUI),"pauseUI").GetValue(MapUI.Current):
                    (LevelPauseGUI)AccessTools.Field(typeof(LevelGUI),"pause").GetValue(LevelGUI.Current);
                if(menu==null || (bool)forceDisabled.GetValue(menu))return;
                options=(OptionsGUI)optionsField.GetValue(menu);
                tower=towerField.GetValue(menu) as Component;
                // The base Remove Player action removes an arbitrary slot and leaves its network connection live.

            }
            if(menu.state!=AbstractPauseGUI.State.Unpaused || options==null)return;
            if(Session.Role==Role.Host)HostParty.Begin((Text[])items.GetValue(menu));
            openedFrame=Time.frameCount;
            setSelection.Invoke(menu,new object[]{0});
            show.Invoke(menu,null);
            setState.Invoke(menu,new object[]{AbstractPauseGUI.State.Paused});
            active=true;
            LocalSettings.UpdatePause();
        }
        private static void Close()
        {
            if(!active)return;
            HostParty.End();
            active=false;
            if(menu!=null) {
                hide.Invoke(menu,null);
                setState.Invoke(menu,new object[]{AbstractPauseGUI.State.Unpaused});
            }
            LocalSettings.UpdatePause();
        }
        internal static void Reset()
        {
            if(active && menu!=null) {
                hide.Invoke(menu,null);
                setState.Invoke(menu,new object[]{AbstractPauseGUI.State.Unpaused});
            }
            HostParty.End();
            active=false;
            if(guestRoot!=null)Object.Destroy(guestRoot);
            guestRoot=null;menu=null;options=null;tower=null;
        }
        internal static void CheckScene()
        {
            if(active && (menu==null || SceneLoader.CurrentlyLoading || ClientMirror.Loading))Close();
        }
        internal static void Tick()
        {
            if(Session.Role==Role.None || active || PersonalMenus.OwnsBack)return;
            if(!LocalSettings.MenuButton(CupheadButton.Pause,true) || !NativeMenus.CanOpenLocalPause)return;
            try { Begin(); }
            catch(Exception ex) {Reset();Plugin.Log.LogError("Cannot open the local game menu: "+ex);}
        }
        [HarmonyPatch(typeof(AbstractPauseGUI),"UpdateInput")]
        private static class StopSharedOpen
        {
            private static bool Prefix(AbstractPauseGUI __instance)
            {
                return Session.Role==Role.None || (!(__instance is LevelPauseGUI) && !(__instance is MapEquipUI));
            }
        }
        [HarmonyPatch(typeof(AbstractPauseGUI),"Unpause")]
        private static class Resume
        {
            private static bool Prefix(AbstractPauseGUI __instance)
            {
                if(!active || __instance!=menu)return true;
                if(HostParty.Back()){setSelection.Invoke(menu,new object[]{0});return false;}
                Close();return false;
            }
        }
        [HarmonyPatch(typeof(LevelPauseGUI),"Select")]
        private static class Select
        {
            private static bool Prefix(LevelPauseGUI __instance)
            {
                if(!active || __instance!=menu)return true;
                int index=(int)getSelection.Invoke(menu,null);
                if(HostParty.Select(index)){setSelection.Invoke(menu,new object[]{0});return false;}
                if(index==0 || index==2 || index==3)return true;
                if(Session.Role==Role.Client) {
                    if(index==4){Close();Session.Stop("you disconnected");}
                    return false;
                }
                if(LocalSettings.OtherPause)return false;
                return true;
            }
        }
        // Only this computer may navigate its open menu, even when another player's pause bit is set.
        [HarmonyPatch]
        private static class LocalMenuInput
        {
            private static System.Collections.Generic.IEnumerable<MethodBase> TargetMethods()
            {
                foreach(var type in new[]{typeof(AbstractPauseGUI),typeof(OptionsGUI),typeof(RestartTowerConfirmGUI)}) {
                    yield return AccessTools.Method(type,"GetButtonDown");
                    yield return AccessTools.Method(type,"GetButton");
                }
            }
            private static bool Prefix(Component __instance,MethodBase __originalMethod,CupheadButton __0,ref bool __result)
            {
                if(!active || (__instance!=menu && __instance!=options && __instance!=tower))return true;
                __result=Time.frameCount!=openedFrame && LocalSettings.MenuButton(__0,__originalMethod.Name=="GetButtonDown");
                return false;
            }
        }
    }
}
