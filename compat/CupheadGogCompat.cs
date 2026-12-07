// C#; Cuphead 1.3.4 GOG x64; BepInEx 5 on Unity 2017.4.9.
using System;
using System.Reflection;
using BepInEx;
using Galaxy.Api;
using HarmonyLib;

namespace CupheadGogCompat
{
    [BepInPlugin("local.cuphead.gog.compat", "Cuphead GOG multiplayer compatibility", "1.0.0")]
    public sealed class CupheadGogCompat : BaseUnityPlugin
    {
        private Harmony harmony;
        private static CupheadGogCompat instance;
        private static bool dlc_logged;

        private void Awake()
        {
            instance = this;
            Type steam_manager = AccessTools.TypeByName("SteamManager");
            MethodInfo original = steam_manager == null ? null : AccessTools.Method(steam_manager, "Awake");
            MethodInfo prefix = typeof(CupheadGogCompat).GetMethod("skip_steam_awake", BindingFlags.NonPublic | BindingFlags.Static);
            MethodInfo dlc_method = AccessTools.Method(typeof(DLCManager), "DLCEnabled");
            MethodInfo dlc_prefix = typeof(CupheadGogCompat).GetMethod("gog_dlc_enabled", BindingFlags.NonPublic | BindingFlags.Static);
            MethodInfo store_method = AccessTools.Method(typeof(DLCManager), "CanRedirectToStore");
            MethodInfo store_prefix = typeof(CupheadGogCompat).GetMethod("disable_steam_store", BindingFlags.NonPublic | BindingFlags.Static);
            if (original == null || prefix == null || dlc_method == null || dlc_prefix == null || store_method == null || store_prefix == null)
            {
                Logger.LogError("Expected GOG/Steam compatibility methods were not found; patch inactive.");
                return;
            }

            harmony = new Harmony("local.cuphead.gog.compat");
            harmony.Patch(original, new HarmonyMethod(prefix));
            harmony.Patch(dlc_method, new HarmonyMethod(dlc_prefix));
            harmony.Patch(store_method, new HarmonyMethod(store_prefix));
            Logger.LogInfo("Disabled Steam initialization and restored the GOG Galaxy DLC check.");
        }

        // The upstream multiplayer assembly was compiled for Steam and crashes when it initializes CSteamworks on GOG.
        private static bool skip_steam_awake()
        {
            return false;
        }

        private static bool gog_dlc_enabled(ref bool __result)
        {
            try
            {
                if (!GogGalaxyManager.IsInitialized())
                {
                    // The multiplayer patch loads Steam's main assembly with GOG's firstpass assembly.
                    // Create the original GOG manager if that assembly no longer creates it itself.
                    GogGalaxyManager manager = GogGalaxyManager.Instance;
                }
                __result = GogGalaxyManager.IsInitialized() && GalaxyInstance.Apps().IsDlcInstalled(2048763853uL);
                if (!dlc_logged && instance != null)
                {
                    dlc_logged = true;
                    instance.Logger.LogInfo("GOG Galaxy initialized=" + GogGalaxyManager.IsInitialized() + ", DLC installed=" + __result);
                }
            }
            catch (Exception ex)
            {
                __result = false;
                if (!dlc_logged && instance != null)
                {
                    dlc_logged = true;
                    instance.Logger.LogWarning("GOG DLC check failed: " + ex.Message);
                }
            }
            return false;
        }

        private static bool disable_steam_store(ref bool __result)
        {
            __result = false;
            return false;
        }

        private void OnDestroy()
        {
            if (harmony != null)
            {
                harmony.UnpatchSelf();
            }
        }
    }
}
