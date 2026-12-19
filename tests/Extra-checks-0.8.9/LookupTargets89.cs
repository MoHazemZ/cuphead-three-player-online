// C# 7.3 / Cuphead.exe GOG 1.3.4 x64 / Unity 2017.4.9f1 / Mono.Cecil metadata audit.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Mono.Cecil;

internal static class LookupTargets89
{
    static readonly Dictionary<string,TypeDefinition> types = new Dictionary<string,TypeDefinition>();
    static int targets, failed;
    static void Add(TypeDefinition t)
    {
        if (!types.ContainsKey(t.FullName)) types.Add(t.FullName, t);
        foreach (var child in t.NestedTypes) Add(child);
    }
    static void Check(string expected, bool valid, string actual)
    {
        targets++;
        if (!valid) failed++;
        Console.WriteLine((valid?"PASS ":"FAIL ")+ expected+" -> "+actual);
    }
    static IEnumerable<TypeDefinition> Chain(string type)
    {
        TypeDefinition item;
        var seen=new HashSet<string>();
        while(type!=null && seen.Add(type) && types.TryGetValue(type,out item))
        {
            yield return item;
            type=item.BaseType==null ? null : item.BaseType.GetElementType().FullName;
        }
    }
    static void Field(string type,string name,string expected,bool requireStatic=false)
    {
        var field=Chain(type).SelectMany(t=>t.Fields).FirstOrDefault(f=>f.Name==name);
        Check(type+"."+name,field!=null && field.FieldType.FullName==expected && field.IsStatic==requireStatic,field==null?"missing":field.FullName);
    }
    static void Method(string type,string name,string parameter=null,bool declared=false)
    {
        var hits=Chain(type).Take(declared?1:int.MaxValue).SelectMany(t=>t.Methods).Where(m=>m.Name==name).ToList();
        bool good=hits.Count==1;
        if(parameter=="skipOtherPlayers") good=good && hits[0].Parameters.Any(p=>p.Name==parameter && p.ParameterType.FullName=="System.Boolean");
        if(parameter=="CupheadButton") good=good && hits[0].ReturnType.FullName=="System.Boolean" && hits[0].Parameters.Count>0 && hits[0].Parameters[0].ParameterType.FullName==parameter;
        if(name=="Awake") good=good && hits[0].Parameters.Count==0 && !hits[0].IsStatic;
        Check(type+"."+name,good,String.Join(", ",hits.Select(m=>m.FullName)));
    }
    static int Main(string[] args)
    {
        foreach(string file in Directory.GetFiles(args[0],"*.dll"))
        {
            try { var module=ModuleDefinition.ReadModule(file);foreach(var t in module.Types)Add(t); }
            catch(BadImageFormatException){}
        }
        Field("SteamManager","s_instance","SteamManager",true);
        Method("SteamManager","Awake");
        var slot=types["PlayerManager"].Fields.Single(f=>f.Name=="playerSlots");
        Field(slot.FieldType.GetElementType().FullName,"canJoin","System.Boolean");
        var prop=Chain("OnlineInterfaceSteam").SelectMany(t=>t.Properties).FirstOrDefault(p=>p.Name=="SavePath");
        Check("OnlineInterfaceSteam.SavePath",prop!=null && prop.PropertyType.FullName=="System.String" && prop.GetMethod!=null && !prop.GetMethod.IsStatic,prop==null?"missing":prop.FullName);
        foreach(string name in new[]{"IsIntroB","ScaredChalice","StartChaliceIntroHold"}) Method("LevelPlayerAnimationController",name);
        foreach(string name in new[]{"HasElementAssignmentConflicts","ShowElementAssignmentConflictWindow","OnElementAssignmentConflictReplaceConfirmed"})
            Method("Rewired.UI.ControlMapper.ControlMapper",name,"skipOtherPlayers");
        Field("MapUI","pauseUI","MapPauseUI");
        Field("LevelGUI","pause","LevelPauseGUI");
        foreach(string type in new[]{"MapUI","LevelGUI"})Field(type,"optionsPrefab","OptionsGUI");
        foreach(string type in new[]{"AbstractPauseGUI","OptionsGUI","RestartTowerConfirmGUI"})
            foreach(string name in new[]{"GetButtonDown","GetButton"})Method(type,name,"CupheadButton");
        foreach(string name in new[]{"displayNameText","subText","descriptionText"}) Field("ShopScenePlayer",name,"TMPro.TextMeshProUGUI");
        Field("ShopScenePlayer","coinImage","UnityEngine.UI.Image");
        Field("ShopScenePlayer","coinSprites","System.Collections.Generic.List`1<UnityEngine.Sprite>");
        Field("ShopScenePlayer","doubleDigitCoinPosition","UnityEngine.Transform");
        foreach(string type in new[]{"ShopScene","ShopScenePlayer","CupheadShopCamera","ControllerDisconnectedPrompt","AudioManagerComponent"})Method(type,"Awake",null,true);
        var weapons=new[]{"AbstractLevelWeapon","AbstractPlaneWeapon","AbstractPlayerSuper","AbstractPlaneSuper"};
        int concrete=0, undetected=0;
        foreach(string type in weapons)Field(type,"player",type.Contains("Plane")?"PlanePlayerController":"LevelPlayerController");
        foreach(var component in types.Values)
        {
            if (component.IsAbstract || component.IsInterface)continue;
            var bases=Chain(component.FullName).ToList();
            if(!bases.Any(b=>weapons.Contains(b.FullName)) || bases.Any(b=>b.FullName=="AbstractProjectile"))continue;
            concrete++;
            var field=bases.SelectMany(t=>t.Fields).FirstOrDefault(f=>f.Name=="player");
            if(field==null || !Chain(field.FieldType.FullName).Any(t=>t.FullName=="AbstractPlayerController"))
            {
                undetected++;
                Console.WriteLine("Unexpected player field "+component.FullName);
            }
        }
        Check("Weapon and super types",concrete>0 && undetected==0,(concrete-undetected)+"/"+concrete);
        Console.WriteLine((targets-failed)+"/"+targets+" lookup checks passed");
        return failed>0?1:0;
    }
}
