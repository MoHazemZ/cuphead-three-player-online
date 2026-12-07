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
            if (!PlayerData.Initialized || !PlayerManager.DoesPlayerExist(PlayerId.PlayerOne)) return;
            try
            {
                if (PlayerManager.IsPlayerJoined(PlayerId.PlayerTwo)) joinedP2 = true;
                if (PlayerManager.IsPlayerJoined(PlayerId.PlayerThree)) joinedP3 = true;
                if (Session.SecondConnected && !joinedP2)
                {
                    if (PlayerManager.AddNextSharedKeyboardPlayer())
                    {
                        joinedP2 = true;
                        Plugin.Log.LogInfo("Network guest P2 joined the playable scene");
                    }
                    nextAttempt = Time.unscaledTime + 1f;
                }
                else if (Session.ThirdConnected && joinedP2 && !joinedP3)
                {
                    if (PlayerManager.AddNextSharedKeyboardPlayer())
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
            if (__result || Session.Role != Role.Host ||
                (!Session.SecondConnected && !Session.ThirdConnected)) return;
            string scene = SceneManager.GetActiveScene().name;
            if (scene.StartsWith("scene_level_", StringComparison.Ordinal) &&
                PlayerData.Initialized && PlayerManager.DoesPlayerExist(PlayerId.PlayerOne))
                __result = true;
        }
    }
}
