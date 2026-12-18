// C# 7.3, Cuphead.exe GOG 1.3.4 x64, BepInEx 5, Unity 2017.4.9f1.
using System;
using System.Collections.Generic;
using System.Reflection;
using CupheadOnline.Net;
using CupheadOnline.Sync;
using HarmonyLib;
using Rewired;
using Rewired.UI.ControlMapper;
using UnityEngine;

namespace CupheadOnline.UI
{
    internal static class SeatControls
    {
        private static bool Online {get {return Session.Role!=Role.None;}}
        // Every PC reads its own Rewired player zero, even when it sends input for P2/P3.
        private static int previousSeat=-1;
        internal static void UpdateSeat()
        {
            int seat=Online?(Session.Role==Role.Host?1:Session.ClientSlot):0;
            if(previousSeat==seat)return;
            previousSeat=seat;
            if(Cuphead.Current==null || Cuphead.Current.controlMapper==null || !Cuphead.Current.controlMapper.isOpen)return;
            if(!Online)Cuphead.Current.controlMapper.Close(true);
            else Labels(Cuphead.Current.controlMapper);
        }
        private static int Limit {get {return Online?1:3;}}
        [HarmonyPatch(typeof(ControlMapper),"DrawPlayersGroup")]
        private static class Players
        {
            private static void Prefix(ControlMapper __instance,ref int ___playerCount)
            {
                ___playerCount=Math.Min(ReInput.players.playerCount,Limit);
                if(__instance.currentPlayerId>=Limit)__instance.currentPlayerId=0;
            }
            private static void Postfix(ControlMapper __instance) {Labels(__instance);}
        }
        [HarmonyPatch(typeof(ControlMapper),"UpdatePlayerButtonColors")]
        private static class Refresh
        {
            private static void Postfix(ControlMapper __instance){Labels(__instance);}
        }
        internal static void Labels(ControlMapper mapper)
        {
            if(mapper==null)return;
            foreach(var item in mapper.GetComponentsInChildren<ButtonInfo>(true)) {
                if(item.identifier=="PlayerColor")item.gameObject.SetActive(false);
                if(item.identifier!="PlayerSelection")continue;
                if(item.intData>=Limit){item.gameObject.SetActive(false);continue;}
                var rect=item.transform as RectTransform;
                if(rect!=null) {
                    rect.anchoredPosition=new Vector2(0,-40*item.intData);
                    rect.sizeDelta=new Vector2(Online?315:205,38);
                }
                if(Online && item.text!=null) {
                    item.text.text=CharacterSelection.SeatLabel(Session.Role==Role.Host?1:Session.NativeSlot);
                    item.text.color=Color.white;
                }
            }
        }
        [HarmonyPatch(typeof(ControlMapper),"OnPlayerSelected")]
        private static class Select
        {
            private static bool Prefix(int playerId){return playerId>=0 && playerId<Limit;}
        }
        [HarmonyPatch]
        private static class Shared
        {
            private static IEnumerable<MethodBase> TargetMethods() {
                yield return AccessTools.Method(typeof(PlayerManager),"PrepareSharedKeyboardControls");
                yield return AccessTools.Method(typeof(PlayerManager),"RestoreSharedKeyboardAssignments");
            }
            private static bool Prefix(){return !Online;}
        }
        [HarmonyPatch]
        private static class Conflicts
        {
            private static IEnumerable<MethodBase> TargetMethods() {
                foreach(var name in new[]{"HasElementAssignmentConflicts","ShowElementAssignmentConflictWindow","OnElementAssignmentConflictReplaceConfirmed"})
                    yield return AccessTools.Method(typeof(ControlMapper),name);
            }
            private static void Prefix(ref bool skipOtherPlayers){if(Online)skipOtherPlayers=true;}
        }
        [HarmonyPatch(typeof(ControlMapper),"OnRestoreDefaultsConfirmed")]
        private static class Restore
        {
            private static void Prefix(ControlMapper __instance,out Action __state)
            {
                __state=__instance.restoreDefaultsDelegate;
                if(!Online)return;
                var mapper=__instance;
                mapper.restoreDefaultsDelegate=delegate {
                    var maps=ReInput.players.GetPlayer(0).controllers.maps;
                    if(mapper.showKeyboard)maps.LoadDefaultMaps(ControllerType.Keyboard);
                    if(mapper.showMouse)maps.LoadDefaultMaps(ControllerType.Mouse);
                    if(mapper.showControllers)maps.LoadDefaultMaps(ControllerType.Joystick);
                };
            }
            private static void Finalizer(ControlMapper __instance,Action __state)
            {
                __instance.restoreDefaultsDelegate=__state;
            }
        }
    }
}
