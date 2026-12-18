// C# 7.3, Cuphead.exe GOG 1.3.4 x64, BepInEx 5, Unity 2017.4.9f1.
using CupheadOnline.Net;
using CupheadOnline.UI;
using UnityEngine;

namespace CupheadOnline.Sync
{
    internal static class GhostWatch
    {
        private static readonly PlayerDeathEffect[] ghosts=new PlayerDeathEffect[3];
        private static Connection previousA,previousB;
        private static ushort serial;
        private static byte gone;
        internal static void Track(PlayerDeathEffect ghost,PlayerId id)
        {
            if(Session.Role==Role.Host && (int)id>=0 && (int)id<3)ghosts[(int)id]=ghost;
        }
        internal static void Reset()
        {
            previousA=previousB=null;serial=0;gone=0;
            for(int i=0;i<3;i++)ghosts[i]=null;
        }
        internal static void Update(Connection connection,ushort scene)
        {
            byte next=0;
            var camera=CupheadLevelCamera.Current;
            var level=Level.Current;
            if(camera!=null && level!=null && !level.Ending && !SceneLoader.CurrentlyLoading) {
                for(int i=0;i<3;i++) {
                    var ghost=ghosts[i];
                    if(ghost==null)continue;
                    var player=PlayerManager.GetPlayer((PlayerId)i);
                    if(player==null || !player.IsDead) {ghosts[i]=null;continue;}
                    // Match PlayerDeathEffect.checkOutOfFrame_cr. Never infer a KO from
                    // invisible sprites, a missing packet, low HP or elapsed seconds.
                    Vector2 point=ghost.transform.position;
                    if(point.y>camera.transform.position.y && !camera.ContainsPoint(point,new Vector2(1000f,10f)))
                        next|=(byte)(1<<i);
                }
            }
            if(next==gone && serial==scene && previousA==Session.Connection && previousB==Session.ThirdConnection)return;
            previousA=Session.Connection;previousB=Session.ThirdConnection;serial=scene;gone=next;
            var packet=new NetWriter(3);packet.U16(scene);packet.U8(gone);
            connection.SendReliable(MsgType.GhostState,packet);
        }
        internal static void Receive(NetReader r)
        {
            if(r.Remaining!=3)return;
            ushort level=r.U16();byte mask=r.U8();
            if(mask>7)return;
            serial=level;gone=mask;
        }
        internal static bool Reveal {get {return OutOfRange && PartyOptions.AfterGhost.Value;}}
        internal static bool OutOfRange
        {
            get {
                if(gone==0 || serial==0)return false;
                if(Session.IsHost)return serial==HostSync.CurrentSerial && (gone&1)!=0;
                return Session.IsClient && !ClientMirror.Loading && ClientMirror.LoadedSerial==serial &&
                    (gone & (1<<(Session.NativeSlot-1)))!=0;
            }
        }
    }
}
