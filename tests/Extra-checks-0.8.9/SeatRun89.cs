// C# 7.3 / Cuphead.exe GOG 1.3.4 x64 / Unity 2017.4.9f1 session sources exercised on .NET 10.
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;
using System.Threading;
using System.Net;
using System.Net.Sockets;
class SeatRun
{
    delegate string Act(string op, int arg=0);
    static Act Player(string name)
    {
        var context=new AssemblyLoadContext(name,true);
        var entry=context.LoadFromAssemblyPath(Path.GetFullPath("SeatPeer.dll")).GetType("SeatPeer").GetMethod("Run");
        return (Act)Delegate.CreateDelegate(typeof(Act),entry);
    }
    static int Port()
    {
        for(int tries=0;tries<50;tries++)
        {
            using(var s=new Socket(AddressFamily.InterNetwork,SocketType.Dgram,ProtocolType.Udp))
            using(var t=new Socket(AddressFamily.InterNetwork,SocketType.Dgram,ProtocolType.Udp))
            {
                s.Bind(new IPEndPoint(IPAddress.Loopback,0));
                int p=((IPEndPoint)s.LocalEndPoint).Port;
                if(p==65535)continue;
                try {t.Bind(new IPEndPoint(IPAddress.Loopback,p+1));return p;}catch(SocketException){}
            }
        }
        throw new Exception("No available local test pair");
    }
    static Act host,second,third;
    static int checks;
    static void Require(bool value,string message)
    {
        if(!value)throw new Exception(message+" described as "+host("status")+" | "+second("status")+" | "+third("status"));
        checks++;
    }
    static void Poll(string stage,Func<bool> ready,int limit=6500)
    {
        var t=Stopwatch.StartNew();
        while(t.ElapsedMilliseconds<limit){
            host("tick");second("tick");third("tick");
            if(ready()){checks++;return;}
            Thread.Sleep(3);
        }
        Require(false,stage+" "+host("either")+" "+second("state")+" "+third("state")+" queues "+host("queues"));
    }
    static void VerifyInputs(int i)
    {
        int one=1000+i,two=2000+i;
        second("send",one);third("send",two);
        Poll("input routing",()=>host("inputs")==one+"/"+two);
    }
    static void Outage()
    {
        second("loss",15);third("loss",15);
        Poll("both reservations",()=>host("either")=="False/False/True/True",17500);
        Poll("automatic re-entry",()=>host("either")=="True/True/False/False"&&host("queues")=="0/0",13500);
        Console.WriteLine("PASS concurrent timeout and reconnect "+second("state")+" "+third("state"));
    }
    static void Main()
    {
        host=Player("host");second=Player("second");third=Player("third");
        try
        {
            int port=Port();
            host("host",port);
            second("probe",port);third("probe",port+1);
            Poll("preflight",()=>second("probe-state")!="busy" && third("probe-state")!="busy");
            Require(second("probe-state").Contains("10/10") && third("probe-state").Contains("10/10"),"UDP probe reply on both sockets");
            Require(host("either")=="False/False/False/False","probes must not claim either seat");
            host("lock",1);second("probe",port);
            Poll("locked preview",()=>second("probe-state")!="busy");
            Require(second("probe-state").Contains("No reply"),"locked room does not respond to public tests");
            host("lock",0);
            Console.WriteLine("PASS UDP preflight, both ports, no slot adoption, locked listener");
            second("second",port);third("third",port);
            Poll("initial joins",()=>host("either")=="True/True/False/False"&&host("queues")=="0/0");
            VerifyInputs(0);
            int expected=0;
            for(int step=1;step<=12;step++)
            {
                bool swapped=step%2==1;
                var removed=swapped?second:third;
                var promoted=swapped?third:second;
                int native=swapped?3:2;
                int faults=1+step%3;
                expected+=faults;
                host("kick",faults);
                Poll("promotion",()=>removed("state")=="None/Failed/0/0"&&
                    promoted("state")=="Client/Connected/2/"+native&&host("either")=="True/False/False/False");
                Require(removed("status").Contains("Removed by host"),"removed status");
                host("skip");
                removed("replacement",port);
                Poll("replacement seat",()=>removed("state")=="Client/Connected/3/"+(5-native)&&host("queues")=="0/0"&&host("either")=="True/True/False/False");
                Require(host("counts")==expected+"/"+step,"delivery fault counts");
                VerifyInputs(step);
                Console.WriteLine("PASS promotion "+step+" lost="+faults+" plus first welcome "+second("state")+" "+third("state"));
                if(step==1 || step==12){Outage();VerifyInputs(step+100);}
            }
            Console.WriteLine("PASS UDP 12 promotions, 24 lost order datagrams, 12 lost welcomes, 4 guest returns "+checks+" checks");
        }
        finally {second("stop");third("stop");host("stop");}
    }
}
