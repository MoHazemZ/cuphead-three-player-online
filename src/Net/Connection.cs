// C# 7.3; Cuphead 1.3.4 GOG x64 with multiplayer assembly; BepInEx 5 on Unity 2017.4.9.
using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace CupheadOnline.Net
{
    public delegate void MessageHandler(MsgType type, NetReader reader);

    /// <summary>
    /// Message layer over an unreliable datagram transport.
    /// Datagram: magic(2) version(1) ack(u16 = next reliable seq expected) sack(u32: bit i = seq ack+1+i already
    /// buffered out of order) generation(u32: accepted Hello nonce), then messages:
    ///   flags(u8: bit0 reliable) [seq u16 if reliable] type(u8) length(u16) payload
    /// Reliable messages are delivered in order exactly once; unreliable ones best-effort.
    /// </summary>
    public sealed partial class Connection : IDisposable
    {
        public const int MaxReliablePayload = 1000;
        private const int MessageOverhead = 6;
        private const int UiHeader = 5; // original type, total bytes, offset
        private const int UiChunk = MaxReliablePayload - UiHeader;
        private byte[] partialUi;
        private MsgType partialType;
        private int partialOffset;
        private const int ReceiveWindow = 2048;
        // Never let an unresponsive receiver wrap the reliable sequence space.
        private const int ReliableLimit = 8192;
        private const double TimeoutSeconds = 12.0;

        private sealed class Pending
        {
            public ushort Seq;
            public MsgType Type;
            public byte[] Payload;
            public double LastSent = -1;
            public double Interval; // per-message resend backoff
        }

        private struct Queued
        {
            public MsgType Type;
            public int Offset;
            public int Length;
        }

        private readonly IDatagramTransport transport;
        private readonly Stopwatch clock;
        private bool dispatchingHello,awaitingWelcome,dispatchingHandshake;
        private uint generation,receivingHelloGeneration;
        internal uint ReceivingHelloGeneration {get {return receivingHelloGeneration;}}
        internal bool ReceivingHello {get {return dispatchingHello;}}
        private readonly LinkedList<Pending> unacked = new LinkedList<Pending>();
        private readonly List<Queued> unreliable = new List<Queued>();
        // Each connection owns these bytes until its Flush finishes. Reliable retransmit storage is separate.
        private readonly NetWriter queuedPayload = new NetWriter(4096);
        private readonly Dictionary<ushort, KeyValuePair<MsgType, byte[]>> outOfOrder = new Dictionary<ushort, KeyValuePair<MsgType, byte[]>>();
        private readonly NetWriter datagram = new NetWriter(2048);
        private readonly NetReader reader = new NetReader(new byte[0], 0, 0);
        private ushort nextSendSeq;
        private ushort nextRecvSeq;
        private double lastReceive;
        private double lastSend;
        private bool disposed, reliableOverflow;

        public event MessageHandler OnMessage;

        public double Now { get { return clock.Elapsed.TotalSeconds; } }
        public double RttSeconds { get; private set; }
        public double LatestRttSeconds { get; private set; }
        public bool TimedOut { get { return reliableOverflow || (transport.HasPeer && lastReceive > 0 && Now - lastReceive > TimeoutSeconds); } }
        public bool HasReceived { get { return lastReceive > 0; } }
        /// <summary>Test hook: drop all traffic in both directions until this time (DateTime.UtcNow ticks).</summary>
        public static long TestDropUntil;
        private static bool Dropping { get { return TestDropUntil != 0 && DateTime.UtcNow.Ticks < TestDropUntil; } }
        public IDatagramTransport Transport { get { return transport; } }
        // Host world snapshots are enqueued independently on both reliable links.
        public Connection MirrorWorldTo { get; set; }
        public long BytesSent { get; private set; }
        public long BytesReceived { get; private set; }

        public Connection(IDatagramTransport transport) : this(transport,Stopwatch.StartNew()) { }

        private Connection(IDatagramTransport transport,Stopwatch clock)
        {
            this.transport=transport;this.clock=clock;
            RttSeconds=0.1;
        }

        /// <summary>Keep stale ACK/data from a previous generation from cancelling the new opener.</summary>
        public void BeginHandshake(uint nonce) {if(disposed)throw new ObjectDisposedException("Connection");if(nonce==0)throw new ArgumentOutOfRangeException("nonce");generation=nonce;awaitingWelcome=true;}

        public void CompleteHandshake()
        {
            if(disposed || !awaitingWelcome || !dispatchingHandshake)throw new InvalidOperationException("A matching Welcome is required");
            awaitingWelcome=false;nextRecvSeq=1;outOfOrder.Clear();lastReceive=Math.Max(double.Epsilon,Now);
            for(var node=unacked.First;node!=null;) {
                var next=node.Next;if(node.Value.Seq==0 && node.Value.Type==MsgType.Hello)unacked.Remove(node);node=next;
            }
        }

        /// <summary>Consume a validated opener and transfer transport ownership without losing its first Hello.</summary>
        public Connection RestartAfterHello()
        {
            if(disposed || !dispatchingHello)throw new InvalidOperationException("A live reliable Hello is required");
            // Keep the peer clock while resetting reliable sequence space. The old receiver must stop immediately.
            var replacement=new Connection(transport,clock);
            replacement.generation=receivingHelloGeneration;
            replacement.nextRecvSeq=1;
            replacement.lastReceive=Math.Max(double.Epsilon,replacement.Now);
            disposed=true;MirrorWorldTo=null;OnMessage=null;partialUi=null;
            unacked.Clear();unreliable.Clear();queuedPayload.Reset();outOfOrder.Clear();
            return replacement;
        }

        /// <summary>Reply only to an unestablished opener, using its generation so the joining client can read Reject.</summary>
        public void RejectHello(NetWriter payload) {ReplyHello(MsgType.Reject,payload);}

        internal void UpdateHello(NetWriter payload)
        {
            if(disposed || !awaitingWelcome || payload.Length>MaxReliablePayload)return;
            var head=unacked.First;
            if(head==null || head.Value.Seq!=0 || head.Value.Type!=MsgType.Hello)return;
            head.Value.Payload=payload.ToArray();head.Value.LastSent=-1;head.Value.Interval=0;
        }

        internal void ReplyHello(MsgType type,NetWriter payload)
        {
            if(type!=MsgType.Reject && type!=MsgType.Admission)throw new ArgumentException("Invalid admission reply");
            if(disposed || !dispatchingHello)throw new InvalidOperationException("A live reliable Hello is required");
            // Reply to this opener only. Never put a reject in the listening seat's
            // sequence space. A retried Hello gets the same sequence-zero reply.
            if (generation != 0 || payload.Length > MaxUnreliablePayload) return;
            BeginDatagram(1, 0, receivingHelloGeneration);
            datagram.U8(1);
            datagram.U16(0);
            datagram.U8((byte)type);
            datagram.U16((ushort)payload.Length);
            datagram.Bytes(payload.Buffer, 0, payload.Length);
            EmitDatagram();
        }

        public void SendReliable(MsgType type, NetWriter payload)
        {
            EnqueueReliable(type, payload, true);
        }

        // A joining player can miss the map's music cue. Playing it on the
        // other connection too would restart the track for an existing guest.
        internal void SendInitialAudio(NetWriter payload)
        {
            EnqueueReliable(MsgType.Audio, payload, false);
        }

        private void EnqueueReliable(MsgType type, NetWriter payload, bool mirror)
        {
            if (disposed) return;
            if (payload.Length > MaxReliablePayload) throw new ArgumentException("Reliable payload too large: " + payload.Length);
            if (mirror && MirrorWorldTo != null && IsWorldMessage(type)) MirrorWorldTo.SendReliable(type, payload);
            // Re-enter the usual reconnect flow before sequence comparisons become
            // ambiguous. A stalled guest must not stall the other guest's stream.
            if (reliableOverflow || unacked.Count >= ReliableLimit) { reliableOverflow = true; return; }
            unacked.AddLast(new Pending { Seq = nextSendSeq++, Type = type, Payload = payload.ToArray() });
        }

        private static bool PublicUi(MsgType type)
        {
            return type == MsgType.UiSnapshot || type == MsgType.NativeMenu;
        }

        // Keep ordinary labels on their original path. Only an oversized public
        // label needs multiple consecutive entries in the ordered stream.
        internal void SendUi(MsgType type, NetWriter payload)
        {
            if (!PublicUi(type)) throw new ArgumentException("Expected public UI", "type");
            if (payload.Length > ushort.MaxValue) throw new ArgumentOutOfRangeException("payload");
            if (payload.Length <= MaxReliablePayload) { SendReliable(type, payload); return; }
            var part = new NetWriter(MaxReliablePayload);
            for (int offset = 0; offset < payload.Length; offset += UiChunk)
            {
                part.Reset();
                part.U8((byte)type);
                part.U16((ushort)payload.Length);
                part.U16((ushort)offset);
                part.Bytes(payload.Buffer, offset, Math.Min(UiChunk, payload.Length - offset));
                SendReliable(MsgType.UiPart, part);
            }
        }

        /// <summary>Queues an unreliable message for the next Flush. Payload bytes are copied.</summary>
        public void SendUnreliable(MsgType type, NetWriter payload)
        {
            SendLocal(type,payload);
            if (MirrorWorldTo != null && IsWorldMessage(type)) MirrorWorldTo.SendUnreliable(type, payload);
        }
        internal void SendLocal(MsgType type,NetWriter payload)
        {
            if (disposed) return;
            int offset = queuedPayload.Length;
            queuedPayload.Bytes(payload.Buffer, 0, payload.Length);
            unreliable.Add(new Queued { Type = type, Offset = offset, Length = payload.Length });
        }

        private static bool IsWorldMessage(MsgType type)
        {
            return type!=MsgType.Admission && type!=MsgType.Intermission && type!=MsgType.SceneRequest &&
                type != MsgType.PersonalCard && type != MsgType.CardAction &&
                type != MsgType.Hello && type != MsgType.Welcome && type != MsgType.Reject &&
                type != MsgType.SeatOrder && type != MsgType.Bye && type != MsgType.Input && type != MsgType.SceneReady &&
                type != MsgType.Ping && type != MsgType.Pong && type != MsgType.PrivatePause;
        }

        public int MaxUnreliablePayload { get { return transport.MaxDatagramSize - Protocol.HeaderSize - MessageOverhead; } }

        public int PendingReliableCount { get { return unacked.Count; } }

        // Validate all framing before touching the receive clock, ACK queue or
        // gameplay. A truncated tail must not commit a valid-looking prefix.
        private static bool CompleteMessages(byte[] data, int length)
        {
            int offset = Protocol.HeaderSize;
            while (offset < length)
            {
                byte flags = data[offset];
                if (flags > 1) return false;
                int header = flags == 1 ? 6 : 4;
                if (length - offset < header) return false;
                offset += header;
                int size = data[offset - 2] | data[offset - 1] << 8;
                if (size > length - offset) return false;
                offset += size;
            }
            return true;
        }

        public void Receive()
        {
            byte[] data;
            int length;
            // Give the other seat and Unity a turn even when the socket stays busy.
            int budget = 512;
            while (!disposed && budget-- > 0 && transport.TryReceive(out data, out length))
            {
                BytesReceived += length;
                if (Dropping || !Protocol.IsHello(data, length) || !CompleteMessages(data, length)) continue;
                reader.Reset(data, 3, length - 3);
                try
                {
                    ushort ack=reader.U16();uint sack=reader.U32();uint incomingGeneration=reader.U32();
                    bool opener=Protocol.IsConnectRequest(data,length);
                    // Generation correlation precedes every ACK, reliable buffer or input update.
                    if((!opener || awaitingWelcome) && incomingGeneration!=generation)continue;
                    if(awaitingWelcome) {
                        int first=Protocol.HeaderSize,start=first+6;
                        if(length<start || data[first]!=1 || data[first+1]!=0 || data[first+2]!=0)continue;
                        MsgType kind=(MsgType)data[first+3];
                        if(kind!=MsgType.Welcome && kind!=MsgType.Reject && kind!=MsgType.Admission)continue;
                        int size=data[first+4] | data[first+5]<<8;
                        if(size>length-start)throw new FormatException("truncated handshake response");
                        dispatchingHandshake=true;
                        try {Dispatch(kind,data,start,size);}finally {dispatchingHandshake=false;}
                        continue;
                    }
                    // A new peer generation starts at seq0, independent of this generation's ACK/wrap position.
                    // Isolate the opener: trailing input/old messages must not cross the handover boundary.
                    if(opener) {
                        if(incomingGeneration==0)continue;
                        int start=Protocol.HeaderSize+6;
                        if(length<start)throw new FormatException("truncated Hello header");
                        int size=data[Protocol.HeaderSize+4] | data[Protocol.HeaderSize+5]<<8;
                        if(size>length-start)throw new FormatException("truncated Hello payload");
                        dispatchingHello=true;receivingHelloGeneration=incomingGeneration;
                        try {Dispatch(MsgType.Hello,data,start,size);}
                        finally {dispatchingHello=false;receivingHelloGeneration=0;}
                        continue;
                    }
                    // Acks for messages never sent come from a previous connection to the same peer; ignore those.
                    if ((short)(ack - nextSendSeq) > 0) continue;
                    lastReceive = Math.Max(double.Epsilon, Now);
                    ProcessAck(ack, sack);
                    while (reader.Remaining > 0 && !disposed)
                    {
                        byte flags = reader.U8();
                        bool reliable = (flags & 1) != 0;
                        ushort seq = reliable ? reader.U16() : (ushort)0;
                        MsgType type = (MsgType)reader.U8();
                        int len = reader.U16();
                        if (len > reader.Remaining) throw new FormatException("message length " + len + " exceeds datagram");
                        int start = reader.Position;
                        if (reliable)
                        {
                            HandleReliable(seq, type, data, start, len);
                        }
                        else if (type != MsgType.UiPart)
                        {
                            Dispatch(type, data, start, len);
                        }
                        reader.Reset(data, start + len, length - (start + len));
                    }
                }
                catch (FormatException ex)
                {
                    Plugin.Log.LogWarning("Dropping malformed packet: " + ex.Message);
                }
            }
        }

        private void ProcessAck(ushort ack, uint sack)
        {
            // Everything with seq < ack (mod 2^16) was received in order; sack marks later ones already buffered.
            LinkedListNode<Pending> node = unacked.First;
            while (node != null)
            {
                LinkedListNode<Pending> next = node.Next;
                short delta = (short)(node.Value.Seq - ack);
                // Pending messages are ordered. The 32-bit selective ACK cannot name any later ones.
                if (node.Value.LastSent < 0 || delta > 32) break;
                if (delta < 0 || (delta >= 1 && delta <= 32 && (sack & (1u << (delta - 1))) != 0)) unacked.Remove(node);
                node = next;
            }
        }

        private uint SelectiveAck()
        {
            uint bits = 0;
            if (outOfOrder.Count == 0) return 0;
            for (int i = 0; i < 32; i++)
            {
                if (outOfOrder.ContainsKey((ushort)(nextRecvSeq + 1 + i))) bits |= 1u << i;
            }
            return bits;
        }

        private void HandleReliable(ushort seq, MsgType type, byte[] data, int start, int len)
        {
            short delta = (short)(seq - nextRecvSeq);
            if (delta < 0)
            {
                // Duplicate. A repeated Hello still goes up: the session tells a retransmit from a peer that lost
                // us and redialled (a new connection nonce).
                if (seq == 0 && type == MsgType.Hello) Dispatch(type, data, start, len);
                return;
            }
            if (delta > 0)
            {
                if (delta > ReceiveWindow) return; // nonsense; never buffer unboundedly
                if (!outOfOrder.ContainsKey(seq))
                {
                    byte[] copy = new byte[len];
                    Buffer.BlockCopy(data, start, copy, 0, len);
                    outOfOrder[seq] = new KeyValuePair<MsgType, byte[]>(type, copy);
                }
                return;
            }
            nextRecvSeq++;
            DispatchOrdered(type, data, start, len);
            KeyValuePair<MsgType, byte[]> buffered;
            while (!disposed && outOfOrder.TryGetValue(nextRecvSeq, out buffered))
            {
                outOfOrder.Remove(nextRecvSeq);
                nextRecvSeq++;
                DispatchOrdered(buffered.Key, buffered.Value, 0, buffered.Value.Length);
            }
        }

        private readonly NetReader dispatchReader = new NetReader(new byte[0], 0, 0);

        private void DispatchOrdered(MsgType type, byte[] data, int start, int len)
        {
            // Delivery here is already ordered and deduplicated. An interruption
            // abandons the entire label. Never dispatch partial UTF-8 or commands.
            if (type != MsgType.UiPart)
            {
                partialUi = null;
                Dispatch(type, data, start, len);
                return;
            }
            if (len <= UiHeader || len > MaxReliablePayload) { partialUi = null; return; }
            dispatchReader.Reset(data, start, len);
            MsgType original = (MsgType)dispatchReader.U8();
            int total = dispatchReader.U16();
            int offset = dispatchReader.U16();
            int bytes = len - UiHeader;
            if (!PublicUi(original) || total <= MaxReliablePayload || bytes != Math.Min(UiChunk, total - offset))
            {
                partialUi = null;
                return;
            }
            if (offset == 0)
            {
                partialUi = new byte[total];
                partialType = original;
                partialOffset = 0;
            }
            if (partialUi == null || total != partialUi.Length || original != partialType || offset != partialOffset)
            {
                partialUi = null;
                return;
            }
            Buffer.BlockCopy(data, start + UiHeader, partialUi, offset, bytes);
            partialOffset += bytes;
            if (partialOffset != total) return;
            var complete = partialUi;
            partialUi = null;
            Dispatch(original, complete, 0, total);
        }

        private void Dispatch(MsgType type, byte[] data, int start, int len)
        {
            if (type == MsgType.Pong && len >= 8)
            {
                double sent = BitConverter.ToDouble(data, start);
                double sample = Now - sent;
                if (len != 8 || !(sent > 0 && sample >= 0 && sample <= 3)) return;
                for (int i = 0; i < probes.Length; i++)
                {
                    if (probes[i] != sent || answered[i]) continue;
                    answered[i] = true;
                    lag[i]=(int)Math.Round(sample*1000);
                    LatestRttSeconds = sample;
                    RttSeconds = RttSeconds * 0.85 + sample * 0.15;
                    break;
                }
                return;
            }
            if (type == MsgType.Ping && len >= 8)
            {
                NetWriter pong = new NetWriter(8);
                pong.Bytes(data, start, 8);
                SendUnreliable(MsgType.Pong, pong);
                return;
            }
            MessageHandler handler = OnMessage;
            if (handler == null) return;
            dispatchReader.Reset(data, start, len);
            try
            {
                handler(type, dispatchReader);
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError("Error handling " + type + ": " + ex);
            }
        }

        // Account for one round-trip probe per second. Give late responses three
        // seconds before counting a miss and never interpret a duplicate as a new success.
        private readonly double[] probes=new double[HistorySize];
        private readonly bool[] answered=new bool[HistorySize];
        private int nextProbe;
        private double lastPing;
        internal double Silence {get {return lastReceive>0?Now-lastReceive:0;}}
        internal int MissedPercent
        {
            get {
                int samples=0,missed=0;double cutoff=Now-3;
                for(int i=0;i<probes.Length;i++)if(probes[i]>0 && probes[i]<=cutoff && probes[i]>cutoff+3-HistorySize) {
                    samples++;if(!answered[i])missed++;
                }
                return samples==0?-1:(100*missed+samples/2)/samples;
            }
        }

        /// <summary>Sends queued messages, resends unacked reliables, and keeps the link alive.</summary>
        public void Flush()
        {
            if (disposed || !transport.HasPeer) return;
            double now = Now;
            Assess(now);
            if (now - lastPing > 1.0)
            {
                lastPing = now;
                probes[nextProbe]=now;answered[nextProbe]=false;nextProbe=(nextProbe+1)%probes.Length;
                NetWriter ping = new NetWriter(8);
                ping.Bytes(BitConverter.GetBytes(now), 0, 8);
                SendUnreliable(MsgType.Ping, ping);
            }

            double resendAfter = Math.Max(0.05, RttSeconds * 1.5);
            int max = transport.MaxDatagramSize;
            BeginDatagram();
            int byteBudget = 32 * 1024; // cap reliable bytes per flush (first sends and resends)
            foreach (Pending p in unacked)
            {
                if ((ushort)(p.Seq - unacked.First.Value.Seq) > ReceiveWindow) break;
                if (p.LastSent >= 0 && now - p.LastSent < p.Interval) continue;
                int size = MessageOverhead + p.Payload.Length;
                if (byteBudget < size) break;
                byteBudget -= size;
                // First resend after ~1.5 RTT, then back off exponentially (cap 1 s).
                p.Interval = p.LastSent < 0 ? resendAfter : Math.Min(1.0, Math.Max(resendAfter, p.Interval * 2));
                if (datagram.Length + size > max) { EmitDatagram(); BeginDatagram(); }
                datagram.U8(1);
                datagram.U16(p.Seq);
                datagram.U8((byte)p.Type);
                datagram.U16((ushort)p.Payload.Length);
                datagram.Bytes(p.Payload, 0, p.Payload.Length);
                p.LastSent = now;
                // Both sides intentionally consume only the opener during a handshake.
                // Seat order and the first snapshot must travel in their own datagrams.
                if (p.Type == MsgType.Welcome || p.Type == MsgType.Hello) {
                    EmitDatagram();
                    BeginDatagram();
                }
            }
            for (int i = 0; i < unreliable.Count; i++)
            {
                Queued q = unreliable[i];
                int size = MessageOverhead - 2 + q.Length;
                if (Protocol.HeaderSize + size > max) continue; // caller must chunk; drop oversize
                if (datagram.Length + size > max) { EmitDatagram(); BeginDatagram(); }
                datagram.U8(0);
                datagram.U8((byte)q.Type);
                datagram.U16((ushort)q.Length);
                datagram.Bytes(queuedPayload.Buffer, q.Offset, q.Length);
            }
            unreliable.Clear();
            queuedPayload.Reset();
            if (datagram.Length > Protocol.HeaderSize || now - lastSend > 0.1)
            {
                EmitDatagram();
            }
        }

        private void BeginDatagram()
        {
            BeginDatagram(nextRecvSeq, SelectiveAck(), generation);
        }

        private void BeginDatagram(ushort ack, uint sack, uint nonce)
        {
            datagram.Reset();
            datagram.U8(Protocol.Magic0);
            datagram.U8(Protocol.Magic1);
            datagram.U8(Protocol.Version);
            datagram.U16(ack);
            datagram.U32(sack);
            datagram.U32(nonce);
        }

        private void EmitDatagram()
        {
            if (!Dropping) transport.Send(datagram.Buffer, datagram.Length);
            BytesSent += datagram.Length;
            lastSend = Now;
        }

        public void SendBye()
        {
            for (int i = 0; i < 3; i++)
            {
                SendUnreliable(MsgType.Bye, new NetWriter(1));
                Flush();
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            MirrorWorldTo = null;
            OnMessage = null;
            unacked.Clear();
            unreliable.Clear();
            queuedPayload.Reset();
            outOfOrder.Clear();
            partialUi = null;
            transport.Dispose();
        }
    }
}
