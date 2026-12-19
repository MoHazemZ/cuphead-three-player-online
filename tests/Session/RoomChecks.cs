// C# 7.3, Cuphead.exe GOG 1.3.4 x64, Unity 2017.4.9f1. Session regressions run on .NET 10.
using System;
using System.Reflection;
using CupheadOnline.Net;
using UnityEngine;

internal static partial class Program
{
    private static FieldInfo ConnectionField(string name)
    {
        return typeof(Connection).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic);
    }
    private static void FillHistory(Connection link,int now,int ms,int swing,int missed)
    {
        var probes=(double[])ConnectionField("probes").GetValue(link);
        var answered=(bool[])ConnectionField("answered").GetValue(link);
        var values=(int[])ConnectionField("lag").GetValue(link);
        for(int i=0;i<probes.Length;i++) {
            probes[i]=now-i-.25;
            answered[i]=i>=missed;
            values[i]=ms+(i%2==0?swing:0);
        }
        // Index zero is newest, and the rest wrap backwards.
        Array.Reverse(probes);Array.Reverse(answered);Array.Reverse(values);
        ConnectionField("nextProbe").SetValue(link,0);
    }
    static void CheckConnections()
    {
        using(var a=new Connection(new Wire().Open()))
        using(var b=new Connection(new Wire().Open())) {
            var buckets=new int[30];a.History(buckets,100);
            Require(Array.TrueForAll(buckets,v=>v==-3),"fresh history has no fake zero latency");
            FillHistory(a,100,42,5,5);a.History(buckets,100);
            Require(buckets[0]==42 && buckets[24]==42 && buckets[25]==-1 && buckets[26]==-1 && buckets[27]==-2 && buckets[29]==-2,"30s oldest to newest, pending and missed");
            a.History(buckets,140);
            Require(Array.TrueForAll(buckets,v=>v==-3),"old history ages out on suspension");
            a.Assess(100);
            Require(a.Diagnosis=="Missed checks" && a.SuggestedInterval==1,"one bad window does not reduce pace");
            for(int i=1;i<30;i++)a.Assess(100+i*.03);
            Require(a.SuggestedInterval==1,"multiple frames cannot advance hysteresis");
            for(int i=101;i<=107;i++) {
                FillHistory(a,i,33,110,0);FillHistory(b,i,240,2,0);
                a.Assess(i);b.Assess(i);
            }
            Require(a.JitterMs==110 && a.Diagnosis=="Uneven timing" && a.SuggestedInterval==3,"persistent variation backs off");
            Require(b.JitterMs==2 && b.Diagnosis=="High latency" && b.SuggestedInterval==1,"stable distant guest keeps normal rate");
            for(int i=108;i<116;i++){FillHistory(a,i,66,3,0);a.Assess(i);}
            Require(a.SuggestedInterval==3,"do not oscillate immediately on recovery");
            for(int i=116;i<=125;i++){FillHistory(a,i,66,3,0);a.Assess(i);}
            Require(a.SuggestedInterval==1 && a.Diagnosis=="Steady","return to normal after sustained recovery");
            ConnectionField("lastReceive").SetValue(a,125.0);a.Assess(128);
            Require(a.Diagnosis=="No reply" && b.SuggestedInterval==1,"warning before timeout, isolated from other guest");
        }
    }
    static void CheckIntermission()
    {
        Intermission.Reset();
        Intermission.Count=Intermission.Protect=true;
        Require(!Intermission.Step(1,0,true,1,0),"entering a fight must not pause");
        Require(Intermission.Step(2,2,true,1,0),"P2 paused");
        Require(Intermission.Step(3,6,true,1,0),"P3 joined the pause");
        Require(Intermission.Step(4,4,true,1,0) && !Intermission.Counting,"another menu stays open");
        Require(Intermission.Step(5,0,true,1,0) && Intermission.Remaining(5)==3,"full countdown");
        Require(Intermission.Step(7,1,true,1,0) && !Intermission.Counting,"pause during countdown");
        Require(Intermission.Step(8,0,true,1,0) && Intermission.Step(10.99f,0,true,1,0) && !Intermission.Step(11,0,true,1,0),"new countdown after last menu");
        Require(Intermission.Step(12,0,true,1,6) && Intermission.Missing==6,"two stalled links");
        Intermission.ContinueWithoutGuest();
        Require(Intermission.Step(13,0,true,1,6) && !Intermission.Step(16,0,true,1,6),"host may continue without waiting");
        Intermission.Step(17,0,true,1,0);
        Require(Intermission.Lost(2,true),"returning link rearms protection");
        Require(Intermission.Step(18,0,true,1,0) && Intermission.Missing==2,"timeout retains controller");
        Intermission.Joined(2,true,19);
        Intermission.Ready(2,65535);
        Require(Intermission.Step(20,1,true,1,0) && Intermission.Missing==2,"stale SceneReady ignored");
        Intermission.Ready(2,1);
        Require(Intermission.Step(21,1,true,1,0) && !Intermission.Counting && Intermission.Missing==0,"rejoining does not close host pause");
        Require(Intermission.Step(22,0,true,1,0) && !Intermission.Step(23,0,true,2,0),"scene change cancels stale count");
        Require(!Intermission.Lost(3,false) && !Intermission.Step(24,0,true,2,0),"leave has no hold");
        Intermission.Joined(2,true,26);
        Require(Intermission.Step(27,0,true,2,0) && Intermission.Step(44,0,true,2,0) && !Intermission.Step(47,0,true,2,0),"load deadline releases hold");
        Require(!Intermission.Step(48,0,false,2,4),"map is never held for missing packets");
        Intermission.Count=Intermission.Protect=false;Intermission.Reset();
        Require(Intermission.Step(49,1,true,3,2) && !Intermission.Step(50,0,true,3,2),"both options off");
        Intermission.Reset();
    }
    private static byte[] WithProof(byte[] packet,byte[] proof)
    {
        var reply=new byte[packet.Length+32];
        Buffer.BlockCopy(packet,0,reply,0,packet.Length);reply[Protocol.HeaderSize+4]+=32;
        Buffer.BlockCopy(proof,0,reply,packet.Length,32);return reply;
    }
    private static byte[] Message(Wire wire,MsgType type)
    {
        while(wire.Outgoing.Count!=0) {
            var p=wire.Outgoing.Dequeue();
            if(p.Length>=19 && p[16]==(byte)type)return p;
        }
        throw new Exception("missing "+type);
    }
    private static void CheckPrivacy()
    {
        const string pass="Ki rose 0123!";
        var a=new Wire();var b=new Wire();Time.realtimeSinceStartup=100;
        Session.Stop("test");
        RoomAccess.Configure(pass,true,false);
        Session.StartHostThree(a.Open,b.Open,"Host");
        a.Incoming.Enqueue(Hello(2,731));Session.PreUpdate();
        var q=Message(a,MsgType.Admission);
        Require(q.Length==40 && q[23]==1 && RoomAccess.Pending(2,100)==null && !Session.SecondConnected,"challenge before approval");
        var data=new NetWriter();data.U8(Protocol.Version);data.Bytes(q,24,16);data.U32(731);data.U8(2);data.Str("Player 2");data.Bytes(new byte[16],0,16);
        byte[] expected;
        using(var mac=new System.Security.Cryptography.HMACSHA256(System.Text.Encoding.UTF8.GetBytes(pass)))expected=mac.ComputeHash(data.ToArray());
        b.Incoming.Enqueue(Hello(3,732));Session.PreUpdate();
        Message(b,MsgType.Admission);
        b.Incoming.Enqueue(WithProof(Hello(3,732),expected));Session.PreUpdate();Message(b,MsgType.Reject);
        Require(!Session.ThirdConnected && RoomAccess.Pending(3,100)==null,"incorrect credential on P3");
        a.Incoming.Enqueue(WithProof(Hello(2,731),expected));Session.PreUpdate();
        Require(Message(a,MsgType.Admission)[23]==2 && RoomAccess.Pending(2,100)=="Player 2","verified guest awaits approval");
        a.Incoming.Enqueue(Hello(2,735,name:"Different"));Session.PreUpdate();Message(a,MsgType.Reject);
        Require(RoomAccess.Pending(2,100)=="Player 2","pending request not replaced by a second join");
        RoomAccess.Decide(2,true,100);
        a.Incoming.Enqueue(WithProof(Hello(2,731),expected));Session.PreUpdate();Session.PostUpdate();
        Require(Session.SecondConnected && HasWelcome(a,2),"approved");
        int prior=a.Releases;
        a.Incoming.Enqueue(Hello(2,755,name:"Stray"));Session.PreUpdate();
        Require(a.Releases==prior && Session.SecondConnected,"stray opener does not unbind active peer");
        RoomAccess.Configure(null,true,true);
        b.Incoming.Enqueue(Hello(3,736));Session.PreUpdate();Message(b,MsgType.Reject);
        Require(!Session.ThirdConnected && Session.SecondConnected,"locked host refuses new guest");
        typeof(Session).GetMethod("LoseConnection",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new object[]{"test"});
        var impostor=Hello(2,740);impostor[impostor.Length-1]=1;
        a.Incoming.Enqueue(impostor);Session.PreUpdate();
        Require(!Session.SecondConnected && Session.Reserved(2),"same name and address but wrong ticket");
        a.Incoming.Enqueue(Hello(2,741));Session.PreUpdate();
        Require(Session.SecondConnected,"reconnect through lock using ticket");
        RoomAccess.Configure("",true,false);Time.realtimeSinceStartup=104;
        b.Incoming.Enqueue(Hello(3,742));Session.PreUpdate();
        Require(RoomAccess.Pending(3,104)=="Player 3" && RoomAccess.Pending(3,150)==null,"approval expires");
        RoomAccess.Decide(3,false,104);
        b.Incoming.Enqueue(Hello(3,742));Session.PreUpdate();
        Require(!Session.ThirdConnected,"declined");
        Session.Stop("done");
        Require(!RoomAccess.Approval && !RoomAccess.PasswordSet && !RoomAccess.Locked,"privacy clears when leaving");
        var wire=new Wire();uint nonce=BeginClient(wire,3);var plain=Message(wire,MsgType.Hello);
        var challenge=new NetWriter();challenge.U32(nonce);challenge.U8(1);challenge.Bytes(new byte[16],0,16);
        wire.Incoming.Enqueue(Response(MsgType.Admission,challenge,generation:nonce));Session.PreUpdate();
        Require(RoomAccess.Prompt && Session.SubmitPassword(pass),"password prompt");
        Session.PostUpdate();var response=Message(wire,MsgType.Hello);
        Require(response.Length==plain.Length+32 && !System.Text.Encoding.UTF8.GetString(response).Contains(pass),"client sends binary proof only");
        Require(Session.Connection.PendingReliableCount==1 && !RoomAccess.Prompt,"retry uses sequence zero");
        wire.Incoming.Enqueue(Response(MsgType.Admission,challenge,generation:nonce));Session.PreUpdate();
        Require(!RoomAccess.Prompt,"duplicate challenge cannot erase answer");
        var waiting=new NetWriter();waiting.U32(nonce);waiting.U8(2);
        wire.Incoming.Enqueue(Response(MsgType.Admission,waiting,generation:nonce));Session.PreUpdate();
        Require(RoomAccess.Waiting,"approval wait started");
        wire.Incoming.Enqueue(Response(MsgType.Admission,challenge,generation:nonce));Session.PreUpdate();
        Require(RoomAccess.Waiting && !RoomAccess.Prompt,"delayed duplicate challenge does not interrupt approval");
        var newSalt=new byte[16];newSalt[0]=7;
        var rotated=new NetWriter();rotated.U32(nonce);rotated.U8(1);rotated.Bytes(newSalt,0,16);
        wire.Incoming.Enqueue(Response(MsgType.Admission,rotated,generation:nonce));Session.PreUpdate();
        Require(!RoomAccess.Waiting && RoomAccess.Prompt && Session.SubmitPassword(pass+"2"),"changed host password refreshes dialog");
        wire.Incoming.Enqueue(Welcome(3,nonce));Session.PreUpdate();
        Require(Session.IsClient && !RoomAccess.Challenged,"approved client admitted");
        Session.Stop("done");Time.realtimeSinceStartup=0;
    }
}
