// C# 7.3, Cuphead.exe GOG 1.3.4 x64, BepInEx 5, Unity 2017.4.9f1.
using System.Collections.Generic;
using UnityEngine;
using CupheadOnline.Net;
using CupheadOnline.UI;

namespace CupheadOnline.Sync
{
    internal static class MercyEffects
    {
        // Native sprites own timing and facing. One optional, collider-free child
        // per effect root lets the ordinary renderer stream carry it to both guests.
        private sealed class Phase
        {
            internal Component root;
            internal SpriteRenderer art;
            internal int kind,seen;
            internal double start;
        }
        private static readonly List<Phase> active=new List<Phase>(6);
        internal static void Begin()
        {
            if(largeCells.Count>0 && SceneLoader.CurrentlyLoading)largeCells.Clear();
            for(int i=active.Count-1;i>=0;i--) {
                var phase=active[i];
                if(phase.root==null || phase.art==null) {active.RemoveAt(i);continue;}
                if(Time.frameCount-phase.seen>1 && phase.art.enabled)phase.art.enabled=false;
            }
        }
        internal static void Frame(Component root,SpriteRenderer actor,int kind)
        {
            if(kind<=0 || kind>3 || MercyArt.Effect(0)==null || !NativeMenus.InLevel)return;
            if(kind==1 && (Level.Current==null || Level.Current.LevelType!=Level.Type.Battle))return;
            Phase phase=null;
            for(int i=0;i<active.Count;i++)if(active[i].root==root){phase=active[i];break;}
            if(phase==null) {
                var go=new GameObject("Mercy energy",typeof(SpriteRenderer));
                go.transform.SetParent(root.transform,false);
                phase=new Phase{root=root,art=go.GetComponent<SpriteRenderer>()};active.Add(phase);
            }
            if(phase.seen==Time.frameCount && phase.kind==kind)return;
            if(kind!=phase.kind || Time.frameCount-phase.seen>2) {phase.start=MercyArt.PlayTime;phase.kind=kind;}
            phase.seen=Time.frameCount;
            var art=phase.art;
            float duration=kind==1?1.75f:kind==2?.56f:.52f;
            float t=(float)(MercyArt.PlayTime-phase.start)/duration;
            if(t>=1) {art.enabled=false;return;}
            var bounds=actor.bounds;
            var parent=root.transform.lossyScale;
            if(Mathf.Abs(parent.x)<.01f || Mathf.Abs(parent.y)<.01f || bounds.size.y<4f){art.enabled=false;return;}
            int cell=kind==1?(int)(t*20)%4:Mathf.Clamp((int)(t*4),0,3);
            var sprite=MercyArt.Effect((kind-1)*4+cell);
            if(art.sprite!=sprite)art.sprite=sprite;
            art.gameObject.layer=actor.gameObject.layer;
            art.sortingLayerID=actor.sortingLayerID;
            art.sortingOrder=actor.sortingOrder+(kind==1?-1:1);
            float height=kind==1?Mathf.Clamp(bounds.size.y*1.44f,172,248):kind==2?216f:234f;
            var point=bounds.center;
            point.y=kind==1?bounds.min.y+height*.35f:point.y+(kind==2?28f*t:0);
            art.transform.position=point;
            art.transform.rotation=Quaternion.identity;
            art.transform.localScale=new Vector3(height/(200f*Mathf.Abs(parent.x)),height/(200f*Mathf.Abs(parent.y)),1);
            float fade=Mathf.Min(1,(1-t)*5f);
            if(kind==1)fade*=Mathf.Min(1,t*12f);
            art.color=new Color(1,1,1,fade*(kind==1?.87f:.98f));
            art.enabled=true;
        }

        private struct Flare {internal Rect area;internal float alpha;}
        private static readonly Flare[] flares=new Flare[120];
        private static int recorded=-1,count;
        private static Texture2D halo;
        internal static bool Pink {get {return LocalSettings.PinkShots!=null && LocalSettings.PinkShots.Value;}}
        internal static bool PinkOwner(byte owner,byte kind)
        {
            return (kind&PlayerPresentation.Projectile)!=0 && owner>0 && owner<=3 && Pink &&
                CharacterSelection.Custom((PlayerId)(owner-1));
        }
        // Some flight drawings have the same bounds as the muzzle flash or
        // explosion. Resolve the large cells by sprite name once, on either rig.
        private static readonly Dictionary<Sprite,bool> largeCells=new Dictionary<Sprite,bool>();
        private static bool LargeBullet(Sprite sprite)
        {
            bool bullet;
            if(largeCells.TryGetValue(sprite,out bullet))return bullet;
            string name=sprite.name;
            bullet=(name.StartsWith("weapon_charge_",System.StringComparison.Ordinal) && name.Contains("_loop_")) ||
                (name.StartsWith("spread_",System.StringComparison.Ordinal) && name.Contains("_idle_")) ||
                name.StartsWith("weapon_wide_bullet_",System.StringComparison.Ordinal) ||
                name.StartsWith("weapon_upshot_bullet_",System.StringComparison.Ordinal) ||
                name.StartsWith("crack_bullet_",System.StringComparison.Ordinal);
            if(largeCells.Count>=128)largeCells.Clear();
            largeCells[sprite]=bullet;
            return bullet;
        }
        // The overlay is local. Do not recolor shared materials or upload a
        // guest's preferences, and don't draw through another player's menus.
        internal static bool Collect(SpriteRenderer body,Camera view,float alpha)
        {
            if(alpha<=0 || body.sprite==null || !view.orthographic || view.orthographicSize<=0)return false;
            if(recorded!=Time.frameCount){recorded=Time.frameCount;count=0;}
            // A horizontal Peashooter is 159 x 43, including the streak. Use
            // the short axis before rotation so diagonal shots keep their glow
            // and large explosion sprites or entire supers never get a halo.
            Vector3 cell=body.sprite.bounds.size,scale=body.transform.lossyScale;
            float x=Mathf.Abs(cell.x*scale.x),y=Mathf.Abs(cell.y*scale.y);
            float size=Mathf.Min(x,y);
            // Lobber is 152x146, Spread is 182x182, a charged shot is 363x363.
            if(size<2f || ((size>175f || Mathf.Max(x,y)>248f) && !LargeBullet(body.sprite)))return false;
            var p=view.WorldToScreenPoint(body.bounds.center);
            Rect viewport=view.pixelRect;
            if(p.x<viewport.xMin || p.y<viewport.yMin || p.x>=viewport.xMax || p.y>=viewport.yMax)return false;
            float diameter=Mathf.Clamp(size*1.18f,19f,54f)*view.pixelHeight/(2*view.orthographicSize);
            if(count<flares.Length)flares[count++]=new Flare{area=new Rect(p.x-diameter*.5f,Screen.height-p.y-diameter*.5f,diameter,diameter),alpha=alpha};
            return true;
        }
        internal static void Draw()
        {
            if(!Pink || recorded!=Time.frameCount || count==0 || Event.current.type!=EventType.Repaint ||
                !NativeMenus.InLevel || CupheadTime.IsPaused() || LocalSettings.PartyPaused || Overlay.Visible || RoomPanel.Modal)return;
            if(halo==null) {
                var data=new Color32[48*48];
                for(int y=0;y<48;y++)for(int x=0;x<48;x++) {
                    float dx=Mathf.Abs(x-23.5f)/24,dy=Mathf.Abs(y-23.5f)/24,r=Mathf.Sqrt(dx*dx+dy*dy);
                    float core=Mathf.Clamp01(1f-(dx+dy+7*dx*dy)*2.2f);
                    float glow=Mathf.Clamp01(1f-r);
                    data[48*y+x]=new Color(1,.09f+.9f*core,.57f+.43f*core,Mathf.Clamp01(glow*glow*1.5f+core*.45f));
                }
                halo=new Texture2D(48,48,TextureFormat.RGBA32,false);halo.wrapMode=TextureWrapMode.Clamp;
                halo.hideFlags=HideFlags.HideAndDontSave;halo.SetPixels32(data);halo.Apply(false,true);
            }
            var c=GUI.color;int depth=GUI.depth;GUI.depth=3;
            for(int i=0;i<count;i++){GUI.color=new Color(1,1,1,flares[i].alpha);GUI.DrawTexture(flares[i].area,halo);}
            GUI.color=c;GUI.depth=depth;
        }
    }
}
