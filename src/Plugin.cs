// C# 7.3; Cuphead 1.3.4 GOG x64 with multiplayer assembly; BepInEx 5 on Unity 2017.4.9.
using System;
using System.Collections;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using CupheadOnline.Net;
using CupheadOnline.Sync;
using CupheadOnline.UI;
using HarmonyLib;
using UnityEngine;

namespace CupheadOnline
{
    [BepInPlugin(Guid, DisplayName, Version)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Guid = "dev.cupheadonline.mod";
        public const string Version = "0.9.0";
        /// <summary>Unofficial mod: the name must not suggest it is made or endorsed by Studio MDHR.</summary>
        public const string DisplayName = "Cuphead three-player online (experimental)";

        public static ManualLogSource Log;
        public static Plugin Instance;

        public static ConfigEntry<string> PlayerName;
        public static ConfigEntry<int> Port;
        public static ConfigEntry<string> LastAddress;
        public static ConfigEntry<string> LastSteamId;
        public static ConfigEntry<KeyCode> MenuKey;
        // Older configurations can bind Escape here, swallowing the native Back key.
        internal static KeyCode OnlineKey { get { return MenuKey.Value == KeyCode.Escape ? KeyCode.F8 : MenuKey.Value; } }
        public static ConfigEntry<int> SendInterval;
        public static ConfigEntry<string> LastPartnerId;
        public static ConfigEntry<string> LastPartnerName;
        public static ConfigEntry<bool> BackupSaves;
        public static ConfigEntry<int> BackupsToKeep;
        public static ConfigEntry<bool> CheckForUpdates;
        public static ConfigEntry<bool> HarderBosses { get; private set; }
        public static ConfigEntry<bool> EaseBosses { get; private set; }
        public static ConfigEntry<bool> ShowBossBar { get; private set; }
        public static ConfigEntry<bool> RequireReady;
        public static ConfigEntry<bool> ListRoom;

        public const string Repository = "MoHazemZ/cuphead-three-player-online";
        public const string RepoUrl = "https://github.com/" + Repository;

        /// <summary>Patch classes that failed to apply (the game changed under the mod); shown in the menu.</summary>
        public static readonly System.Collections.Generic.List<string> HookFailures = new System.Collections.Generic.List<string>();

        /// <summary>Scripted or autostarted runs (two instances on one machine) must keep running while unfocused.</summary>
        public static bool AlwaysRunInBackground { get; private set; }

        private Harmony harmony;
        private DiskLogListener debugListener;
        private float dumpAt;
        private float nextShot;
        private int shotIndex;
        private readonly string shotDir = Environment.GetEnvironmentVariable("CUPHEAD_ONLINE_SHOTS");

        private void Awake()
        {
            Instance = this;
            Log = Logger;
            UI.LocalSettings.Init();
            UI.RoomPanel.Init();
            ThirdPlayerSkin.Load();
            CustomP1Selector.Init();
            RoseEquipmentCard.Load();
            PlayerName = Config.Bind("General", "PlayerName", Environment.UserName, "Name shown to the other player.");
            Port = Config.Bind("Network", "Port", Protocol.DefaultPort, "UDP port used when hosting by IP.");
            ListRoom = Config.Bind("Network", "ListRoom", true, "While hosting by IP, answer LAN and Radmin searches on UDP 27959. Disable for direct IP only.");
            LastAddress = Config.Bind("Network", "LastAddress", "127.0.0.1:" + Protocol.DefaultPort, "Last host address joined by IP.");
            LastSteamId = Config.Bind("Network", "LastSteamId", "", "Last host SteamID64 joined via Steam.");
            MenuKey = Config.Bind("General", "MenuKey", KeyCode.F8, "Key that opens the online menu.");
            SendInterval = Config.Bind("Network", "SendInterval", 1, "Host: send world state every N frames (1 = 60 Hz, 2 = 30 Hz for slow connections).");
            LastPartnerId = Config.Bind("Network", "LastPartnerSteamId", "", "SteamID64 of the last person you played with over Steam (for 'Play with ...').");
            LastPartnerName = Config.Bind("Network", "LastPartnerName", "", "Their Steam name when you last played.");
            BackupSaves = Config.Bind("Saves", "BackupSaves", true, "Copy your Cuphead saves to BepInEx/CupheadOnline/SaveBackups when an online session starts.");
            BackupsToKeep = Config.Bind("Saves", "BackupsToKeep", 10, "How many save backups to keep (oldest are deleted).");
            CheckForUpdates = Config.Bind("Updates", "CheckForUpdates", true, "Once per launch, ask GitHub whether a newer release of the mod is out.");
            PartyOptions.Bind(Config);
            QuickReconnect.Bind(Config);
            ShowBossBar = Config.Bind("Local display","ShowBossBar",false,"Show boss HP, percentage and phase markers on this computer.");
            HarderBosses = Config.Bind("Lobby","HarderBosses",false,"Use the solo-to-duo health increase again in three-player boss fights.");
            EaseBosses = Config.Bind("Lobby","EaseBosses",false,"With harder bosses on, adjust to living players, including revives.");
            RequireReady = Config.Bind("Lobby", "RequireReady", false, "Host: require every connected player to press Ready before entering a level. Off lets the host start directly after everyone has a character.");

            DiagnosticsExport.Init();
            if (DebugDump.Enabled)
            {
                // Two instances on one machine share LogOutput.log; give each its own file too.
                using (var process = System.Diagnostics.Process.GetCurrentProcess())
                    debugListener = new DiskLogListener("CupheadOnline-" + process.Id + ".log", LogLevel.All);
                BepInEx.Logging.Logger.Listeners.Add(debugListener);
            }
            harmony = new Harmony(Guid);
            PatchAll();
            AudioSync.Install(harmony);
            HostSync.Install();
            PlayerPresentation.Install();
            ClientMirror.Install();
            SteamSupport.Install();
            AlwaysRunInBackground = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CUPHEAD_ONLINE")) ||
                !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CUPHEAD_ONLINE_SCRIPT"));
            if (AlwaysRunInBackground) Application.runInBackground = true;
            StartCoroutine(EndOfFrame());
            StartCoroutine(AutoStart());
            StartCoroutine(UpdateCheck.Run());
            TestDriver.Start(this);
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, mode) => { if (scene.name != HostSync.LoadHelperScene) dumpAt = Time.realtimeSinceStartup + 4f; };
            Log.LogInfo(DisplayName + " " + Version + " loaded. Press " + OnlineKey + " for the online menu." +
                (HookFailures.Count > 0 ? " " + HookFailures.Count + " game hook(s) failed: " + string.Join(", ", HookFailures.ToArray()) : ""));
        }

        /// <summary>
        /// Harmony's PatchAll stops at the first patch class whose target is missing, leaving every later one
        /// unapplied. Patch class by class instead, so one hook broken by a game update disables only its feature,
        /// and the menu can say so. (tools/HookCheck validates named targets during supported builds.)
        /// </summary>
        private void PatchAll()
        {
            foreach (Type type in AccessTools.GetTypesFromAssembly(typeof(Plugin).Assembly))
            {
                try
                {
                    harmony.CreateClassProcessor(type).Patch();
                }
                catch (Exception ex)
                {
                    HookFailures.Add(type.Name);
                    Log.LogError("Could not hook the game (" + type.FullName + "): " + (ex.InnerException ?? ex).Message);
                }
            }
        }

        private void Update()
        {
            PlayerPresentation.BeginFrame();
            ThirdPlayerSkin.Restore();
            HostSync.SendInterval = Mathf.Max(1, SendInterval.Value);
            TestDriver.Update();
            ClientMirror.Update();
            UI.LocalSettings.Tick();
            UI.RoomBrowser.Tick();
            PathProbe.Tick();
            if (!UI.RoomPanel.Modal && !UI.LocalSettings.Capturing && !UI.LocalSettings.Open && !UI.NativeOnlineMenu.TypingAddress && Input.GetKeyDown(OnlineKey)) { if (Overlay.Visible) Overlay.Visible=false; else if (RoomPanel.HasRequest || Intermission.Missing!=0 || !UI.NativeOnlineMenu.Shortcut()) Overlay.Visible=true; }
            bool diagnosticsHandled=DiagnosticsExport.Tick();
            if(!diagnosticsHandled && DebugDump.Enabled && Application.isFocused && Input.GetKeyDown(KeyCode.F9) &&
                (Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl)) &&
                (Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift)))DebugDump.Dump("CtrlShiftF9");
            if (shotDir != null && Time.realtimeSinceStartup > nextShot)
            {
                nextShot = Time.realtimeSinceStartup + 5f;
                string role = Session.Role == Role.None ? "offline" : Session.Role.ToString().ToLowerInvariant();
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(shotDir, role + "_" + (shotIndex++ % 6) + ".png"));
            }
            if (DebugDump.Enabled && dumpAt > 0 && Time.realtimeSinceStartup > dumpAt) { dumpAt = 0; DebugDump.Dump("auto"); }
            try
            {
                Session.PreUpdate();
                UI.LocalSettings.TickPause();
                ThreePlayerHudLayout.RefreshOrder();
                SeatControls.UpdateSeat();
                QuickReconnect.Track();
                PersonalMenus.Tick();
            }
            catch (Exception ex)
            {
                Log.LogError("Network receive failed: " + ex);
            }
        }

        /// <summary>Capture after the frame is rendered, so transforms (camera LateUpdates) and isVisible are final.</summary>
        private IEnumerator EndOfFrame()
        {
            WaitForEndOfFrame wait = new WaitForEndOfFrame();
            while (true)
            {
                yield return wait;
                try
                {
                    Session.PostUpdate();
                }
                catch (Exception ex)
                {
                    Log.LogError("Network send failed: " + ex);
                }
                finally { ThirdPlayerSkin.Restore(); }
            }
        }

        /// <summary>
        /// Optional autostart, from the CUPHEAD_ONLINE environment variable or a --online=... argument:
        ///   host | host:PORT | host3:PORT | join:HOST:PORT | join3:HOST:PORT | steamhost | steamjoin:STEAMID64
        /// </summary>
        private IEnumerator AutoStart()
        {
            string spec = Environment.GetEnvironmentVariable("CUPHEAD_ONLINE");
            string[] args = Environment.GetCommandLineArgs();
            foreach (string arg in args)
            {
                if (arg.StartsWith("--online=", StringComparison.Ordinal)) spec = arg.Substring(9);
            }
            // Steam starts the game with "+connect_lobby ID" when an invite (or a friend's "Join Game") is accepted
            // while Cuphead is closed.
            ulong launchLobby = string.IsNullOrEmpty(spec) ? SteamSupport.ParseConnectLobby(args) : 0;
            if (launchLobby != 0) spec = "steamlobby:" + launchLobby;
            if (string.IsNullOrEmpty(spec)) yield break;
            float deadline = Time.realtimeSinceStartup + 30f;
            while (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "scene_title" && Time.realtimeSinceStartup < deadline) yield return null;
            yield return new WaitForSeconds(2f);
            while (launchLobby != 0 && !SteamSupport.Available && Time.realtimeSinceStartup < deadline + 15f) yield return null;
            Log.LogInfo("Autostart: " + spec);
            try
            {
                string[] parts = spec.Split(':');
                switch (parts[0])
                {
                    case "host":
                        int hostPort = parts.Length > 1 ? int.Parse(parts[1]) : Port.Value;
                        Session.StartHost(() => UdpTransport.Host(hostPort), PlayerName.Value);
                        break;
                    case "host3":
                        int hostThreePort = parts.Length > 1 ? int.Parse(parts[1]) : Port.Value;
                        if (hostThreePort <= 0 || hostThreePort >= 65535) throw new ArgumentOutOfRangeException("hostThreePort");
                        Session.StartHostThree(() => UdpTransport.Host(hostThreePort),
                            () => UdpTransport.Host(hostThreePort + 1), PlayerName.Value);
                        break;
                    case "steamhost":
                        SteamSupport.HostViaSteam();
                        break;
                    case "join":
                        string joinHost = parts[1];
                        int joinPort = parts.Length > 2 ? int.Parse(parts[2]) : Port.Value;
                        Session.StartClient(() => UdpTransport.Connect(joinHost, joinPort), PlayerName.Value);
                        break;
                    case "join3":
                        string joinThreeHost = parts[1];
                        int joinThreeBasePort = parts.Length > 2 ? int.Parse(parts[2]) : Port.Value;
                        if (joinThreeBasePort <= 0 || joinThreeBasePort >= 65535) throw new ArgumentOutOfRangeException("joinThreeBasePort");
                        Session.StartClient(() => UdpTransport.Connect(joinThreeHost, joinThreeBasePort + 1), PlayerName.Value, 3);
                        break;
                    case "steamjoin":
                        SteamSupport.JoinViaSteam(ulong.Parse(parts[1]));
                        break;
                    case "steamlobby":
                        SteamSupport.JoinLobby(ulong.Parse(parts[1]));
                        break;
                    default:
                        Log.LogWarning("Unknown autostart spec " + spec);
                        break;
                }
            }
            catch (Exception ex)
            {
                Log.LogError("Autostart failed: " + ex.Message);
            }
        }

        private void LateUpdate()
        {
            UI.NativeOnlineMenu.Tick();
            Overlay.UpdateCursor();
            RemoteJoin.Tick();
            NativeMenus.RememberBackPage();
            ThirdPlayerSkin.LateUpdate();
        }

        private void OnGUI()
        {
            UI.PartyHud.BeginLayout();
            MercyEffects.Draw();
            UI.BossBar.Draw();
            UI.TeamResults.Draw();
            UI.PersonalCard.Draw();
            Overlay.Draw();
            UI.LocalSettings.Draw();
            NativeMenus.Draw();
            PlayerPresentation.Draw();
            UI.RoomPanel.Draw();
        }

        private void OnDestroy()
        {
            PathProbe.Stop();
            UI.RoomBrowser.Stop();
            DiagnosticsExport.Shutdown();
            if (debugListener != null)
            {
                if (BepInEx.Logging.Logger.Listeners.Remove(debugListener)) debugListener.Dispose();
                debugListener = null;
            }
        }

        private void OnApplicationQuit()
        {
            DiagnosticsExport.Shutdown();
            PlayerPresentation.Uninstall();
            Session.Stop("quit");
        }
    }
}
