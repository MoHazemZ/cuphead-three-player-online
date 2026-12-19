// C#; Cuphead 1.3.4 x64 production protocol correctness checks on .NET 10, without Unity/game binaries.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using CupheadOnline.Net;

internal sealed class MemoryTransport : IDatagramTransport
{
    public bool Peer=true,Capture=true;
    public readonly List<byte[]> Outgoing=new List<byte[]>();
    public readonly Queue<byte[]> Incoming=new Queue<byte[]>();
    public int Disposals;
    public long Bytes;
    public bool HasPeer {get{return Peer;}}
    public string PeerDescription {get{return "independent-test";}}
    public int MaxDatagramSize {get{return 1200;}}
    public void Send(byte[] data,int length) {Bytes+=length;if(Capture)Outgoing.Add(data.AsSpan(0,length).ToArray());}
    public bool TryReceive(out byte[] data,out int length) {if(Incoming.Count==0){data=null;length=0;return false;}data=Incoming.Dequeue();length=data.Length;return true;}
    public void Dispose() {Disposals++;}
}
internal sealed record Message(bool Reliable,ushort Sequence,byte Type,byte[] Payload);
internal static class TestSuite
{
    static readonly List<string> passed=new List<string>();
    static readonly List<byte> codecBytes=new List<byte>(),packetBytes=new List<byte>();
    static int floatCases,stringCases,packetCases;
    static void Require(bool condition,string text) {if(!condition)throw new Exception(text);}
    static void Equal(byte[] a,byte[] b,string text) {Require(a.AsSpan().SequenceEqual(b),text+" ("+Convert.ToHexString(a.AsSpan(0,Math.Min(24,a.Length)))+" vs "+Convert.ToHexString(b.AsSpan(0,Math.Min(24,b.Length)))+")");}
    static void Pass(string name) {passed.Add(name);}
    static byte[] Payload(int length,int seed) {byte[] p=new byte[length];for(int i=0;i<p.Length;i++)p[i]=(byte)(seed+i*17);return p;}
    static NetWriter Writer(byte[] bytes) {var w=new NetWriter(Math.Max(1,bytes.Length));w.Bytes(bytes,0,bytes.Length);return w;}
    static byte[] Ack(ushort next,uint sack=0,uint generation=0) {return new byte[]{Protocol.Magic0,Protocol.Magic1,Protocol.Version,(byte)next,(byte)(next>>8),(byte)sack,(byte)(sack>>8),(byte)(sack>>16),(byte)(sack>>24),(byte)generation,(byte)(generation>>8),(byte)(generation>>16),(byte)(generation>>24)};}
    static uint Generation(byte[] packet) {return (uint)(packet[9]|packet[10]<<8|packet[11]<<16|packet[12]<<24);}
    static byte[] ReliablePacket(ushort seq,byte type,byte[] body,uint generation=0)
    {
        var p=new List<byte>(Ack(0,0,generation));p.Add(1);p.Add((byte)seq);p.Add((byte)(seq>>8));p.Add(type);p.Add((byte)body.Length);p.Add((byte)(body.Length>>8));p.AddRange(body);return p.ToArray();
    }
    static List<Message> Decode(MemoryTransport transport,bool record=true)
    {
        var result=new List<Message>();
        foreach(byte[] packet in transport.Outgoing) {
            Require(packet.Length<=transport.MaxDatagramSize,"datagram exceeded MTU");
            Require(packet.Length>=Protocol.HeaderSize && packet[0]==0xC0 && packet[1]==0x9E && packet[2]==Protocol.Version,"wire header changed");
            int p=Protocol.HeaderSize;
            while(p<packet.Length) {
                byte flags=packet[p++];bool reliable=(flags&1)!=0;ushort seq=0;
                if(reliable){seq=(ushort)(packet[p]|packet[p+1]<<8);p+=2;}
                byte type=packet[p++];int length=packet[p]|packet[p+1]<<8;p+=2;
                Require(p+length<=packet.Length,"bad message length");byte[] body=packet.AsSpan(p,length).ToArray();p+=length;
                if(type==5 || type==6)continue;
                var message=new Message(reliable,seq,type,body);result.Add(message);
                if(record){packetBytes.Add(reliable?(byte)1:(byte)0);packetBytes.Add((byte)seq);packetBytes.Add((byte)(seq>>8));packetBytes.Add(type);packetBytes.Add((byte)length);packetBytes.Add((byte)(length>>8));packetBytes.AddRange(body);packetCases++;}
            }
            Require(p==packet.Length,"trailing bytes");
        }
        return result;
    }
    static void Codecs()
    {
        uint[] edges={0,0x80000000,1,0x80000001,0x007FFFFF,0x00800000,0x7F7FFFFF,0xFF7FFFFF,0x7F800000,0xFF800000,0x7FC00000,0x7FA00001,0xFFC01234,0xFFA00001,0xBF800000,0xC2F60000};
        var w=new NetWriter(1);uint bits=0x29ABC731;
        for(int i=0;i<100000+edges.Length;i++) {
            uint current=i<edges.Length?edges[i]:(bits=unchecked(bits*1664525u+1013904223u));
            float value=BitConverter.Int32BitsToSingle(unchecked((int)current));w.Reset();w.F32(value);
            byte[] expected=BitConverter.GetBytes(value);if(!BitConverter.IsLittleEndian)Array.Reverse(expected);
            Equal(w.ToArray(),expected,"F32 bit mismatch at "+current.ToString("X8"));
            Require(w.Length==4,"F32 length");codecBytes.AddRange(w.ToArray());
            var reader=new NetReader(w.Buffer,0,w.Length);Require(BitConverter.SingleToInt32Bits(reader.F32())==BitConverter.SingleToInt32Bits(value),"F32 roundtrip bits");floatCases++;
        }
        string[] texts={null,"","ASCII","العربية مرحباً","🙂🌹", "line\nnext\0end", "\uD800", "\uDC00", "a\uD800b\uDC00c", "\uD800\uD800\uDC00",new string('x',127),new string('x',128),new string('ش',8193)};
        foreach(string text in texts) {
            w.Reset();w.U8(0xA7);w.Str(text);w.U8(0x5C);
            byte[] utf=Encoding.UTF8.GetBytes(text??"");var expected=new List<byte>{0xA7};uint n=(uint)utf.Length;
            while(n>=128){expected.Add((byte)(n|128));n>>=7;}expected.Add((byte)n);expected.AddRange(utf);expected.Add(0x5C);
            Equal(w.ToArray(),expected.ToArray(),"UTF8 string wire mismatch");codecBytes.AddRange(w.ToArray());
            var reader=new NetReader(w.Buffer,1,w.Length-2);Require(reader.Str()==Encoding.UTF8.GetString(utf),"UTF8 roundtrip");Require(reader.Remaining==0,"UTF8 prefix length");stringCases++;
        }
        w.Reset();w.U16(0xABCD);w.I16(-900);w.I32(-12345678);w.U32(uint.MaxValue);w.Bool(true);w.Bool(false);w.I8(-101);w.VarU(uint.MaxValue);
        var r=new NetReader(w.Buffer,0,w.Length);Require(r.U16()==0xABCD && r.I16()==-900 && r.I32()==-12345678 && r.U32()==uint.MaxValue && r.Bool() && !r.Bool() && r.I8()==-101 && r.VarU()==uint.MaxValue && r.Remaining==0,"mixed reset/growth roundtrip");
        byte[] copy=w.ToArray();w.Buffer[0]^=0xFF;Require(copy[0]!=w.Buffer[0],"ToArray lost copy semantics");
        Pass("100016 float bit patterns including signed zero/infinity/NaNs");Pass("UTF8 null/ASCII/Arabic/emoji/malformed surrogates/varint boundaries");Pass("writer growth/reset and primitive roundtrips");
    }
    static void ReaderLimits()
    {
        var r = new NetReader(new byte[]{42, 11, 12, 13}, 1, 2);
        bool rejected = false;
        try { r.Skip(-1); } catch (FormatException) { rejected = true; }
        Require(rejected && r.Position==1 && r.Remaining==2, "negative skip crossed the payload boundary");
        rejected = false;
        try { r.Skip(int.MaxValue); } catch (FormatException) { rejected = true; }
        Require(rejected && r.U8()==11, "integer overflow crossed the payload boundary");
        rejected = false;
        try { r.PeekU8(int.MaxValue); } catch (FormatException) { rejected = true; }
        Require(rejected && r.U8()==12, "peek overflow crossed the payload boundary");
        foreach(var value in new byte[][] {
            new byte[]{0x81,0x80,0x80,0x80,0x10},
            new byte[]{0x80,0x80,0x80,0x80,0x80,0},
            new byte[]{0xfe,0xff,0xff,0xff,0xff}
        }) {
            r.Reset(value,0,value.Length);
            rejected=false;
            try { r.VarU(); } catch (FormatException) { rejected = true; }
            Require(rejected,"invalid fifth varint byte wrapped to a valid number");
        }
        var shortHeader=ReliablePacket(0,(byte)MsgType.Hello,new byte[]{1},1);
        Require(!Protocol.IsConnectRequest(shortHeader,Protocol.HeaderSize+4) &&
                !Protocol.IsConnectRequest(shortHeader,shortHeader.Length-1),"truncated Hello adopted a peer");
        var empty=new NetWriter(0);empty.Str("OK");
        Require(new NetReader(empty.Buffer,0,empty.Length).Str()=="OK","zero-capacity writer failed to grow");
        Pass("reader bounds, truncated openers, 32-bit varints and zero-capacity growth");
    }

    static void HeaderGolden()
    {
        Require(Protocol.Version==11 && Protocol.HeaderSize==13,"update golden packet tests when intentionally changing the protocol");
        byte[] header=Ack(0x1234,0x89ABCDEF,0x13579BDF);
        Equal(header,new byte[]{0xC0,0x9E,11,0x34,0x12,0xEF,0xCD,0xAB,0x89,0xDF,0x9B,0x57,0x13},"v11 header endian/layout");
        Require(Protocol.IsHello(header,header.Length) && !Protocol.IsHello(header,header.Length-1),"v11 minimum header length");
        byte[] older=(byte[])header.Clone();older[2]=10;Require(!Protocol.IsHello(older,older.Length),"older protocol accepted");
        byte[] opener=ReliablePacket(0,(byte)MsgType.Hello,new byte[]{42,0,0,0},42);
        Require(Protocol.IsConnectRequest(opener,opener.Length),"valid reliable sequence-zero opener not classified");
        byte[] nonzero=ReliablePacket(1,(byte)MsgType.Hello,new byte[]{42,0,0,0},42);Require(!Protocol.IsConnectRequest(nonzero,nonzero.Length),"nonzero sequence classified as opener");
        opener[Protocol.HeaderSize]=0;Require(!Protocol.IsConnectRequest(opener,opener.Length),"unreliable Hello classified as opener");
        Pass("protocol v11 13-byte header golden endian layout, generation field, older-version rejection and opener framing");
    }
    static void UnreliableLifetime()
    {
        var t=new MemoryTransport();using(var c=new Connection(t)) {
            var payload=Writer(Payload(900,11));byte[] original=payload.ToArray();c.SendUnreliable(MsgType.Input,payload);
            Array.Fill(payload.Buffer,(byte)0xEE);payload.Reset();c.Flush();
            var messages=Decode(t);Require(messages.Count==1 && messages[0].Type==10,"lost/extra input");Equal(messages[0].Payload,original,"caller mutation changed queued input");t.Outgoing.Clear();
            var expected=new List<byte[]>();
            for(int i=0;i<180;i++){byte[] value=Payload(17+(i*83)%1100,i);expected.Add(value);payload.Reset();payload.Bytes(value,0,value.Length);c.SendUnreliable(MsgType.Snapshot,payload);}
            c.SendUnreliable(MsgType.Input,Writer(Payload(1600,5)));byte[] tail=Payload(73,0x88);c.SendUnreliable(MsgType.Input,Writer(tail));expected.Add(tail);
            Array.Fill(payload.Buffer,(byte)0xFA);c.Flush();messages=Decode(t);
            Require(t.Outgoing.Count>5,"did not exercise multiple datagrams");Require(messages.Count==expected.Count,"growth/oversize dropped valid messages");
            for(int i=0;i<expected.Count;i++)Equal(messages[i].Payload,expected[i],"arena growth/cross-message corruption "+i);
            t.Outgoing.Clear();c.SendUnreliable(MsgType.Input,Writer(new byte[]{91,92}));c.Flush();messages=Decode(t);Require(messages.Count==1,"queue not reset after flush");Equal(messages[0].Payload,new byte[]{91,92},"queue reset payload");
            t.Outgoing.Clear();int boundary=t.MaxDatagramSize-Protocol.HeaderSize-4;byte[] edge=Payload(boundary,0x22);
            Require(c.MaxUnreliablePayload+Protocol.HeaderSize+6==t.MaxDatagramSize,"caller payload budget did not account for v11 header");
            c.SendUnreliable(MsgType.Input,Writer(edge));c.SendUnreliable(MsgType.Input,Writer(Payload(boundary+1,0x44)));c.Flush();messages=Decode(t);
            Require(messages.Count==1 && t.Outgoing.Count==1 && t.Outgoing[0].Length==t.MaxDatagramSize,"MTU boundary or one-byte oversize handling changed");Equal(messages[0].Payload,edge,"MTU boundary payload corrupted");
        }
        Require(t.Disposals==1,"transport disposal count");
        var waiting=new MemoryTransport{Peer=false};using(var c=new Connection(waiting)){c.SendUnreliable(MsgType.Input,Writer(new byte[]{7,8,9}));c.Flush();Require(waiting.Outgoing.Count==0,"sent without peer");waiting.Peer=true;c.Flush();Equal(Decode(waiting)[0].Payload,new byte[]{7,8,9},"no-peer flush destroyed queue");}
        Pass("unreliable caller mutation, growth, multiple datagrams, oversize drop, queue reset, no-peer preservation");
    }
    static void MirroredLifetime()
    {
        var t1=new MemoryTransport();var t2=new MemoryTransport();using(var p1=new Connection(t1))using(var p2=new Connection(t2)) {
            p1.MirrorWorldTo=p2;var w=Writer(Payload(850,17));byte[] original=w.ToArray();p1.SendUnreliable(MsgType.Snapshot,w);
            w.Reset();w.Bytes(Payload(600,99),0,600);p1.SendUnreliable(MsgType.Input,w);p1.Flush();Array.Fill(w.Buffer,(byte)0xFF);
            for(int i=0;i<30;i++)p1.SendUnreliable(MsgType.Input,Writer(Payload(650,i)));p1.Flush();
            p2.Flush();var remote=Decode(t2);Require(remote.Count==1,"non-world input mirrored or old data replayed");Equal(remote[0].Payload,original,"P1 Flush/reuse corrupted P3 queued world data");
            var first=Decode(t1);Equal(first[0].Payload,original,"P2 world data corrupted");Require(first.Count==32,"P2 independent queue count");
            t1.Outgoing.Clear();t2.Outgoing.Clear();w.Reset();w.Bytes(Payload(90,27),0,90);original=w.ToArray();p1.SendUnreliable(MsgType.Snapshot,w);p2.Flush();Array.Fill(w.Buffer,(byte)0xA0);p1.Flush();
            Equal(Decode(t1)[0].Payload,original,"opposite flush order P2");Equal(Decode(t2)[0].Payload,original,"opposite flush order P3");
        }
        Pass("independent P2/P3 world queues and both flush orders");
    }
    static void PrivateCards()
    {
        var a=new MemoryTransport();var b=new MemoryTransport();
        using(var second=new Connection(a))using(var third=new Connection(b)) {
            second.MirrorWorldTo=third;
            second.SendReliable(MsgType.PersonalCard,Writer(new byte[]{2,11}));
            third.SendReliable(MsgType.PersonalCard,Writer(new byte[]{3,22}));
            second.SendReliable(MsgType.MapActivity,Writer(new byte[]{0,5,9}));
            third.Flush();second.Flush();
            foreach(var t in new[]{a,b}) {
                var messages=Decode(t);
                Require(messages.Count==2 && messages[0].Type==(byte)MsgType.PersonalCard,"private card leaked between seats");
                Equal(messages[0].Payload,t==a?new byte[]{2,11}:new byte[]{3,22},"personal inventory routed to wrong seat");
                Require(messages[1].Type==(byte)MsgType.MapActivity && messages[1].Sequence==1,"missing shared map activity");
            }
        }
        Pass("personal cards stay on their own connection and both guests see map activity");
    }
    static void ReliableLifetime()
    {
        var t1=new MemoryTransport();var t2=new MemoryTransport();var p1=new Connection(t1);var p2=new Connection(t2);
        try {
            p1.MirrorWorldTo=p2;var w=Writer(Payload(1000,77));byte[] original=w.ToArray();p1.SendReliable(MsgType.Characters,w);Array.Fill(w.Buffer,(byte)0x88);w.Reset();p1.Flush();p2.Flush();
            var a=Decode(t1);var b=Decode(t2);Require(a.Count==1 && b.Count==1 && a[0].Reliable && b[0].Sequence==0,"initial reliable sequence/type");Equal(a[0].Payload,original,"reliable caller lifetime P2");Equal(b[0].Payload,original,"reliable caller lifetime P3");
            t1.Incoming.Enqueue(Ack(1));p1.Receive();Require(p1.PendingReliableCount==0 && p2.PendingReliableCount==1,"P2 ACK affected P3 lifetime");t1.Outgoing.Clear();t2.Outgoing.Clear();
            Thread.Sleep(190);p1.Flush();p2.Flush();Require(Decode(t1).Count==0,"acked reliable replayed");b=Decode(t2);Require(b.Count==1 && b[0].Sequence==0,"unacked P3 reliable not retransmitted");Equal(b[0].Payload,original,"P3 retransmit bytes corrupted after P2 ACK");
            t2.Incoming.Enqueue(Ack(1));p2.Receive();Require(p2.PendingReliableCount==0,"P3 ACK not cleared");
        } finally {p1.Dispose();p1.Dispose();p2.Dispose();}
        Require(t1.Disposals==1 && t2.Disposals==1,"Dispose not idempotent");
        var t=new MemoryTransport();using(var receiver=new Connection(t)) {
            var delivered=new List<int>();receiver.OnMessage+=(type,r)=>delivered.Add(r.U8());
            t.Incoming.Enqueue(ReliablePacket(1,35,new byte[]{22}));t.Incoming.Enqueue(ReliablePacket(0,35,new byte[]{11}));t.Incoming.Enqueue(ReliablePacket(1,35,new byte[]{22}));receiver.Receive();
            Require(delivered.SequenceEqual(new[]{11,22}),"reliable reorder/duplicate delivery");
        }
        Pass("reliable caller mutation, independent ACK/retransmit, reorder/duplicate delivery, disposal");
    }
    static void UiFragments()
    {
        foreach (var original in new[] { MsgType.UiSnapshot, MsgType.NativeMenu })
        foreach (int length in new[] { 1000, 1001, 1990, 5000, 65535 })
        {
            var first = new MemoryTransport();
            var second = new MemoryTransport();
            using var host = new Connection(first);
            using var mirror = new Connection(second);
            host.MirrorWorldTo = mirror;
            var bytes = Payload(length, 88);
            host.SendUi(original, Writer(bytes));
            for (int i = 0; i < 3; i++) { host.Flush(); mirror.Flush(); }
            foreach (var tx in new[] { first, second })
            {
                var rx = new MemoryTransport();
                using var guest = new Connection(rx);
                int delivered = 0;
                guest.OnMessage += (kind, r) => {
                    Require(kind == original, "unexpected UI type");
                    var received = new byte[r.Remaining];
                    for (int j = 0; j < received.Length; j++) received[j] = r.U8();
                    Equal(received, bytes, "fragmented UI payload");
                    delivered++;
                };
                Require(tx.Outgoing.All(p => p.Length <= tx.MaxDatagramSize), "oversized UI datagram");
                foreach (var p in tx.Outgoing.Skip(1).Reverse()) rx.Incoming.Enqueue(p);
                guest.Receive();
                Require(delivered == 0, "incomplete UI was presented");
                rx.Incoming.Enqueue(tx.Outgoing.First());
                foreach (var p in tx.Outgoing) rx.Incoming.Enqueue(p);
                guest.Receive();
                Require(delivered == 1, "failed to recover a missing first UI datagram exactly once");
            }
        }
        var io = new MemoryTransport();
        using var c = new Connection(io);
        bool refused = false;
        try { c.SendUi(MsgType.PersonalCard, Writer(Payload(1100, 9))); } catch (ArgumentException) { refused = true; }
        Require(refused && c.PendingReliableCount == 0, "private data entered the world stream");
        refused = false;
        try { c.SendUi(MsgType.UiSnapshot, Writer(Payload(65536, 9))); } catch (ArgumentOutOfRangeException) { refused = true; }
        Require(refused && c.PendingReliableCount == 0, "oversized UI wrapped the length field");
        Require(NetWriter.UiLabel("12\U0001F30E34", 4) == "12\u2026", "UI label split a surrogate");
        var handled = new List<MsgType>();
        c.OnMessage += (kind, r) => handled.Add(kind);
        ushort seq = 0;
        void Fragment(MsgType kind, int offset, int bytes)
        {
            var w = new NetWriter();
            w.U8((byte)kind); w.U16(1001); w.U16((ushort)offset); w.Bytes(new byte[bytes], 0, bytes);
            io.Incoming.Enqueue(ReliablePacket(seq++, (byte)MsgType.UiPart, w.ToArray()));
        }
        Fragment(MsgType.PersonalCard, 0, 995); Fragment(MsgType.PersonalCard, 995, 6);
        Fragment(MsgType.UiSnapshot, 0, 995); Fragment(MsgType.UiSnapshot, 994, 7);
        Fragment(MsgType.UiSnapshot, 0, 995); Fragment(MsgType.NativeMenu, 995, 6);
        Fragment(MsgType.UiSnapshot, 0, 995);
        io.Incoming.Enqueue(ReliablePacket(seq++, (byte)MsgType.Scene, new byte[]{1}));
        Fragment(MsgType.UiSnapshot, 995, 6);
        Fragment(MsgType.NativeMenu, 0, 995); Fragment(MsgType.NativeMenu, 995, 6);
        c.Receive();
        Require(handled.SequenceEqual(new[] { MsgType.Scene, MsgType.NativeMenu }), "invalid fragments leaked or blocked later UI");
        Pass("public UI, mirrored ordered reassembly, duplicate and interrupted messages, size and privacy bounds");
    }

    static void AckBeforeFlush()
    {
        var transport = new MemoryTransport();
        var connection = new Connection(transport);
        var data = Writer(Payload(1000,23));
        for (int i=0;i<40;i++) connection.SendReliable(MsgType.Scene,data);
        connection.Flush();
        var sent = Decode(transport,false);
        Require(sent.Count>0 && sent.Count<40,"test did not cross a flush budget");
        transport.Incoming.Enqueue(Ack((ushort)sent.Count,uint.MaxValue));
        connection.Receive();
        Require(connection.PendingReliableCount==40-sent.Count,"selective ACK discarded never-sent data");
        transport.Incoming.Enqueue(Ack(40));
        connection.Receive();
        Require(connection.PendingReliableCount==40-sent.Count,"cumulative ACK discarded never-sent data");
        transport.Outgoing.Clear();
        connection.Flush();
        Require(Decode(transport,false).Count==40-sent.Count,"second batch lost before flush");
        transport.Incoming.Enqueue(Ack(40));
        connection.Receive();
        Require(connection.PendingReliableCount==0,"valid cumulative ACK ignored");
        connection.SendReliable(MsgType.Scene,data);
        connection.Dispose();
        connection.SendReliable(MsgType.Scene,data);
        Require(connection.PendingReliableCount==0,"closed connection still queues data");
        Pass("unsent data survives cumulative and selective ACKs across flush limits");
    }
    static void BackloggedPeer()
    {
        var transport = new MemoryTransport();
        using var link = new Connection(transport);
        using var other = new Connection(new MemoryTransport());
        var data = Writer(new byte[] { 9 });
        for (int i=0;i<2100;i++) link.SendReliable(MsgType.Scene,data);
        link.Flush();
        Require(Decode(transport,false).Count==2049,"sent data outside the receive window");
        transport.Incoming.Enqueue(Ack(2049));
        link.Receive();
        transport.Outgoing.Clear();
        link.Flush();
        Require(Decode(transport,false).Count==51,"queue failed to advance after ACK");
        for (int i=0;i<10000;i++) link.SendReliable(MsgType.Scene,data);
        link.MirrorWorldTo=other;
        link.SendReliable(MsgType.Scene,data);
        Require(link.TimedOut && link.PendingReliableCount==8192,"unbounded stalled link");
        Require(!other.TimedOut && other.PendingReliableCount==1,"stalled guest interrupted healthy guest");
        Pass("receiver window, slow peer backlog bound and independent mirror");
    }
    static void DatagramIntegrity()
    {
        var t = new MemoryTransport();
        using var c = new Connection(t);
        int deliveries = 0;
        c.OnMessage += (type, r) => deliveries++;
        c.SendReliable(MsgType.Scene, Writer(new byte[]{42}));c.Flush();
        byte[] message = {0,(byte)MsgType.Input,1,0,7};
        foreach (var invalid in new byte[][] {new byte[]{1}, new byte[]{0,10,3,0,1}, new byte[]{2,10,0,0}})
        {
            t.Incoming.Enqueue(Ack(1).Concat(message).Concat(invalid).ToArray());
            c.Receive();
            Require(c.PendingReliableCount == 1 && !c.HasReceived && deliveries == 0,
                "malformed trailing message accepted ACK, liveness or earlier input");
        }
        Require(!Protocol.IsHello(null, Protocol.HeaderSize) && !Protocol.IsHello(Ack(1), Protocol.HeaderSize + 1),
            "impossible transport bounds");
        t.Incoming.Enqueue(Ack(1).Concat(message).ToArray());c.Receive();
        Require(c.PendingReliableCount == 0 && c.HasReceived && deliveries == 1, "valid datagram after malformed traffic");
        var probes = (double[])typeof(Connection).GetField("probes",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(c);
        var answered = (bool[])typeof(Connection).GetField("answered",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(c);
        double sent = probes[0] = c.Now;
        byte[] echo = Ack(1).Concat(new byte[]{0,(byte)MsgType.Pong,8,0}).Concat(BitConverter.GetBytes(sent)).ToArray();
        t.Incoming.Enqueue(echo);c.Receive();
        double measured = c.RttSeconds;
        t.Incoming.Enqueue(echo);c.Receive();
        Require(answered[0] && c.RttSeconds == measured, "duplicate Pong changed the latency estimate");
        Pass("whole datagram validation, ACK isolation and duplicate latency probes");
    }
    static void RestartOwnership()
    {
        var transport=new MemoryTransport();var third_transport=new MemoryTransport();var old=new Connection(transport);var third=new Connection(third_transport);Connection replacement=null;
        try {
            bool rejected=false;try{old.RestartAfterHello();}catch(InvalidOperationException){rejected=true;}
            Require(rejected,"restart accepted outside reliable Hello dispatch");
            old.SendReliable(MsgType.Characters,Writer(new byte[]{0xA1}));old.SendUnreliable(MsgType.Snapshot,Writer(new byte[]{0xB1}));old.MirrorWorldTo=third;
            typeof(Connection).GetField("nextRecvSeq",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(old,(ushort)40000);
            int old_calls=0,new_calls=0;old.OnMessage+=(type,r)=> {
                old_calls++;Require(type==MsgType.Hello && old.ReceivingHello,"restart opener dispatch context");Require(r.U8()==42 && r.Remaining==0,"opener payload changed");
                replacement=old.RestartAfterHello();replacement.OnMessage+=(next,reader)=>{Require(next==MsgType.Characters && reader.U8()==81,"new stream delivered unexpected message");new_calls++;};
            };
            byte[] opener=ReliablePacket(0,(byte)MsgType.Hello,new byte[]{42},42);Array.Copy(Ack(500,0,42),opener,Protocol.HeaderSize);
            var trailing=new List<byte>(opener);trailing.AddRange(new byte[]{0,(byte)MsgType.Input,1,0,99});transport.Incoming.Enqueue(trailing.ToArray());
            old.Receive();Require(replacement!=null && old_calls==1 && new_calls==0,"opener was lost or trailing message crossed handover");
            Require(old.PendingReliableCount==0 && old.MirrorWorldTo==null,"old queued work/mirror retained after restart");
            Require(transport.Disposals==0,"restart closed live transport");old.Dispose();old.Flush();Require(transport.Disposals==0 && transport.Outgoing.Count==0,"old owner affected transferred transport");
            replacement.SendReliable(MsgType.Welcome,Writer(new byte[]{71}));replacement.Flush();var messages=Decode(transport);Require(messages.Count==1 && messages[0].Reliable && messages[0].Sequence==0 && messages[0].Type==(byte)MsgType.Welcome,"replacement did not restart send sequence at zero");
            Require(transport.Outgoing[0][3]==1 && transport.Outgoing[0][4]==0 && Generation(transport.Outgoing[0])==42,"replacement did not consume opener/bind generation");Require(third_transport.Outgoing.Count==0,"retired mirror received replacement traffic");
            transport.Incoming.Enqueue(Ack(1,0,41));transport.Incoming.Enqueue(ReliablePacket(200,(byte)MsgType.Characters,new byte[]{99},41));replacement.Receive();
            Require(replacement.PendingReliableCount==1 && new_calls==0,"old-generation ACK/high-sequence data affected restarted owner");
            byte[] next_packet=ReliablePacket(1,(byte)MsgType.Characters,new byte[]{81},42);Array.Copy(Ack(1,0,42),next_packet,Protocol.HeaderSize);transport.Incoming.Enqueue(next_packet);replacement.Receive();
            Require(new_calls==1 && old_calls==1 && replacement.PendingReliableCount==0,"fresh sequence one/ACK did not reach replacement");
            transport.Outgoing.Clear();old.SendReliable(MsgType.Characters,Writer(new byte[]{0xE1}));old.SendUnreliable(MsgType.Input,Writer(new byte[]{0xE2}));old.Flush();old.Dispose();
            Require(transport.Outgoing.Count==0 && transport.Disposals==0,"retired owner sent or disposed after handover");
        } finally {old.Dispose();if(replacement!=null)replacement.Dispose();third.Dispose();}
        Require(transport.Disposals==1 && third_transport.Disposals==1,"transport ownership disposal count after restart");
        Pass("validated-Hello restart transfers transport, isolates old sequence/queues/trailing input, and restarts send/receive sequence ownership");
    }
    static void JoinAndBurst()
    {
        var tx = new MemoryTransport();
        var rx = new MemoryTransport();
        using var listener = new Connection(tx);
        using var guest = new Connection(rx);
        guest.BeginHandshake(42);
        guest.SendReliable(MsgType.Hello,Writer(new byte[]{42}));
        guest.Flush();
        Connection accepted=null;
        listener.OnMessage+=(type,reader)=>{
            if(type==MsgType.Hello && reader.U8()==42)accepted=listener.RestartAfterHello();
        };
        tx.Incoming.Enqueue(rx.Outgoing[0]);
        listener.Receive();
        Require(accepted!=null,"host did not bind to the opener");
        using var host=accepted;
        int states = 0;
        guest.OnMessage += (type, reader) => {
            if (type == MsgType.Welcome) guest.CompleteHandshake();
            if (type == MsgType.SeatOrder && reader.U8()==2) states++;
        };
        host.SendReliable(MsgType.Welcome,Writer(new byte[]{42}));
        host.SendReliable(MsgType.SeatOrder,Writer(new byte[]{2}));
        host.Flush();
        Require(tx.Outgoing.Count>=2 && tx.Outgoing[0].Length==Protocol.HeaderSize+7,"handshake not isolated");
        foreach(var packet in tx.Outgoing) rx.Incoming.Enqueue(packet);
        guest.Receive();
        Require(states==1 && guest.PendingReliableCount==0,"seat order delayed until resend");
        // A cumulative ACK can cross 65535. A selective ACK marks +32 but never +33.
        typeof(Connection).GetField("nextSendSeq",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(guest,(ushort)65530);
        for(int i=0;i<80;i++)guest.SendReliable(MsgType.Characters,Writer(new byte[]{1}));
        guest.Flush();
        rx.Incoming.Enqueue(Ack(2,1u<<31,42));
        guest.Receive();
        Require(guest.PendingReliableCount==71,"selective ACK boundary after wrap");
        rx.Incoming.Enqueue(Ack(74,0,42));
        guest.Receive();
        Require(guest.PendingReliableCount==0,"final ACK after wrap");
        for(int i=0;i<700;i++)rx.Incoming.Enqueue(Ack(0,0,42));
        guest.Receive();
        Require(rx.Incoming.Count>0 && rx.Incoming.Count<700,"one link monopolized the frame");
        guest.Receive();
        Require(rx.Incoming.Count==0,"burst did not drain");
        Pass("first-flush seat delivery and bounded 700-packet burst");
    }
    static void ClientHandshakeIsolation()
    {
        var transport=new MemoryTransport();using(var connection=new Connection(transport)) {
            bool rejected=false;try{connection.CompleteHandshake();}catch(InvalidOperationException){rejected=true;}Require(rejected,"handshake completed outside response dispatch");
            connection.BeginHandshake(42);connection.SendReliable(MsgType.Hello,Writer(new byte[]{42,0,0,0}));connection.Flush();transport.Outgoing.Clear();
            connection.SendReliable(MsgType.Characters,Writer(new byte[]{77}));int welcomes=0,data_calls=0;
            connection.OnMessage+=(type,r)=> {
                if(type==MsgType.Welcome){welcomes++;if(r.U32()==42)connection.CompleteHandshake();}
                else {Require(type==MsgType.Characters && r.U8()==81,"stale handshake data reached normal callback");data_calls++;}
            };
            transport.Incoming.Enqueue(Ack(2,0,42));var stale=new List<byte>(Ack(2,0,42));stale.AddRange(new byte[]{0,(byte)MsgType.Input,1,0,99});transport.Incoming.Enqueue(stale.ToArray());
            byte[] wrong=ReliablePacket(0,(byte)MsgType.Welcome,new byte[]{41,0,0,0},42);Array.Copy(Ack(2,0,42),wrong,Protocol.HeaderSize);transport.Incoming.Enqueue(wrong);connection.Receive();
            Require(connection.PendingReliableCount==2 && welcomes==1 && data_calls==0 && !connection.HasReceived,"stale ACK/data or unmatched Welcome altered new opener");
            transport.Incoming.Enqueue(ReliablePacket(0,(byte)MsgType.Welcome,new byte[]{42,0,0,0},41));connection.Receive();Require(welcomes==1 && connection.PendingReliableCount==2,"wrong-generation Welcome reached handshake callback");
            byte[] correct=ReliablePacket(0,(byte)MsgType.Welcome,new byte[]{42,0,0,0},42);Array.Copy(Ack(2,0,42),correct,Protocol.HeaderSize);var appended=new List<byte>(correct);appended.AddRange(new byte[]{0,(byte)MsgType.Input,1,0,98});transport.Incoming.Enqueue(appended.ToArray());connection.Receive();
            Require(connection.PendingReliableCount==1 && welcomes==2 && data_calls==0 && connection.HasReceived,"accepted Welcome did not clear only pending Hello or leaked trailing data");
            connection.Flush();var sent=Decode(transport);Require(sent.Count==1 && sent[0].Reliable && sent[0].Sequence==1 && sent[0].Type==(byte)MsgType.Characters,"handshake dropped unrelated reliable request");Require(transport.Outgoing[0][3]==1 && transport.Outgoing[0][4]==0 && Generation(transport.Outgoing[0])==42,"accepted Welcome receive sequence/generation not retained");
            transport.Incoming.Enqueue(Ack(2,0,41));transport.Incoming.Enqueue(ReliablePacket(201,(byte)MsgType.Characters,new byte[]{99},41));connection.Receive();Require(data_calls==0 && connection.PendingReliableCount==1,"old-generation ACK/high-sequence data affected accepted client");
            byte[] next=ReliablePacket(1,(byte)MsgType.Characters,new byte[]{81},42);Array.Copy(Ack(2,0,42),next,Protocol.HeaderSize);transport.Incoming.Enqueue(next);connection.Receive();Require(data_calls==1 && connection.PendingReliableCount==0,"post-handshake sequence/ACK processing failed");
        }
        var reject_transport=new MemoryTransport();using(var connection=new Connection(reject_transport)) {
            connection.BeginHandshake(42);connection.SendReliable(MsgType.Hello,Writer(new byte[]{42}));int rejects=0;
            connection.OnMessage+=(type,r)=>{Require(type==MsgType.Reject && r.U8()==55,"unexpected handshake rejection callback");rejects++;};
            reject_transport.Incoming.Enqueue(ReliablePacket(0,(byte)MsgType.Reject,new byte[]{55},42));connection.Receive();Require(rejects==1 && connection.PendingReliableCount==1,"rejection was lost or implicitly accepted");
        }
        var disposed=new Connection(new MemoryTransport());disposed.Dispose();bool disposed_rejected=false;try{disposed.BeginHandshake(42);}catch(ObjectDisposedException){disposed_rejected=true;}Require(disposed_rejected,"disposed connection accepted handshake");
        Pass("client handshake rejects stale ACK/data until callback accepts Welcome, preserves other requests, isolates trailing data, and delivers Reject");
    }
    static void Discovery()
    {
        var query=new byte[RoomDiscovery.Size];
        RoomDiscovery.MakeQuery(query);
        var reply=(byte[])query.Clone();
        Require(!Protocol.IsConnectRequest(query,query.Length),"search claimed a gameplay slot");
        Require(!RoomDiscovery.Answer(reply,23,17,29830,true,3),"short search");
        Require(!RoomDiscovery.Answer(reply,24,17,65535,true,3),"overflowing P3");
        Require(RoomDiscovery.Answer(reply,24,17,29830,true,3),"no search response");
        Require(!RoomDiscovery.Answer(reply,24,17,29830,true,3),"reply loop");
        var lan=new IPEndPoint(IPAddress.Parse("192.168.2.10"),RoomDiscovery.Port);
        var vpn=new IPEndPoint(IPAddress.Parse("26.1.2.3"),RoomDiscovery.Port);
        var rooms=new List<RoomDiscovery.Room>();
        foreach(int bad in new[]{0,3,4,5,8,11,15,22,23}) {
            var invalid=(byte[])reply.Clone();invalid[bad]^=128;
            RoomDiscovery.Record(rooms,query,invalid,24,lan,0);
        }
        RoomDiscovery.Record(rooms,query,reply,23,lan,0);
        RoomDiscovery.Record(rooms,query,reply,24,new IPEndPoint(lan.Address,27960),0);
        Require(rooms.Count==0,"invalid discovery response accepted");
        RoomDiscovery.Record(rooms,query,reply,24,lan,1);
        RoomDiscovery.Record(rooms,query,reply,24,vpn,1);
        RoomDiscovery.Record(rooms,query,reply,24,lan,2);
        Require(rooms.Count==1 && rooms[0].Network=="RADMIN" && rooms[0].Endpoint.Port==29830 && rooms[0].Seats==3,"multi-adapter room");
        reply[23]=2;RoomDiscovery.Record(rooms,query,reply,24,vpn,3);
        Require(rooms.Count==1 && rooms[0].Seats==2,"P2 seat incorrectly open");
        reply=(byte[])query.Clone();
        Require(RoomDiscovery.Answer(reply,24,18,65535,false,3),"2P room");
        RoomDiscovery.Record(rooms,query,reply,24,lan,1);
        Require(rooms.Count==2 && rooms[1].Seats==1 && !rooms[1].Three,"P3 advertised for a 2P room");
        for(int id=19;id<70;id++) {
            reply=(byte[])query.Clone();
            RoomDiscovery.Answer(reply,24,(uint)id,2000,true,0);
            RoomDiscovery.Record(rooms,query,reply,24,lan,1);
        }
        Require(rooms.Count==32,"room limit");
        Pass("LAN and Radmin search, challenge, seats, deduplication and bounds");
    }
    public static int Main(string[] args)
    {
        string output=args.Length>0?args[0]:null;
        try {
            ReaderLimits();Discovery();AckBeforeFlush();BackloggedPeer();UiFragments();
            JoinAndBurst();
            PrivateCards();
            DatagramIntegrity();Codecs();HeaderGolden();UnreliableLifetime();MirroredLifetime();ReliableLifetime();RestartOwnership();ClientHandshakeIsolation();Require(CupheadOnline.Plugin.Log.Errors.Count==0,"unexpected production protocol logs: "+string.Join(";",CupheadOnline.Plugin.Log.Errors));
            var result=new{status="PASS",runtime=System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription,architecture=System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture.ToString(),assembly=Assembly.GetExecutingAssembly().GetName().Name,scope="Links production Protocol.cs, Connection.cs and RoomDiscovery.cs; stubs only for Plugin.Log and IDatagramTransport. No Unity/game binaries or session simulation.",protocol_version=Protocol.Version,gates=passed,float_cases=floatCases,string_cases=stringCases,packet_messages_checked=packetCases,codec_sha256=Convert.ToHexString(SHA256.HashData(codecBytes.ToArray())).ToLowerInvariant(),packet_sha256=Convert.ToHexString(SHA256.HashData(packetBytes.ToArray())).ToLowerInvariant()};
            string json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});if(output!=null){Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));File.WriteAllText(output,json);}Console.WriteLine(json);return 0;
        } catch(Exception error) {string json=JsonSerializer.Serialize(new{status="FAIL",error=error.ToString(),gates_passed=passed},new JsonSerializerOptions{WriteIndented=true});if(output!=null){Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));File.WriteAllText(output,json);}Console.Error.WriteLine(json);return 1;}
    }
}
