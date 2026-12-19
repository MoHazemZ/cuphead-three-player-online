// C# 7.3, Cuphead.exe GOG 1.3.4 x64, BepInEx 5, Unity 2017.4.9f1.
using System;
using System.Security.Cryptography;
using System.Text;

namespace CupheadOnline.Net
{
    // This is a lobby gate for trusted friends. Gameplay and session tickets
    // still travel over the underlying transport. Use it on a trusted network.
    internal static class RoomAccess
    {
        private const int TokenSize=16;
        internal const int MaxPassword=48;
        private sealed class Request
        {
            internal string Id,Name;
            internal uint Nonce;
            internal byte[] Ticket,Challenge;
            internal float Expires;
            internal int Seat,Decision;
            internal bool Verified;
        }
        private static readonly Request[] requests=new Request[4];
        private static readonly byte[][] admitted=new byte[4][];
        private static readonly float[] retryAfter=new float[4];
        private static string password="";
        private static byte[] ticket,challenge,proof;
        internal static bool Locked { get; private set; }
        internal static bool Approval { get; private set; }
        internal static bool PasswordSet {get {return password.Length!=0;}}
        internal static bool Waiting {get;private set;}
        internal static bool Prompt {get {return challenge!=null && proof==null && !Waiting;}}
        internal static bool Challenged {get {return challenge!=null || Waiting;}}
        internal static void Configure(string value,bool approval,bool locked)
        {
            if(value!=null) {
                if(value.Length>MaxPassword)throw new ArgumentException("Room password is too long");
                password=value;
            }
            Approval=approval;Locked=locked;
            Array.Clear(requests,0,requests.Length);
        }
        private static byte[] RandomToken()
        {
            var bytes=new byte[TokenSize];
            var rng=RandomNumberGenerator.Create();
            try {rng.GetBytes(bytes);} finally {
                // Unity's .NET 3.5 base class predates IDisposable.
                var disposable=rng as IDisposable;if(disposable!=null)disposable.Dispose();
            }
            return bytes;
        }
        internal static void Reset(bool keepSettings)
        {
            if(!keepSettings)Configure("",false,false);
            Array.Clear(admitted,0,admitted.Length);Array.Clear(requests,0,requests.Length);
            Array.Clear(retryAfter,0,retryAfter.Length);
            ticket=null;ClearChallenge();
        }
        internal static void ClearChallenge()
        {
            proof=null;challenge=null;Waiting=false;
        }
        internal static void WriteTicket(NetWriter w)
        {
            if(ticket==null)ticket=RandomToken();
            w.Bytes(ticket,0,ticket.Length);
            if(proof!=null)w.Bytes(proof,0,proof.Length);
        }
        private static byte[] Read(NetReader r,int count)
        {
            var bytes=new byte[count];
            for(int i=0;i<count;i++)bytes[i]=r.U8();
            return bytes;
        }
        private static byte[] Response(string secret,byte[] salt,uint nonce,int seat,string name,byte[] key)
        {
            var data=new NetWriter(128);
            data.U8(Protocol.Version);data.Bytes(salt,0,salt.Length);data.U32(nonce);data.U8((byte)seat);data.Str(name);
            data.Bytes(key,0,key.Length);
            using(var mac=new HMACSHA256(Encoding.UTF8.GetBytes(secret)))
                return mac.ComputeHash(data.Buffer,0,data.Length);
        }
        private static bool Equal(byte[] a,byte[] b)
        {
            if(a==null || b==null || a.Length!=b.Length)return false;
            int different=0;
            for(int i=0;i<a.Length;i++)different|=a[i]^b[i];
            return different==0;
        }
        internal static bool Submit(string value,uint nonce,int seat,string name)
        {
            if(!Prompt || ticket==null || String.IsNullOrEmpty(value) || value.Length>MaxPassword)return false;
            proof=Response(value,challenge,nonce,seat,name,ticket);
            return true;
        }
        internal static bool OnRequest(NetReader r,uint nonce)
        {
            if(r.Remaining<5 || r.U32()!=nonce)return false;
            byte op=r.U8();
            if(op==2 && r.Remaining==0){Waiting=true;return true;}
            if(op!=1 || r.Remaining!=TokenSize)return false;
            byte[] next=Read(r,TokenSize);
            // A delayed duplicate must not bring a password form back over
            // an approval wait. A changed host password issues a new challenge.
            if(Waiting && Equal(next,challenge))return false;
            if(!Equal(next,challenge)){Waiting=false;challenge=next;proof=null;}
            return true;
        }
        private static bool Ask(Connection link,Request q,bool pass)
        {
            var w=new NetWriter(24);w.U32(q.Nonce);w.U8((byte)(pass?1:2));
            if(pass)w.Bytes(q.Challenge,0,q.Challenge.Length);
            link.ReplyHello(MsgType.Admission,w);
            return false;
        }
        private static bool Deny(Connection link,string reason)
        {
            var w=new NetWriter(96);w.Str(reason);w.U32(link.ReceivingHelloGeneration);
            link.RejectHello(w);return false;
        }
        internal static string Pending(int native,float now)
        {
            Request q=requests[native];
            if(q==null || q.Expires<=now || !q.Verified || q.Decision!=0 || q.Seat!=Session.Number(native))return null;
            return q.Name.Length==0?"Player "+q.Seat:q.Name;
        }
        internal static void Decide(int native,bool allow,float now)
        {
            if(Pending(native,now)!=null)requests[native].Decision=allow?1:-1;
        }
        internal static void Forget(int native)
        {
            admitted[native]=null;requests[native]=null;
        }
        internal static bool Admit(Connection link,int native,string id,string name,bool reserved,NetReader r,float now)
        {
            if(r.Remaining!=TokenSize && r.Remaining!=TokenSize+32)return false;
            byte[] key=Read(r,TokenSize);
            // The ticket stays with the native controller, including a P3 promoted
            // to public P2. A matching name alone never unlocks a reserved seat.
            if(reserved)return Equal(admitted[native],key) || Deny(link,"That seat is reserved for a reconnecting player.");
            if(Locked)return Deny(link,"The host locked this room.");
            int seat=Session.Number(native);
            if(PasswordSet || Approval) {
                uint nonce=link.ReceivingHelloGeneration;
                Request q=requests[native];
                if(q==null || q.Expires<=now || q.Seat!=seat || q.Nonce!=nonce || q.Name!=name || q.Id!=id || !Equal(q.Ticket,key)) {
                    if(q!=null && q.Seat==seat && q.Expires>now && q.Verified && q.Decision>=0)
                        return Deny(link,"This seat has a pending join request.");
                    if(now<retryAfter[native])return Deny(link,"Wait a moment before trying again.");
                    q=new Request{Id=id,Name=name,Nonce=nonce,Ticket=key,Seat=seat,Expires=now+45f,
                        Challenge=PasswordSet?RandomToken():null,Verified=!PasswordSet};
                    requests[native]=q;
                    // A new attempt always needs a fresh challenge.
                    if(PasswordSet)return Ask(link,q,true);
                }
                if(q.Decision<0)return Deny(link,"The host declined the request.");
                if(!q.Verified) {
                    if(r.Remaining!=32)return Ask(link,q,true);
                    if(!Equal(Response(password,q.Challenge,nonce,seat,name,key),Read(r,32))) {
                        q.Decision=-1;retryAfter[native]=now+1.25f;
                        return Deny(link,"Incorrect room password.");
                    }
                    q.Verified=true;
                }
                if(Approval && q.Decision==0)return Ask(link,q,false);
            }
            requests[native]=null;admitted[native]=key;
            return true;
        }
    }
}
