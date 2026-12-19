// C# 7.3, Cuphead.exe GOG 1.3.4 x64, BepInEx 5, Unity 2017.4.9f1.
using System.Text;
using CupheadOnline.Net;
using CupheadOnline.Sync;
using UnityEngine;

namespace CupheadOnline.UI
{
    internal static class LinkPanel
    {
        private static readonly string[] modes={"Room","Every frame","Every 2","Every 3","Auto"};
        private static readonly int[] samples=new int[Connection.HistorySize];
        private static bool expanded;
        internal static void Draw()
        {
            if(Session.Role==Role.None)return;
            if(GUILayout.Button((expanded?"Hide":"Show")+" 30-second connection history"+
                (Session.Role==Role.Host?" and per-player rates":"")))expanded=!expanded;
            if(!expanded)return;
            if(Session.Role==Role.Host) {
                Peer("P2",Session.GuestLink(2),Session.GuestConnected(2),Session.Number(2));
                if(Session.ThirdMode)Peer("P3",Session.GuestLink(3),Session.GuestConnected(3),Session.Number(3));
                GUILayout.Label("Room follows the shared rate. Auto slows just this player's sprite updates during sustained trouble.");
            } else Peer("Host",Session.Connection,Session.IsClient,0);
            GUILayout.Label("Left to right, in milliseconds. Red = missed check. Grey = waiting or no sample.");
        }
        private static void Peer(string title,Connection link,bool connected,int native)
        {
            string line=title+"   ·   ";
            if(connected && link!=null) {
                double now=link.Now;
                line+=(link.Diagnosis??"Measuring")+"   ·   "+Mathf.RoundToInt((float)link.LatestRttSeconds*1000)+" ms latest   ·   "+link.JitterMs+" ms variation";
                if(native>0) {
                    int interval=HostSync.Interval(native);
                    line+=interval==1?"   ·   Every frame":"   ·   1 in "+interval+" frames";
                }
                GUILayout.Label(line);
                Rect box=GUILayoutUtility.GetRect(220,800,44,44,GUILayout.ExpandWidth(true));
                if(Event.current.type==EventType.Repaint) {
                    link.History(samples,now);
                    var old=GUI.color;
                    GUI.color=new Color32(39,26,36,245);GUI.DrawTexture(box,Texture2D.whiteTexture);
                    float dx=box.width/samples.Length;
                    for(int i=0;i<samples.Length;i++) {
                        int ms=samples[i];
                        GUI.color=ms==-1?new Color32(245,87,84,255):ms<0?new Color32(140,126,139,255):
                            ms>140?new Color32(253,180,72,255):new Color32(118,224,190,255);
                        float height=ms==-1?38:ms<0?3:Mathf.Clamp(ms*.15f,5,38);
                        GUI.DrawTexture(new Rect(box.x+dx*i+1,box.yMax-3-height,dx-2,height),Texture2D.whiteTexture);
                    }
                    GUI.color=old;
                }
            } else GUILayout.Label(line+"Waiting for player");
            if(native==0)return;
            GUILayout.BeginHorizontal();
            for(int i=0;i<modes.Length;i++) {
                bool selected=HostSync.Pace[native]==i;
                if(GUILayout.Toggle(selected,modes[i],GUI.skin.button) && !selected)HostSync.Pace[native]=i;
            }
            GUILayout.EndHorizontal();
        }
        internal static void Report(StringBuilder text,Connection link)
        {
            link.History(samples,link.Now);
            text.Append("  Link: ").Append(link.Diagnosis??"Measuring").Append(", variation ").Append(link.JitterMs).AppendLine(" ms");
            text.Append("  Last 30 s, ms (oldest first, - no data, ? pending, x missed):");
            for(int i=0;i<samples.Length;i++) {
                int ms=samples[i];text.Append(' ').Append(ms==-3?"-":ms==-2?"?":ms==-1?"x":ms.ToString());
            }
            text.AppendLine();
        }
    }
}
