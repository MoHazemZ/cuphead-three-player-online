// C# 7.3; Cuphead 1.3.4 GOG x64 with multiplayer assembly; BepInEx 5 on Unity 2017.4.9.
using System;
using CupheadOnline.Net;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CupheadOnline.Sync
{
    /// <summary>Register network guests through the game's own join path, including its level spawn event.</summary>
    public static class RemoteJoin
    {
        private static float nextAttempt;
        private static string currentScene;
        private static bool joinedP2;
        private static bool joinedP3;

        public static void ResetSlot(int slot)
        {
            if (slot == 2) joinedP2 = false;
            if (slot == 3) joinedP3 = false;
        }

        private static int joining_slot = -1;
        private static bool JoinSlot(int seat)
        {
            joining_slot = seat - 1;
            try { return PlayerManager.AddNextSharedKeyboardPlayer(); }
            finally { joining_slot = -1; }
        }
        [HarmonyPatch(typeof(PlayerManager), "GetNextSharedKeyboardSlot")]
        private static class ExactSlot
        {
            private static bool Prefix(ref int __result)
            {
                if (joining_slot >= 1) { __result = joining_slot; return false; }
                for (int i=1;i<3;i++) if (!PlayerManager.IsPlayerJoined((PlayerId)i))
                { __result=i;return false; }
                __result=-1;return false;
            }
        }

        public static void Tick()
        {
            if (Session.Role != Role.Host || Time.unscaledTime < nextAttempt) return;
            string scene = SceneManager.GetActiveScene().name;
            if (scene != currentScene)
            {
                currentScene = scene;
                joinedP2 = false;
                joinedP3 = false;
            }
            if (!scene.StartsWith("scene_map", StringComparison.Ordinal) &&
                !scene.StartsWith("scene_level_", StringComparison.Ordinal)) return;
            // A native level entrance owns its own Pause/Unpause pair. Do not
            // start one on top of a menu, countdown, or another guest's entrance.
            if (!PlayerData.Initialized || SceneLoader.CurrentlyLoading || UI.LocalSettings.PartyPaused ||
                PauseManager.state==PauseManager.State.Paused) return;
            bool on_map = Map.Current != null && Map.Current.players != null &&
                Map.Current.players.Length > 0 && Map.Current.players[0] != null;
            if (!on_map && !PlayerManager.DoesPlayerExist(PlayerId.PlayerOne)) return;
            try
            {
                // The game may release a native controller without a scene change.
                // Wait a frame before reclaiming it so PlayerLeave can finish.
                bool wasP2 = joinedP2, wasP3 = joinedP3;
                joinedP2 = PlayerManager.IsPlayerJoined(PlayerId.PlayerTwo);
                joinedP3 = PlayerManager.IsPlayerJoined(PlayerId.PlayerThree);
                if (Session.SecondConnected && !joinedP2 && !wasP2)
                {
                    if (JoinSlot(2))
                    {
                        joinedP2 = true;
                        Plugin.Log.LogInfo("Network guest P2 joined the playable scene");
                    }
                    nextAttempt = Time.unscaledTime + 1f;
                }
                else if (Session.ThirdConnected && !joinedP3 && !wasP3)
                {
                    if (JoinSlot(3))
                    {
                        joinedP3 = true;
                        Plugin.Log.LogInfo("Network guest P3 joined the playable scene");
                    }
                    nextAttempt = Time.unscaledTime + 1f;
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning("Network player join failed: " + ex.Message);
                nextAttempt = Time.unscaledTime + 2f;
            }
        }
    }

    [HarmonyPatch(typeof(PlayerManager), "get_CanAddSharedKeyboardPlayer")]
    internal static class RemoteLevelJoinPatch
    {
        [HarmonyPostfix]
        private static void Postfix(ref bool __result)
        {
            if (Session.Role != Role.Host ||
                (!Session.SecondConnected && !Session.ThirdConnected)) return;
            string scene = SceneManager.GetActiveScene().name;
            if (scene.StartsWith("scene_level_", StringComparison.Ordinal) &&
                PlayerData.Initialized && PlayerManager.DoesPlayerExist(PlayerId.PlayerOne))
                __result = true;
            if (PlayerManager.IsPlayerJoined(PlayerId.PlayerTwo) && PlayerManager.IsPlayerJoined(PlayerId.PlayerThree)) __result=false;
        }
    }
}
