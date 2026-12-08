// C# 7.3, Cuphead GOG 1.3.4 x64, BepInEx 5, Unity 2017.4.9.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using UnityEngine;
using UnityEngine.Networking;

namespace CupheadOnline.UI
{
    internal sealed class HostAddressMenu
    {
        private readonly int port;
        private readonly List<KeyValuePair<string, IPAddress>> local = new List<KeyValuePair<string, IPAddress>>();
        private int selected;
        private IPAddress publicIp;
        private bool lookingUp;
        private string message;
        private string lastCopied;
        private float copiedUntil;

        internal HostAddressMenu(int port)
        {
            this.port = port;
            try
            {
                foreach (NetworkInterface adapter in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (adapter.OperationalStatus != OperationalStatus.Up) continue;
                    foreach (UnicastIPAddressInformation entry in adapter.GetIPProperties().UnicastAddresses)
                        AddLocal(adapter.Name, entry.Address);
                }
            }
            catch (Exception) { /* Some Unity Mono builds only implement DNS enumeration. */ }
            if (local.Count == 0)
            {
                try
                {
                    foreach (IPAddress ip in Dns.GetHostAddresses(Dns.GetHostName())) AddLocal("LAN / VPN", ip);
                }
                catch (SocketException) { /* Public lookup is still available. */ }
            }
            // Let Windows choose the default route. Connecting an unsent UDP socket does not transmit a packet.
            try
            {
                using (Socket route = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    route.Connect(new IPEndPoint(IPAddress.Parse("192.0.2.1"), 9));
                    IPAddress primary = ((IPEndPoint)route.LocalEndPoint).Address;
                    AddLocal("Default network", primary);
                    for (int i = 0; i < local.Count; i++) if (local[i].Value.Equals(primary)) selected = i;
                }
            }
            catch (SocketException) { /* A LAN can have local peers without a default route. */ }
        }

        private void AddLocal(string name, IPAddress ip)
        {
            if (ip.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(ip) || ip.Equals(IPAddress.Any)) return;
            foreach (var item in local) if (item.Value.Equals(ip)) return;
            local.Add(new KeyValuePair<string, IPAddress>(name, ip));
        }

        internal string PrimaryEndpoint {get {return (publicIp!=null?publicIp.ToString():local.Count>0?local[selected].Value.ToString():"127.0.0.1")+":"+port;}}
        internal void CopyPrimary() {CopyEndpoint(PrimaryEndpoint);}

        internal void Draw()
        {
            if (local.Count > 0)
            {
                var entry = local[selected];
                GUILayout.BeginHorizontal();
                GUILayout.Label("LAN / VPN (" + entry.Key + ")");
                if (local.Count > 1 && GUILayout.Button("Next network", GUILayout.Width(105)))
                    selected = (selected + 1) % local.Count;
                GUILayout.EndHorizontal();
                DrawAddress(entry.Value);
            }
            else GUILayout.Label("No local IPv4 address found.");

            if (publicIp != null)
            {
                GUILayout.Label("Public IP");
                DrawAddress(publicIp);
                GUILayout.Label("Forward UDP " + port + (Net.Session.ThirdMode ? " and " + (port + 1) : "") + " on your router for internet play.");
            }
            else if (lookingUp) GUILayout.Label("Looking up public IP…");
            else if (GUILayout.Button("Show public IP for internet play"))
                Plugin.Instance.StartCoroutine(LookUpPublicIp());
            if (!string.IsNullOrEmpty(message)) GUILayout.Label(message);
        }

        private void DrawAddress(IPAddress ip)
        {
            string endpoint = ip + ":" + port;
            GUILayout.BeginHorizontal();
            GUILayout.Label(endpoint);
            bool copied = lastCopied == endpoint && Time.realtimeSinceStartup < copiedUntil;
            if (GUILayout.Button(copied ? "Copied!" : "Copy IP", GUILayout.Width(85)))
                CopyEndpoint(endpoint);
            GUILayout.EndHorizontal();
        }

        private void CopyEndpoint(string endpoint)
        {
            try
            {
                GUIUtility.systemCopyBuffer = endpoint;
                lastCopied = endpoint;
                copiedUntil = Time.realtimeSinceStartup + 2f;
                message = null;
            }
            catch (Exception) { message = "Clipboard unavailable. You can share the address shown above."; }
        }

        private IEnumerator LookUpPublicIp()
        {
            lookingUp = true;
            message = null;
            try
            {
                using (UnityWebRequest request = UnityWebRequest.Get("https://api.ipify.org"))
                {
                    request.timeout = 8;
                    yield return request.SendWebRequest();
                    IPAddress ip;
                    if (!request.isNetworkError && !request.isHttpError &&
                        IPAddress.TryParse(request.downloadHandler.text.Trim(), out ip) && ip.AddressFamily == AddressFamily.InterNetwork)
                        publicIp = ip;
                }
            }
            finally
            {
                lookingUp = false;
                if (publicIp == null) message = "Public IP lookup failed. Retry or use the LAN / VPN address.";
            }
        }
    }
}
