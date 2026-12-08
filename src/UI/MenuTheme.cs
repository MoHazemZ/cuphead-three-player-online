// C# 7.3; Cuphead GOG 1.3.4 x64; BepInEx 5 / Unity 2017.4.9.
using UnityEngine;

namespace CupheadOnline.UI
{
    internal static class MenuTheme
    {
        private static GUISkin skin;
        private static Texture2D Texture(Color fill,Color border)
        {
            var texture=new Texture2D(8,8,TextureFormat.RGBA32,false);
            var pixels=new Color[64];
            for(int y=0;y<8;y++)for(int x=0;x<8;x++)pixels[y*8+x]=(x==0||y==0||x==7||y==7)?border:fill;
            texture.SetPixels(pixels);texture.Apply();texture.hideFlags=HideFlags.HideAndDontSave;
            return texture;
        }
        internal static GUISkin Skin
        {
            get {
                if(skin!=null)return skin;
                skin=Object.Instantiate(GUI.skin);skin.hideFlags=HideFlags.HideAndDontSave;
                Color ink=new Color(.16f,.12f,.09f),cream=new Color(.94f,.89f,.72f);
                var paper=Texture(cream,ink);var button=Texture(new Color(.78f,.32f,.24f),ink);
                var focus=Texture(new Color(.94f,.71f,.31f),ink);var field=Texture(new Color(1,.97f,.86f),ink);
                try{skin.font=FontLoader.GetFont(FontLoader.FontType.CupheadMemphis_Medium_merged);}catch{ }
                skin.label.fontSize=17;skin.label.wordWrap=true;skin.label.normal.textColor=ink;skin.label.padding=new RectOffset(3,3,4,5);
                skin.window.normal.background=skin.window.onNormal.background=paper;
                skin.window.normal.textColor=skin.window.onNormal.textColor=ink;
                skin.window.fontSize=22;skin.window.border=new RectOffset(2,2,2,2);
                skin.window.padding=new RectOffset(14,14,40,12);
                foreach(GUIStyle style in new[]{skin.button,skin.toggle,skin.textField}) {
                    style.fontSize=16;style.wordWrap=true;style.padding=new RectOffset(10,10,8,8);
                }
                skin.button.normal.background=button;
                skin.button.hover.background=skin.button.active.background=skin.button.focused.background=focus;
                skin.button.normal.textColor=cream;
                skin.button.hover.textColor=skin.button.active.textColor=skin.button.focused.textColor=ink;
                skin.button.border=new RectOffset(2,2,2,2);
                skin.toggle.normal.textColor=skin.toggle.onNormal.textColor=ink;
                skin.toggle.padding=new RectOffset(22,6,6,6);
                skin.textField.normal.background=skin.textField.focused.background=field;
                skin.textField.normal.textColor=skin.textField.focused.textColor=ink;
                skin.textField.border=new RectOffset(2,2,2,2);
                skin.settings.cursorColor=ink;skin.settings.selectionColor=new Color(.75f,.45f,.2f,.5f);
                return skin;
            }
        }
    }
}
