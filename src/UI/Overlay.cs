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
        internal sealed class PeerRates
        {
            private Connection connection;
            private long sent, received;
            private float sampledAt;
            internal float UpKbps, DownKbps;
            internal bool Measured;

            internal void Sample(Connection current, bool connected, float now)
            {
                if (!connected || current == null)
                {
                    connection = null; sent = received = 0; sampledAt = now;
                    UpKbps = DownKbps = 0; Measured = false;
                    return;
                }
                // A reconnect has new counters. Never subtract a previous connection's totals.
                if (!ReferenceEquals(connection, current) || now < sampledAt || current.BytesSent < sent || current.BytesReceived < received)
                {
                    connection = current; sent = current.BytesSent; received = current.BytesReceived; sampledAt = now;
                    UpKbps = DownKbps = 0; Measured = false;
                    return;
                }
                float elapsed = now - sampledAt;
                if (elapsed < 1f) return;
                UpKbps = (current.BytesSent - sent) * 8f / 1000f / elapsed;
                DownKbps = (current.BytesReceived - received) * 8f / 1000f / elapsed;
                sent = current.BytesSent; received = current.BytesReceived; sampledAt = now; Measured = true;
            }
        }
        private static readonly PeerRates primaryRates = new PeerRates(), thirdRates = new PeerRates();
        private static int selectedOnlineSlot;
        private static GUIStyle slotTitleStyle;
        private static GUIStyle slotButtonStyle;

        /// <summary>
        /// Cuphead.Update hides the OS cursor every frame in fullscreen (Cursor.visible = !Screen.fullScreen).
        /// CursorPatch routes that assignment here so the cursor stays visible while the menu is open.
        /// </summary>
        public static void SetGameCursorVisible(bool visible)
        {
            bool aiming=LocalSettings.PointerEnabled;
            bool show=!aiming && (visible || Visible || RoomPanel.Modal || LocalSettings.Open || PrivatePause.Open || NativeOnlineMenu.IsOpen || !Application.isFocused);
            if(Cursor.visible!=show)Cursor.visible=show;
            if(aiming && Cursor.lockState!=CursorLockMode.None)Cursor.lockState=CursorLockMode.None;
        }

        /// <summary>Use the same visibility decision after a menu or focus change in this frame.</summary>
        public static void UpdateCursor()
        {
            SetGameCursorVisible(!Screen.fullScreen);
        }

        public static void Draw()
        {
            if (address == null) address = Plugin.LastAddress.Value;
            if (steamId == null) steamId = Plugin.LastSteamId.Value;
            if (portText == null) portText = Plugin.Port.Value.ToString();
            SampleRates();
            if (!NativeOnlineMenu.Available) DrawBadge();
            DrawSaveScreenSelector();
            if (!Visible || RoomPanel.Modal) return;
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

        internal static void SampleRates()
        {
            float now = Time.unscaledTime;
            primaryRates.Sample(Session.Connection, Session.Role == Role.Host ? Session.SecondConnected :
                Session.Role == Role.Client && Session.State == LinkState.Connected, now);
            thirdRates.Sample(Session.ThirdConnection, Session.Role == Role.Host && Session.ThirdMode && Session.ThirdConnected, now);
        }

        internal static PeerRates RatesForSeat(int slot) { return Session.Role == Role.Host && Session.Number(slot) == 3 ? thirdRates : primaryRates; }

        private static void DrawPeerRates(string seat, Connection connection, bool connected, PeerRates rates)
        {
            if (!connected || connection == null) { GUILayout.Label(seat + ": waiting for connection"); return; }
            GUILayout.Label(string.Format("{0}: {1}   RTT: {2:0} ms (latest {3:0})   Waiting: {4}", seat,
                connection.Transport.PeerDescription, connection.RttSeconds * 1000, connection.LatestRttSeconds * 1000, connection.PendingReliableCount));
            GUILayout.Label(rates.Measured ? string.Format("Up: {0:0.0} kbit/s   Down: {1:0.0} kbit/s", rates.UpKbps, rates.DownKbps) : "Bandwidth: measuring…");
        }

        private static void DrawBadge()
        {
            if(TeamResults.Visible)return;
            string text;
            if(Session.State==LinkState.Connected && PartyOptions.Links.Value){PartyHud.DrawLink();return;}
            if(Session.State==LinkState.Connected && CupheadOnline.Sync.NativeMenus.InLevel)return;
            if (Session.State == LinkState.Connected)
            {
                Connection live = Session.BroadcastConnection;
                if (Session.IsHost && Session.ThirdMode)
                    text = "HOST P1 · P2 " + (Session.GuestConnected(2) ? Session.GuestName(2) : "open") +
                        " · P3 " + (Session.GuestConnected(3) ? Session.GuestName(3) : "open");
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
                text = "Online co-op: press " + Plugin.OnlineKey + " to host or join";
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
            if (GUI.Button(new Rect(bx, by + 2f * (bh + gap), bw, bh), "P3 · Join", slotButtonStyle))
            {
                selectedOnlineSlot = 3;
                Visible = true;
            }
            if (Sync.CustomP1Selector.IsSelecting)
            {
                if (GUI.Button(new Rect(bx, by + 3f * (bh + gap), bw, bh), "P1 · " + Sync.CharacterSelection.CustomName, slotButtonStyle))
                    Sync.CustomP1Selector.SelectCustom();
                GUI.Label(new Rect(x + 10f, y + height - 46f, width - 20f, 26f),
                    "P1: Left/Right cycles Cuphead, Mugman, " + Sync.CharacterSelection.CustomName + ".", GUI.skin.label);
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
            UdpTransport listener=Session.Role==Role.Host && Session.Connection!=null ? Session.GuestLink(2).Transport as UdpTransport : null;
            if(listener==null) {lastListener=null;hostAddresses=null;return;}
            if(listener!=lastListener){lastListener=listener;hostAddresses=new HostAddressMenu(listener.LocalPort);}
        }
        internal static void Probe(string input,int slot)
        {
            string host;int port;ParseAddress(input,out host,out port);
            PathProbe.Begin(host,JoinPort(input,slot,port),slot);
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
            if (GUILayout.Button("Display / HUD")) LocalSettings.OpenDisplay();
            GUILayout.EndHorizontal();
            Plugin.ShowBossBar.Value=GUILayout.Toggle(Plugin.ShowBossBar.Value,"Show boss HP bar, numbers and phase progress");
            if(Session.Role==Role.Host) { CupheadOnline.Sync.BossScaling.Draw();HostParty.Draw(); }
            RoomPanel.Controls();
            DiagnosticsExport.DrawControls();
            if (Session.Role == Role.Host && Session.ThirdMode)
            {
                for (int seat = 2; seat <= 3; seat++)
                    if (Session.Reserved(seat)) GUILayout.Label("P" + seat + " is reserved for a reconnect. The other players can keep playing.");
            }
            else if (Session.Reconnecting)
            {
                GUILayout.Label("Reconnecting automatically for up to " + (int)Session.ReconnectWindow + " seconds.");
            }
            if (!string.IsNullOrEmpty(error)) GUILayout.Label("<color=#911c18>" + error + "</color>", Rich());
            if (Plugin.HookFailures.Count > 0)
            {
                GUILayout.Label("<color=#89301d>" + Plugin.HookFailures.Count + " game hook(s) failed to load (" + string.Join(", ", Plugin.HookFailures.ToArray()) +
                    "), so parts of online play may not work. Is this mod version made for your Cuphead version?</color>", Rich());
            }
            if (UpdateCheck.NewerVersion != null)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Version " + UpdateCheck.NewerVersion + " of the mod is out (you have " + Plugin.Version + "). Download the new release and replace the mod files with Cuphead closed.");
                if (GUILayout.Button("Get v" + UpdateCheck.NewerVersion, GUILayout.Width(100))) Application.OpenURL(UpdateCheck.ReleaseUrl);
                GUILayout.EndHorizontal();
            }
            RefreshFriends();

            if (Session.Role != Role.None)
            {
                if (Session.Role == Role.Host)
                {
                    DrawPeerRates("P2",Session.GuestLink(2),Session.GuestConnected(2),RatesForSeat(2));
                    if(Session.ThirdMode)DrawPeerRates("P3",Session.GuestLink(3),Session.GuestConnected(3),RatesForSeat(3));
                    GUILayout.Label(string.Format("Total sampled traffic — Up: {0:0.0} kbit/s   Down: {1:0.0} kbit/s{2}",
                        primaryRates.UpKbps+thirdRates.UpKbps,primaryRates.DownKbps+thirdRates.DownKbps,
                        (Session.SecondConnected&&!primaryRates.Measured)||(Session.ThirdMode&&Session.ThirdConnected&&!thirdRates.Measured)?" (new link measuring)":""));
                }
                else DrawPeerRates("Host link (you are P"+Session.ClientSlot+")",Session.Connection,
                    Session.State==LinkState.Connected,primaryRates);
                LinkPanel.Draw();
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
                    EnsureHostAddresses();
                    if(hostAddresses!=null) {
                        RoomBrowser.ToggleListing();
                        GUILayout.Label(RoomBrowser.HostStatus);
                        hostAddresses.Draw();
                    }
                    GUILayout.Label(Session.ThirdMode ?
                        "You are P1. P2 uses the first UDP port; P3 uses the next port.\nGuests join the map automatically after connecting." :
                        "You are P1. Your friend joins as P2; each player chooses a character.\nThey join the map automatically once connected.");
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

            QuickReconnect.Draw();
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
            GUILayout.Label("<b>Host</b> — you keep your save; each player chooses their character.", Rich());
            RoomBrowser.ToggleListing();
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
                    if (!int.TryParse(portText, out port) || port <= 0 || port > 65535) throw new FormatException("Invalid port");
                    Plugin.Port.Value = port;
                    Session.StartHost(() => UdpTransport.Host(port), Plugin.PlayerName.Value);
                });
            }
            if (GUILayout.Button("Host three players by IP"))
            {
                Guard(() =>
                {
                    int port;
                    if (!int.TryParse(portText, out port) || port <= 0 || port >= 65535) throw new FormatException("Invalid P2/P3 port pair");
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
            RoomBrowser.DrawSearch();
            if (!PlayerData.Initialized)
            {
                GUILayout.Label("<color=#753622>Tip: pick any save slot first so the game finishes loading.</color>", Rich());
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
                        if (!ulong.TryParse(steamId.Trim(), out parsed)) throw new FormatException("SteamID must be a 17-digit number");
                        Plugin.LastSteamId.Value = steamId.Trim();
                        SteamSupport.JoinViaSteam(parsed);
                    });
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.BeginHorizontal();
            GUILayout.Label("IP:port", GUILayout.Width(70));
            string nextAddress=GUILayout.TextField(address);
            if(address!=nextAddress){PathProbe.Clear();address=nextAddress;}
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
            GUILayout.Label("P2 joins the entered port. P3 joins that port + 1.");
            GUILayout.BeginHorizontal();
            if(GUILayout.Button("Test P2 connection"))Guard(()=>Probe(address,2));
            if(GUILayout.Button("Test P3 connection"))Guard(()=>Probe(address,3));
            GUILayout.EndHorizontal();
            if(!string.IsNullOrEmpty(PathProbe.Result))GUILayout.Label(PathProbe.Result);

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
            PathProbe.Clear();
            address = pasted;
        }

        private static void ParseAddress(string input, out string host, out int port)
        {
            host = (input ?? "").Trim();
            bool exactThird = host.StartsWith("p3://",StringComparison.OrdinalIgnoreCase);
            if(exactThird)host=host.Substring(5);
            port = Protocol.DefaultPort;
            int colon = host.LastIndexOf(':');
            if (colon > 0)
            {
                if (!int.TryParse(host.Substring(colon + 1), out port) || port < 1 || port > 65535)
                    throw new ArgumentException("Enter a UDP port from 1 to 65535.");
                host = host.Substring(0, colon);
            }
            if(exactThird && colon<=0)throw new ArgumentException("A P3 invite must include its exact UDP port.");
            UriHostNameType kind = Uri.CheckHostName(host);
            if (kind != UriHostNameType.IPv4 && kind != UriHostNameType.Dns)
                throw new ArgumentException("Enter an IPv4 address or hostname, optionally followed by a port.");
        }

        private static void ConnectByIp(int slot)
        {
            string host;
            int port;
            ParseAddress(address, out host, out port);
            int chosenPort=JoinPort(address,slot,port);
            Plugin.LastAddress.Value = address.Trim();
            Session.StartClient(() => UdpTransport.Connect(host, chosenPort), Plugin.PlayerName.Value, slot);
        }

        internal static int JoinPort(string input,int slot,int port)
        {
            if(slot!=2 && slot!=3)throw new ArgumentException("Choose P2 or P3.");
            if(port<1 || port>65535)throw new ArgumentException("Enter a UDP port from 1 to 65535.");
            bool exactThird=(input ?? "").Trim().StartsWith("p3://",StringComparison.OrdinalIgnoreCase);
            if(exactThird && slot!=3)throw new ArgumentException("This invite is for P3. Choose Join as P3.");
            if (exactThird && port == 1) throw new ArgumentException("A P3 invite needs a port from 2 to 65535.");
            if(slot==3 && !exactThird && port==65535)throw new ArgumentException("P3 needs a base port below 65535.");
            return port+(slot==3 && !exactThird?1:0);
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

        internal static void Guard(Action action)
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
