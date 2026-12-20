// C# 7.3; Cuphead GOG 1.3.4 x64 / Unity 2017.4.9f1 session tests, game collaborators only.
using System;
using System.Collections.Generic;
using CupheadOnline.Net;

namespace UnityEngine
{
    public static class Application {public static string version="1.3.4";public static bool runInBackground;}
    public static class Time {public static float realtimeSinceStartup,unscaledTime;}
}
namespace CupheadOnline
{
    public static class Plugin {public const string Version="0.9.1";public static readonly TestLog Log=new TestLog();}
    public sealed class TestLog
    {
        public readonly List<string> Errors=new List<string>();
        public void LogInfo(string text) { }
        public void LogDebug(string text) {Errors.Add(text);}
        public void LogWarning(string text) {Errors.Add(text);}
        public void LogError(string text) {Errors.Add(text);}
    }
}
namespace CupheadOnline.Net
{
    public interface IDatagramTransport:IDisposable
    {
        bool HasPeer {get;}string PeerDescription {get;}int MaxDatagramSize {get;}
        void Send(byte[] data,int length);bool TryReceive(out byte[] data,out int length);
    }
    public static class SteamSupport {public static void EndHosting(){}public static void RememberPartner(IDatagramTransport transport){}}
}
namespace CupheadOnline.UI
{
    public static class LocalSettings
    {
        public static void PauseMix(bool paused){AudioManager.Events.Add(paused ? "paused" : "resumed");}
        public static readonly bool[] Paused=new bool[4];
        public static void SetSlotPaused(int seat,bool paused){
            if(Paused[seat]==paused)return;Paused[seat]=paused;
            if(Session.SecondConnected && Session.Connection!=null)SendMask(Session.Connection);
            if(Session.ThirdConnected && Session.ThirdConnection!=null)SendMask(Session.ThirdConnection);
        }
        public static void EndSession(){Array.Clear(Paused,0,Paused.Length);}
        public static void SendMask(Connection connection){var w=new NetWriter();w.U8(0);connection.SendReliable(MsgType.PrivatePause,w);}
        public static void ReceiveMask(byte mask){}
        public static void ClientConnected(){}
    }
}
namespace CupheadOnline.Sync
{
    public static class HostSync
    {
        public static ushort CurrentSerial;
        public static int JoinedSecond,JoinedThird,DroppedSecond,DroppedThird;
        public static void OnClientJoined(Connection connection){JoinedSecond++;}
        public static void OnThirdClientJoined(){JoinedThird++;}
        public static void OnSecondDisconnected(){DroppedSecond++;}
        public static void OnThirdDisconnected(){DroppedThird++;}
        public static void OnSessionEnded(){}
        public static int Resends;public static void ResendScene(){Resends++;}public static void OnClientSceneReady(ushort serial){}
        public static void Tick(Connection connection){}
    }
    public static class CharacterSelection
    {
        public static readonly bool[] Rejoined=new bool[4];
        public static void ResetHost(){Array.Clear(Rejoined,0,Rejoined.Length);}
        public static void Join(int seat,bool rejoined){Rejoined[seat]=rejoined;}
        public static int Broadcasts;
        public static void Broadcast(){ Broadcasts++; }
        public static void Receive(NetReader reader){}
        public static bool Choose(int seat,int choice){return true;}
        public static void SetReady(int seat,bool ready){}
    }
    public static class SaveBackups {public static int Count;public static void BackUp(){Count++;}}
    public static class RemoteInput
    {
        public static int SecondInputs,ThirdInputs;public static uint LastSecond,LastThird;
        public static void ResetHost(){} public static void ResetSecond(){} public static void ResetThird(){}
        public static void ReleaseIfStale(double second,double third){}
        public static void OnInputMessage(NetReader reader,double now){SecondInputs++;LastSecond=reader.U32();}
        public static void OnThirdInputMessage(NetReader reader,double now){ThirdInputs++;LastThird=reader.U32();}
    }
    public static class NativeMenus {public static void Receive(NetReader reader){}}
    public static class PersonalMenus
    {
        public static void Ready(int seat,ushort serial){}
        public static void Reset(){}
        public static void ResetSeat(int seat){}
        public static int LastSender;
        public static void ReceiveAction(int seat,NetReader reader){LastSender=seat;}
        public static void ReceiveCard(NetReader reader){}
        public static void ReceiveActivity(NetReader reader){}
    }
    public static class ClientMirror
    {
        public static bool Mirroring, Loading;
        public static string LoadedScene;
        public static ushort LoadedSerial;
        public static void OnSessionEnded(){Mirroring=false;}
        public static void OnReconnected(){Mirroring=true;}
        public static void OnConnected(){Mirroring=true;}
        public static void Tick(Connection connection){}
        public static void OnMessage(MsgType type,NetReader reader){}
    }
}
