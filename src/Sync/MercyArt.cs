// C# 7.3, Cuphead.exe GOG 1.3.4 x64, BepInEx 5, Unity 2017.4.9f1.
using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using UnityEngine;

namespace CupheadOnline.Sync
{
    // Cosmetic cels only. Leave the native animation clock, game events and colliders alone.
    internal static class MercyArt
    {
        private static readonly Sprite[] idle=new Sprite[15],victory=new Sprite[4],swing=new Sprite[8],expressions=new Sprite[4],effects=new Sprite[12];
        private static readonly Dictionary<Sprite,int> sequences=new Dictionary<Sprite,int>();
        private static readonly HashSet<Sprite> decorations=new HashSet<Sprite>();
        private static bool loaded;
        // Cuphead pauses its own clocks instead of Unity timeScale. Characters and
        // combat effects must advance together, independent of the menus and link.
        internal static double PlayTime {get;private set;}
        internal static void Advance()
        {
            if(!CupheadTime.IsPaused() && !UI.LocalSettings.PartyPaused)
                PlayTime+=CupheadTime.Delta[CupheadTime.Layer.Player];
        }
        private static float resultStart=-1;
        private static int resultFrame=-1;
        private static Texture2D Open(string file,int width,int height,bool readable)
        {
            string path=Path.Combine(Path.Combine(Paths.PluginPath,"CupheadOnline3P"),file+".png");
            var texture=new Texture2D(2,2,TextureFormat.RGBA32,false);
            try {
                if(!texture.LoadImage(File.ReadAllBytes(path),!readable) || texture.width!=width || texture.height!=height)
                    throw new IOException("unexpected sheet size");
                texture.filterMode=FilterMode.Bilinear;texture.wrapMode=TextureWrapMode.Clamp;
                texture.name="Mercy_"+file;
                texture.hideFlags=HideFlags.HideAndDontSave;
                return texture;
            } catch(Exception ex) {
                UnityEngine.Object.Destroy(texture);
                Plugin.Log.LogWarning("Using the original Mercy animation for "+file+" ("+ex.Message+")");
                return null;
            }
        }
        private static Sprite Cel(Texture2D sheet,string family,int frame,int x,int top,int w,int h,float pivotX,float pivotY,float ppu)
        {
            var sprite=Sprite.Create(sheet,new Rect(x,sheet.height-top-h,w,h),new Vector2(pivotX/w,1f-pivotY/h),ppu,0,SpriteMeshType.FullRect);
            sprite.name="Rose_Mercy_"+family+"_"+(frame+1).ToString("D2");
            sprite.hideFlags=HideFlags.HideAndDontSave;
            return sprite;
        }
        internal static void Load()
        {
            if(loaded)return;
            loaded=true;
            var poses=Open("mercy-poses",1774,887,true);
            var ki=Open("mercy-ki",1774,887,false);
            if(poses!=null) {
                LoadIdle(poses);
                poses.Apply(false,true);
                for(int i=0;i<4;i++) {
                    int left=Mathf.RoundToInt(i*443.5f);
                    victory[i]=Cel(poses,"Triumph",i,left+3,424,437,462,235,193,1.4f);
                }
            }
            if(ki!=null) {
                // Fist and blade describe an arc about the player. Register the curled
                // body itself so the weapon's changing silhouette never moves the body.
                int[] left={24,476,940,1389,39,443,860,1330},top={0,2,63,50,477,479,520,454};
                int[] width={370,390,407,383,361,367,416,409},height={396,398,332,393,409,398,313,365};
                int[] px={205,630,1090,1544,219,661,1127,1569},py={263,246,228,203,626,624,673,666};
                for(int i=0;i<8;i++)swing[i]=Cel(ki,"Ki",i,left[i],top[i],width[i],height[i],
                    px[i]-left[i],py[i]-top[i]+125,2.18f);
            }
            LoadPortrait();
            LoadEffects();
        }
        // Assemble once, at load, so the existing sprite mirror only needs a frame
        // ID. The boots stay planted. The torso and folded sleeves move as one,
        // overlapping the trousers at the broadest part of the knees (row 328).
        // No scale, blending, extra renderers or changes to the player's hitbox.
        private static void LoadIdle(Texture2D poses)
        {
            const int w=300,h=418,columns=5,rows=3,hip=328;
            int[] key  ={3,3,3, 0,0,0,0,0,0, 1,1,1,1, 2,2};
            int[] drop ={5,4,3, 3,2,0,-2,-3,-4, 1,0,-1,-2, -2,-3};
            int[] dx   ={0,1,-2,-1};
            var sheet=new Texture2D(w*columns,h*rows,TextureFormat.RGBA32,false);
            sheet.name="Mercy_Fold";
            sheet.hideFlags=HideFlags.HideAndDontSave;
            sheet.filterMode=FilterMode.Bilinear;
            sheet.wrapMode=TextureWrapMode.Clamp;
            try {
                var src=poses.GetPixels32();
                var cell=new Color32[w*h];
                for(int i=0;i<idle.Length;i++) {
                    int k=key[i],left=Mathf.RoundToInt(k*443.5f)+70-dx[k];
                    for(int y=0;y<h;y++) {
                        bool legs=y>=hip;
                        int sy=legs?y:y-drop[i];
                        int offset=(h-1-y)*w;
                        if(sy<0 || y>=415) {Array.Clear(cell,offset,w);continue;}
                        Array.Copy(src,(poses.height-1-5-sy)*poses.width+(legs?70:left),cell,offset,w);
                        // The victory blade grazes the very bottom of the source row.
                        if(y>=388)for(int x=offset;x<offset+w;x++) {
                            Color32 p=cell[x];
                            if(p.r>p.g+24 && p.b>p.g+16)cell[x]=new Color32();
                        }
                    }
                    sheet.SetPixels32(i%columns*w,(rows-1-i/columns)*h,w,h,cell);
                }
                sheet.Apply(false,true);
                for(int i=0;i<idle.Length;i++)
                    idle[i]=Cel(sheet,"Fold",i,i%columns*w,i/columns*h,w,h,175,379,2.56f);
            } catch(Exception e) {
                UnityEngine.Object.Destroy(sheet);
                Plugin.Log.LogWarning("Using the original folded-arm poses: "+e.Message);
                for(int i=0;i<idle.Length;i++)
                    idle[i]=Cel(poses,"Fold",i,Mathf.RoundToInt(key[i]*443.5f)+70,5,w,h,175,379,2.56f);
            }
        }

        // One breath spans 32 film ticks. Ease through the two turnarounds and
        // blink briefly every third breath. Start level after a run or landing.
        private static readonly int[] breath={
            5,6,7,8,9,10,11,12,12,12,11,10,9,8,7,6,
            5,4,3,2,1,1,0,0,0,0,1,1,2,3,4,5
        };
        private static int idleFrame=-1;
        private static double idleStart;
        private static Sprite Standing()
        {
            if(idleFrame<0 || Time.frameCount-idleFrame>1)idleStart=PlayTime;
            idleFrame=Time.frameCount;
            int t=(int)((PlayTime-idleStart)*24.0%96.0);
            if(t>=70 && t<=73)return idle[t==70 || t==73 ? 13 : 14];
            return idle[breath[t%breath.Length]];
        }

        private static void LoadPortrait()
        {
            var sheet=Open("mercy-expressions",1254,1254,true);
            if(sheet==null)return;
            // Edge matte fits the native printed card, including the descender of
            // the 'y'. The art sits behind native slots, labels and selection rings.
            var pixels=sheet.GetPixels32();
            for(int y=0;y<1254;y++)for(int x=0;x<1254;x++) {
                int u=x%627,v=626-y%627;
                int edge=Math.Min(Math.Min(u,626-u),Math.Min(v,626-v));
                float a=Mathf.Clamp01((edge-1)/17f);
                if(v<55 && u<242)a*=Mathf.Clamp01((v-44+(u-207)*.9f)/8f);
                pixels[y*1254+x].a=(byte)(255*a);
            }
            // RGB-only PNGs load as RGB24. Move the four cels to a single read-only RGBA atlas.
            var rgba=new Texture2D(1254,1254,TextureFormat.RGBA32,false);
            rgba.name="Mercy_Expressions";rgba.wrapMode=TextureWrapMode.Clamp;rgba.filterMode=FilterMode.Bilinear;
            rgba.hideFlags=HideFlags.HideAndDontSave;rgba.SetPixels32(pixels);rgba.Apply(false,true);
            UnityEngine.Object.Destroy(sheet);
            for(int i=0;i<4;i++)expressions[i]=Cel(rgba,"Expression",i,i%2*627,i/2*627,627,627,313,313,100);
        }
        internal static Sprite Portrait(float age)
        {
            float t=age%6.8f;
            if(t<.74f || t>5.23f)return expressions[0];
            if(t<1.7f || t>=2f && t<3.05f || t>=3.17f && t<4.65f)return expressions[1];
            return t>=4.65f?expressions[3]:expressions[2];
        }
        internal static Sprite Victory(Sprite fallback)
        {
            if(victory[0]==null)return fallback;
            if(resultStart<0 || Time.frameCount>resultFrame+2)resultStart=Time.unscaledTime;
            resultFrame=Time.frameCount;
            float t=Time.unscaledTime-resultStart;
            if(t<.98f)return victory[t<.23f?0:t<.36f?1:2];
            t=(t-.98f)%4.6f;
            return victory[t<2.5f?3:t<2.61f?0:t<3.5f?1:2];
        }
        private static int Describe(Sprite art)
        {
            int sequence;
            if(sequences.TryGetValue(art,out sequence))return sequence;
            string n=art.name;
            if(n.StartsWith("Rose_cuphead_idle_",StringComparison.Ordinal))sequence=1;
            else if(n.StartsWith("Rose_ch_charm_parry_attack_",StringComparison.Ordinal) ||
                    n.StartsWith("Rose_cuphead_parry_",StringComparison.Ordinal)) {
                // Ordinary, pink contact and Whetstone have matching eight-frame tracks.
                // Replace only the render cel. A normal parry still deals no axe damage.
                int frame=n[n.Length-1]-'0';if(frame>0 && frame<9)sequence=10+frame;
            } else if(n.StartsWith("Rose_cuphead_intro_",StringComparison.Ordinal) ||
                      n.StartsWith("Rose_cuphead_plane_intro_",StringComparison.Ordinal))sequence=2;
            else if(n.StartsWith("Rose_cuphead_death_body_",StringComparison.Ordinal) ||
                      n.StartsWith("Rose_cuphead_plane_ghost_",StringComparison.Ordinal) ||
                      n.StartsWith("Rose_cuphead_ghost_",StringComparison.Ordinal))sequence=3;
            else if(n.StartsWith("Rose_cuphead_revive_",StringComparison.Ordinal) ||
                      n.StartsWith("Rose_plane_cuphead_revive_",StringComparison.Ordinal))sequence=4;
            sequences[art]=sequence;return sequence;
        }
        internal static Sprite Resolve(Sprite art,out int effect)
        {
            int sequence=Describe(art);
            effect=sequence>=2 && sequence<=4?sequence-1:0;
            if(sequence>=11 && swing[sequence-11]!=null)return swing[sequence-11];
            if(sequence!=1 || idle[0]==null)return art;
            return Standing();
        }
        internal static bool Cosmetic(Sprite sprite){return sprite!=null && decorations.Contains(sprite);}
        internal static Sprite Effect(int index){return effects[index];}
        private static void LoadEffects()
        {
            const int w=1448,h=1086;
            var sheet=Open("mercy-energy",w,h,true);if(sheet==null)return;
            // Suppress the faint halo at cell boundaries so it cannot form a square.
            var rgba=sheet.GetPixels32();
            for(int i=0;i<rgba.Length;i++){
                int alpha=rgba[i].a;
                rgba[i].a=(byte)((alpha*alpha+127)/255);
            }
            sheet.SetPixels32(rgba);sheet.Apply(false,true);
            for(int i=0;i<12;i++) {
                int left=i%4*w/4,right=(i%4+1)*w/4,top=i/4*h/3,bottom=(i/4+1)*h/3;
                effects[i]=Cel(sheet,"Energy",i,left+2,top+2,right-left-4,bottom-top-4,
                    (right-left-4)*.5f,(bottom-top-4)*.5f,(bottom-top-4)/200f);
                decorations.Add(effects[i]);
            }
        }
    }
}
