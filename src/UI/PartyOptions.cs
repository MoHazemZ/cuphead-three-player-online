// C# 7.3, Cuphead.exe GOG 1.3.4 x64, BepInEx 5, Unity 2017.4.9f1.
using BepInEx.Configuration;
using UnityEngine;

namespace CupheadOnline.UI
{
    internal static class PartyOptions
    {
        internal static ConfigEntry<bool> Stats,Links,Names,Hp,Percent,Phase,Custom,AfterGhost;
        internal static ConfigEntry<int> Scale,X,Y,Opacity,NameSize,NameAlpha,Health;
        private const string Hud="Local display";
        internal static void Bind(ConfigFile cfg)
        {
            AfterGhost=cfg.Bind(Hud,"ShowAfterGhost",true,"See living teammates at full opacity after your ghost leaves parry range.");
            Stats=cfg.Bind(Hud,"TeamResults",false,"Show personal and team statistics on the victory screen.");
            Links=cfg.Bind(Hud,"ConnectionIndicators",false,"Show measured ping, missed probes and connection warnings.");
            Names=cfg.Bind(Hud,"TeammateNames",false,"Show teammate names above characters.");
            NameSize=Range(cfg,"NameSize",16,10,32);
            NameAlpha=Range(cfg,"NameOpacity",90,5,100);
            Hp=cfg.Bind(Hud,"BossNumbers",true,"Show remaining and total effective boss HP.");
            Percent=cfg.Bind(Hud,"BossPercent",true,"Show remaining health percentage.");
            Phase=cfg.Bind(Hud,"BossPhase",true,"Show next health threshold and distance.");
            Scale=Range(cfg,"BossBarSize",100,60,180);
            X=Range(cfg,"BossBarX",50,0,100);
            Y=Range(cfg,"BossBarY",0,0,100);
            Opacity=Range(cfg,"BossBarOpacity",100,5,100);
            Custom=cfg.Bind("Lobby","CustomBossHealth",false,"Override the harder three-player boss multiplier.");
            Health=cfg.Bind("Lobby","BossHealthPercent",300,new ConfigDescription("Three-player effective health as a percent of solo.",new AcceptableValueRange<int>(200,600)));
        }
        private static ConfigEntry<int> Range(ConfigFile cfg,string key,int value,int min,int max)
        {
            return cfg.Bind(Hud,key,value,new ConfigDescription(key,new AcceptableValueRange<int>(min,max)));
        }
        internal static void Slider(string label,ConfigEntry<int> option,int min,int max,string unit,int step=1)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label,GUILayout.Width(132));
            if(GUILayout.Button("−",GUILayout.Width(30)))option.Value=Mathf.Max(min,option.Value-step);
            float raw=GUILayout.HorizontalSlider(option.Value,min,max,GUILayout.ExpandWidth(true));
            int rounded=Mathf.Clamp(Mathf.RoundToInt(raw/step)*step,min,max);
            if(rounded!=option.Value)option.Value=rounded;
            if(GUILayout.Button("+",GUILayout.Width(30)))option.Value=Mathf.Min(max,option.Value+step);
            GUILayout.Label(option.Value+unit,GUILayout.Width(56));
            GUILayout.EndHorizontal();
        }
        internal static void Draw()
        {
            GUILayout.Label("ONLINE   /   THIS SCREEN");
            AfterGhost.Value=GUILayout.Toggle(AfterGhost.Value,"Show teammates after my ghost leaves");
            Stats.Value=GUILayout.Toggle(Stats.Value,"Team statistics after winning");
            Links.Value=GUILayout.Toggle(Links.Value,"Ping, missed checks and connection warnings");
            Names.Value=GUILayout.Toggle(Names.Value,"Names above teammates");
            if(Names.Value) {
                Slider("Name size",NameSize,10,32," px");
                Slider("Name opacity",NameAlpha,5,100,"%");
            }
            GUILayout.Label("BOSS HEALTH");
            Plugin.ShowBossBar.Value=GUILayout.Toggle(Plugin.ShowBossBar.Value,"Show boss health bar");
            if(!Plugin.ShowBossBar.Value)return;
            GUILayout.BeginHorizontal();
            Hp.Value=GUILayout.Toggle(Hp.Value,"HP numbers");
            Percent.Value=GUILayout.Toggle(Percent.Value,"Percent");
            Phase.Value=GUILayout.Toggle(Phase.Value,"Next phase");
            GUILayout.EndHorizontal();
            Slider("Bar size",Scale,60,180,"%");
            Slider("Left to right",X,0,100,"%");
            Slider("Top to bottom",Y,0,100,"%");
            Slider("Bar opacity",Opacity,5,100,"%");
            if(GUILayout.Button("Reset boss bar layout")) {
                Scale.Value=Opacity.Value=100;X.Value=50;Y.Value=0;
                Hp.Value=Percent.Value=Phase.Value=true;
            }
        }
    }
}
