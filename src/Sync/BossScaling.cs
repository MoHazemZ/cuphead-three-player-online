// C# 7.3, Cuphead.exe GOG 1.3.4 x64, BepInEx 5, Unity 2017.4.9f1.
using System;
using CupheadOnline.Net;
using HarmonyLib;
using UnityEngine;

namespace CupheadOnline.Sync
{
    // Cuphead scales effective enemy health at projectile creation. Do not rewrite
    // timeline damage, phase boundaries, or the damage a player takes.
    [HarmonyPatch(typeof(PlayerManager),"get_DamageMultiplier")]
    internal static class BossScaling
    {
        private static Level checkedLevel;
        private static bool supported;
        internal static bool IsBoss(Levels id)
        {
            return Array.IndexOf(Level.world1BossLevels,id)>=0 || Array.IndexOf(Level.world2BossLevels,id)>=0 ||
                Array.IndexOf(Level.world3BossLevels,id)>=0 || Array.IndexOf(Level.world4BossLevels,id)>=0 ||
                Array.IndexOf(Level.world4MiniBossLevels,id)>=0 || Array.IndexOf(Level.worldDLCBossLevelsWithSaltbaker,id)>=0 ||
                id==Levels.Graveyard;
        }
        private static float Health(int players)
        {
            switch(Cuphead8Mod.Difficulty) {
                case Cuphead8Mod.MultiplayerDifficulty.Easy: return Cuphead8Mod.GetEasyEnemyMultiplier(players);
                case Cuphead8Mod.MultiplayerDifficulty.Hard:
                case Cuphead8Mod.MultiplayerDifficulty.Extreme: return players;
                default: return Cuphead8Mod.GetDefaultEnemyMultiplier(players);
            }
        }
        private static float Target()
        {
            if(UI.PartyOptions.Custom.Value)return UI.PartyOptions.Health.Value/100f;
            float solo=Health(1),duo=Health(2);
            return Mathf.Max(Health(3),duo+(duo-solo));
        }
        private static void Postfix(ref float __result)
        {
            if(!Session.IsHost || !Plugin.HarderBosses.Value || !Session.SecondConnected || !Session.ThirdConnected)return;
            var level=Level.Current;
            if(level==null || !level.PlayersCreated || level.Ending)return;
            if(checkedLevel!=level) {
                checkedLevel=level;
                supported=level.LevelType==Level.Type.Battle && IsBoss(level.CurrentLevel);
            }
            if(!supported || !PlayerManager.IsPlayerJoined(PlayerId.PlayerTwo) ||
                !PlayerManager.IsPlayerJoined(PlayerId.PlayerThree) || PlayerManager.TotalCount!=3)return;
            // Count is live (not lobby size). Falling through uses the exact native
            // 1P/2P result, including every revive and any existing difficulty preset.
            if(Plugin.EaseBosses.Value && PlayerManager.Count<3)return;
            __result=1f/Target();
        }
        internal static void Draw()
        {
            if(Session.Role!=Role.Host || !Session.ThirdMode)return;
            GUILayout.Label("BOSS DIFFICULTY   /   HOST");
            float solo=Health(1),duo=Health(2),trio=Target();
            Plugin.HarderBosses.Value=GUILayout.Toggle(Plugin.HarderBosses.Value,
                "Harder 3P bosses   ("+trio.ToString("0.##")+"x effective HP)");
            bool previous=GUI.enabled;
            GUI.enabled=previous && Plugin.HarderBosses.Value;
            Plugin.EaseBosses.Value=GUILayout.Toggle(Plugin.EaseBosses.Value,
                "Scale down on death and back up on revive");
            UI.PartyOptions.Custom.Value=GUILayout.Toggle(UI.PartyOptions.Custom.Value,"Custom 3P health multiplier");
            if(UI.PartyOptions.Custom.Value)
                UI.PartyOptions.Slider("HP vs. solo",UI.PartyOptions.Health,200,600,"%",5);
            GUI.enabled=previous;
            GUILayout.Label(!Plugin.HarderBosses.Value?"Game defaults. Solo and two-player fights always stay unchanged.":
                Plugin.EaseBosses.Value?string.Format("Alive: 1 = {0:0.##}x    2 = {1:0.##}x    3 = {2:0.##}x",solo,duo,trio):
                "Stays at "+trio.ToString("0.##")+"x while all three are in the fight, even after a KO.");
        }
    }
}
