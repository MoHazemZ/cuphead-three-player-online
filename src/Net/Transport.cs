// C# 7.3, Cuphead GOG 1.3.4 x64, BepInEx 5, Unity 2017.4.9.
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using Steamworks;

namespace CupheadOnline.Net
{
    /// <summary>Unreliable datagram pipe to exactly one remote peer.</summary>
    public interface IDatagramTransport : IDisposable
    {
        /// <summary>True once a remote peer is known (client: immediately; host: after first packet).</summary>
        bool HasPeer { get; }
        string PeerDescription { get; }
        int MaxDatagramSize { get; }
        void Send(byte[] data, int length);
        /// <summary>Returns false when no datagram is pending. The buffer is owned by the transport until the next call.</summary>
        bool TryReceive(out byte[] data, out int length);
    }

    /// <summary>Plain UDP. The host binds a port and adopts the first peer that sends a connect request (Hello).</summary>
    public sealed class UdpTransport : IDatagramTransport, Session.ISeatTransport
    {
        private Socket socket;
        private readonly int originalPort;

        string Session.IPendingPeer.ReconnectId { get { return peer == null ? null : peer.Address.ToString(); } }

        void Session.IPendingPeer.ReleasePendingPeer()
        {
            if (isHost) peer = null;
        }
        void Session.ISeatTransport.SetSeat(int initial,int current)
        {
            if(!isHost && initial==3 && current==2)
                peer=new IPEndPoint(peer.Address,originalPort-1);
        }
        void Session.ISeatTransport.SwapPorts(Session.ISeatTransport target)
        {
            var other=(UdpTransport)target;
            var old=socket;socket=other.socket;other.socket=old;
            int port=LocalPort;LocalPort=other.LocalPort;other.LocalPort=port;
        }
        private IPEndPoint peer;
        private long nextProbe;
        private EndPoint receiveFrom = new IPEndPoint(IPAddress.Any, 0);
        private readonly byte[] recvBuffer = new byte[2048];
        private readonly bool isHost;

        public bool HasPeer { get { return peer != null; } }
        public int LocalPort { get; private set; }
        public string PeerDescription { get { return peer == null ? "(waiting)" : peer.ToString(); } }
        public int MaxDatagramSize { get { return 1200; } }

        public static UdpTransport Host(int port)
        {
            return new UdpTransport(new IPEndPoint(IPAddress.Any, port), null, true);
        }

        public static UdpTransport Connect(string host, int port)
        {
            IPAddress address;
            if (!IPAddress.TryParse(host, out address))
            {
                address = null;
                foreach (IPAddress candidate in Dns.GetHostAddresses(host))
                {
                    if (candidate.AddressFamily == AddressFamily.InterNetwork) { address = candidate; break; }
                }
                if (address == null) throw new InvalidOperationException("Could not resolve an IPv4 address for " + host);
            }
            if (address.AddressFamily != AddressFamily.InterNetwork)
                throw new ArgumentException("Use an IPv4 address for this connection.", "host");
            return new UdpTransport(new IPEndPoint(IPAddress.Any, 0), new IPEndPoint(address, port), false);
        }

        private UdpTransport(IPEndPoint bind, IPEndPoint remote, bool isHost)
        {
            this.isHost = isHost;
            socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            try
            {
                socket.Blocking = false;
                socket.ReceiveBufferSize = 1 << 20;
                socket.SendBufferSize = 1 << 20;
                socket.Bind(bind);
                LocalPort = ((IPEndPoint)socket.LocalEndPoint).Port;
                peer = remote;
                originalPort=remote==null?0:remote.Port;
            }
            catch
            {
                // The caller never receives a transport to dispose if binding fails.
                socket.Close();
                throw;
            }
        }

        public void Send(byte[] data, int length)
        {
            if (peer == null) return;
            try { socket.SendTo(data, 0, length, SocketFlags.None, peer); }
            catch (SocketException) { }
        }

        public bool TryReceive(out byte[] data, out int length)
        {
            data = recvBuffer;
            length = 0;
            for (int attempt=0; attempt<64; attempt++)
            {
                // Available is zero when an empty UDP datagram is at the head.
                if (!socket.Poll(0, SelectMode.SelectRead)) return false;
                int n;
                try { n = socket.ReceiveFrom(recvBuffer, ref receiveFrom); }
                catch (SocketException) { return false; }
                if (n <= 0) continue;
                if(isHost && PathProbe.Request(recvBuffer,n)) {
                    long now=System.Diagnostics.Stopwatch.GetTimestamp();
                    if(!RoomAccess.Locked && now>=nextProbe) {
                        nextProbe=now+System.Diagnostics.Stopwatch.Frequency/24;
                        recvBuffer[5]=2;
                        try{socket.SendTo(recvBuffer,0,n,SocketFlags.None,receiveFrom);}catch(SocketException){}
                    }
                    continue;
                }
                if (peer == null)
                {
                    if (!isHost || !Protocol.IsConnectRequest(recvBuffer, n)) continue;
                    // ReceiveFrom can replace its endpoint reference. Keep the adopted peer independent of scratch state.
                    IPEndPoint from = (IPEndPoint)receiveFrom;
                    peer = new IPEndPoint(new IPAddress(from.Address.GetAddressBytes()), from.Port);
                }
                else if (!receiveFrom.Equals(peer))
                {
                    // A promotion arrives from the base port of the same host. Connection.Receive
                    // verifies this session's generation before accepting any message or ACK.
                    var from=(IPEndPoint)receiveFrom;
                    if(isHost || !Session.IsClient || Session.ClientSlot!=3 || from.Port!=peer.Port-1 ||
                       !peer.Address.Equals(from.Address) || !Protocol.IsHello(recvBuffer,n) ||
                       Protocol.IsConnectRequest(recvBuffer,n))continue;
                }
                length = n;
                return true;
            }
            return false;
        }

        public void Dispose()
        {
            try { socket.Close(); } catch { }
        }
    }

    /// <summary>Steam P2P (ISteamNetworking) — NAT traversal and relay through Valve, no port forwarding needed.</summary>
    public sealed class SteamTransport : IDatagramTransport, Session.IPendingPeer
    {
        private const int Channel = 7;
        private CSteamID peer;
        private bool hasPeer;
        private readonly bool isHost;
        private readonly byte[] recvBuffer = new byte[4096];
        private Callback<P2PSessionRequest_t> sessionRequest;

        string Session.IPendingPeer.ReconnectId { get { return hasPeer ? peer.m_SteamID.ToString() : null; } }

        void Session.IPendingPeer.ReleasePendingPeer()
        {
            if (!isHost || !hasPeer) return;
            hasPeer = false;
            peer = CSteamID.Nil;
        }

        public bool HasPeer { get { return hasPeer; } }
        public string PeerDescription
        {
            get
            {
                if (!hasPeer) return "(waiting)";
                string name = SteamFriends.GetFriendPersonaName(peer);
                return string.IsNullOrEmpty(name) ? peer.ToString() : name + " (" + peer + ")";
            }
        }
        public int MaxDatagramSize { get { return 1150; } }

        public static bool Available
        {
            get
            {
                // SteamManager (Assembly-CSharp) is internal; it owns SteamAPI.Init and RunCallbacks.
                try
                {
                    System.Reflection.PropertyInfo p = HarmonyLib.AccessTools.Property(HarmonyLib.AccessTools.TypeByName("SteamManager"), "Initialized");
                    return p != null && (bool)p.GetValue(null, null) && SteamUser.GetSteamID().IsValid();
                }
                catch { return false; }
            }
        }

        public static ulong LocalId { get { return SteamUser.GetSteamID().m_SteamID; } }

        public ulong PeerId { get { return hasPeer ? peer.m_SteamID : 0UL; } }

        public static SteamTransport Host()
        {
            return new SteamTransport(true, CSteamID.Nil);
        }

        public static SteamTransport Connect(ulong steamId)
        {
            return new SteamTransport(false, new CSteamID(steamId));
        }

        private SteamTransport(bool isHost, CSteamID remote)
        {
            this.isHost = isHost;
            SteamNetworking.AllowP2PPacketRelay(true);
            sessionRequest = Callback<P2PSessionRequest_t>.Create(OnSessionRequest);
            if (!isHost)
            {
                peer = remote;
                hasPeer = true;
            }
        }

        private void OnSessionRequest(P2PSessionRequest_t request)
        {
            if (!isHost && request.m_steamIDRemote != peer) return;
            if (isHost && hasPeer && request.m_steamIDRemote != peer) return;
            SteamNetworking.AcceptP2PSessionWithUser(request.m_steamIDRemote);
        }

        public void Send(byte[] data, int length)
        {
            if (!hasPeer) return;
            // Plain unreliable (not NoDelay): NoDelay packets are dropped until the P2P session is established.
            SteamNetworking.SendP2PPacket(peer, data, (uint)length, EP2PSend.k_EP2PSendUnreliable, Channel);
        }

        public bool TryReceive(out byte[] data, out int length)
        {
            data = recvBuffer;
            length = 0;
            uint size;
            int budget = 64;
            while (budget-- > 0 && SteamNetworking.IsP2PPacketAvailable(out size, Channel))
            {
                if (size > recvBuffer.Length)
                {
                    // Drain oversized junk.
                    byte[] big = new byte[size];
                    CSteamID junkFrom;
                    if (!SteamNetworking.ReadP2PPacket(big, size, out size, out junkFrom, Channel)) return false;
                    continue;
                }
                CSteamID from;
                if (!SteamNetworking.ReadP2PPacket(recvBuffer, (uint)recvBuffer.Length, out size, out from, Channel)) return false;
                if (!hasPeer)
                {
                    if (!isHost || !Protocol.IsConnectRequest(recvBuffer, (int)size)) continue;
                    peer = from;
                    hasPeer = true;
                }
                else if (from != peer)
                {
                    continue;
                }
                length = (int)size;
                return true;
            }
            return false;
        }

        public void Dispose()
        {
            if (hasPeer) SteamNetworking.CloseP2PSessionWithUser(peer);
            if (sessionRequest != null) sessionRequest.Unregister();
            sessionRequest = null;
        }
    }
}
