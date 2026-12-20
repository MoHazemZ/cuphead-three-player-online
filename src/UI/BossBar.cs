// C# 7.3, Cuphead.exe GOG 1.3.4 x64, BepInEx 5, Unity 2017.4.9f1.
using CupheadOnline.Net;
using CupheadOnline.Sync;
using UnityEngine;

namespace CupheadOnline.UI
{
    // Each PC draws its own HUD. The host sends measurements only, never a rendered overlay.
    internal static class BossBar
    {
        private struct Reading
        {
            internal float maximum,fraction,next;
        }
        private static readonly NetWriter packet=new NetWriter(18);
        private static Reading received;
        private static ushort serial;
        private static uint sequence;
        private static float nextSend,lastPacket=-10f;
        private static float fill,trail,flash,hold,previous=-1f;
        private static int key=-1,shown=-1,limit=-1,percent=-1,phase=-2;
        private static string caption,details;
        private static bool lastPercent,lastPhase;
        private static float alpha;
        private static GUIStyle text;
        private static readonly Color ink=new Color(.105f,.081f,.083f,.96f),cream=new Color(1f,.91f,.69f);
        private static readonly Color gold=new Color(.98f,.74f,.16f),red=new Color(.94f,.19f,.13f),green=new Color(.25f,.8f,.42f);

        private static bool Measure(out Reading value)
        {
            value=default(Reading);
            var level=Level.Current;
            if(level==null || !level.Started || level.Ending || level.LevelType!=Level.Type.Battle ||
               !BossScaling.IsBoss(level.CurrentLevel))return false;
            var timeline=level.timeline;
            if(timeline==null || !(timeline.health>0f))return false;
            float damage=PlayerManager.DamageMultiplier;
            if(!(damage>0f))return false;
            value.maximum=timeline.health/damage;
            value.fraction=Mathf.Clamp01(1f-timeline.damage/timeline.health);
            value.next=0f;
            // Events give remaining HP fractions, sometimes in reverse order.
            if(timeline.events!=null)foreach(var marker in timeline.events)
                if(marker!=null && marker.percentage>value.next && marker.percentage<value.fraction-.00001f)
                    value.next=marker.percentage;
            return Valid(value);
        }
        private static bool Valid(Reading v)
        {
            return v.maximum>0f && v.maximum<100000000f && v.fraction>=0f && v.fraction<=1f && v.next>=0f && v.next<=v.fraction;
        }
        internal static void Send(Connection connection,ushort scene)
        {
            float now=Time.realtimeSinceStartup;
            if(now<nextSend)return;
            nextSend=now+.08f;
            Reading v;
            if(!Measure(out v))return;
            packet.Reset();packet.U16(scene);packet.U32((uint)Time.frameCount);
            packet.F32(v.maximum);packet.F32(v.fraction);packet.F32(v.next);
            connection.SendUnreliable(MsgType.BossHealth,packet);
        }
        internal static void Reset()
        {
            serial=0;sequence=0;lastPacket=-10f;key=-1;previous=-1f;
        }
        internal static void Receive(NetReader reader)
        {
            if(reader.Remaining!=18 || ClientMirror.Loading)return;
            ushort scene=reader.U16();uint stamp=reader.U32();
            if(scene==0 || scene!=ClientMirror.LoadedSerial || (scene==serial && (int)(stamp-sequence)<=0))return;
            var v=new Reading {maximum=reader.F32(),fraction=reader.F32(),next=reader.F32()};
            if(!Valid(v))return;
            serial=scene;sequence=stamp;received=v;lastPacket=Time.realtimeSinceStartup;
        }
        private static void Box(float x,float y,float w,float h,Color color)
        {
            if(w<=0)return;
            color.a*=alpha;GUI.color=color;GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);
        }
        private static void UpdateText(Reading v)
        {
            int max=Mathf.RoundToInt(v.maximum);
            int hp=Mathf.Clamp(Mathf.CeilToInt(v.fraction*v.maximum-.0001f),v.fraction>0?1:0,max);
            int pct=Mathf.Clamp(Mathf.CeilToInt(v.fraction*100f-.0001f),v.fraction>0?1:0,100);
            int left=v.next>0?Mathf.Max(1,Mathf.CeilToInt((v.fraction-v.next)*100f-.0001f)):-1;
            if(hp==shown && limit==max && pct==percent && left==phase && lastPercent==PartyOptions.Percent.Value && lastPhase==PartyOptions.Phase.Value)return;
            lastPercent=PartyOptions.Percent.Value;lastPhase=PartyOptions.Phase.Value;
            shown=hp;limit=max;percent=pct;phase=left;
            caption=hp+" / "+max+" HP";
            details=lastPercent?pct+"% LEFT":"";
            if(lastPhase && left>0)details+=(lastPercent?"   ·   ":"")+"NEXT PHASE  "+left+"%";
        }
        internal static void Draw()
        {
            if(Event.current.type!=EventType.Repaint)return;
            // The shared pause notice uses the same space. Suspend the bar on
            // every screen, including players without a local pause menu.
            if(!Plugin.ShowBossBar.Value || Overlay.Visible || LocalSettings.PartyPaused ||
                PauseManager.state==PauseManager.State.Paused || SceneLoader.CurrentlyLoading) {
                previous=-1;return;
            }
            Reading v;
            int id;
            if(Session.Role==Role.Client) {
                if(!Session.IsClient || serial!=ClientMirror.LoadedSerial || ClientMirror.Loading || Time.realtimeSinceStartup-lastPacket>.75f){previous=-1;return;}
                v=received;id=serial;
            } else {
                if(!Measure(out v)){previous=-1;return;}
                id=Level.Current.GetInstanceID();
            }
            float now=Time.unscaledTime;
            if(key!=id || previous<0) {
                key=id;fill=trail=previous=v.fraction;flash=0;hold=0;
            }
            if(v.fraction<previous-.00001f){flash=.34f;hold=now+.18f;}
            previous=v.fraction;
            float dt=Time.unscaledDeltaTime;
            fill=Mathf.Lerp(fill,v.fraction,1f-Mathf.Exp(-18f*dt));
            if(now>=hold)trail=Mathf.Lerp(trail,fill,1f-Mathf.Exp(-6f*dt));
            trail=Mathf.Clamp(trail,fill,fill+.13f);
            Color accent=fill<.5f?Color.Lerp(red,gold,fill*2):Color.Lerp(gold,green,(fill-.5f)*2);
            if(fill<.2f)accent=Color.Lerp(accent,cream,.12f*(1+Mathf.Sin(now*7f)));
            accent=Color.Lerp(accent,Color.white,flash);flash=Mathf.Max(0f,flash-3f*dt);
            UpdateText(v);
            alpha=PartyOptions.Opacity.Value/100f;
            float scale=Mathf.Clamp(Mathf.Min(Screen.height/810f,Screen.width/1440f),.8f,2.8f)*PartyOptions.Scale.Value/100f;
            scale=Mathf.Min(scale,(Screen.width-12)/412f);
            float w=Mathf.Round(408*scale),margin=Mathf.Round(10*scale);
            bool numbers=PartyOptions.Hp.Value;
            float height=(numbers || details.Length>0?51:28)*scale;
            float x=margin+Mathf.Round((Screen.width-w-2*margin)*PartyOptions.X.Value/100f);
            float y=margin+Mathf.Round((Screen.height-height-2*margin)*PartyOptions.Y.Value/100f);
            PartyHud.Reserve(new Rect(x-2,y,w+4,height+2));
            Color old=GUI.color;int depth=GUI.depth;
            GUI.depth=-5;
            Box(x-2,y+2,w+4,height,ink);
            Box(x,y,w,height,cream);
            Box(x+2,y+2,w-4,height-4,ink);
            float inner=w-14*scale,edge=x+7*scale;
            Box(edge,y+7*scale,inner,14*scale,new Color(.27f,.20f,.17f));
            Box(edge,y+7*scale,inner*trail,14*scale,red);
            Box(edge,y+7*scale,inner*fill,14*scale,accent);
            Box(edge,y+7*scale,inner*fill,3*scale,new Color(1,1,1,.24f));
            if(PartyOptions.Phase.Value && v.next>0) {
                Box(edge+inner*v.next-2*scale,y+5*scale,4*scale,18*scale,ink);
                Box(edge+inner*v.next-scale,y+5*scale,2*scale,18*scale,cream);
            }
            if(text==null)text=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold,wordWrap=false,padding=new RectOffset()};
            text.fontSize=Mathf.RoundToInt(16*scale);text.alignment=TextAnchor.MiddleLeft;
            text.normal.textColor=cream;GUI.color=new Color(1,1,1,alpha);
            var line=new Rect(edge+3,y+22*scale,inner-6,25*scale);
            if(numbers) {
                if(details.Length==0)text.alignment=TextAnchor.MiddleCenter;
                GUI.Label(line,caption,text);
            }
            if(details.Length>0) {
                text.alignment=numbers?TextAnchor.MiddleRight:TextAnchor.MiddleCenter;
                text.fontSize=Mathf.RoundToInt(14*scale);GUI.Label(line,details,text);
            }
            GUI.color=old;GUI.depth=depth;
        }
    }
}
