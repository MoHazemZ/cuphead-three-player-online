// C# 7.3, Cuphead.exe GOG 1.3.4 x64, Unity 2017.4.9f1 audio events tested on .NET 10.
using System;
using System.Collections.Generic;
using System.Reflection;
using CupheadOnline.Net;
using CupheadOnline.Sync;

// Capture the interceptor pair installed by AudioSync. These checks exercise
// the real scene queue, encoder, connection and playback dispatcher. Native
// audio and Harmony's IL patching are covered by the separate game tests.
namespace HarmonyLib
{
    public static class AccessTools
    {
        public static MethodInfo Method(Type type, string name) { return type.GetMethod(name); }
    }
    public sealed class HarmonyMethod
    {
        public readonly MethodInfo Method;
        public HarmonyMethod(Type type, string name)
        {
            Method = type.GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic);
        }
    }
    public sealed class Harmony
    {
        private readonly Dictionary<MethodInfo, Action<object[]>> calls = new Dictionary<MethodInfo, Action<object[]>>();
        public void Patch(MethodInfo target, HarmonyMethod prefix, HarmonyMethod finalizer)
        {
            calls.Add(target, args =>
            {
                object[] enter = {target, args, false};
                try
                {
                    if ((bool)prefix.Method.Invoke(null, enter)) target.Invoke(null, args);
                }
                finally { finalizer.Method.Invoke(null, new[] {enter[2]}); }
            });
        }
        public void Call(string name, params object[] args) { calls[typeof(AudioManager).GetMethod(name)](args); }
    }
}

internal sealed class Map { internal static Map Current; }
internal static class SceneLoader { internal static bool CurrentlyLoading; }
internal static class PauseManager
{
    public enum State { Unpaused, Paused }
    public static State state;
    public static void Pause() { state = State.Paused; }
    public static void Unpause() { state = State.Unpaused; }
}

internal static class AudioManager
{
    public static readonly List<string> Events = new List<string>();
    public static void PlayBGM() { Events.Add("default"); }
    public static void StopBGM() { Events.Add("stop"); }
    public static void StartBGMAlternate(int index) { Events.Add("alternate" + index); }
    public static void SnapshotReset(string scene, float time) { Events.Add(scene); }
}

internal static partial class Program
{
    private static void CheckAudioDelivery()
    {
        var hooks = new HarmonyLib.Harmony();
        AudioSync.Install(hooks);
        Map.Current = new Map();
        HostSync.CurrentSerial = 8;
        hooks.Call("PlayBGM");
        using (var temp = new Connection(new Wire().Open()))
        {
            SceneLoader.CurrentlyLoading = true;
            AudioSync.SendMapMusic(temp);
            SceneLoader.CurrentlyLoading = false;
            HostSync.CurrentSerial++;
            AudioSync.SendMapMusic(temp);
            Require(temp.PendingReliableCount == 0, "stale or loading scene played old music");
            hooks.Call("PlayBGM");
            hooks.Call("StopBGM");
            AudioSync.SendMapMusic(temp);
            Require(temp.PendingReliableCount == 0, "stopped music replayed");
        }
        foreach (int track in new[] {-1, 0, 5})
        {
            // A host can select music before there are any guests to send to.
            if (track < 0) hooks.Call("PlayBGM");
            else hooks.Call("StartBGMAlternate", track);
            AudioManager.Events.Clear();
            var wire = new Wire();
            using (var sender = new Connection(wire.Open()))
            using (var peer = new Connection(new Wire().Open()))
            using (var receiver = new Connection(wire.Open()))
            {
                sender.MirrorWorldTo = peer;
                AudioSync.SendMapMusic(sender);
                Require(sender.PendingReliableCount == 1 && peer.PendingReliableCount == 0, "wrong music recipient");
                sender.Flush();
                while (wire.Outgoing.Count != 0) wire.Incoming.Enqueue(wire.Outgoing.Dequeue());
                ClientMirror.Loading = ClientMirror.Mirroring = true;
                ClientMirror.LoadedSerial = 0;
                receiver.OnMessage += (type, reader) =>
                {
                    Require(type == MsgType.Audio, "wrong scene cue type");
                    AudioSync.OnAudioMessage(reader, reader.Remaining);
                };
                receiver.Receive();
                hooks.Call("StopBGM");
                Require(AudioManager.Events.Count == 0, "played before load or allowed local sound during mirror");
                ClientMirror.LoadedSerial = HostSync.CurrentSerial;
                ClientMirror.LoadedScene = "scene_map_world_3";
                ClientMirror.Loading = false;
                AudioSync.FlushWaiting(ClientMirror.LoadedSerial);
                string expected = track < 0 ? "default" : "alternate" + track;
                Require(string.Join(",", AudioManager.Events) == ClientMirror.LoadedScene + "," + expected, "wrong track or mixer order");
                Require(!AudioSync.Replaying, "audio replay guard leaked");
                ClientMirror.Mirroring = false;
            }
        }
        AudioManager.Events.Clear();
        ClientMirror.Mirroring = true;
        ClientMirror.LoadedScene = "scene_level_bee";
        AudioSync.FlushWaiting(++HostSync.CurrentSerial);
        AudioSync.RestorePause(true);
        AudioSync.RestorePause(true);
        Require(PauseManager.state == PauseManager.State.Paused, "missing paused state on rejoin");
        AudioSync.RestorePause(false);
        AudioSync.RestorePause(false);
        Require(PauseManager.state == PauseManager.State.Unpaused && !AudioSync.Replaying, "audio remained paused");
        Require(string.Join(",", AudioManager.Events) == "scene_level_bee,paused,resumed", "redundant audio during pause changes");
        ClientMirror.Mirroring = false;
        ClientMirror.LoadedSerial = HostSync.CurrentSerial = 0;
        ClientMirror.LoadedScene = null;
        Map.Current = null;
        AudioManager.Events.Clear();
    }
}
