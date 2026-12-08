// C# 7.3; Cuphead 1.3.4 GOG x64 with multiplayer assembly; BepInEx 5 on Unity 2017.4.9.
using System;
using System.Collections.Generic;
using System.Reflection;
using CupheadOnline.Net;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CupheadOnline.UI
{
    /// <summary>IMGUI menu (F8). Uses UnityEngine.Input/IMGUI, so it keeps working while Rewired input is blocked.</summary>
    public static class Overlay
    {
        public static bool Visible;
        private static Rect window = new Rect(40, 40, 460, 10);
        private static Vector2 lobbyScroll;
        private static string address;
        private static string steamId;
        private static string portText;
        private static string error;
        private static UdpTransport lastListener;
        private static HostAddressMenu hostAddresses;
        private static List<SteamSupport.FriendInfo> friends = new List<SteamSupport.FriendInfo>();
        private static float lastFriendScan = -10f;
        private static SteamSupport.PartnerInfo partner;
        private static float hintUntil = 12f;
        private static long lastBytesSent, lastBytesReceived;
        private static float lastRateSample;
        private static float upKbps, downKbps;
        private static int selectedOnlineSlot;
        private static GUIStyle slotTitleStyle;
        private static GUIStyle slotButtonStyle;

        /// <summary>
        /// Cuphead.Update hides the OS cursor every frame in fullscreen (Cursor.visible = !Screen.fullScreen).
        /// CursorPatch routes that assignment here so the cursor stays visible while the menu is open.
        /// </summary>
        public static void SetGameCursorVisible(bool visible)
        {
            Cursor.visible = visible || Visible || LocalSettings.ShowCursor || NativeOnlineMenu.IsOpen;
        }

        /// <summary>Fallback for game builds the patch does not match: re-show the cursor after the game hid it.</summary>
        public static void UpdateCursor()
        {
            if(LocalSettings.AimCursor) {Cursor.visible=false;Cursor.lockState=CursorLockMode.None;}
            else if ((Visible || LocalSettings.ShowCursor || NativeOnlineMenu.IsOpen) && !Cursor.visible) Cursor.visible = true;
        }

        public static void Draw()
        {
            if (address == null)
            {
                address = Plugin.LastAddress.Value;
                steamId = Plugin.LastSteamId.Value;
                portText = Plugin.Port.Value.ToString();
            }
            SampleRates();
            if (!NativeOnlineMenu.Available) DrawBadge();
            DrawSaveScreenSelector();
            if (!Visible) return;
            GUISkin previous=GUI.skin;
            Matrix4x4 matrix=GUI.matrix;
            float scale=Mathf.Min(1f,Screen.width/760f,Screen.height/660f);
            GUI.matrix=Matrix4x4.TRS(Vector3.zero,Quaternion.identity,Vector3.one*scale);
            GUI.skin=MenuTheme.Skin;
            float width=Mathf.Min(730,Screen.width/scale-24),height=Mathf.Min(620,Screen.height/scale-24);
            window=new Rect((Screen.width/scale-width)/2,(Screen.height/scale-height)/2,width,height);
            GUI.depth=-90;
            GUI.Window(0x0C0FFEE,window,DrawCard,"ONLINE CO-OP  /  "+Plugin.Version);
            GUI.skin=previous;GUI.matrix=matrix;
        }

        private static void SampleRates()
        {
            Connection c = Session.Connection;
            if (c == null) { upKbps = downKbps = 0; return; }
            float now = Time.unscaledTime;
            if (now - lastRateSample < 1f) return;
            float dt = now - lastRateSample;
            if (lastRateSample > 0 && dt > 0)
            {
                upKbps = (c.BytesSent - lastBytesSent) * 8f / 1000f / dt;
                downKbps = (c.BytesReceived - lastBytesReceived) * 8f / 1000f / dt;
            }
            lastBytesSent = c.BytesSent;
            lastBytesReceived = c.BytesReceived;
            lastRateSample = now;
        }

        private static void DrawBadge()
        {
            string text;
            if (Session.State == LinkState.Connected)
            {
                Connection live = Session.BroadcastConnection;
                if (Session.IsHost && Session.ThirdMode)
                    text = "HOST P1 · P2 " + (Session.SecondConnected ? Session.RemoteName : "open") +
                        " · P3 " + (Session.ThirdConnected ? Session.ThirdName : "open");
                else
                    text = (Session.IsHost ? "HOST" : "CLIENT P" + Session.ClientSlot) + " · " + Session.RemoteName +
                        (live == null ? "" : " · " + Mathf.RoundToInt((float)live.RttSeconds * 1000f) + " ms");
            }
            else if (Session.Role != Role.None)
            {
                text = Session.Status;
            }
            else if (Time.unscaledTime < hintUntil)
            {
                text = "Online co-op: press " + Plugin.MenuKey.Value + " to host or join";
                if (Plugin.HookFailures.Count > 0) text += "  ·  " + Plugin.HookFailures.Count + " game hook(s) failed, see menu";
                else if (UpdateCheck.NewerVersion != null) text += "  ·  v" + UpdateCheck.NewerVersion + " is out";
            }
            else return;
            if (badgeStyle == null) badgeStyle = new GUIStyle(GUI.skin.box) { fontSize = 13, alignment = TextAnchor.MiddleLeft };
            GUIStyle style = badgeStyle;
            Vector2 size = style.CalcSize(new GUIContent(text));
            GUI.Box(new Rect(8, Screen.height - size.y - 8, size.x + 8, size.y), text, style);
        }

        // The save screen's two original portraits choose P1's save identity. This panel chooses an online slot.
        private static void DrawSaveScreenSelector()
        {
            if (NativeOnlineMenu.Available || Session.Role != Role.None || SceneManager.GetActiveScene().name != "scene_slot_select") return;
            float width = Mathf.Clamp(Screen.width * 0.25f, 260f, 460f);
            float height = Mathf.Clamp(Screen.height * 0.40f, 220f, 480f);
            float x = Mathf.Max(8f, Screen.width - width - 20f);
            float y = Mathf.Max(8f, Screen.height * 0.16f);
            float fontScale = Mathf.Clamp(Screen.height / 1200f, 0.7f, 1f);
            if (slotTitleStyle == null)
            {
                slotTitleStyle = new GUIStyle(GUI.skin.label) { fontSize = 23, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                slotButtonStyle = new GUIStyle(GUI.skin.button) { fontSize = 19, alignment = TextAnchor.MiddleCenter };
            }
            slotTitleStyle.fontSize = Mathf.RoundToInt(23f * fontScale);
            slotButtonStyle.fontSize = Mathf.RoundToInt(19f * fontScale);
            GUI.Box(new Rect(x, y, width, height), "");
            GUI.Label(new Rect(x + 10f, y + 10f, width - 20f, 38f), "ONLINE PLAYER SLOT", slotTitleStyle);
            Texture2D skin = Sync.ThirdPlayerSkin.Sheet;
            float previewWidth = width * 0.34f;
            float previewHeight = height * 0.57f;
            if (skin != null)
                GUI.DrawTextureWithTexCoords(new Rect(x + 12f, y + 62f, previewWidth, previewHeight), skin,
                    new Rect(0f, 2f / 3f, 0.25f, 1f / 3f), true);
            float bx = x + previewWidth + 24f;
            float bw = width - previewWidth - 36f;
            float bh = Mathf.Max(36f, height * 0.12f);
            float gap = Mathf.Max(7f, height * 0.025f);
            float by = y + 76f;
            if (GUI.Button(new Rect(bx, by, bw, bh), "P1 · Host 3P", slotButtonStyle))
            {
                selectedOnlineSlot = 1;
                Visible = true;
            }
            if (GUI.Button(new Rect(bx, by + bh + gap, bw, bh), "P2 · Join", slotButtonStyle))
            {
                selectedOnlineSlot = 2;
                Visible = true;
            }
            if (GUI.Button(new Rect(bx, by + 2f * (bh + gap), bw, bh), "P3 · Join Custom", slotButtonStyle))
            {
                selectedOnlineSlot = 3;
                Visible = true;
            }
            if (Sync.CustomP1Selector.IsSelecting)
            {
                if (GUI.Button(new Rect(bx, by + 3f * (bh + gap), bw, bh), "P1 · Custom", slotButtonStyle))
                    Sync.CustomP1Selector.SelectCustom();
                GUI.Label(new Rect(x + 10f, y + height - 46f, width - 20f, 26f),
                    "P1: Left/Right cycles Cuphead, Mugman, Custom.", GUI.skin.label);
            }
        }

        private static void DrawCard(int id)
        {
            var closeStyle=new GUIStyle(GUI.skin.button) {fontSize=14,wordWrap=false,padding=new RectOffset(5,5,2,2)};
            if(GUI.Button(new Rect(window.width-104,5,92,30),"CLOSE",closeStyle))Visible=false;
            GUILayout.BeginArea(new Rect(16,44,window.width-32,window.height-60));
            lobbyScroll=GUILayout.BeginScrollView(lobbyScroll);
            DrawWindow(id);
            GUILayout.EndScrollView();GUILayout.EndArea();
        }

        internal static string HostEndpoint { get { EnsureHostAddresses();return hostAddresses==null?"unavailable":hostAddresses.PrimaryEndpoint; } }
        internal static void CopyHostEndpoint() {EnsureHostAddresses();if(hostAddresses!=null)hostAddresses.CopyPrimary();}
        private static void EnsureHostAddresses()
        {
            UdpTransport listener=Session.Connection==null?null:Session.Connection.Transport as UdpTransport;
            if(listener!=null && listener!=lastListener){lastListener=listener;hostAddresses=new HostAddressMenu(listener.LocalPort);}
        }
        internal static void ValidateEndpoint(string input) {string host;int port;ParseAddress(input,out host,out port);}
        internal static void JoinEndpoint(string input,int slot) {address=input;ConnectByIp(slot);}

        private static void DrawWindow(int id)
        {
            if (Session.Role == Role.None && selectedOnlineSlot != 0)
                GUILayout.Label(selectedOnlineSlot == 1 ?
                    "Selected P1: host the three-player game below." :
                    "Selected P" + selectedOnlineSlot + ": enter the host IP below, then choose Join as P" + selectedOnlineSlot + ".");
            GUILayout.Label("Status: " + Session.Status);
            Sync.CharacterSelection.Draw();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("My controls")) LocalSettings.OpenControls();
            if (GUILayout.Button("My display")) LocalSettings.OpenDisplay();
            GUILayout.EndHorizontal();
            if (Session.Reconnecting)
            {
                GUILayout.Label("Reconnecting automatically. The session ends if the link isn't back within " + (int)Session.ReconnectWindow + " s.");
            }
            if (!string.IsNullOrEmpty(error)) GUILayout.Label("<color=#ff8080>" + error + "</color>", Rich());
            if (Plugin.HookFailures.Count > 0)
            {
                GUILayout.Label("<color=#ffb060>" + Plugin.HookFailures.Count + " game hook(s) failed to load (" + string.Join(", ", Plugin.HookFailures.ToArray()) +
                    "), so parts of online play may not work. Is this mod version made for your Cuphead version?</color>", Rich());
            }
            if (UpdateCheck.NewerVersion != null)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Version " + UpdateCheck.NewerVersion + " of the mod is out (you have " + Plugin.Version + "). Run the installer again to update.");
                if (GUILayout.Button("Get v" + UpdateCheck.NewerVersion, GUILayout.Width(100))) Application.OpenURL(UpdateCheck.ReleaseUrl);
                GUILayout.EndHorizontal();
            }
            RefreshFriends();

            if (Session.Role != Role.None)
            {
                Connection c = Session.BroadcastConnection;
                if (c != null)
                {
                    GUILayout.Label(string.Format("Peer: {0}   RTT: {1:0} ms   Up: {2:0} kbit/s   Down: {3:0} kbit/s",
                        c.Transport.PeerDescription, c.RttSeconds * 1000, upKbps, downKbps));
                    GUILayout.Label(string.Format("Latest ping: {0:0} ms   Waiting for acknowledgement: {1} messages",c.LatestRttSeconds*1000,c.PendingReliableCount));
                    if(Session.Role==Role.Host && Session.SecondConnected && Session.ThirdConnected && Session.ThirdConnection!=null) {
                        var p3=Session.ThirdConnection;
                        GUILayout.Label(string.Format("P3 ping: {0:0} ms (latest {1:0})   Waiting: {2}",p3.RttSeconds*1000,p3.LatestRttSeconds*1000,p3.PendingReliableCount));
                    }
                }
                if (Session.Role == Role.Host && SteamSupport.HasLobby && GUILayout.Button("Invite a Steam friend…"))
                {
                    SteamSupport.InviteFriend();
                }
                if (Session.Role == Role.Host && SteamSupport.HasLobby && Session.State != LinkState.Connected && partner.Id != 0 &&
                    GUILayout.Button("Invite " + partner.Name + (partner.InCuphead ? " (in Cuphead)" : partner.Online ? " (online)" : " (offline)")))
                {
                    ulong friend = partner.Id;
                    Guard(() => SteamSupport.Invite(friend));
                }
                if (Session.Role == Role.Host)
                {
                    GUILayout.Label("World updates - use less bandwidth if your friend's view stutters");
                    GUILayout.BeginHorizontal();
                    for(int interval=1;interval<=3;interval++) {
                        bool chosen=Plugin.SendInterval.Value==interval;
                        if(GUILayout.Toggle(chosen,interval==1?"Every frame":interval==2?"Every 2 frames":"Every 3 frames",GUI.skin.button) && !chosen)Plugin.SendInterval.Value=interval;
                    }
                    GUILayout.EndHorizontal();
                    GUILayout.Label("Fewer updates reduce upload use but can make motion less smooth.");
                    UdpTransport listener = Session.Connection == null ? null : Session.Connection.Transport as UdpTransport;
                    if (listener != null)
                    {
                        if (lastListener != listener)
                        {
                            lastListener = listener;
                            hostAddresses = new HostAddressMenu(listener.LocalPort);
                        }
                        hostAddresses.Draw();
                    }
                    GUILayout.Label(Session.ThirdMode ?
                        "You are P1. P2 uses the first UDP port; P3 uses the next port.\nGuests join the map automatically after connecting." :
                        "You play Cuphead (player 1). Your friend controls Mugman (player 2):\nThey join the map automatically once connected.");
                }
                else
                {
                    GUILayout.Label("You selected player " + Session.ClientSlot + ". Use your keyboard/controller;\nthe host's game runs the action and streams it to you.");
                }
                if (GUILayout.Button(Session.Role == Role.Host ? "Stop hosting" : "Disconnect"))
                {
                    Session.Stop("you disconnected");
                    SteamSupport.EndHosting();
                }

                return;
            }

            if (SteamSupport.Available && partner.Id != 0)
            {
                GUILayout.Space(4);
                GUILayout.BeginHorizontal();
                GUILayout.Label("<b>Last played with " + partner.Name + "</b> (" + (partner.Hosting ? "hosting now" : partner.InCuphead ? "in Cuphead" : partner.Online ? "online" : "offline") + ")", Rich());
                ulong friend = partner.Id;
                if (partner.Hosting)
                {
                    if (GUILayout.Button("Join " + partner.Name, GUILayout.Width(170))) Guard(() => SteamSupport.JoinViaSteam(friend));
                }
                else if (GUILayout.Button("Host & invite " + partner.Name, GUILayout.Width(170)))
                {
                    Guard(() => SteamSupport.HostAndInvite(friend));
                }
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(4);
            GUILayout.Label("<b>Host</b> — you keep your save; your friend joins as Mugman.", Rich());
            GUILayout.BeginHorizontal();
            if (SteamSupport.Available && GUILayout.Button("Host via Steam (no port forwarding)", GUILayout.Height(28)))
            {
                Guard(SteamSupport.HostViaSteam);
            }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("UDP port", GUILayout.Width(70));
            portText = GUILayout.TextField(portText, GUILayout.Width(70));
            if (GUILayout.Button("Host by IP"))
            {
                Guard(() =>
                {
                    int port;
                    if (!int.TryParse(portText, out port) || port <= 0 || port > 65535) throw new Exception("Invalid port");
                    Plugin.Port.Value = port;
                    Session.StartHost(() => UdpTransport.Host(port), Plugin.PlayerName.Value);
                });
            }
            if (GUILayout.Button("Host three players by IP"))
            {
                Guard(() =>
                {
                    int port;
                    if (!int.TryParse(portText, out port) || port <= 0 || port >= 65535) throw new Exception("Invalid P2/P3 port pair");
                    Plugin.Port.Value = port;
                    Session.StartHostThree(() => UdpTransport.Host(port), () => UdpTransport.Host(port + 1), Plugin.PlayerName.Value);
                });
            }
            GUILayout.EndHorizontal();
            if (SteamSupport.Available)
            {
                GUILayout.Label("Your SteamID (for friends joining by ID): " + SteamSupport.LocalId);
            }

            GUILayout.Space(8);
            GUILayout.Label("<b>Join</b> — your screen mirrors the host's game.", Rich());
            if (!PlayerData.Initialized)
            {
                GUILayout.Label("<color=#ffd080>Tip: pick any save slot first so the game finishes loading.</color>", Rich());
            }
            if (SteamSupport.Available)
            {
                if (friends.Count == 0) GUILayout.Label("No Steam friends are hosting right now.");
                foreach (SteamSupport.FriendInfo f in friends)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(f.Name);
                    if (GUILayout.Button("Join", GUILayout.Width(80)))
                    {
                        ulong hostId = f.Id;
                        Guard(() => SteamSupport.JoinViaSteam(hostId));
                    }
                    GUILayout.EndHorizontal();
                }
                GUILayout.BeginHorizontal();
                GUILayout.Label("SteamID", GUILayout.Width(70));
                steamId = GUILayout.TextField(steamId);
                if (GUILayout.Button("Join", GUILayout.Width(80)))
                {
                    Guard(() =>
                    {
                        ulong parsed;
                        if (!ulong.TryParse(steamId.Trim(), out parsed)) throw new Exception("SteamID must be a 17-digit number");
                        Plugin.LastSteamId.Value = steamId.Trim();
                        SteamSupport.JoinViaSteam(parsed);
                    });
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.BeginHorizontal();
            GUILayout.Label("IP:port", GUILayout.Width(70));
            address = GUILayout.TextField(address);
            if (GUILayout.Button("Paste IP", GUILayout.Width(85)))
            {
                GUI.FocusControl(null);
                Guard(PasteAddress);
            }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Join as P2")) Guard(() => ConnectByIp(2));
            if (GUILayout.Button("Join as P3")) Guard(() => ConnectByIp(3));
            GUILayout.EndHorizontal();
            GUILayout.Label("P2 joins the entered port; P3 joins that port + 1.");

            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Your name", GUILayout.Width(70));
            Plugin.PlayerName.Value = GUILayout.TextField(Plugin.PlayerName.Value, 24);
            GUILayout.EndHorizontal();

        }

        private static void PasteAddress()
        {
            string pasted = (GUIUtility.systemCopyBuffer ?? "").Trim();
            string host;
            int port;
            ParseAddress(pasted, out host, out port);
            address = pasted;
        }

        private static void ParseAddress(string input, out string host, out int port)
        {
            host = input.Trim();
            port = Protocol.DefaultPort;
            int colon = host.LastIndexOf(':');
            if (colon > 0)
            {
                if (!int.TryParse(host.Substring(colon + 1), out port) || port < 1 || port > 65535)
                    throw new ArgumentException("Enter a UDP port from 1 to 65535.");
                host = host.Substring(0, colon);
            }
            UriHostNameType kind = Uri.CheckHostName(host);
            if (kind != UriHostNameType.IPv4 && kind != UriHostNameType.Dns)
                throw new ArgumentException("Enter an IPv4 address or hostname, optionally followed by a port.");
        }

        private static void ConnectByIp(int slot)
        {
            string host;
            int port;
            ParseAddress(address, out host, out port);
            if (slot == 3 && port == 65535) throw new ArgumentException("P3 needs a base port below 65535.");
            Plugin.LastAddress.Value = address.Trim();
            int chosenPort = port + (slot == 3 ? 1 : 0);
            Session.StartClient(() => UdpTransport.Connect(host, chosenPort), Plugin.PlayerName.Value, slot);
        }

        private static void RefreshFriends()
        {
            if (!SteamSupport.Available || Time.unscaledTime - lastFriendScan < 2f) return;
            lastFriendScan = Time.unscaledTime;
            try { friends = SteamSupport.HostingFriends(); } catch { friends.Clear(); }
            partner = SteamSupport.LastPartner();
        }

        private static GUIStyle rich;
        private static GUIStyle badgeStyle;
        private static GUIStyle Rich()
        {
            if (rich == null) rich = new GUIStyle(GUI.skin.label) { richText = true };
            return rich;
        }

        private static void Guard(Action action)
        {
            error = null;
            try { action(); }
            catch (Exception ex)
            {
                error = ex.Message;
                Plugin.Log.LogError(ex);
            }
        }
    }

    [HarmonyPatch(typeof(Cuphead), "Update")]
    internal static class CursorPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo setVisible = AccessTools.PropertySetter(typeof(Cursor), "visible");
            MethodInfo replacement = AccessTools.Method(typeof(Overlay), "SetGameCursorVisible");
            foreach (CodeInstruction ci in instructions)
            {
                if (ci.Calls(setVisible)) ci.operand = replacement;
                yield return ci;
            }
        }
    }
}
