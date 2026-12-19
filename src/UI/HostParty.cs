// C# 7.3, Cuphead.exe GOG 1.3.4 x64, BepInEx 5, Unity 2017.4.9f1.
using CupheadOnline.Net;
using UnityEngine;
using UnityEngine.UI;

namespace CupheadOnline.UI
{
    internal static class HostParty
    {
        private static Text[] rows;
        private static string[] original;
        private static bool[] visible,localized,fit;
        private static int page,choice,overlayChoice;
        private static Connection selected,overlaySelected;
        private static string Name(int seat)
        {
            string name=(Session.GuestName(seat)??"").Replace("<","").Replace(">","").Replace("\n"," ").Replace("\r"," ").Trim();
            return "P"+seat+(name.Length==0?"":"   "+(name.Length<=14?name:name.Substring(0,char.IsHighSurrogate(name[12])?12:13)+"…"));
        }
        internal static void Draw()
        {
            if(!Session.IsHost)return;
            GUILayout.BeginHorizontal();
            if(overlaySelected!=null && (Session.GuestLink(overlayChoice)!=overlaySelected || !Session.GuestConnected(overlayChoice)))overlaySelected=null;
            if(overlaySelected!=null) {
                if(GUILayout.Button("Cancel"))overlaySelected=null;
                else if(GUILayout.Button("Confirm remove "+Name(overlayChoice))) {
                    Session.RemoveGuest(overlayChoice,overlaySelected);overlaySelected=null;
                }
            } else for(int seat=2;seat<=3;seat++)
                if(Session.GuestConnected(seat) && GUILayout.Button("Remove "+Name(seat))) {
                    overlayChoice=seat;overlaySelected=Session.GuestLink(seat);
                }
            GUILayout.EndHorizontal();
        }
        internal static void Begin(Text[] entries)
        {
            if(Session.Role!=Role.Host || entries.Length<5)return;
            rows=entries;
            int count=rows.Length;
            original=new string[count];visible=new bool[count];localized=new bool[count];fit=new bool[count];
            for(int i=0;i<count;i++) {
                original[i]=rows[i].text; visible[i]=rows[i].gameObject.activeSelf; fit[i]=rows[i].resizeTextForBestFit;
                var localizer=rows[i].GetComponent<LocalizationHelper>();
                localized[i]=localizer!=null && localizer.enabled;
            }
            Show(0);
        }
        private static void Row(int i,string text)
        {
            var localizer=rows[i].GetComponent<LocalizationHelper>();
            if(localizer!=null)localizer.enabled=false;
            rows[i].resizeTextForBestFit=true;rows[i].text=text;rows[i].gameObject.SetActive(true);
        }
        private static void Restore()
        {
            if(rows==null)return;
            for(int i=0;i<rows.Length;i++)if(rows[i]!=null) {
                rows[i].text=original[i];rows[i].resizeTextForBestFit=fit[i];
                var loc=rows[i].GetComponent<LocalizationHelper>();
                if(loc!=null)loc.enabled=localized[i];
                rows[i].gameObject.SetActive(visible[i]);
            }
        }
        internal static void End()
        {
            Restore();rows=null;page=0;selected=null;overlaySelected=null;
        }
        private static void Show(int value)
        {
            page=value;
            if(page==0) {
                Restore();
                Row(4,"MANAGE PLAYERS");
                rows[4].gameObject.SetActive(Session.GuestConnected(2)||Session.GuestConnected(3));
            } else {
                foreach(var row in rows)row.gameObject.SetActive(false);
                Row(0,page==1?"BACK":"CANCEL");
                if(page==1) {
                    for(int seat=2;seat<=3;seat++)if(Session.GuestConnected(seat))Row(seat+1,"REMOVE "+Name(seat));
                } else Row(4,"REMOVE "+Name(choice)+"?");
            }
        }
        internal static bool Back()
        {
            if(page==0)return false;
            Show(page-1);selected=null;return true;
        }
        internal static bool Select(int index)
        {
            if(rows==null || Session.Role!=Role.Host)return false;
            if(page==0 && index!=4)return false;
            if(page==0)Show(1);
            else if(index==0)Back();
            else if(page==1 && (index==3 || index==4) && Session.GuestConnected(index-1)) {
                choice=index-1;selected=Session.GuestLink(choice);Show(2);
            } else {
                if(page==2 && index==4)Session.RemoveGuest(choice,selected);
                selected=null;Show(0);
            }
            return true;
        }
    }
}
