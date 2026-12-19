// C# 7.3; Cuphead 1.3.4 GOG x64; BepInEx 5 on Unity 2017.4.9.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using CupheadOnline.Net;
using CupheadOnline.Sync;
using UnityEngine;

namespace CupheadOnline.UI
{
    /// <summary>Explicit, local-only diagnostic export. No configuration or full log file is copied.</summary>
    internal static class DiagnosticsExport
    {
        private static ConfigEntry<KeyCode> exportKey;
        private static RecentLogs listener;
        private static string status;
        private static float nextExportAt;
        private static readonly string[] privateMenuKeys = { "Controls menu", "Controls menu alternate", "Display menu", "Display menu alternate" };
        private static readonly Regex userPaths = new Regex(@"(?i)(?:[a-z]:[\\/](?:users|documents and settings)[\\/]|/(?:users|home)/|\\\\)[^\r\n\""<>]*");
        private static readonly Regex ipv4 = new Regex(@"(?<![\w.])(?:\d{1,3}\.){3}\d{1,3}(?::\d{1,5})?(?![\w.])");
        private static readonly Regex ipv6 = new Regex(@"(?i)(?:\[[0-9a-f:.%]+\](?::\d{1,5})?|(?<![\w:.])[0-9a-f.]*(?::[0-9a-f.]*){2,}(?:%[\w]+)?(?![\w:.]))");
        private static readonly Regex secret = new Regex(@"(?i)\b(?:authorization|password|passwd|secret|access[_ -]?token|refresh[_ -]?token|api[_ -]?key)\s*[:=]\s*[^\r\n]*");
        private static readonly Regex urlCredentials = new Regex(@"(?i)(https?://)[^\s/@]+:[^\s/@]+@");

        internal static void Init()
        {
            if(exportKey==null)exportKey=Plugin.Instance.Config.Bind("Diagnostics","Export key",KeyCode.F9,
                "Save redacted local diagnostics. None disables the shortcut; the F8 export button still works. Avoid menu/input bindings.");
            if(listener==null)
            {
                listener=new RecentLogs();
                BepInEx.Logging.Logger.Listeners.Add(listener);
            }
        }

        internal static void Shutdown()
        {
            if(listener==null)return;
            BepInEx.Logging.Logger.Listeners.Remove(listener);
            listener.Dispose();listener=null;
        }

        // Root calls once in Update, before the optional debug-dump F9 handler.
        internal static bool Tick()
        {
            if(exportKey==null || !Application.isFocused || LocalSettings.Capturing)return false;
            KeyCode key=exportKey.Value;
            if(key==KeyCode.None || !Input.GetKeyDown(key))return false;
            if(key==KeyCode.F9 && (Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl)) &&
                (Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift)))return false;
            if(ShortcutConflict(key)) {status="Diagnostics shortcut conflicts with a menu binding. Use Export below or change Diagnostics / Export key.";return false;}
            Export();return true;
        }

        private static bool ShortcutConflict(KeyCode key)
        {
            if(key==KeyCode.Escape || key==KeyCode.F10 || key==KeyCode.F11 || (Plugin.MenuKey!=null && key==Plugin.OnlineKey))return true;
            ConfigEntry<KeyCode> binding;
            foreach(string name in privateMenuKeys)
                if(Plugin.Instance.Config.TryGetEntry<KeyCode>("Local controls",name,out binding) && binding.Value==key)return true;
            return false;
        }

        internal static void DrawControls()
        {
            string key=exportKey==null ? "F9" : exportKey.Value.ToString();
            if(GUILayout.Button("Export local diagnostics ["+key+"]"))Export();
            if(!string.IsNullOrEmpty(status))GUILayout.Label(status);
        }

        internal static string Export()
        {
            if(Time.realtimeSinceStartup<nextExportAt)return null;
            nextExportAt=Time.realtimeSinceStartup+2f;
            try
            {
                string report=BuildReport();
                string folder=Path.Combine(Path.Combine(Paths.BepInExRootPath,"CupheadOnline"),"Diagnostics");
                Directory.CreateDirectory(folder);
                string file="diagnostics-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff",CultureInfo.InvariantCulture)+".txt";
                string path=Path.Combine(folder,file);
                File.WriteAllText(path,report,new UTF8Encoding(false));
                status="Saved BepInEx/CupheadOnline/Diagnostics/"+file+" (this computer only).";
                return path;
            }
            catch(Exception ex)
            {
                // Exception messages can contain absolute user paths; keep the UI error bounded and private.
                status="Diagnostics export failed ("+ex.GetType().Name+"). Check that the BepInEx folder is writable.";
                return null;
            }
        }

        internal static string BuildReport()
        {
            Overlay.SampleRates();
            StringBuilder text=new StringBuilder(8192);
            text.AppendLine("Cuphead Online — local diagnostics");
            text.AppendLine("UTC: "+DateTime.UtcNow.ToString("o",CultureInfo.InvariantCulture));
            text.AppendLine("Mod: "+Plugin.Version+"; protocol: "+Protocol.Version);
            text.AppendLine("Game application version: "+Application.version+"; game assembly: "+typeof(Cuphead).Assembly.GetName().Version);
            text.AppendLine("Unity: "+Application.unityVersion+"; BepInEx: "+typeof(BaseUnityPlugin).Assembly.GetName().Version);
            text.AppendLine("Role: "+Session.Role+"; local seat: "+(Session.Role==Role.Host?1:Session.ClientSlot)+"; link: "+Session.State);
            text.AppendLine("Session: "+Redact(Session.Status));
            text.AppendLine("Three seats: "+Session.ThirdMode+"; reconnecting P2/host: "+(Session.Role==Role.Host?Session.Reserved(2):Session.Reconnecting)+"; reconnecting P3: "+(Session.Role==Role.Host && Session.Reserved(3)));
            text.AppendLine("Displayed scene: "+Redact(NativeMenus.DisplayScene));
            text.AppendLine("Scene loading: "+SceneLoader.CurrentlyLoading+"; mirror loading: "+ClientMirror.Loading+"; mirroring: "+ClientMirror.Mirroring);
            text.AppendLine("Hook failures: "+Plugin.HookFailures.Count);
            foreach(string hook in Plugin.HookFailures)text.AppendLine("  Failed hook: "+Redact(hook));
            int interval=Plugin.SendInterval==null?HostSync.SendInterval:Mathf.Max(1,Plugin.SendInterval.Value);
            text.AppendLine("Local host world send setting: every "+interval+" frames (nominal "+(60f/interval).ToString("0.##",CultureInfo.InvariantCulture)+" Hz at 60 FPS; not measured send Hz).");
            if(Session.Role!=Role.Host)text.AppendLine("This setting applies only when this computer hosts; remote host cadence is not reported by the protocol.");
            text.AppendLine("Local last-frame interval: "+(Time.unscaledDeltaTime*1000f).ToString("0.##",CultureInfo.InvariantCulture)+" ms.");
            if(Session.Role==Role.Host)
            {
                AppendPeer(text,"P2",Session.GuestLink(2),Session.GuestConnected(2),Overlay.RatesForSeat(2));
                if(Session.ThirdMode)AppendPeer(text,"P3",Session.GuestLink(3),Session.GuestConnected(3),Overlay.RatesForSeat(3));
            }
            else if(Session.Role==Role.Client)AppendPeer(text,"Host link for P"+Session.ClientSlot,Session.Connection,Session.State==LinkState.Connected,Overlay.RatesForSeat(Session.ClientSlot));
            else text.AppendLine("No active session.");
            text.AppendLine("Traffic counts transport datagram bytes; it does not measure ISP overhead, delivery, or another computer's counters.");
            text.AppendLine("Addresses and user paths are redacted. No configuration file or full game log is included.");
            text.AppendLine("Recent plugin log entries (bounded to 128 entries, 2048 message characters each):");
            if(listener==null)text.AppendLine("  Log listener not initialized.");
            else foreach(string line in listener.Snapshot())text.AppendLine(line);
            return text.ToString();
        }

        private static void AppendPeer(StringBuilder text,string seat,Connection connection,bool connected,Overlay.PeerRates rates)
        {
            text.AppendLine(seat+": "+(connected?"connected":"waiting/disconnected"));
            if(connection==null)return;
            text.AppendLine("  Transport: "+connection.Transport.GetType().Name+"; peer present: "+connection.Transport.HasPeer);
            text.AppendLine(string.Format(CultureInfo.InvariantCulture,"  RTT: {0:0.##} ms; latest RTT: {1:0.##} ms; reliable backlog: {2}",
                connection.RttSeconds*1000,connection.LatestRttSeconds*1000,connection.PendingReliableCount));
            if(connected)LinkPanel.Report(text,connection);
            int missed=connection.MissedPercent;
            text.AppendLine("  Recent ping checks missed: "+(missed<0?"waiting for a sample":missed+"%"));
            text.AppendLine("  Datagram bytes sent: "+connection.BytesSent+"; received: "+connection.BytesReceived);
            text.AppendLine(rates.Measured ? string.Format(CultureInfo.InvariantCulture,"  Up: {0:0.##} kbit/s; Down: {1:0.##} kbit/s",rates.UpKbps,rates.DownKbps) : "  Bandwidth: no complete sample for this connection yet.");
        }

        internal static string Redact(string value)
        {
            if(string.IsNullOrEmpty(value))return value ?? "";
            value=userPaths.Replace(value,"[user-path]");
            value=secret.Replace(value,"[secret-redacted]");
            value=urlCredentials.Replace(value,"$1[credentials]@");
            value=ipv6.Replace(value,delegate(Match match)
            {
                string candidate=match.Value;
                if(candidate.StartsWith("[",StringComparison.Ordinal))candidate=candidate.Substring(1,candidate.IndexOf(']')-1);
                IPAddress parsed;
                return IPAddress.TryParse(candidate,out parsed)?"[ip]":match.Value;
            });
            return ipv4.Replace(value,"[ip]");
        }

        private sealed class RecentLogs : ILogListener
        {
            private readonly Queue<string> entries=new Queue<string>();
            private readonly object gate=new object();
            private bool disposed;
            public void LogEvent(object sender,LogEventArgs args)
            {
                if(!ReferenceEquals(args.Source,Plugin.Log))return;
                try
                {
                    string message=Convert.ToString(args.Data,CultureInfo.InvariantCulture) ?? "";
                    // Do not retain raw addresses/paths or unbounded exception output in the ring.
                    if(message.Length>8192)message="[oversized plugin log entry omitted]";
                    message=Redact(message).Replace('\r',' ').Replace('\n',' ');
                    if(message.Length>2048)message=message.Substring(0,2047)+"…";
                    string line=DateTime.UtcNow.ToString("HH:mm:ss.fff",CultureInfo.InvariantCulture)+" ["+args.Level+"] "+message;
                    lock(gate) {if(disposed)return;while(entries.Count>=128)entries.Dequeue();entries.Enqueue(line);}
                }
                catch(Exception) { /* Diagnostics must not break the logging path. */ }
            }
            internal string[] Snapshot() {lock(gate)return entries.ToArray();}
            public void Dispose() {lock(gate){disposed=true;entries.Clear();}}
        }
    }
}
