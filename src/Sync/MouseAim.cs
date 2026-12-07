// C# 7.3, Cuphead GOG 1.3.4 x64, BepInEx 5, Unity 2017.4.9.
using CupheadOnline.Net;
using HarmonyLib;
using UnityEngine;

namespace CupheadOnline.Sync
{
    internal static class MouseAim
    {
        private static readonly PadState local = new PadState();

        internal static bool Angle(PlayerId slot, Vector3 origin, out float angle)
        {
            angle = 0;
            if (CupheadLevelCamera.Current == null || Session.Role == Role.Client) return false;
            PadState state;
            if (slot == PlayerId.PlayerOne) { UI.LocalSettings.SampleAim(local); state = local; }
            else if (slot == PlayerId.PlayerTwo && RemoteInput.DriveHostPlayerTwo) state = RemoteInput.Remote.Latest;
            else if (slot == PlayerId.PlayerThree && RemoteInput.DriveHostPlayerThree) state = RemoteInput.RemoteThree.Latest;
            else return false;
            if (!state.MouseAim) return false;
            Camera cam = CupheadLevelCamera.Current.camera;
            if (cam == null) return false;
            Vector2 uv = state.MouseViewport;
            Vector3 target = cam.ViewportToWorldPoint(new Vector3(uv.x,uv.y,cam.WorldToViewportPoint(origin).z));
            Vector2 delta = target - origin;
            if (delta.sqrMagnitude < 1f) return false;
            angle = Mathf.Atan2(delta.y,delta.x) * Mathf.Rad2Deg;
            return true;
        }
        [HarmonyPatch(typeof(LevelPlayerWeaponManager), "GetBulletRotation")]
        private static class GroundShot
        {
            private static void Postfix(LevelPlayerWeaponManager __instance, ref float __result)
            {
                float angle;
                if (__instance.player != null && Angle(__instance.player.id,__instance.GetBulletPosition(),out angle)) __result=angle;
            }
        }
        [HarmonyPatch(typeof(LevelPlayerWeaponManager), "UpdateAim")]
        private static class GroundAim
        {
            private static void Postfix(LevelPlayerWeaponManager __instance, Transform ___aim)
            {
                float angle;
                if (__instance.player != null && ___aim != null && Angle(__instance.player.id,__instance.GetBulletPosition(),out angle))
                    ___aim.rotation=Quaternion.Euler(0f,0f,angle);
            }
        }
        [HarmonyPatch(typeof(PlaneWeaponPeashot), "fireBasic")]
        private static class PlaneShot { private static void Postfix(AbstractProjectile __result) { AimPlane(__result); } }
        [HarmonyPatch(typeof(PlaneWeaponPeashot), "fireEx")]
        private static class PlaneEx { private static void Postfix(AbstractProjectile __result) { AimPlane(__result); } }
        [HarmonyPatch(typeof(PlaneWeaponLaser), "fireBasic")]
        private static class PlaneLaser { private static void Postfix(AbstractProjectile __result) { AimPlane(__result); } }
        private static void AimPlane(AbstractProjectile shot)
        {
            float angle;
            if (shot != null && Angle(shot.PlayerId,shot.transform.position,out angle))
                shot.transform.rotation = Quaternion.Euler(0,0,angle);
        }
    }
}
