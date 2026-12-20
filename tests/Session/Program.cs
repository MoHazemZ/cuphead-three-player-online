// C# 7.3; Cuphead GOG 1.3.4 x64 / Unity 2017.4.9f1 session source checked on .NET 10.
using System;
using System.Collections.Generic;
using System.Reflection;
using CupheadOnline;
using CupheadOnline.Net;
using CupheadOnline.Sync;

internal static partial class Program
{
    private sealed class Wire
    {
        internal readonly Queue<byte[]> Incoming=new Queue<byte[]>(),Outgoing=new Queue<byte[]>();
        internal int Opens, Releases;
        internal string Identity = "returning-peer";
        internal Pipe Open(){Opens++;return new Pipe(this);}
    }
    private sealed class Pipe:IDatagramTransport,Session.ISeatTransport
    {
        private readonly Wire wire;internal bool Closed;
        internal Pipe(Wire owner){wire=owner;}
        public void ReleasePendingPeer(){wire.Releases++;}
        public void SwapPorts(Session.ISeatTransport other){if(other==this)throw new Exception("same port");}
        public void SetSeat(int initial,int current){if(initial<2 || current<2)throw new Exception("bad route");}
        public bool HasPeer {get{return !Closed;}}
        public string PeerDescription {get{return wire.Identity;}}
        public string ReconnectId {get{return wire.Identity;}}
        public int MaxDatagramSize {get{return 1200;}}
        public void Send(byte[] data,int length){if(Closed)throw new Exception("send on closed pipe");var copy=new byte[length];Buffer.BlockCopy(data,0,copy,0,length);wire.Outgoing.Enqueue(copy);}
        public bool TryReceive(out byte[] data,out int length){if(Closed || wire.Incoming.Count==0){data=null;length=0;return false;}data=wire.Incoming.Dequeue();length=data.Length;return true;}
        public void Dispose(){Closed=true;}
    }
    private static int assertions;
    private static void Require(bool condition,string text){assertions++;if(!condition)throw new Exception(text);}
    private static byte[] Hello(int slot,uint nonce,byte version=Protocol.Version,string game="1.3.4",bool extra=false,ushort ack=0,string name=null)
    {
        var payload=new NetWriter();payload.U8(version);payload.Str(name??"Player "+slot);payload.Str(game);payload.U32(nonce);payload.U8((byte)slot);payload.Bytes(new byte[16],0,16);if(extra)payload.U8(99);
        var packet=new NetWriter();packet.U8(Protocol.Magic0);packet.U8(Protocol.Magic1);packet.U8(Protocol.Version);packet.U16(ack);packet.U32(0);packet.U32(nonce);
        packet.U8(1);packet.U16(0);packet.U8((byte)MsgType.Hello);packet.U16((ushort)payload.Length);packet.Bytes(payload.Buffer,0,payload.Length);return packet.ToArray();
    }
    private static bool HasWelcome(Wire wire,int seat)
    {
        bool found=false;
        while(wire.Outgoing.Count>0){var data=wire.Outgoing.Dequeue();var r=new NetReader(data,3,data.Length-3);Require(r.U16()==1,"Hello ACK must consume seq0");r.U32();uint packetGeneration=r.U32();Require(packetGeneration!=0,"Welcome has a bound generation");
            while(r.Remaining>0){byte flags=r.U8();ushort seq=(flags&1)!=0?r.U16():(ushort)0;var type=(MsgType)r.U8();int length=r.U16();int start=r.Position;
                if(type==MsgType.Welcome){Require(seq==0,"Welcome must restart at seq0");var value=new NetReader(data,start,length);Require(value.Str()=="Host","Welcome host name");Require(value.U8()==seat,"Welcome seat");Require(value.U32()==packetGeneration,"Welcome echoes bound generation");found=true;}
                r.Reset(data,start+length,data.Length-start-length);
            }
        }return found;
    }
    private static void Clear(Wire a,Wire b){a.Outgoing.Clear();b.Outgoing.Clear();}
    private static void CheckInitialAudio()
    {
        using(var guest = new Connection(new Wire().Open()))
        using(var other = new Connection(new Wire().Open()))
        {
            var music = new NetWriter(10);
            music.U16(7); music.VarU(1); music.U8(0);
            guest.MirrorWorldTo = other;
            guest.SendInitialAudio(music);
            Require(guest.PendingReliableCount == 1, "initial music queued for joining guest");
            Require(other.PendingReliableCount == 0, "no music restart for other guest");
            guest.SendReliable(MsgType.Audio, music);
            Require(guest.PendingReliableCount == 2 && other.PendingReliableCount == 1, "world audio still reaches both guests");
        }
    }
    private static void RunSeat(int seat)
    {
        var second=new Wire();var third=new Wire();Session.StartHostThree(second.Open,third.Open,"Host");
        second.Incoming.Enqueue(Hello(2,102));third.Incoming.Enqueue(Hello(3,103));Session.PreUpdate();Session.PostUpdate();
        Require(Session.SecondConnected && Session.ThirdConnected,"initial three-seat join");Require(HasWelcome(second,2) && HasWelcome(third,3),"initial first Hello accepted");
        var old=seat==2?Session.Connection:Session.ThirdConnection;var other=seat==2?Session.ThirdConnection:Session.Connection;var wire=seat==2?second:third;var transport=(Pipe)old.Transport;
        int initial_opens=wire.Opens;int backups=SaveBackups.Count;Clear(second,third);
        // A long-lived stream can wrap; its old ACK validation must not reject a new seq0 opener.
        typeof(Connection).GetField("nextSendSeq",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(old,(ushort)40000);
        typeof(Connection).GetField("nextRecvSeq",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(old,(ushort)40000);
        CupheadOnline.UI.LocalSettings.Paused[seat]=true;
        wire.Incoming.Enqueue(Hello(seat,(uint)(200+seat),ack:500));Session.PreUpdate();Session.PostUpdate();
        var current=seat==2?Session.Connection:Session.ThirdConnection;
        Require(!ReferenceEquals(current,old),"valid redial creates new sequence owner");Require(ReferenceEquals(current.Transport,transport) && !transport.Closed,"same transport remains live");Require(wire.Opens==initial_opens,"redial does not reopen listener");
        Require(ReferenceEquals(other,seat==2?Session.ThirdConnection:Session.Connection),"other seat connection preserved");Require(Session.SecondConnected && Session.ThirdConnected,"both seats remain connected");Require(HasWelcome(wire,seat),"first new Hello immediately receives Welcome");
        Require(CharacterSelection.Rejoined[seat],"redial is a rejoin");Require(!CupheadOnline.UI.LocalSettings.Paused[seat],"returning seat pause cleared");Require(SaveBackups.Count==backups,"redial does not create fresh save backup");
        int pending=current.PendingReliableCount;
        var stale_ack=new NetWriter();stale_ack.U8(Protocol.Magic0);stale_ack.U8(Protocol.Magic1);stale_ack.U8(Protocol.Version);stale_ack.U16(1);stale_ack.U32(0);stale_ack.U32((uint)(100+seat));wire.Incoming.Enqueue(stale_ack.ToArray());Session.PreUpdate();
        Require(current.PendingReliableCount==pending,"old generation ACK cannot cancel fresh Welcome");
        int input_count=seat==2?RemoteInput.SecondInputs:RemoteInput.ThirdInputs;
        wire.Incoming.Enqueue(InputFrame((uint)(100+seat),4000000000));Session.PreUpdate();
        Require((seat==2?RemoteInput.SecondInputs:RemoteInput.ThirdInputs)==input_count,"old high-sequence Input does not reach session input handler");
        wire.Incoming.Enqueue(InputFrame((uint)(200+seat),1));Session.PreUpdate();
        Require((seat==2?RemoteInput.SecondInputs:RemoteInput.ThirdInputs)==input_count+1 && (seat==2?RemoteInput.LastSecond:RemoteInput.LastThird)==1,"fresh low-sequence Input reaches session after old high sequence is discarded");
        old.Dispose();old.Flush();Require(!transport.Closed,"old owner cannot dispose transferred transport");
        Clear(second,third);wire.Incoming.Enqueue(Hello(seat,(uint)(200+seat)));Session.PreUpdate();Require(ReferenceEquals(current,seat==2?Session.Connection:Session.ThirdConnection),"same nonce retransmit keeps owner");
        wire.Incoming.Enqueue(Hello(seat,(uint)(100+seat)));Session.PreUpdate();Require(ReferenceEquals(current,seat==2?Session.Connection:Session.ThirdConnection),"retired nonce cannot roll back the peer generation");
        var mismatched=Hello(seat,905);mismatched[9]=138;mismatched[10]=3;mismatched[11]=mismatched[12]=0;
        wire.Incoming.Enqueue(mismatched);Session.PreUpdate();Require(ReferenceEquals(current,seat==2?Session.Connection:Session.ThirdConnection),"Hello body/header generation mismatch cannot replace peer");
        foreach(byte[] bad in new[]{Hello(seat==2?3:2,901),Hello(seat,902,(byte)(Protocol.Version+1)),Hello(seat,903,game:"wrong"),Hello(seat,0),Hello(seat,904,extra:true)}){
            wire.Incoming.Enqueue(bad);Session.PreUpdate();Require(ReferenceEquals(current,seat==2?Session.Connection:Session.ThirdConnection),"invalid active Hello ignored");Require(Session.SecondConnected && Session.ThirdConnected,"invalid Hello cannot disconnect peers");
        }
        Session.Stop("test complete");Require(transport.Closed,"final owner disposes transport");
    }
    private static byte[] Response(MsgType type,NetWriter payload,ushort seq=0,ushort ack=1,uint generation=0)
    {
        var packet=new NetWriter();packet.U8(Protocol.Magic0);packet.U8(Protocol.Magic1);packet.U8(Protocol.Version);packet.U16(ack);packet.U32(0);packet.U32(generation);
        packet.U8(1);packet.U16(seq);packet.U8((byte)type);packet.U16((ushort)payload.Length);packet.Bytes(payload.Buffer,0,payload.Length);return packet.ToArray();
    }
    private static byte[] InputFrame(uint generation,uint inputSequence)
    {
        var packet=new NetWriter();packet.U8(Protocol.Magic0);packet.U8(Protocol.Magic1);packet.U8(Protocol.Version);packet.U16(0);packet.U32(0);packet.U32(generation);
        packet.U8(0);packet.U8((byte)MsgType.Input);packet.U16(4);packet.U32(inputSequence);return packet.ToArray();
    }
    private static uint clientGeneration;
    private static byte[] Welcome(int slot,uint? nonce)
    {
        var payload=new NetWriter();payload.Str("Host");payload.U8((byte)slot);if(nonce.HasValue)payload.U32(nonce.Value);return Response(MsgType.Welcome,payload,generation:nonce??clientGeneration);
    }
    private static uint BeginClient(Wire wire,int slot)
    {
        Session.StartClient(wire.Open,"Client",slot);Session.PreUpdate();Session.PostUpdate();
        foreach(var packet in wire.Outgoing){var r=new NetReader(packet,3,packet.Length-3);r.U16();r.U32();r.U32();
            while(r.Remaining>0){byte flags=r.U8();if((flags&1)!=0)r.U16();var type=(MsgType)r.U8();int length=r.U16();int start=r.Position;
                if(type==MsgType.Hello){var payload=new NetReader(packet,start,length);payload.U8();payload.Str();payload.Str();clientGeneration=payload.U32();return clientGeneration;}
                r.Reset(packet,start+length,packet.Length-start-length);
            }
        }throw new Exception("Client did not send Hello");
    }
    private static void RunClientHandshake()
    {
        var wire=new Wire();uint nonce=BeginClient(wire,3);var current=Session.Connection;
        var ack=new NetWriter();ack.U8(Protocol.Magic0);ack.U8(Protocol.Magic1);ack.U8(Protocol.Version);ack.U16(1);ack.U32(0);ack.U32(nonce-1);wire.Incoming.Enqueue(ack.ToArray());
        Session.PreUpdate();Require(Session.State==LinkState.Connecting && current.PendingReliableCount==1,"stale ACK cannot cancel fresh Hello");
        var old_data=new NetWriter();old_data.U8(7);wire.Incoming.Enqueue(Response(MsgType.PrivatePause,old_data,1,generation:nonce-1));Session.PreUpdate();
        Require(Session.State==LinkState.Connecting && current.PendingReliableCount==1,"old reliable data ignored while joining");
        wire.Incoming.Enqueue(Welcome(3,nonce-1));Session.PreUpdate();Require(Session.State==LinkState.Connecting && current.PendingReliableCount==1,"old Welcome nonce ignored without advancing seq0");
        wire.Incoming.Enqueue(Welcome(3,nonce));Session.PreUpdate();Require(Session.State==LinkState.Connected && Session.ClientSlot==3,"matching Welcome completes join");Require(current.PendingReliableCount==0,"validated Welcome consumes pending Hello");
        Require((ushort)typeof(Connection).GetField("nextRecvSeq",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(current)==1,"validated Welcome consumes receive seq0");
        Require(!Session.RemoveGuest(2,current),"client cannot kick another player");
        var order=new NetWriter();order.Bool(true);order.U8(2);
        wire.Incoming.Enqueue(Response(MsgType.SeatOrder,order,1,1,nonce));Session.PreUpdate();
        Require(Session.ClientSlot==2 && Session.NativeSlot==3 && Session.Connection==current,"promotion retains native controller and session");
        var hostile=new NetWriter();hostile.Bool(false);hostile.U8(1);
        wire.Incoming.Enqueue(Response(MsgType.SeatOrder,hostile,2,1,nonce));Session.PreUpdate();
        Require(Session.ClientSlot==2 && Session.NativeSlot==3,"invalid seat order ignored");
        var next=new Wire();uint next_nonce=BeginClient(next,2);Require(next_nonce!=nonce && next_nonce!=0,"back-to-back Dial uses distinct nonzero generation");
        var reject=new NetWriter();reject.Str("Wrong game version");reject.U32(next_nonce);next.Incoming.Enqueue(Response(MsgType.Reject,reject,generation:next_nonce));Session.PreUpdate();Require(Session.State==LinkState.Failed,"matching Reject fails promptly while awaiting Welcome");
        var legacy=new Wire();BeginClient(legacy,2);legacy.Incoming.Enqueue(Welcome(2,null));Session.PreUpdate();Require(Session.State==LinkState.Failed && Session.Status.Contains(Plugin.Version),"nonce-less old host gives clear upgrade error");
        Session.Stop("client tests complete");
    }
    private static void CheckWaitingSeats()
    {
        var duo = new Wire();
        Session.StartHost(duo.Open, "Host");
        duo.Incoming.Enqueue(Hello(2, 4001, game:"wrong"));
        Session.PreUpdate();
        Require(Session.Role == Role.Host && Session.State == LinkState.Waiting && duo.Opens == 1,
            "wrong game version closed a waiting duo host");
        Require(duo.Outgoing.Count == 1 && duo.Outgoing.Dequeue()[Protocol.HeaderSize + 3] == (byte)MsgType.Reject,
            "incompatible guest should receive one isolated rejection");
        duo.Incoming.Enqueue(Hello(2, 4002));
        Session.PreUpdate();Session.PostUpdate();
        Require(Session.SecondConnected && HasWelcome(duo, 2), "next valid guest could not join");
        typeof(Session).GetMethod("LoseConnection", BindingFlags.NonPublic | BindingFlags.Static)
            .Invoke(null, new object[] {"test outage"});
        Require(Session.Reconnecting && !Session.SecondConnected && Session.Reserved(2),
            "disconnected player still counted as connected");
        duo.Incoming.Enqueue(Hello(3, 4003));
        Session.PreUpdate();
        Require(Session.Reconnecting && duo.Opens == 2, "bad join cleared a reconnect reservation");
        duo.Incoming.Enqueue(Hello(2, 4004));
        Session.PreUpdate();
        Require(Session.IsHost && CharacterSelection.Rejoined[2], "duo could not reclaim the reserved seat");
        try { Session.StartClient(() => throw new InvalidOperationException("dial"), "test"); }
        catch (InvalidOperationException) {}
        Require(!UnityEngine.Application.runInBackground && Session.Role == Role.None,
            "failed session switch kept background mode enabled");
        var a = new Wire();var b = new Wire();
        Session.StartHostThree(a.Open, b.Open, "Host");
        a.Incoming.Enqueue(Hello(3, 5001));a.Incoming.Enqueue(Hello(2, 5002));
        b.Incoming.Enqueue(Hello(2, 5003));b.Incoming.Enqueue(Hello(3, 5004));
        Session.PreUpdate();Session.PostUpdate();
        Require(Session.SecondConnected && Session.ThirdConnected && a.Opens == 1 && b.Opens == 1,
            "rejected opener evicted a valid guest in the same receive pass");
        Require(HasWelcome(a, 2) && HasWelcome(b, 3), "valid welcomes missing after rejected openers");
        var survivor = Session.ThirdConnection;
        typeof(Session).GetMethod("DropSecond", BindingFlags.NonPublic | BindingFlags.Static)
            .Invoke(null, new object[] {"test outage", true});
        Require(Session.Reserved(2) && !Session.GuestConnected(2) && Session.GuestConnected(3),
            "only the disconnected seat should wait for recovery");
        int broadcasts = CharacterSelection.Broadcasts;
        UnityEngine.Time.realtimeSinceStartup += Session.ReconnectWindow + 1;
        Session.PreUpdate();
        Require(!Session.Reserved(2) && Session.ThirdConnection == survivor && Session.IsHost &&
            CharacterSelection.Broadcasts == broadcasts + 1, "expired seat did not refresh the remaining guest");
        Session.Stop("done");
    }

    private static void CheckReservedGuest(int seat, bool trio)
    {
        var p2 = new Wire();
        var p3 = new Wire();
        if (trio) Session.StartHostThree(p2.Open, p3.Open, "Host");
        else Session.StartHost(p2.Open, "Host");
        p2.Incoming.Enqueue(Hello(2, 6002));
        if (trio) p3.Incoming.Enqueue(Hello(3, 6003));
        Session.PreUpdate(); Session.PostUpdate();
        var wire = seat == 2 ? p2 : p3;
        var peer = Session.GuestLink(5 - seat);
        int drops = seat == 2 ? HostSync.DroppedSecond : HostSync.DroppedThird;
        CupheadOnline.UI.LocalSettings.Paused[seat]=true;
        string method = trio ? (seat == 2 ? "DropSecond" : "DropThird") : "LoseConnection";
        typeof(Session).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static)
            .Invoke(null, trio ? new object[]{"timeout", true} : new object[]{"timeout"});
        Require(Session.Reserved(seat), "missing reservation for P" + seat);
        Require(!CupheadOnline.UI.LocalSettings.Paused[seat], "departed guest held the game paused");
        Require((seat == 2 ? HostSync.DroppedSecond : HostSync.DroppedThird) == drops + 1,
            "default timeout must remove the virtual controller in duo and trio rooms");
        Clear(p2,p3);
        wire.Identity = "different-peer";
        wire.Incoming.Enqueue(Hello(seat, 7001));
        Session.PreUpdate();
        Require(!Session.GuestConnected(seat) && Session.Reserved(seat),
            "a direct join from another PC took the reserved P" + seat + " seat");
        Require(wire.Outgoing.Count == 1 && wire.Outgoing.Dequeue()[Protocol.HeaderSize + 3] == (byte)MsgType.Reject,
            "reserved guest rejection should be immediate");
        wire.Identity = "returning-peer";
        wire.Incoming.Enqueue(Hello(seat, 7002, name:"another player"));
        Session.PreUpdate();
        Require(!Session.GuestConnected(seat) && Session.Reserved(seat),
            "a different player sharing the same network took a reserved seat");
        Clear(p2,p3);
        wire.Incoming.Enqueue(Hello(seat, 7003));
        Session.PreUpdate(); Session.PostUpdate();
        Require(HasWelcome(wire, seat) && CharacterSelection.Rejoined[seat] && !Session.Reserved(seat),
            "original guest could not recover P" + seat);
        if (trio) Require(Session.GuestLink(5 - seat) == peer, "reservation check changed the other connection");
        if (!trio)
        {
            typeof(Session).GetMethod("LoseConnection",BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null,new object[]{"timeout again"});
            var waiting=Session.Connection;
            int removed=HostSync.DroppedSecond;
            UnityEngine.Time.realtimeSinceStartup+=Session.ReconnectWindow+1;
            Session.PreUpdate();
            Require(!Session.Reserved(2) && Session.Role==Role.Host && !Session.SecondConnected &&
                Session.State==LinkState.Waiting && waiting==Session.Connection,
                "solo host must keep playing and accepting joins after a duo timeout expires");
            Require(HostSync.DroppedSecond==removed,"expired controller removed twice");
            Clear(p2,p3);
            wire.Identity="new-peer";
            wire.Incoming.Enqueue(Hello(2,7004,name:"new player"));
            Session.PreUpdate();Session.PostUpdate();
            Require(Session.SecondConnected && HasWelcome(wire,2) && !CharacterSelection.Rejoined[2],
                "a new guest must be able to join after the reservation expires");
        }
        Session.Stop("reservation checks");
    }

    private static void RunParty()
    {
        var a=new Wire();var b=new Wire();Session.StartHostThree(a.Open,b.Open,"Host");
        a.Incoming.Enqueue(Hello(2,1002));b.Incoming.Enqueue(Hello(3,1003));Session.PreUpdate();Session.PostUpdate();
        var first=Session.GuestLink(2);var survivor=Session.GuestLink(3);
        Require(!Session.RemoveGuest(1,first) && !Session.RemoveGuest(2,survivor) && !Session.RemoveGuest(4,first),"host and mismatched links protected");
        Require(Session.RemoveGuest(2,first),"host can remove P2");
        Require(Session.IsHost && Session.GuestLink(2)==survivor && Session.GuestConnected(2) && !Session.GuestConnected(3),"P3 promoted in place");
        Require(!Session.RemoveGuest(2,first),"old confirmation cannot remove promoted player");
        Clear(a,b);
        // Port 3 is now owned by the old P2 listener. A delayed duplicate
        // from the promoted guest must not join again as their own teammate.
        a.Incoming.Enqueue(Hello(3,1003));Session.PreUpdate();Session.PostUpdate();
        Require(!Session.GuestConnected(3) && Session.GuestLink(2)==survivor,
            "a delayed P3 opener reclaimed the new P3 seat after promotion");
        Clear(a,b);
        a.Incoming.Enqueue(Hello(3,1004));Session.PreUpdate();Session.PostUpdate();
        Require(HasWelcome(a,3) && Session.GuestConnected(3),"replacement joins as P3");
        var replacement=Session.GuestLink(3);
        Require(Session.RemoveGuest(2,survivor) && Session.GuestLink(2)==replacement && Session.Number(2)==2,"second consecutive promotion restores identity order");
        b.Incoming.Enqueue(Hello(3,1004));Session.PreUpdate();
        Require(!Session.GuestConnected(3),"a second socket swap forgot the previous opener");
        Require(Session.RemoveGuest(2,replacement) && !Session.IsHost && Session.Role==Role.Host,"removing last guest keeps lobby open");
        Session.Stop("done");
        a=new Wire();b=new Wire();Session.StartHostThree(a.Open,b.Open,"Host");
        a.Incoming.Enqueue(Hello(2,2002));b.Incoming.Enqueue(Hello(3,2003));Session.PreUpdate();
        first=Session.GuestLink(2);
        Require(Session.RemoveGuest(3,Session.GuestLink(3)) && Session.GuestLink(2)==first && Session.GuestConnected(2),"removing P3 preserves P2");
        int released=b.Releases;
        b.Incoming.Enqueue(Hello(3,2003));Session.PreUpdate();
        Require(!Session.ThirdConnected && b.Releases>released && a.Releases==0,"retired P3 opener released without disturbing P2");
        b.Incoming.Enqueue(Hello(3,2004));Session.PreUpdate();
        Require(Session.ThirdConnected && Session.GuestLink(2)==first,"fresh guest accepted after stale P3");
        Session.Stop("done");
        var single=new Wire();Session.StartHost(single.Open,"Host");
        single.Incoming.Enqueue(Hello(2,3002));Session.PreUpdate();
        Require(Session.RemoveGuest(2,Session.Connection) && Session.State==LinkState.Waiting && single.Opens==2,"duo host reopens P2");
        Session.Stop("done");
    }
    public static int Main()
    {
        try{CheckAudioDelivery();CheckInitialAudio();CheckReservedGuest(2,false);CheckReservedGuest(2,true);CheckReservedGuest(3,true);CheckWaitingSeats();RunSeat(2);RunSeat(3);RunParty();RunClientHandshake();CheckIntermission();CheckPrivacy();CheckConnections();Require(Plugin.Log.Errors.Count==0,"unexpected session warnings/errors");Console.WriteLine("PASS actual Session/Connection first-Hello handover, reliable ACK/seq wrap, stale ACK/Welcome rejection, nonce replay, invalid/duplicate openers and P2/P3 isolation and host-only removal/promotion, per-seat passwords, approval, reconnect tickets, menu and disconnect holds, 30-second history and independent pacing, late map music and pause mix; assertions="+assertions);return 0;}
        catch(Exception error){Console.Error.WriteLine(error);return 1;}
        finally{Session.Stop("cleanup");}
    }
}
