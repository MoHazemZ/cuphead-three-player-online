// C# 7.3, Cuphead GOG 1.3.4 x64, BepInEx 5, Unity 2017.4.9.
using CupheadOnline.Net;
using HarmonyLib;
using UnityEngine;

namespace CupheadOnline.Sync
{
    internal static class MouseAim
    {
        private static readonly PadState local = new PadState();
        private static readonly int lookX=Animator.StringToHash("LookX"),lookY=Animator.StringToHash("LookY"),
            moveX=Animator.StringToHash("MoveX"),locked=Animator.StringToHash("Locked");

        private static bool Direction(PlayerId slot,Vector3 origin,out Vector2 delta)
        {
            delta=Vector2.zero;
            if (CupheadLevelCamera.Current == null || Session.Role == Role.Client || PauseManager.state==PauseManager.State.Paused) return false;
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
            delta = target - origin;
            return delta.sqrMagnitude>=.01f;
        }
        internal static bool Angle(PlayerId slot, Vector3 origin, out float angle)
        {
            Vector2 delta;
            bool valid=Direction(slot,origin,out delta);
            angle=valid?Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg:0;
            return valid;
        }
        private static bool Pose(LevelPlayerController player,out int x,out int y)
        {
            x=y=0;
            Vector2 d;
            if(player==null || player.IsDead || !player.levelStarted || player.motor.Dashing ||
                !Direction(player.id,player.center,out d))return false;
            // Nearest native 45-degree pose. The motor still owns movement, duck and dash.
            float ax=Mathf.Abs(d.x),ay=Mathf.Abs(d.y);
            if(ax>=ay*.41421356f)x=d.x<0?-1:1;
            if(ay>=ax*.41421356f)y=(d.y<0?-1:1)*(player.motor.GravityReversed?-1:1);
            return true;
        }
        [HarmonyPatch(typeof(LevelPlayerAnimationController),"Update")]
        private static class FaceCursor
        {
            private static void Postfix(LevelPlayerAnimationController __instance,bool ___hitAnimation,bool ___super)
            {
                var player=__instance.player;
                int x,y;
                if(___hitAnimation || ___super || !Pose(player,out x,out y) || player.motor.IsUsingSuperOrEx)return;
                var motor=player.motor;
                var anim=__instance.animator;
                if(anim==null || !anim.enabled)return;
                if(x!=0) {
                    var scale=__instance.transform.localScale;
                    scale.x=Mathf.Abs(scale.x)*x;
                    __instance.transform.localScale=scale;
                }
                if(motor.Ducking)return;
                bool stationary=motor.Grounded && (motor.Locked || (int)motor.MoveDirection.x==0);
                anim.SetInteger(lookX,x);
                anim.SetInteger(lookY,y);
                anim.SetBool(locked,stationary || motor.Locked);
                anim.SetInteger(moveX,stationary?0:(int)motor.MoveDirection.x);
                int layer=player.stats.isChalice?5:1;
                anim.SetLayerWeight(layer+1,y>0?anim.GetLayerWeight(layer):0f);
            }
        }
        [HarmonyPatch(typeof(LevelPlayerWeaponManager),"GetDirectionPose")]
        private static class ShotPose
        {
            private static void Postfix(LevelPlayerWeaponManager __instance,ref LevelPlayerWeaponManager.Pose __result)
            {
                int x,y;
                if(!Pose(__instance.player,out x,out y))return;
                __result=y==0?LevelPlayerWeaponManager.Pose.Forward:
                    y>0?(x==0?LevelPlayerWeaponManager.Pose.Up:LevelPlayerWeaponManager.Pose.Up_D):
                    (x==0?LevelPlayerWeaponManager.Pose.Down:LevelPlayerWeaponManager.Pose.Down_D);
            }
        }
        private static Vector2 Muzzle(Vector3 origin,Vector2 delta,float reach)
        {
            // Keep the spawn between the player and even a very close pointer.
            return (Vector2)origin+delta.normalized*Mathf.Min(reach,delta.magnitude*.7f);
        }
        [HarmonyPatch(typeof(LevelPlayerWeaponManager), "GetBulletPosition")]
        private static class GroundMuzzle
        {
            private static void Postfix(LevelPlayerWeaponManager __instance,ref Vector2 __result)
            {
                if(__instance.player==null)return;
                Vector3 origin=__instance.player.center;Vector2 delta;
                if(Direction(__instance.player.id,origin,out delta))__result=Muzzle(origin,delta,35f);
            }
        }
        [HarmonyPatch(typeof(LevelPlayerWeaponManager), "GetBulletRotation")]
        private static class GroundShot
        {
            private static void Postfix(LevelPlayerWeaponManager __instance, ref float __result)
            {
                float angle;
                if (__instance.player != null && Angle(__instance.player.id,__instance.player.center,out angle)) __result=angle;
            }
        }
        [HarmonyPatch(typeof(LevelPlayerWeaponManager), "UpdateAim")]
        private static class GroundAim
        {
            private static void Postfix(LevelPlayerWeaponManager __instance, Transform ___aim)
            {
                float angle;
                if (__instance.player != null && ___aim != null && Angle(__instance.player.id,__instance.player.center,out angle))
                    ___aim.rotation=Quaternion.Euler(0f,0f,angle);
            }
        }
        [HarmonyPatch(typeof(WeaponPeashot), "fireBasic")]
        private static class GroundPeashot
        {
            private static void Postfix(AbstractProjectile __result)
            {
                // Peashot adds a cycling vertical offset after creation. Keep the mouse ray consistent.
                if(__result!=null)Align(__result,35f);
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
            if(shot!=null)Align(shot,55f);
        }
        private static void Align(AbstractProjectile shot,float reach)
        {
            if(Session.Role==Role.Client || (uint)shot.PlayerId>=3u)return;
            var player=PlayerManager.GetPlayer(shot.PlayerId);
            Vector2 delta;
            if(player==null || !Direction(player.id,player.center,out delta))return;
            Vector2 point=Muzzle(player.center,delta,reach);
            shot.transform.position=new Vector3(point.x,point.y,shot.transform.position.z);
            shot.transform.rotation=Quaternion.Euler(0,0,Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg);
        }
    }
}
