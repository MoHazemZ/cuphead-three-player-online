// C# 7.3; Cuphead GOG 1.3.4 x64; BepInEx 5 / Unity 2017.4.9.
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace CupheadOnline.Sync
{
    [HarmonyPatch]
    internal static class RemoveReplacementHealthBoxes
    {
        private static System.Collections.Generic.IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(LevelHUDPlayerHealth),"CreateStableHealthDisplay");
            yield return AccessTools.Method(typeof(LevelHUDPlayerHealth),"CreatePlayerMarker");
        }
        private static bool Prefix() { return false; }
    }
    // Restore the verified stock 1.3.4 animator path; the extended assembly substitutes Arial boxes.
    [HarmonyPatch(typeof(LevelHUDPlayerHealth),"Init")]
    internal static class NativeHealthInit
    {
        private static void Postfix(LevelHUDPlayerHealth __instance)
        {
            foreach(Transform child in __instance.transform)
                if(child.name=="StableHealthBackground" || child.name=="StableHealthText" || child.name=="PlayerColorMarker")child.gameObject.SetActive(false);
            __instance.GetComponent<Image>().enabled=true;
            __instance.animator.enabled=true;
        }
    }
    [HarmonyPatch(typeof(LevelHUDPlayerHealth),"OnHealthChanged")]
    internal static class NativeHealthChanged
    {
        private static bool Prefix(LevelHUDPlayerHealth __instance,int health)
        {
            var player=(AbstractPlayerController)AccessTools.PropertyGetter(typeof(AbstractLevelHUDComponent),"_player").Invoke(__instance,null);
            if(player==null)return true;
            __instance.GetComponent<Image>().enabled=true;
            __instance.animator.enabled=true;
            __instance.animator.SetInteger("Health",Mathf.Clamp(health,0,player.stats.HealthMax));
            __instance.animator.Play("Entry");
            var last=AccessTools.Field(typeof(LevelHUDPlayerHealth),"lastHealth");
            if((int)last.GetValue(__instance)!=health)AccessTools.Method(typeof(LevelHUDPlayerHealth),"OnChangedHealth").Invoke(__instance,null);
            last.SetValue(__instance,health);
            return false;
        }
    }
    [HarmonyPatch(typeof(LevelHUDPlayerHealth),"ChangedHealthTween")]
    internal static class NativeHealthFlash
    {
        private static void Postfix(LevelHUDPlayerHealth __instance,float value)
        { __instance.GetComponent<Image>().color=Color.Lerp(Color.white,Color.gray,value); }
    }
    [HarmonyPatch(typeof(LevelHUDPlayer),"SetupEightPlayerLayout")]
    internal static class ThreePlayerHudLayout
    {
        private static bool Prefix(LevelHUDPlayer __instance,PlayerId id)
        {
            if((int)id<0 || (int)id>=3){__instance.gameObject.SetActive(false);return false;}
            __instance.ResetPosition();
            __instance.name="Player"+((int)id+1)+"HUD";
            var rect=(RectTransform)__instance.transform;
            rect.anchorMin=rect.anchorMax=new Vector2((int)id/3f,0);
            rect.pivot=Vector2.zero;
            rect.anchoredPosition=new Vector2(24,16);
            rect.localScale=Vector3.one;
            return false;
        }
    }
}
