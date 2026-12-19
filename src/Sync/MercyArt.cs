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
        private static readonly Sprite[] idle=new Sprite[4],victory=new Sprite[4],swing=new Sprite[8],expressions=new Sprite[4],effects=new Sprite[12];
        private static readonly Dictionary<Sprite,int> sequences=new Dictionary<Sprite,int>();
        private static readonly HashSet<Sprite> decorations=new HashSet<Sprite>();
        private static bool loaded;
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
            var poses=Open("mercy-poses",1774,887,false);
            var ki=Open("mercy-ki",1774,887,false);
            if(poses!=null) {
                for(int i=0;i<4;i++) {
                    int left=Mathf.RoundToInt(i*443.5f);
                    // The pivot is the same boot contact throughout the breathing cycle.
                    idle[i]=Cel(poses,"Fold",i,left+70,5,300,418,175,379,2.56f);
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
            else if(n.StartsWith("Rose_ch_charm_parry_attack_",StringComparison.Ordinal)) {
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
            float beat=Time.time%4f;
            int frame=beat<.36f?0:beat<.73f?1:beat<1.04f?3:beat<1.42f?0:beat<1.76f?1:beat<1.9f?2:
                beat<2.19f?3:beat<2.62f?0:beat<3.01f?1:beat<3.38f?3:beat<3.72f?0:1;
            return idle[frame];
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
