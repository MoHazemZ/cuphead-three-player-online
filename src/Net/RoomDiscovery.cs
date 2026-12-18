// C# 7.3, Cuphead GOG 1.3.4 x64, BepInEx 5 / Unity 2017.4.9.
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace CupheadOnline.Net
{
    // Separate from gameplay. A search must never claim a slot, send a Hello, or carry a save or username.
    internal sealed class RoomDiscovery : IDisposable
    {
        internal const int Port=27959;
        internal const int Size=24;
        internal sealed class Room
        {
            internal uint Id;
            internal IPEndPoint Endpoint;
            internal int Seats;
            internal bool Three;
            internal float Seen;
            internal string Code { get {return Id.ToString("X8").Substring(0,5);} }
            internal string Network { get {return Endpoint.Address.GetAddressBytes()[0]==26?"RADMIN":"LAN";} }
        }
        internal sealed class Route
        {
            internal IPAddress Address;
            internal IPAddress Broadcast;
            internal uint Mask;
            internal bool Matches(IPAddress ip)
            {
                return Eligible(ip) && ((Number(ip)^Number(Address))&Mask)==0;
            }
        }
        private static uint Number(IPAddress ip)
        {
            byte[] b=ip.GetAddressBytes();
            return ((uint)b[0]<<24)|((uint)b[1]<<16)|((uint)b[2]<<8)|b[3];
        }
        private static bool Eligible(IPAddress ip)
        {
            if(ip.AddressFamily!=AddressFamily.InterNetwork)return false;
            var b=ip.GetAddressBytes();
            return b[0]==10 || (b[0]==172 && b[1]>=16 && b[1]<=31) || (b[0]==192 && b[1]==168) ||
                b[0]==26 || IPAddress.IsLoopback(ip);
        }
        private readonly List<Route> routes=new List<Route>();
        private void Add(IPAddress ip,IPAddress mask,bool radmin)
        {
            if(!Eligible(ip) || IPAddress.IsLoopback(ip))return;
            foreach(var route in routes)if(route.Address.Equals(ip))return;
            var bytes=ip.GetAddressBytes();
            // 26/8 is also public address space. Only use a directed broadcast on a confirmed Radmin adapter.
            if(bytes[0]==26 && !radmin)return;
            uint bits=mask==null?0:Number(mask);
            if(bits==0 || bits>=0xfffffffeu)bits=radmin?0xff000000u:0xffffff00u;
            for(int i=0;i<4;i++)bytes[i]|=(byte)(~bits>>(24-i*8));
            routes.Add(new Route{Address=ip,Mask=bits,Broadcast=new IPAddress(bytes)});
        }
        private void Enumerate()
        {
            try {
                foreach(var adapter in NetworkInterface.GetAllNetworkInterfaces()) {
                    try {
                        if(adapter.OperationalStatus!=OperationalStatus.Up)continue;
                        bool radmin=(adapter.Name+" "+adapter.Description).IndexOf("Radmin",StringComparison.OrdinalIgnoreCase)>=0;
                        foreach(var entry in adapter.GetIPProperties().UnicastAddresses) {
                            if(entry.Address.AddressFamily!=AddressFamily.InterNetwork)continue;
                            IPAddress mask=null;
                            try {mask=entry.IPv4Mask;} catch(NotImplementedException) {} catch(NotSupportedException) {}
                            Add(entry.Address,mask,radmin);
                        }
                    } catch(Exception) { /* Legacy Mono may not support a particular adapter. */ }
                }
            } catch(Exception) { /* DNS fallback for older Unity players. */ }
            if(routes.Count==0) {
                try {foreach(var ip in Dns.GetHostAddresses(Dns.GetHostName()))Add(ip,null,false);}
                catch(SocketException) {}
            }
        }
        private readonly List<Socket> sockets=new List<Socket>();
        private readonly byte[] input=new byte[512],query=new byte[Size];
        private EndPoint from=new IPEndPoint(IPAddress.Any,0);
        private readonly bool host;
        private float nextSend,budgetReset;
        private int replies;
        internal readonly List<Room> Rooms=new List<Room>();
        internal readonly uint Id;
        internal bool HasRadmin {get {foreach(var route in routes)if(route.Address.GetAddressBytes()[0]==26)return true;return false;}}
        internal string Code {get {return Id.ToString("X8").Substring(0,5);}}

        internal RoomDiscovery(bool hosting)
        {
            host=hosting;
            Id=BitConverter.ToUInt32(Guid.NewGuid().ToByteArray(),0)|1u;
            Enumerate();
            if(routes.Count==0)throw new InvalidOperationException("No LAN or Radmin adapter found");
            if(host)Open(IPAddress.Any,Port);
            else {
                MakeQuery(query);
                for(int i=routes.Count-1;i>=0;i--) {
                    try {Open(routes[i].Address,0);}
                    catch(SocketException) {routes.RemoveAt(i);}
                }
                sockets.Reverse();
                if(sockets.Count==0)throw new InvalidOperationException("No usable network adapter");
            }
        }
        private void Open(IPAddress address,int port)
        {
            var s=new Socket(AddressFamily.InterNetwork,SocketType.Dgram,ProtocolType.Udp);
            try {
                s.Blocking=false;
                if(!host)s.EnableBroadcast=true;
                s.Bind(new IPEndPoint(address,port));
                sockets.Add(s);
            } catch {s.Close();throw;}
        }
        // Fixed-size query and reply. A random per-search challenge excludes delayed responses.
        internal static void MakeQuery(byte[] data)
        {
            Array.Clear(data,0,Size);
            data[0]=67;data[1]=51;data[2]=80;data[3]=1;data[4]=Protocol.Version;
            Array.Copy(Guid.NewGuid().ToByteArray(),0,data,6,10);
        }
        internal static bool Answer(byte[] data,int length,uint id,int port,bool three,int seats)
        {
            if(length!=Size || data[0]!=67 || data[1]!=51 || data[2]!=80 || data[3]!=1 ||
                data[4]!=Protocol.Version || data[5]!=0 || port<1 || port>(three?65534:65535))return false;
            for(int i=16;i<Size;i++)if(data[i]!=0)return false;
            data[5]=1;
            for(int i=0;i<4;i++)data[16+i]=(byte)(id>>(i*8));
            data[20]=(byte)port;data[21]=(byte)(port>>8);
            data[22]=(byte)(three?3:2);data[23]=(byte)(seats&(three?3:1));
            return true;
        }
        internal static void Record(List<Room> rooms,byte[] query,byte[] data,int length,IPEndPoint source,float now)
        {
            if(length!=Size || source.Port!=Port || data[5]!=1)return;
            for(int i=0;i<16;i++)if(i!=5 && query[i]!=data[i])return;
            uint id=(uint)(data[16]|(data[17]<<8)|(data[18]<<16)|(data[19]<<24));
            int port=data[20]|(data[21]<<8);
            bool three=data[22]==3;
            if(id==0 || port==0 || (!three && data[22]!=2) || (three && port==65535) || data[23]>(three?3:1))return;
            Room room=null;
            foreach(var current in rooms)if(current.Id==id && current.Endpoint.Port==port){room=current;break;}
            if(room==null) {
                if(rooms.Count>=32)return;
                rooms.Add(room=new Room{Id=id});
            } else if(room.Network=="RADMIN" && source.Address.GetAddressBytes()[0]!=26 && now-room.Seen<2.5f)return;
            // Use the packet source only. No advertised hostname or address is accepted.
            room.Endpoint=new IPEndPoint(source.Address,port);
            room.Three=three;room.Seats=data[23];room.Seen=now;
        }
        private bool Local(IPAddress address)
        {
            foreach(var route in routes)if(route.Matches(address))return true;
            return false;
        }
        internal void Tick(float now,int port,bool three,int seats)
        {
            if(host && now>=budgetReset){budgetReset=now+1;replies=0;}
            if(!host) {
                for(int i=Rooms.Count-1;i>=0;i--)if(now-Rooms[i].Seen>4.5f)Rooms.RemoveAt(i);
                if(now>=nextSend) {
                    nextSend=now+1.5f;
                    for(int i=0;i<sockets.Count;i++) {
                        // Bind one socket per address so Windows does not choose only the default Wi-Fi route.
                        try {sockets[i].SendTo(query,new IPEndPoint(routes[i].Broadcast,Port));} catch(SocketException) {}
                        try {sockets[i].SendTo(query,new IPEndPoint(IPAddress.Broadcast,Port));} catch(SocketException) {}
                    }
                }
            }
            int budget=16;
            for(int i=0;i<sockets.Count && budget>0;i++) {
                var socket=sockets[i];
                try {
                    while(budget>0 && socket.Poll(0,SelectMode.SelectRead)) {
                        budget--;
                        int bytes=socket.ReceiveFrom(input,ref from);
                        var peer=(IPEndPoint)from;
                        if(bytes!=Size || peer.Port==0)continue;
                        if(host) {
                            if(replies>=32 || !Local(peer.Address) || !Answer(input,bytes,Id,port,three,seats))continue;
                            replies++;
                            socket.SendTo(input,0,Size,SocketFlags.None,peer);
                        } else if(routes[i].Matches(peer.Address))Record(Rooms,query,input,bytes,peer,now);
                    }
                } catch(SocketException) { /* ICMP errors, oversized datagrams or a temporarily unavailable adapter. */ }
            }
        }
        public void Dispose()
        {
            foreach(var socket in sockets)socket.Close();
            sockets.Clear();Rooms.Clear();
        }
    }
}
