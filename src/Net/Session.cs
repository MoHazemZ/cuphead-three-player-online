// C# 7.3; Cuphead 1.3.4 GOG x64 with multiplayer assembly; BepInEx 5 on Unity 2017.4.9.
using System;
using System.Collections.Generic;
using CupheadOnline.Sync;
using UnityEngine;

namespace CupheadOnline.Net
{
    public enum Role { None, Host, Client }

    public enum LinkState { Idle, Waiting, Connecting, Connected, Failed }

    /// <summary>Owns the one network link and routes messages to the host/client sync modules.</summary>
    public static class Session
    {
        public static Role Role { get; private set; }
        public static LinkState State { get; private set; }
        public static string Status { get; private set; }
        public static Connection Connection { get; private set; }
        public static Connection ThirdConnection { get; private set; }
        public static bool ThirdMode { get; private set; }
        public static bool ThirdReconnecting { get; private set; }
        public static bool SecondConnected { get; private set; }
        public static bool ThirdConnected { get; private set; }
        public static string ThirdName { get; private set; }
        public static int ClientSlot { get; private set; }
        // Public seats may change. Keep the live controller, input stream, inventory and
        // in-flight world updates attached to their original game slot.
        private static int initialSlot;
        private static bool swapped;
        internal static int Number(int slot) {return swapped && (slot==2 || slot==3)?5-slot:slot;}
        internal static int NativeSlot {get {return Number(ClientSlot);}}
        internal static Connection GuestLink(int seat) {return Number(seat)==2?Connection:ThirdConnection;}
        internal static bool GuestConnected(int seat) {return (seat==2 || seat==3) && (Number(seat)==2?SecondConnected:ThirdConnected);}
        internal static bool Reserved(int seat) {return Number(seat)==2?Reconnecting:ThirdReconnecting;}
        internal static string GuestName(int seat) {return Number(seat)==2?RemoteName:ThirdName;}
        private static string SeatStatus(int seat)
        {
            return "P" + seat + (GuestConnected(seat) ? " connected" : Reserved(seat) ? " reconnecting" : " open");
        }
        private static string PartyStatus()
        {
            return SeatStatus(2) + (ThirdMode ? " / " + SeatStatus(3) : "");
        }
        internal interface IPendingPeer {
            // Reopening a UDP socket changes the port. Preserve the address
            // and display name only for this lobby's short reconnect window.
            string ReconnectId { get; }
            void ReleasePendingPeer();
        }
        internal interface ISeatTransport : IPendingPeer {
            void SwapPorts(ISeatTransport other);
            void SetSeat(int initial,int current);
        }
        private static void SendOrder(int native) {
            var w=new NetWriter(2);
            w.Bool(swapped); w.U8((byte)Number(native));
            (native==2?Connection:ThirdConnection).SendReliable(MsgType.SeatOrder,w);
        }

        internal static bool RemoveGuest(int seat,Connection expected) {
            if(!IsHost || (seat!=2 && seat!=3) || !GuestConnected(seat) ||
               expected==null || GuestLink(seat)!=expected)return false;
            int native=Number(seat);
            bool promote=seat==2 && GuestConnected(3);
            var w=new NetWriter(48);
            w.Str("Removed by host"); w.U32(native==2?acceptedNonce:acceptedThirdNonce);
            for(int i=0;i<3;i++) {expected.SendUnreliable(MsgType.Reject,w);expected.Flush();}
            if(native==2)DropSecond("removed by host",false);
            else DropThird("removed by host",false);
            if(promote && IsHost && GuestConnected(3)) {
                // Keep the advertised base port for P2. Only swap sockets and factories,
                // never the remote endpoints or the reliable state of the surviving link.
                var a=Connection.Transport as ISeatTransport;
                var b=ThirdConnection.Transport as ISeatTransport;
                var promoted=GuestLink(3);
                swapped=!swapped;
                SendOrder(Number(2));
                // First send over the established route so a guest behind NAT can open
                // the new route. Retransmissions then use the ordinary P2 socket.
                promoted.Flush();
                if(a!=null && b!=null)a.SwapPorts(b);
                var open=openTransport;openTransport=openThirdTransport;openThirdTransport=open;
                CharacterSelection.Broadcast();
            }
            if(Role==Role.Host)Status=PartyStatus();
            return true;
        }
        public static Connection BroadcastConnection
        {
            get { return Role == Role.Host && ThirdMode ? (SecondConnected ? Connection : ThirdConnected ? ThirdConnection : null) : Connection; }
        }
        public static string RemoteName { get; private set; }
        /// <summary>The link dropped without a goodbye; the client is redialling, the host waits for it to come back.</summary>
        public static bool Reconnecting { get; private set; }

        /// <summary>How long a dropped player may take to come back before the session ends.</summary>
        public const float ReconnectWindow = 60f;

        private static Func<IDatagramTransport> openTransport;
        private static Func<IDatagramTransport> openThirdTransport;
        private static float reconnectDeadline;
        private static float thirdReconnectDeadline;
        private static uint helloNonce;
        private static uint acceptedNonce;
        private static uint acceptedThirdNonce;
        private static readonly string[] guestIds = new string[4], guestNames = new string[4];
        private static uint nextNonce=(uint)new System.Random().Next(1,int.MaxValue);
        private static readonly Queue<uint> secondNonceOrder=new Queue<uint>(),thirdNonceOrder=new Queue<uint>();
        private static readonly HashSet<uint> secondNonces=new HashSet<uint>(),thirdNonces=new HashSet<uint>();
        // Openers identify the advertised seat. Its listener moves to the
        // other native controller after a promotion, so use the public number.
        private static bool SeenOpener(int seat, uint nonce)
        {
            return (seat == 2 ? secondNonces : thirdNonces).Contains(nonce);
        }
        private static void RememberNonce(int seat, uint nonce)
        {
            var order = seat == 2 ? secondNonceOrder : thirdNonceOrder;
            var seen = seat == 2 ? secondNonces : thirdNonces;
            if (!seen.Add(nonce)) return;
            order.Enqueue(nonce);
            if (order.Count > 64) seen.Remove(order.Dequeue());
        }
        private static bool? runInBackgroundBefore;
        private static double connectStarted;
        private static double lastHelloSent;
        private static string localName;

        public static bool IsHost { get { return Role == Role.Host && State == LinkState.Connected; } }
        public static bool IsClient { get { return Role == Role.Client && State == LinkState.Connected; } }

        static Session()
        {
            Status = "Offline";
        }

        /// <param name="listen">Opens the listening transport; called again to wait for a dropped player.</param>
        public static void StartHost(Func<IDatagramTransport> listen, string playerName)
        {
            Stop("restart");
            IDatagramTransport transport = listen();
            openTransport = listen;
            localName = PlayerLabel(playerName);
            Role = Role.Host;
            CharacterSelection.ResetHost();
            PersonalMenus.Reset();
            Listen(transport);
            Status = "Hosting — waiting for a player to join";
            KeepRunningInBackground(true);
        }

        public static void StartHostThree(Func<IDatagramTransport> listenSecond,
            Func<IDatagramTransport> listenThird, string playerName)
        {
            StartHost(listenSecond, playerName);
            try
            {
                ThirdMode = true;
                openThirdTransport = listenThird;
                ListenThird(listenThird());
                Status = "Hosting P1; waiting for P2 and P3";
            }
            catch
            {
                Stop("could not open third player port");
                throw;
            }
        }

        /// <param name="dial">Opens a transport to the host; called again to reconnect after a drop.</param>
        public static void StartClient(Func<IDatagramTransport> dial, string playerName)
        {
            StartClient(dial, playerName, 2);
        }

        public static void StartClient(Func<IDatagramTransport> dial, string playerName, int slot)
        {
            if (slot != 2 && slot != 3) throw new ArgumentOutOfRangeException("slot");
            Stop("restart");
            RoomAccess.Reset(false);
            IDatagramTransport transport = dial();
            openTransport = dial;
            localName = PlayerLabel(playerName);
            ClientSlot = initialSlot = slot;
            Role = Role.Client;
            Dial(transport);
            Status = "Connecting to " + transport.PeerDescription + " ...";
            KeepRunningInBackground(true);
        }

        private static void Listen(IDatagramTransport transport)
        {
            State = LinkState.Waiting;
            Connection = new Connection(transport);
            Connection.OnMessage += HostOnMessage;
            Plugin.Log.LogInfo("Hosting: " + transport.GetType().Name);
        }

        private static void Dial(IDatagramTransport transport)
        {
            State = LinkState.Connecting;
            var route=transport as ISeatTransport;
            if(route!=null)route.SetSeat(initialSlot,ClientSlot);
            Connection = new Connection(transport);
            Connection.OnMessage += ClientOnMessage;
            helloNonce=++nextNonce;if(helloNonce==0)helloNonce=++nextNonce;
            RoomAccess.ClearChallenge();
            Connection.BeginHandshake(helloNonce);
            connectStarted = Connection.Now;
            lastHelloSent = -10;
            Plugin.Log.LogInfo("Connecting: " + transport.PeerDescription);
        }

        private static void ListenThird(IDatagramTransport transport)
        {
            ThirdConnection = new Connection(transport);
            ThirdConnection.OnMessage += HostThirdOnMessage;
            Plugin.Log.LogInfo("Hosting third slot: " + transport.GetType().Name);
        }

        private static void RefreshBroadcast()
        {
            if (!ThirdMode || Role != Role.Host) return;
            if (Connection != null) Connection.MirrorWorldTo = SecondConnected && ThirdConnected ? ThirdConnection : null;
            if (ThirdConnection != null) ThirdConnection.MirrorWorldTo = null;
            State = SecondConnected || ThirdConnected ? LinkState.Connected : LinkState.Waiting;
        }

        /// <summary>
        /// The link timed out (or the client redialled): keep the session and wait for it to come back. The host
        /// keeps its game and Mugman, and listens again; the client keeps its mirrored scene, and redials.
        /// </summary>
        private static void LoseConnection(string why)
        {
            if (Role == Role.Host && ThirdMode)
            {
                DropSecond(why, true);
                return;
            }
            if (Role == Role.Host) {Intermission.Lost(2,true);UI.LocalSettings.SetSlotPaused(2, false);}
            if (Role == Role.Client) { UI.LocalSettings.EndSession();PersonalMenus.Reset(); }
            else PersonalMenus.ResetSeat(2);
            Plugin.Log.LogInfo("Connection lost (" + why + "); reconnecting for up to " + ReconnectWindow + " s");
            Connection.Dispose(); // no goodbye: the other side should keep waiting for us
            Connection = null;
            Reconnecting = true;
            reconnectDeadline = Time.realtimeSinceStartup + ReconnectWindow;
            try
            {
                if (Role == Role.Host)
                {
                    SecondConnected = false;
                    RemoteInput.ResetHost(); // Mugman lets go of every button while his player is away
                    Listen(openTransport());
                    Status = RemoteName + " lost connection — waiting for them to come back";
                }
                else
                {
                    Dial(openTransport());
                    Status = "Connection lost — reconnecting to " + RemoteName + " ...";
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError("Could not reopen the connection: " + ex.Message);
                Stop("connection timed out");
            }
        }

        private static void DropSecond(string reason, bool reconnecting)
        {
            UI.LocalSettings.SetSlotPaused(2, false);
            PersonalMenus.ResetSeat(2);
            Plugin.Log.LogInfo("Player 2 disconnected: " + reason);
            if (Connection != null) { Connection.Dispose(); Connection = null; }
            SecondConnected = false;
            Reconnecting = reconnecting;
            if(!reconnecting)RoomAccess.Forget(2);
            CharacterSelection.Broadcast();
            if(Intermission.Lost(2,reconnecting))RemoteInput.ResetSecond();else HostSync.OnSecondDisconnected();
            reconnectDeadline = Time.realtimeSinceStartup + ReconnectWindow;
            try
            {
                Listen(openTransport());
                RefreshBroadcast();
                Status = PartyStatus();
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError("Could not reopen P2 port: " + ex.Message);
                Stop("P2 port failed");
            }
        }

        private static void DropThird(string reason, bool reconnecting)
        {
            UI.LocalSettings.SetSlotPaused(3, false);
            PersonalMenus.ResetSeat(3);
            Plugin.Log.LogInfo("Player 3 disconnected: " + reason);
            if (ThirdConnection != null) { ThirdConnection.Dispose(); ThirdConnection = null; }
            ThirdConnected = false;
            ThirdReconnecting = reconnecting;
            if(!reconnecting)RoomAccess.Forget(3);
            if (Connection != null) Connection.MirrorWorldTo = null;
            CharacterSelection.Broadcast();
            if(Intermission.Lost(3,reconnecting))RemoteInput.ResetThird();else HostSync.OnThirdDisconnected();
            thirdReconnectDeadline = Time.realtimeSinceStartup + ReconnectWindow;
            try
            {
                ListenThird(openThirdTransport());
                RefreshBroadcast();
                Status = PartyStatus();
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError("Could not reopen P3 port: " + ex.Message);
                Stop("P3 port failed");
            }
        }

        /// <summary>
        /// Unity stops updating an unfocused window unless runInBackground is set, which would freeze the partner's
        /// game (and time the session out) whenever this player alt-tabs. Keep running while a session exists, and
        /// put the game's own setting back afterwards so offline play pauses on alt-tab as usual.
        /// </summary>
        private static void KeepRunningInBackground(bool keep)
        {
            if (keep)
            {
                if (runInBackgroundBefore == null) runInBackgroundBefore = Application.runInBackground;
                Application.runInBackground = true;
            }
            else if (runInBackgroundBefore != null)
            {
                Application.runInBackground = runInBackgroundBefore.Value;
                runInBackgroundBefore = null;
            }
        }

        public static void Stop(string reason)
        {
            Intermission.Reset();
            RoomAccess.Reset(reason=="restart" && Role==Role.None);
            UI.LocalSettings.EndSession();
            PersonalMenus.Reset();
            if (ThirdConnection != null)
            {
                try { ThirdConnection.SendBye(); } catch { }
                ThirdConnection.Dispose();
                ThirdConnection = null;
            }
            if (Connection != null)
            {
                try { Connection.SendBye(); } catch { }
                Connection.Dispose();
                Connection = null;
                Plugin.Log.LogInfo("Session stopped: " + reason);
            }
            if (Role == Role.Host) HostSync.OnSessionEnded();
            if (Role == Role.Client) ClientMirror.OnSessionEnded();
            SteamSupport.EndHosting(); // clear rich presence / lobby on every kind of session end
            Role = Role.None;
            State = LinkState.Idle;
            RemoteName = null;
            ThirdName = null;
            ThirdMode = false;
            SecondConnected = false;
            ThirdConnected = false;
            ThirdReconnecting = false;
            openThirdTransport = null;
            acceptedThirdNonce = 0;
            secondNonces.Clear();thirdNonces.Clear();secondNonceOrder.Clear();thirdNonceOrder.Clear();
            Array.Clear(guestIds, 0, guestIds.Length);
            Array.Clear(guestNames, 0, guestNames.Length);
            ClientSlot = initialSlot = 0;
            swapped = false;
            Reconnecting = false;
            openTransport = null;
            acceptedNonce = 0;
            KeepRunningInBackground(false);
            Status = reason == "restart" ? "Offline" : "Offline (" + reason + ")";
        }

        /// <summary>Called early every frame: receive and dispatch network traffic.</summary>
        public static void PreUpdate()
        {
            if (Connection == null) return;
            Connection.Receive();
            if (Connection == null) return; // a message may have ended the session
            if (ThirdConnection != null) ThirdConnection.Receive();
            if (Connection == null) return;
            // Only a validated Hello owns a seat. Release tentative endpoints
            // without closing the listener or discarding a reconnect reservation.
            if (Role == Role.Host)
            {
                if (!SecondConnected) (Connection.Transport as IPendingPeer)?.ReleasePendingPeer();
                if (ThirdConnection != null && !ThirdConnected)
                    (ThirdConnection.Transport as IPendingPeer)?.ReleasePendingPeer();
            }
            if ((Role == Role.Host ? (ThirdMode ? SecondConnected : State == LinkState.Connected) :
                State == LinkState.Connected) && Connection.TimedOut)
            {
                LoseConnection("no packets for a while");
                return;
            }
            if (ThirdConnected && ThirdConnection != null && ThirdConnection.TimedOut)
            {
                DropThird("no packets for a while", true);
            }
            if (Reconnecting && (ThirdMode ? !SecondConnected : State != LinkState.Connected) && Time.realtimeSinceStartup > reconnectDeadline)
            {
                if (Role == Role.Host && ThirdMode) {
                    Reconnecting = false; RoomAccess.Forget(2);
                    if(Intermission.Forget(2))HostSync.OnSecondDisconnected();
                    Status = PartyStatus(); CharacterSelection.Broadcast();
                }
                else
                {
                    Stop(Role == Role.Host ? RemoteName + " did not come back" : "lost the connection to the host");
                    return;
                }
            }
            if (ThirdReconnecting && Time.realtimeSinceStartup > thirdReconnectDeadline)
            {
                ThirdReconnecting = false;
                RoomAccess.Forget(3);if(Intermission.Forget(3))HostSync.OnThirdDisconnected();
                Status = PartyStatus();
                CharacterSelection.Broadcast();
            }
            if (IsHost) RemoteInput.ReleaseIfStale(Connection==null?0:Connection.Now,ThirdConnection==null?0:ThirdConnection.Now);
            if (Role == Role.Client && State == LinkState.Connecting)
            {
                double now = Connection.Now;
                if (lastHelloSent < 0)
                {
                    lastHelloSent = now;
                    SendHello(); // reliable: the connection layer retransmits until the host acks
                }
                if (!Reconnecting && now - connectStarted > (RoomAccess.Challenged ? 45.0 : 20.0))
                {
                    Stop("could not reach host");
                    State = LinkState.Failed;
                }
            }
        }

        /// <summary>Called late every frame: produce outgoing traffic and flush.</summary>
        public static void PostUpdate()
        {
            if (Connection == null && ThirdConnection == null) return;
            // A failing sync tick must never stop acks/pings from going out.
            try
            {
                if (IsHost && BroadcastConnection != null) HostSync.Tick(BroadcastConnection);
                if (IsClient && Connection != null) ClientMirror.Tick(Connection);
            }
            catch (Exception ex)
            {
                LogThrottled("Sync tick failed: " + ex);
            }
            if (Connection != null) Connection.Flush();
            if (ThirdConnection != null) ThirdConnection.Flush();
        }

        private static float lastErrorLog = -100f;
        private static int suppressedErrors;

        private static void LogThrottled(string message)
        {
            if (Time.unscaledTime - lastErrorLog < 5f) { suppressedErrors++; return; }
            lastErrorLog = Time.unscaledTime;
            Plugin.Log.LogError(message + (suppressedErrors > 0 ? " (+" + suppressedErrors + " suppressed)" : ""));
            suppressedErrors = 0;
        }

        internal static bool SubmitPassword(string value)
        {
            if(Role!=Role.Client || State!=LinkState.Connecting || Connection==null ||
                !RoomAccess.Submit(value,helloNonce,ClientSlot,localName))return false;
            SendHello(true); Status="Checking room password ...";
            return true;
        }

        private static void SendHello(bool replace=false)
        {
            NetWriter w = new NetWriter(64);
            w.U8(Protocol.Version);
            w.Str(localName);
            w.Str(Application.version);
            w.U32(helloNonce); // newer field: hosts before 0.1.3 stop reading after the game version
            w.U8((byte)ClientSlot);
            RoomAccess.WriteTicket(w);
            if(replace)Connection.UpdateHello(w);
            else Connection.SendReliable(MsgType.Hello, w);
        }

        private static string PlayerLabel(string name)
        {
            // Use the same length as the name field. Keep menu formatting
            // and line breaks out of remote labels and connection status.
            string label = (name ?? "").Replace("\r"," ").Replace("\n"," ").Replace("\t"," ")
                .Replace("<","").Replace(">","").Trim();
            if (label.Length <= 24) return label;
            return label.Substring(0, char.IsHighSurrogate(label[23]) ? 23 : 24);
        }

        private static bool MatchesGuest(Connection link, int native, string name, bool reserved, NetReader r)
        {
            IPendingPeer peer = link.Transport as IPendingPeer;
            string id = peer == null ? link.Transport.PeerDescription : peer.ReconnectId;
            if (reserved && (guestIds[native] != id || guestNames[native] != name))
            {
                var reply = new NetWriter(96);
                reply.Str("P" + Number(native) + " is reserved for a reconnecting player.");
                reply.U32(link.ReceivingHelloGeneration);
                link.RejectHello(reply);
                // A stray opener on the established socket must not detach the live guest.
                if (peer != null && !GuestConnected(Number(native))) peer.ReleasePendingPeer();
                return false;
            }
            if(!RoomAccess.Admit(link,native,id,name,reserved,r,Time.realtimeSinceStartup))return false;
            guestIds[native] = id;
            guestNames[native] = name;
            return true;
        }

        private static void HostOnMessage(MsgType type, NetReader r)
        {
            switch (type)
            {
                case MsgType.Hello:
                {
                    if(Connection==null || !Connection.ReceivingHello)return;
                    byte version=r.U8();string name=r.Str();string gameVersion=r.Str();
                    bool shape=r.Remaining==21 || r.Remaining==53;
                    uint nonce=shape?r.U32():0;int slot=shape?r.U8():0;
                    bool valid=shape && nonce!=0 && version==Protocol.Version && gameVersion==Application.version && slot==Number(2) && nonce==Connection.ReceivingHelloGeneration;
                    if (valid && SeenOpener(slot, nonce)) return;
                    if(SecondConnected) {
                        // Invalid/same-generation openers cannot tear down or pollute a live peer's reliable stream.
                        if(!valid || nonce==acceptedNonce)return;
                    } else if(!valid) {
                        NetWriter reject=new NetWriter(64);
                        reject.Str("Expected P"+Number(2)+" and protocol "+Protocol.Version+", game "+Application.version);reject.U32(Connection.ReceivingHelloGeneration);
                        Connection.RejectHello(reject);
                        return;
                    }
                    name = PlayerLabel(name);
                    if (!MatchesGuest(Connection, 2, name, Reconnecting || SecondConnected,r)) return;
                    bool rejoined=SecondConnected || Reconnecting;
                    Connection=Connection.RestartAfterHello();
                    Connection.OnMessage+=HostOnMessage;
                    RemoteName = string.IsNullOrEmpty(name) ? "Player "+Number(2) : name;
                    State = LinkState.Connected;
                    SecondConnected = true;
                    Reconnecting = false;
                    acceptedNonce = nonce;RememberNonce(slot, nonce);
                    Status = ThirdMode ? PartyStatus() :
                        rejoined ? RemoteName + " reconnected" : RemoteName + " joined - joining the map automatically";
                    NetWriter welcome = new NetWriter(64);
                    welcome.Str(localName);
                    welcome.U8((byte)Number(2));welcome.U32(nonce);
                    Connection.SendReliable(MsgType.Welcome, welcome);
                    if(swapped)SendOrder(2);
                    if(rejoined)UI.LocalSettings.SetSlotPaused(2,false);
                    UI.LocalSettings.SendMask(Connection);
                    Intermission.Joined(2,rejoined,Time.realtimeSinceStartup);
                    CharacterSelection.Join(2,rejoined);
                    PersonalMenus.ResetSeat(2);
                    RefreshBroadcast();
                    HostSync.OnClientJoined(Connection);
                    SteamSupport.RememberPartner(Connection.Transport);
                    if (!rejoined) SaveBackups.BackUp();
                    Plugin.Log.LogInfo("Client " + (rejoined ? "rejoined: " : "joined: ") + RemoteName + " from " + Connection.Transport.PeerDescription);
                    break;
                }
                case MsgType.ReadyRequest:
                    if(SecondConnected && r.Remaining==1) CharacterSelection.SetReady(2,r.Bool());
                    break;
                case MsgType.CharacterRequest:
                    if(SecondConnected && r.Remaining==1) { if(!CharacterSelection.Choose(2,(sbyte)r.U8()))CharacterSelection.Broadcast(); }
                    break;
                case MsgType.Input:
                    if (SecondConnected) RemoteInput.OnInputMessage(r, Connection.Now);
                    break;
                case MsgType.CardAction:
                    if(SecondConnected)PersonalMenus.ReceiveAction(2,r);
                    break;
                case MsgType.PrivatePause:
                    if (SecondConnected && r.Remaining == 1) UI.LocalSettings.SetSlotPaused(2, r.Bool());
                    break;
                case MsgType.SceneRequest:
                    if(SecondConnected && r.Remaining==0 && Connection.AllowSceneRequest())HostSync.ResendScene();
                    break;
                case MsgType.SceneReady:
                    if (SecondConnected && r.Remaining==2) {
                        ushort serial=r.U16();HostSync.OnClientSceneReady(serial);PersonalMenus.Ready(2,serial);Intermission.Ready(2,serial);
                    }
                    break;
                case MsgType.Bye:
                    if (!SecondConnected) return;
                    if (ThirdMode) DropSecond("left", false);
                    else Stop("player 2 left");
                    break;
            }
        }

        private static void HostThirdOnMessage(MsgType type, NetReader r)
        {
            switch (type)
            {
                case MsgType.Hello:
                {
                    if(ThirdConnection==null || !ThirdConnection.ReceivingHello)return;
                    byte version=r.U8();string name=r.Str();string gameVersion=r.Str();
                    bool shape=r.Remaining==21 || r.Remaining==53;
                    uint nonce=shape?r.U32():0;int slot=shape?r.U8():0;
                    bool valid=shape && nonce!=0 && version==Protocol.Version && gameVersion==Application.version && slot==Number(3) && nonce==ThirdConnection.ReceivingHelloGeneration;
                    if (valid && SeenOpener(slot, nonce)) return;
                    if(ThirdConnected) {
                        if(!valid || nonce==acceptedThirdNonce)return;
                    } else if(!valid) {
                        NetWriter reject=new NetWriter(64);
                        reject.Str("Expected P"+Number(3)+" and protocol "+Protocol.Version+", game "+Application.version);reject.U32(ThirdConnection.ReceivingHelloGeneration);
                        ThirdConnection.RejectHello(reject);return;
                    }
                    name = PlayerLabel(name);
                    if (!MatchesGuest(ThirdConnection, 3, name, ThirdReconnecting || ThirdConnected,r)) return;
                    bool rejoined=ThirdConnected || ThirdReconnecting;
                    ThirdConnection=ThirdConnection.RestartAfterHello();
                    ThirdConnection.OnMessage+=HostThirdOnMessage;
                    ThirdName = string.IsNullOrEmpty(name) ? "Player "+Number(3) : name;
                    ThirdConnected = true;
                    ThirdReconnecting = false;
                    acceptedThirdNonce = nonce;RememberNonce(slot, nonce);
                    RefreshBroadcast();
                    Status = PartyStatus();
                    NetWriter welcome = new NetWriter(64);
                    welcome.Str(localName);
                    welcome.U8((byte)Number(3));welcome.U32(nonce);
                    ThirdConnection.SendReliable(MsgType.Welcome, welcome);
                    if(swapped)SendOrder(3);
                    if(rejoined)UI.LocalSettings.SetSlotPaused(3,false);
                    UI.LocalSettings.SendMask(ThirdConnection);
                    Intermission.Joined(3,rejoined,Time.realtimeSinceStartup);
                    CharacterSelection.Join(3,rejoined);
                    PersonalMenus.ResetSeat(3);
                    HostSync.OnThirdClientJoined();
                    if (!rejoined) SaveBackups.BackUp();
                    Plugin.Log.LogInfo("Player 3 " + (rejoined ? "rejoined: " : "joined: ") + ThirdName + " from " + ThirdConnection.Transport.PeerDescription);
                    break;
                }
                case MsgType.ReadyRequest:
                    if(ThirdConnected && r.Remaining==1) CharacterSelection.SetReady(3,r.Bool());
                    break;
                case MsgType.CharacterRequest:
                    if(ThirdConnected && r.Remaining==1) { if(!CharacterSelection.Choose(3,(sbyte)r.U8()))CharacterSelection.Broadcast(); }
                    break;
                case MsgType.Input:
                    if (ThirdConnected) RemoteInput.OnThirdInputMessage(r, ThirdConnection.Now);
                    break;
                case MsgType.CardAction:
                    if(ThirdConnected)PersonalMenus.ReceiveAction(3,r);
                    break;
                case MsgType.PrivatePause:
                    if (ThirdConnected && r.Remaining == 1) UI.LocalSettings.SetSlotPaused(3, r.Bool());
                    break;
                case MsgType.SceneRequest:
                    if(ThirdConnected && r.Remaining==0 && ThirdConnection.AllowSceneRequest())HostSync.ResendScene();
                    break;
                case MsgType.SceneReady:
                    if (ThirdConnected && r.Remaining==2) {
                        ushort serial=r.U16();HostSync.OnClientSceneReady(serial);PersonalMenus.Ready(3,serial);Intermission.Ready(3,serial);
                    }
                    break;
                case MsgType.Bye:
                    if (ThirdConnected) DropThird("left", false);
                    break;
            }
        }

        private static void ClientOnMessage(MsgType type, NetReader r)
        {
            switch (type)
            {
                case MsgType.SeatOrder:
                    if(!IsClient || r.Remaining!=2)return;
                    bool flip=r.Bool();int assigned=r.U8();
                    if(assigned!=ClientSlot && !(ClientSlot==3 && assigned==2))return;
                    swapped=flip;ClientSlot=assigned;
                    var route=Connection.Transport as ISeatTransport;
                    if(route!=null)route.SetSeat(initialSlot,ClientSlot);
                    Status="Connected to "+RemoteName+" as P"+ClientSlot;
                    break;
                case MsgType.NativeMenu:
                    if(State==LinkState.Connected) NativeMenus.Receive(r);
                    break;
                case MsgType.PersonalCard:
                    if(State==LinkState.Connected)PersonalMenus.ReceiveCard(r);
                    break;
                case MsgType.MapActivity:
                    if(State==LinkState.Connected)PersonalMenus.ReceiveActivity(r);
                    break;
                case MsgType.Characters:
                    if(State==LinkState.Connected) CharacterSelection.Receive(r);
                    break;
                case MsgType.PrivatePause:
                    if (State == LinkState.Connected && r.Remaining == 1) UI.LocalSettings.ReceiveMask(r.U8());
                    break;
                case MsgType.Intermission:
                    if(IsClient)Intermission.Receive(r,Time.realtimeSinceStartup,Connection.RttSeconds);
                    break;
                case MsgType.Admission:
                    if(State==LinkState.Connecting && RoomAccess.OnRequest(r,helloNonce))
                        Status=RoomAccess.Waiting?"Waiting for the host to approve ...":RoomAccess.Prompt?"Room password required":"Checking room password ...";
                    break;
                case MsgType.Welcome:
                {
                    if (State == LinkState.Connected) return;
                    bool rejoined = Reconnecting && ClientMirror.Mirroring;
                    string hostName=r.Str();int assignedSlot=r.U8();
                    if(r.Remaining==0) {
                        Stop("Use the same v0.9.0 mod release on every PC.");State=LinkState.Failed;return;
                    }
                    if(r.Remaining!=4 || r.U32()!=helloNonce)return;
                    RemoteName=PlayerLabel(hostName);
                    if (assignedSlot != ClientSlot)
                    {
                        Stop("host assigned unexpected player slot " + assignedSlot);
                        State = LinkState.Failed;
                        return;
                    }
                    RoomAccess.ClearChallenge();
                    Connection.CompleteHandshake();
                    State = LinkState.Connected;
                    Reconnecting = false;
                    Status = (rejoined ? "Reconnected to " : "Connected to ") + RemoteName + " as P" + ClientSlot;
                    if (rejoined) ClientMirror.OnReconnected();
                    else ClientMirror.OnConnected();
                    UI.LocalSettings.ClientConnected();
                    SteamSupport.RememberPartner(Connection.Transport);
                    if (!rejoined) SaveBackups.BackUp();
                    Plugin.Log.LogInfo(Status);
                    break;
                }
                case MsgType.Reject:
                    string reason=r.Str();
                    if(r.Remaining==4) {if(r.U32()!=helloNonce)return;}
                    else if(r.Remaining!=0)return;
                    Stop(reason);
                    State = LinkState.Failed;
                    break;
                case MsgType.Bye:
                    Stop("host ended the session");
                    break;
                default:
                    if (State == LinkState.Connected) ClientMirror.OnMessage(type, r);
                    break;
            }
        }
    }
}
