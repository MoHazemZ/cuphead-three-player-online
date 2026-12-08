// C# 7.3; Cuphead GOG 1.3.4 x64; BepInEx 5 / Unity 2017.4.9.
using HarmonyLib;
using UnityEngine;
namespace CupheadOnline.Sync
{
    [HarmonyPatch(typeof(AbstractProjectile),"OnCollisionDie")]
    internal static class ProjectileSafety
    {
        private static bool Prefix(AbstractProjectile __instance,GameObject hit)
        {
            if(__instance==null || hit==null || !__instance.CompareTag("PlayerProjectile"))return true;
            return hit.GetComponentInParent<AbstractPlayerController>()==null && hit.GetComponentInParent<LevelPlayerWeaponFiringHitbox>()==null;
        }
    }
}
