// C# 7.3, Cuphead GOG 1.3.4 x64 / Unity 2017.4.9, host-authoritative character reservations.
using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using UnityEngine;
using UnityEngine.SceneManagement;
using HarmonyLib;
using CupheadOnline.Net;

namespace CupheadOnline.Sync
{
    public static class CharacterSelection
    {
        private static readonly int[] choices = { 0, 1, 2 };
        private static readonly string[] names = { "Cuphead", "Mugman", "Rose" };
        public static bool InLevel { get { return SceneManager.GetActiveScene().name.StartsWith("scene_level_",StringComparison.Ordinal); } }
        public static bool CanChoose { get { return !InLevel && !SceneLoader.CurrentlyLoading && SceneManager.GetActiveScene().name!="scene_load_helper"; } }
        private static int activeMask=1;
        private static bool Active(int seat) { return Session.Role==Role.Client ? (activeMask & (1<<(seat-1)))!=0 : seat==1 || seat==2 && Session.SecondConnected || seat==3 && Session.ThirdConnected; }
        public static int Choice(int seat) { return choices[seat-1]; }
        public static bool Custom(PlayerId id)
        {
            return Session.Role==Role.None ? id==PlayerId.PlayerOne && CustomP1Selector.Selected : (int)id>=0 && (int)id<3 && Choice((int)id+1)==2;
        }
        public static void ResetHost()
        {
            choices[0]=CustomP1Selector.Selected?2:PlayerManager.player1IsMugman?1:0;
            choices[1]=(choices[0]+1)%3;choices[2]=(choices[0]+2)%3;
        }
        public static void Join(int seat, bool rejoined = false)
        {
            if(rejoined && Choice(seat)>=0) {
                bool available=true;
                for(int s=1;s<=3;s++)if(s!=seat && Active(s) && Choice(s)==Choice(seat))available=false;
                if(available){Broadcast();return;}
            }
            for(int c=0;c<3;c++) {
                bool free=true;
                for(int s=1;s<=3;s++) if(s!=seat && Active(s) && Choice(s)==c)free=false;
                if(free){choices[seat-1]=c;break;}
            }
            Broadcast();
        }
        public static bool Choose(int seat,int character)
        {
            if(Session.Role!=Role.Host || seat<1 || seat>3 || character< -1 || character>2 || !Active(seat) || !CanChoose)return false;
            if(character>=0)for(int s=1;s<=3;s++)if(s!=seat && Active(s) && Choice(s)==character)return false;
            choices[seat-1]=character;
            if(seat==1 && character>=0)CustomP1Selector.SetOnlineChoice(character);
            MapPlayerController map=null;
            if(Map.Current!=null && Map.Current.players!=null && seat<=Map.Current.players.Length)map=Map.Current.players[seat-1];
            if(map!=null && map.animationController!=null)map.animationController.Init(MapPlayerPose.Default);
            Broadcast();return true;
        }
        public static void Broadcast()
        {
            if(Session.Role!=Role.Host)return;
            var w=new NetWriter();for(int i=0;i<3;i++)w.U8((byte)choices[i]);
            w.U8((byte)(1|(Session.SecondConnected?2:0)|(Session.ThirdConnected?4:0)));
            if(Session.SecondConnected)Session.Connection.SendReliable(MsgType.Characters,w);
            if(Session.ThirdConnected)Session.ThirdConnection.SendReliable(MsgType.Characters,w);
        }
        public static void Receive(NetReader r)
        {
            if(r.Remaining!=4)return;
            int a=(sbyte)r.U8(),b=(sbyte)r.U8(),c=(sbyte)r.U8(),mask=r.U8();
            if(a< -1||b< -1||c< -1||a>2||b>2||c>2)return;
            choices[0]=a;choices[1]=b;choices[2]=c;activeMask=mask;
        }
        public static void Draw()
        {
            if(Session.Role==Role.None)return;
            GUILayout.Label("CHARACTERS");
            int seat=Session.Role==Role.Host?1:Session.ClientSlot;
            GUILayout.BeginHorizontal();
            for(int c=0;c<3;c++) {
                int owner=0;
                for(int s=1;s<=3;s++)if(Active(s)&&Choice(s)==c)owner=s;
                bool enabled=GUI.enabled;
            GUI.enabled=enabled && CanChoose && (owner==0||owner==seat) && (Session.Role==Role.Host||Session.State==LinkState.Connected);
                if(GUILayout.Button(names[c]+(owner==0?"":owner==seat?" (you)":" (P"+owner+" · taken)"))) {
                    if(Session.Role==Role.Host)Choose(seat,c);
                    else {var w=new NetWriter();w.U8((byte)c);Session.Connection.SendReliable(MsgType.CharacterRequest,w);}
                }
                GUI.enabled=enabled;
            }
            GUILayout.EndHorizontal();
            bool previous=GUI.enabled; GUI.enabled=previous && CanChoose && Choice(seat)>=0 && (Session.Role==Role.Host || Session.State==LinkState.Connected);
            if(GUILayout.Button("Release my character")) {
                if(Session.Role==Role.Host)Choose(seat,-1);
                else {var w=new NetWriter();w.U8(255);Session.Connection.SendReliable(MsgType.CharacterRequest,w);}
            }
            GUI.enabled=previous;
            if(!CanChoose)GUILayout.Label("Choose characters on the map or before entering the game.");
            else if(!AllSelected())GUILayout.Label("Everyone needs a character before entering a level.");
        }
        private static bool AllSelected()
        {
            for(int seat=1;seat<=3;seat++)if(Active(seat)&&Choice(seat)<0)return false;
            return true;
        }
        [HarmonyPatch]
        private static class RequirePicks
        {
            private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
            {
                foreach(var method in typeof(SceneLoader).GetMethods(System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Static))
                    if(method.Name=="LoadLevel")yield return method;
            }
            private static bool Prefix()
            {
                if(Session.Role!=Role.Host||AllSelected())return true;
                UI.Overlay.Visible=true;return false;
            }
        }
        private static bool IntroIdentity(LevelPlayerAnimationController controller)
        {
            if(Session.Role==Role.None || controller.player==null || (int)controller.player.id<0 || (int)controller.player.id>=3)return PlayerManager.player1IsMugman;
            bool mugman=Choice((int)controller.player.id+1)==1;
            return controller.player.id==PlayerId.PlayerTwo?!mugman:mugman;
        }
        [HarmonyPatch]
        private static class DlcIdentity
        {
            private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
            {
                foreach(string name in new[]{"IsIntroB","ScaredChalice","StartChaliceIntroHold"})
                    yield return AccessTools.Method(typeof(LevelPlayerAnimationController),name);
            }
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var field=AccessTools.Field(typeof(PlayerManager),"player1IsMugman");
                foreach(var code in instructions) {
                    if(code.opcode==OpCodes.Ldsfld && Equals(code.operand,field)) {
                        var argument=new CodeInstruction(OpCodes.Ldarg_0);argument.labels.AddRange(code.labels);
                        argument.blocks.AddRange(code.blocks);yield return argument;
                        yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(CharacterSelection),"IntroIdentity"));
                    } else yield return code;
                }
            }
        }
        [HarmonyPatch(typeof(Cuphead8Mod),"UsesCupheadSprites")]
        private static class Identity
        {
            private static bool Prefix(PlayerId id,ref bool __result)
            {
                if(Session.Role==Role.None||(int)id<0||(int)id>=3)return true;
                __result=Choice((int)id+1)!=1;return false;
            }
        }
    }
}
