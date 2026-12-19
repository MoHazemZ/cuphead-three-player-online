// C# 7.3 / Cuphead.exe GOG 1.3.4 x64 / Unity 2017.4.9f1 session sources exercised on .NET 10.
using System;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using CupheadOnline;
using CupheadOnline.Net;
using CupheadOnline.Sync;

public static class SeatPeer
{
    // Use the real UDP send, receive, endpoint and swap logic. Only bind on localhost.
    sealed class Loopback : IDatagramTransport, Session.ISeatTransport
    {
        readonly UdpTransport inner;
        public Loopback(int port,bool host)
        {
            var args=new object[] {new IPEndPoint(IPAddress.Loopback,host?port:0),
                host?null:new IPEndPoint(IPAddress.Loopback,port),host};
            inner=(UdpTransport)Activator.CreateInstance(typeof(UdpTransport), BindingFlags.Instance | BindingFlags.NonPublic,null,args,null);
        }
        public bool HasPeer=>inner.HasPeer;
        public int MaxDatagramSize=>inner.MaxDatagramSize;
        public string PeerDescription=>inner.PeerDescription;
        public string ReconnectId=>((Session.IPendingPeer)inner).ReconnectId;
        public void ReleasePendingPeer()=>((Session.IPendingPeer)inner).ReleasePendingPeer();
        public void SetSeat(int initial,int current)=>((Session.ISeatTransport)inner).SetSeat(initial,current);
        public void SwapPorts(Session.ISeatTransport other)=>((Session.ISeatTransport)inner).SwapPorts(((Loopback)other).inner);
        public bool TryReceive(out byte[] bytes,out int len)=>inner.TryReceive(out bytes,out len);
        public void Dispose()=>inner.Dispose();
        public void Send(byte[] bytes,int n)
        {
            bool promotion=false,welcome=false;
            for(int p=Protocol.HeaderSize;p<n;)
            {
                int head=(bytes[p++]&1)==1?2:0;
                p+=head;
                MsgType kind=(MsgType)bytes[p++];
                int size=bytes[p]|bytes[p+1]<<8;
                p+=2;
                if(kind==MsgType.SeatOrder && size==2 && bytes[p+1]==2)promotion=true;
                if(kind==MsgType.Welcome)welcome=true;
                p+=size;
            }
            if(promotion && toDrop>0){
                if(toDrop==1 && inner.LocalPort!=basePort && lostForPromotion!=0)throw new Exception("Retransmission did not move to the base port");
                toDrop--;lostForPromotion++;lostOrders++;return;
            }
            if(welcome && skipWelcome){skipWelcome=false;lostWelcomes++;return;}
            if(promotion && lostForPromotion>0){
                if(inner.LocalPort!=basePort)throw new Exception("Promotion sent on the old public port");
                lostForPromotion=0;
            }
            inner.Send(bytes,n);
        }
    }
    static readonly Stopwatch clock=Stopwatch.StartNew();
    static int basePort, toDrop, lostOrders, lostWelcomes,lostForPromotion;
    static bool skipWelcome;
    public static string Run(string command,int n)
    {
        UnityEngine.Time.realtimeSinceStartup=UnityEngine.Time.unscaledTime=(float)clock.Elapsed.TotalSeconds;
        switch(command)
        {
            case "probe":PathProbe.Begin("127.0.0.1",n,2);break;
            case "probe-state":return PathProbe.Busy?"busy":PathProbe.Result;
            case "lock":RoomAccess.Configure("",false,n!=0);break;
            case "host":
                basePort=n;Session.StartHostThree(()=>new Loopback(n,true),()=>new Loopback(n+1,true),"Host");break;
            case "second": Session.StartClient(()=>new Loopback(n,false),"Second",2);break;
            case "third": Session.StartClient(()=>new Loopback(n+1,false),"Third",3);break;
            case "replacement":Session.StartClient(()=>new Loopback(n+1,false),"Replacement",3);break;
            case "kick":
                toDrop=n;lostForPromotion=0;
                if(!Session.RemoveGuest(2,Session.GuestLink(2)))throw new Exception("Could not remove P2");
                break;
            case "skip":skipWelcome=true;break;
            case "tick":
                PathProbe.Tick();Session.PreUpdate();Session.PostUpdate();
                if(Plugin.Log.Errors.Count!=0)throw new Exception(String.Join(" ",Plugin.Log.Errors));
                break;
            case "loss":Connection.TestDropUntil=DateTime.UtcNow.AddSeconds(n).Ticks;break;
            case "send":
                var payload=new NetWriter();payload.U32((uint)n);
                Session.Connection.SendUnreliable(MsgType.Input,payload);
                break;
            case "inputs":return RemoteInput.LastSecond+"/"+RemoteInput.LastThird;
            case "state":return Session.Role+"/"+Session.State+"/"+Session.ClientSlot+"/"+Session.NativeSlot;
            case "either":return Session.GuestConnected(2)+"/"+Session.GuestConnected(3)+"/"+Session.Reserved(2)+"/"+Session.Reserved(3);
            case "queues":return (Session.Connection?.PendingReliableCount??0)+"/"+(Session.ThirdConnection?.PendingReliableCount??0);
            case "counts":return lostOrders+"/"+lostWelcomes;
            case "status":return Session.Status;
            case "stop":Session.Stop("done");break;
            default:throw new Exception(command);
        }
        return "";
    }
}
