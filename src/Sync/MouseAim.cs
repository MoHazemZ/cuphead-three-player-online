// C# 7.3, Cuphead GOG 1.3.4 x64, BepInEx 5, Unity 2017.4.9.
using CupheadOnline.Net;
using HarmonyLib;
using UnityEngine;
using DirectionPose = LevelPlayerWeaponManager.Pose;

namespace CupheadOnline.Sync
{
    internal static class MouseAim
    {
        private static readonly PadState local = new PadState();
        private static readonly int lookX=Animator.StringToHash("LookX"),lookY=Animator.StringToHash("LookY"),
            moveX=Animator.StringToHash("MoveX"),locked=Animator.StringToHash("Locked");

        private static PadState Pointer(PlayerId slot)
        {
            if (Session.Role==Role.Client || CupheadLevelCamera.Current==null || CupheadTime.IsPaused() ||
                UI.LocalSettings.PartyPaused || SceneLoader.CurrentlyLoading)return null;
            if(slot==PlayerId.PlayerOne) { UI.LocalSettings.SampleAim(local); return local; }
            if(slot==PlayerId.PlayerTwo && RemoteInput.DriveHostPlayerTwo)return RemoteInput.Remote.Latest;
            if(slot==PlayerId.PlayerThree && RemoteInput.DriveHostPlayerThree)return RemoteInput.RemoteThree.Latest;
            return null;
        }

        private static bool Direction(PadState state,Vector3 origin,out Vector2 delta)
        {
            delta=Vector2.zero;
            Camera cam = CupheadLevelCamera.Current.camera;
            if (cam == null) return false;
            Vector2 uv = state.MouseViewport;
            Vector3 target = cam.ViewportToWorldPoint(new Vector3(uv.x,uv.y,cam.WorldToViewportPoint(origin).z));
            delta = target - origin;
            return delta.sqrMagnitude>=.01f;
        }
        private static bool Pose(LevelPlayerController player,out int x,out int y)
        {
            x=y=0;
            if(player==null || player.IsDead || !player.levelStarted || player.motor.Dashing || player.motor.Ducking ||
                (!player.motor.Locked && !player.input.actions.GetButton((int)CupheadButton.Shoot) &&
                 !player.input.actions.GetButton((int)CupheadButton.Super)))return false;
            var state=Pointer(player.id);
            Vector2 d;
            if(state==null || !state.MouseAim || !Direction(state,player.center,out d))return false;
            // Nearest native 45-degree pose. The motor still owns movement, duck and dash.
            float ax=Mathf.Abs(d.x),ay=Mathf.Abs(d.y);
            if(ax>=ay*.41421356f)x=d.x<0?-1:1;
            if(ay>=ax*.41421356f)y=(d.y<0?-1:1)*(player.motor.GravityReversed?-1:1);
            int run=(int)player.motor.LookDirection.x;
            // Never turn against the movement input. The grounded run has only forward and upper-diagonal poses.
            if(!player.motor.Locked && run!=0) {
                if(x*run<0 || (y<0 && player.motor.Grounded))y=0;
                x=run;
            }
            return true;
        }
        // HandleDash latches TrueLookDirection before applying any velocity on
        // the next physics step. The cursor pose only changes the visible facing.
        // Correct the latch once, leaving buffered input, speed and cooldown native.
        [HarmonyPatch(typeof(LevelPlayerMotor),"HandleDash")]
        private static class DashDirection
        {
            private static void Postfix(LevelPlayerMotor __instance,LevelPlayerMotor.DashManager ___dashManager)
            {
                if(___dashManager.state!=LevelPlayerMotor.DashManager.State.Start)return;
                var player=__instance.player;
                if(player==null || player.IsDead || !player.levelStarted)return;
                var state=Pointer(player.id);
                if(state==null || (!state.MouseAim && !state.MouseDash))return;
                // Standard aim keeps steering with the stick/keys when running, but
                // from a standstill the last visible pose beats a stale walk direction.
                if(!state.MouseDash && !__instance.Locked && (int)__instance.LookDirection.x!=0)return;
                Vector2 d;
                int sign=0;
                if(state.MouseDash && Direction(state,player.center,out d) && Mathf.Abs(d.x)>2f)
                    sign=d.x<0 ? -1 : 1;
                else if(player.animationController!=null) {
                    float facing=player.animationController.transform.localScale.x;
                    if(Mathf.Abs(facing)>.01f)sign=facing<0 ? -1 : 1;
                }
                if(sign!=0)___dashManager.direction=sign;
            }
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
                bool stationary=motor.Grounded && (motor.Locked || (int)motor.LookDirection.x==0);
                anim.SetInteger(lookX,x);
                anim.SetInteger(lookY,y);
                anim.SetBool(locked,stationary || motor.Locked);
                anim.SetInteger(moveX,stationary?0:(int)motor.LookDirection.x);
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
        [HarmonyPatch(typeof(LevelPlayerWeaponManager),"GetBulletPosition")]
        private static class GroundMuzzle
        {
            private static void Postfix(LevelPlayerWeaponManager __instance,ref Vector2 __result)
            {
                int x,y;
                var player=__instance.player;
                if(!Pose(player,out x,out y))return;
                var direction=y==0?DirectionPose.Forward:y>0?(x==0?DirectionPose.Up:DirectionPose.Up_D):
                    (x==0?DirectionPose.Down:DirectionPose.Down_D);
                var motor=player.motor;
                var pose=!motor.Grounded?DirectionPose.Jump:!motor.Locked && (int)motor.LookDirection.x!=0?
                    (y>0?DirectionPose.Up_D_R:DirectionPose.Forward_R):direction;
                var offset=LevelPlayerWeaponManager.ProjectilePosition.Get(pose,direction,player.stats.isChalice);
                var origin=__instance.transform.position;
                int facing=x==0?(__instance.transform.localScale.x<0?-1:1):x;
                __result=new Vector2(origin.x+offset.x*facing,origin.y+offset.y*motor.GravityReversalMultiplier);
            }
        }
        [HarmonyPatch(typeof(LevelPlayerWeaponManager),"GetBulletRotation")]
        private static class GroundShot
        {
            private static void Postfix(LevelPlayerWeaponManager __instance,ref float __result)
            {
                int x,y;
                if(Pose(__instance.player,out x,out y))
                    __result=Mathf.Atan2(y*__instance.player.motor.GravityReversalMultiplier,x)*Mathf.Rad2Deg;
            }
        }
    }
}
