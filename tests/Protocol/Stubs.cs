// C#; Cuphead 1.3.4 x64 production protocol correctness checks on .NET 10, without Unity/game binaries.
using System;
using System.Collections.Generic;
namespace CupheadOnline
{
    public static class Plugin { public static readonly TestLog Log=new TestLog(); }
    public sealed class TestLog
    {
        public readonly List<string> Errors=new List<string>();
        public void LogWarning(string text) { Errors.Add(text); }
        public void LogError(string text) { Errors.Add(text); }
    }
}
namespace CupheadOnline.Net
{
    public interface IDatagramTransport : IDisposable
    {
        bool HasPeer {get;}
        string PeerDescription {get;}
        int MaxDatagramSize {get;}
        void Send(byte[] data,int length);
        bool TryReceive(out byte[] data,out int length);
    }
}
