// C# 7.3, Cuphead.exe GOG 1.3.4 x64, BepInEx 5, Unity 2017.4.9f1.
using System;
using System.Diagnostics;

namespace CupheadOnline.Net
{
    // A fixed, same-size request/reply on the chosen room socket. This never
    // sends a Hello, adopts a peer, or reads the lobby name or password.
    internal static class PathProbe
    {
        private const int Size=24,Tries=10;
        private static UdpTransport transport;
        private static readonly double[] sent=new double[Tries],samples=new double[Tries];
        private static readonly Stopwatch clock=new Stopwatch();
        private static readonly byte[] query=new byte[Size];
        private static int seat,issued;
        private static double next;
        internal static bool Busy {get {return transport!=null;}}
        internal static string Result {get;private set;}
        internal static bool Request(byte[] data,int size)
        {
            return data!=null && size==Size && data.Length>=Size && data[0]==67 && data[1]==51 && data[2]==80 &&
                data[3]==81 && data[4]==Protocol.Version && data[5]==1 && data[6]<Tries && data[7]==0;
        }
        internal static void Begin(string address,int port,int slot)
        {
            if(Session.Role!=Role.None)throw new InvalidOperationException("Disconnect before testing a new room.");
            Stop();Result=null;
            transport=UdpTransport.Connect(address,port);seat=slot;issued=0;next=0;
            query[0]=67;query[1]=51;query[2]=80;query[3]=81;query[4]=Protocol.Version;query[5]=1;
            Buffer.BlockCopy(Guid.NewGuid().ToByteArray(),0,query,8,16);
            for(int i=0;i<Tries;i++)samples[i]=-1;
            Result="Testing P"+seat+" …";clock.Reset();clock.Start();
        }
        private static bool Matches(byte[] data,int size)
        {
            if(size!=Size || data[5]!=2 || data[6]>=issued)return false;
            for(int i=0;i<Size;i++)if(i!=5 && i!=6 && query[i]!=data[i])return false;
            return true;
        }
        internal static void Tick()
        {
            if(transport==null)return;
            if(Session.Role!=Role.None){Stop();Result=null;return;}
            try {
                byte[] data;int size;
                for(int k=0;k<32 && transport.TryReceive(out data,out size);k++) {
                    if(!Matches(data,size))continue;
                    int index=data[6];
                    if(samples[index]<0)samples[index]=clock.Elapsed.TotalMilliseconds-sent[index];
                }
                double now=clock.Elapsed.TotalMilliseconds;
                if(issued<Tries && now>=next) {
                    query[6]=(byte)issued;sent[issued++]=now;next=now+180;
                    transport.Send(query,Size);
                }
                if(issued<Tries || now-next<850)return;
                int replies=0;double sum=0,diff=0,last=-1;
                foreach(double ms in samples)if(ms>=0) {
                    if(last>=0)diff+=Math.Abs(last-ms);
                    sum+=ms;last=ms;replies++;
                }
                Result="P"+seat+"   "+(replies==0?"No reply. Check host, VPN, port and version.":
                    replies+"/10 replies   ·   "+Math.Round(sum/replies)+" ms average"+
                    (replies>1?"   ·   "+Math.Round(diff/(replies-1))+" ms variation":""));
                Stop();
            } catch(Exception) {Result="Test stopped. Check the address and try again.";Stop();}
        }
        internal static void Clear(){Stop();Result=null;}
        internal static void Stop()
        {
            clock.Stop();if(transport!=null)transport.Dispose();transport=null;
        }
    }
}
