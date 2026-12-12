// C# 7.3; Cuphead GOG 1.3.4 x64, BepInEx 5 / Unity 2017.4.9f1.
using System;
using System.Reflection;
using System.IO;
using System.Collections.Generic;
using BepInEx;
using CupheadOnline.Net;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace CupheadOnline.Sync
{
    // Dress the native equipment flow; native inventory, unlock checks and input remain authoritative.
    internal static class RoseEquipmentCard
    {
        internal static Sprite FrontArtwork {get;private set;}
        internal static void Load()
        {
            if(FrontArtwork!=null && FrontArtwork.texture!=null)return;
            string path=Path.Combine(Path.Combine(Paths.PluginPath,"CupheadOnline3P"),"rose-equipment-front.png");
            if(!File.Exists(path)){Plugin.Log.LogWarning("Rose equipment artwork is missing: "+path);return;}
            Texture2D texture=null;
            try {
                texture=new Texture2D(2,2,TextureFormat.RGBA32,false);texture.name="RoseEquipmentFront";
                if(!texture.LoadImage(File.ReadAllBytes(path)))throw new IOException("PNG could not be decoded");
                FrontArtwork=Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
                FrontArtwork.name="RoseEquipmentFront";
                texture.hideFlags=HideFlags.HideAndDontSave;
                FrontArtwork.hideFlags=HideFlags.HideAndDontSave;
            } catch(Exception error) {
                if(texture!=null)UnityEngine.Object.Destroy(texture);
                Plugin.Log.LogWarning("Could not load Rose equipment artwork: "+error.Message);
            }
        }
        private static readonly MethodInfo owner_getter=AccessTools.PropertyGetter(typeof(AbstractMapEquipUICardSide),"playerID");
        private static readonly FieldInfo front_index=AccessTools.Field(typeof(MapEquipUICardFront),"index");
        private static readonly FieldInfo back_index=AccessTools.Field(typeof(MapEquipUICardBackSelect),"index");
        private static readonly FieldInfo back_slot=AccessTools.Field(typeof(MapEquipUICardBackSelect),"slot");
        private static readonly FieldInfo back_title=AccessTools.Field(typeof(MapEquipUICardBackSelect),"titleText");
        private static readonly FieldInfo back_description=AccessTools.Field(typeof(MapEquipUICardBackSelect),"descriptionText");
        internal static readonly FieldInfo back_header=AccessTools.Field(typeof(MapEquipUICardBackSelect),"headerText");
        private static readonly Weapon[] weapons=(Weapon[])AccessTools.Field(typeof(MapEquipUICardBackSelect),"WEAPONS").GetValue(null);
        private static readonly Super[] supers=(Super[])AccessTools.Field(typeof(MapEquipUICardBackSelect),"SUPERS").GetValue(null);
        private static readonly Super[] chalice_supers=(Super[])AccessTools.Field(typeof(MapEquipUICardBackSelect),"CHALICESUPERS").GetValue(null);
        private static readonly Charm[] charms=(Charm[])AccessTools.Field(typeof(MapEquipUICardBackSelect),"CHARMS").GetValue(null);
        internal static PlayerId Owner(AbstractMapEquipUICardSide side) {return (PlayerId)owner_getter.Invoke(side,null);}
        internal static bool Themed(AbstractMapEquipUICardSide side) {return Session.Role!=Role.Client && CharacterSelection.Custom(Owner(side));}
        internal static string Name(Weapon power)
        {
            switch(power) {
                case Weapon.level_weapon_peashot:return "Rose Shot";
                case Weapon.level_weapon_spreadshot:return "Divine Scatter";
                case Weapon.level_weapon_homing:return "Rose Pursuit";
                case Weapon.level_weapon_bouncer:return "Dark Mortar";
                case Weapon.level_weapon_charge:return "Black Burst";
                case Weapon.level_weapon_boomerang:return "Time Sickle";
                case Weapon.level_weapon_crackshot:return "Rift Shot";
                case Weapon.level_weapon_wide_shot:return "Divine Fan";
                case Weapon.level_weapon_upshot:return "Ascending Rose";
                default:return WeaponProperties.GetDisplayName(power);
            }
        }
        internal static string Name(Super power)
        {
            switch(power) {
                case Super.level_super_chalice_vert_beam:return "Divine Ascent";
                case Super.level_super_chalice_shield:return "Divine Shield";
                case Super.level_super_chalice_iii:return "Rose Legion";
                case Super.level_super_beam:return "Divine Beam";
                case Super.level_super_invincible:return "Divine Barrier";
                case Super.level_super_ghost:return "Phantom Reaper";
                default:return WeaponProperties.GetDisplayName(power);
            }
        }
        internal static string Name(Charm power)
        {
            switch(power) {
                case Charm.charm_health_up_1:return "Vital Aura";
                case Charm.charm_super_builder:return "Ki Focus";
                case Charm.charm_smoke_dash:return "Shadow Step";
                case Charm.charm_parry_plus:return "Divine Reflex";
                case Charm.charm_health_up_2:return "Immortal Aura";
                case Charm.charm_parry_attack:return "Rose Scythe";
                case Charm.charm_chalice:return "Astral Cookie";
                case Charm.charm_curse:return "Forbidden Power";
                case Charm.charm_healer:return "Soul Ring";
                default:return WeaponProperties.GetDisplayName(power);
            }
        }
        [HarmonyPatch(typeof(Cuphead8Mod),"GetPlayerName")]
        private static class CharacterLabel
        {
            private static bool Prefix(PlayerId id,ref string __result)
            {
                if((int)id<0 || (int)id>=3 || !CharacterSelection.Custom(id))return true;
                __result="Rose";return false;
            }
        }
        [HarmonyPatch(typeof(MapEquipUICardFront),"Init")]
        private static class FrontInit
        {
            private static void Postfix(MapEquipUICardFront __instance) {Ensure(__instance);}
        }
        [HarmonyPatch(typeof(AbstractMapEquipUICardSide),"Init")]
        private static class BackInit
        {
            private static void Postfix(AbstractMapEquipUICardSide __instance) {if(__instance is MapEquipUICardBackSelect)Ensure(__instance);}
        }
        private static void Ensure(AbstractMapEquipUICardSide side)
        {
            if(Session.Role==Role.Client || (int)Owner(side)<0 || (int)Owner(side)>=3)return;
            var decoration=side.GetComponent<RoseCardDecoration>();
            if(decoration==null)decoration=side.gameObject.AddComponent<RoseCardDecoration>();
            decoration.Initialize(side);
        }
        [HarmonyPatch(typeof(MapEquipUICardFront),"ChangeSelection")]
        private static class FrontText
        {
            private static void Postfix(MapEquipUICardFront __instance)
            {
                if(!Themed(__instance))return;
                var loadout=PlayerData.Data.Loadouts.GetPlayerLoadout(Owner(__instance));
                int index=(int)front_index.GetValue(__instance);
                string text=index==0 && loadout.primaryWeapon!=Weapon.None?Name(loadout.primaryWeapon):
                    index==1 && loadout.secondaryWeapon!=Weapon.None?Name(loadout.secondaryWeapon):
                    index==2 && loadout.super!=Super.None?Name(loadout.super):
                    index==3 && loadout.charm!=Charm.None?Name(loadout.charm):null;
                if(text!=null)__instance.title.text=text;
            }
        }
        [HarmonyPatch(typeof(MapEquipUICardBackSelect),"UpdateText")]
        private static class BackText
        {
            private static void Postfix(MapEquipUICardBackSelect __instance)
            {
                if(!Themed(__instance))return;
                int index=(int)back_index.GetValue(__instance);if(index<0)return;
                var slot=(MapEquipUICard.Slot)back_slot.GetValue(__instance);PlayerId owner=Owner(__instance);
                string name=null,original=null;
                if((slot==MapEquipUICard.Slot.SHOT_A || slot==MapEquipUICard.Slot.SHOT_B) && index<weapons.Length && PlayerData.Data.IsUnlocked(owner,weapons[index])) {name=Name(weapons[index]);original=WeaponProperties.GetDisplayName(weapons[index]);}
                else if(slot==MapEquipUICard.Slot.SUPER && index<supers.Length && PlayerData.Data.IsUnlocked(owner,supers[index])) {name=Name(PlayerData.Data.Loadouts.GetPlayerLoadout(owner).charm==Charm.charm_chalice?chalice_supers[index]:supers[index]);original=WeaponProperties.GetDisplayName(supers[index]);}
                else if(slot==MapEquipUICard.Slot.CHARM && index<charms.Length && PlayerData.Data.IsUnlocked(owner,charms[index])) {name=Name(charms[index]);original=((Text)back_title.GetValue(__instance)).text;}
                var header=back_header.GetValue(__instance) as LocalizationHelper;
                if(header!=null && header.textComponent!=null)header.textComponent.text=slot==MapEquipUICard.Slot.SUPER?"ROSE / SUPER":slot==MapEquipUICard.Slot.CHARM?"ROSE / AURA":slot==MapEquipUICard.Slot.SHOT_A?"ROSE / SHOT A":"ROSE / SHOT B";
                if(name==null)return; // Preserve native locked-item question marks and unlock requirements.
                ((Text)back_title.GetValue(__instance)).text=name.ToUpperInvariant();
                var description=(TMPro.TMP_Text)back_description.GetValue(__instance);
                description.text=original+"\n"+description.text;
            }
        }
    }

    public sealed class RoseCardDecoration : MonoBehaviour
    {
        private AbstractMapEquipUICardSide side;
        private GameObject artwork;
        private bool themed;
        private struct Plate {public Image image;public Sprite originalOverride;public bool enabled,background;}
        private readonly List<Plate> plates=new List<Plate>();
        internal void Initialize(AbstractMapEquipUICardSide owner)
        {
            side=owner;
            if(artwork==null)Build();
            themed=RoseEquipmentCard.Themed(side);
            Apply(themed);
        }
        private RectTransform Element(string name,Transform parent,Vector2 min,Vector2 max)
        {
            var go=new GameObject(name,typeof(RectTransform));go.layer=gameObject.layer;
            var rect=(RectTransform)go.transform;rect.SetParent(parent,false);rect.anchorMin=min;rect.anchorMax=max;rect.offsetMin=rect.offsetMax=Vector2.zero;
            return rect;
        }
        private void Band(Transform parent,string name,Vector2 min,Vector2 max,Color color)
        {
            var image=Element(name,parent,min,max).gameObject.AddComponent<Image>();image.color=color;image.raycastTarget=false;
        }
        private void Build()
        {
            var rect=Element("Rose arsenal artwork",transform,Vector2.zero,Vector2.one);artwork=rect.gameObject;
            if(side is MapEquipUICardFront) {
                foreach(var image in side.GetComponentsInChildren<Image>(true)) {
                    string name=image.sprite==null?"":image.sprite.name.Replace("(Clone)","").TrimEnd();
                    // Atlas binding can happen after Init. The two native background objects are stable.
                    bool background=image.name=="Back_Cuphead" || image.name=="Back_Mugman" ||
                        name=="ch_equip_front" || name=="mm_equip_front";
                    if(background || name.StartsWith("ch_equip_front_",StringComparison.Ordinal) || name.StartsWith("mm_equip_front_",StringComparison.Ordinal) ||
                        name=="generic_equip_front_title_noise" || image.name=="Cuphead2POverlay" || image.name=="Mugman1POverlay" ||
                        image.name=="ChaosCuphead" || image.name=="ChaosMugman" || image.name=="Noise")
                        plates.Add(new Plate{image=image,background=background});
                }
                return;
            }
            Color ink=new Color(.25f,.08f,.19f,1),rose=new Color(.67f,.26f,.42f,1);
            Band(rect,"Rose header wash",new Vector2(.025f,.82f),new Vector2(.975f,.957f),new Color(.35f,.04f,.28f,.18f));
            Band(rect,"Rose top rule",new Vector2(.07f,.957f),new Vector2(.93f,.965f),rose);
            Band(rect,"Rose bottom rule",new Vector2(.07f,.055f),new Vector2(.93f,.063f),rose);
            var title=Element("Rose arsenal heading",rect,new Vector2(.2f,.875f),new Vector2(.8f,.95f)).gameObject.AddComponent<Text>();
            title.text="ROSE'S ARSENAL";title.font=ClientMirror.FontForSdf("CupheadMemphis-Medium");title.fontSize=25;title.resizeTextForBestFit=true;title.resizeTextMinSize=14;title.resizeTextMaxSize=25;title.alignment=TextAnchor.MiddleCenter;title.color=ink;title.raycastTarget=false;
            var portrait=Element("Rose portrait",rect,new Vector2(.795f,.83f),new Vector2(.935f,.95f)).gameObject.AddComponent<Image>();
            portrait.sprite=CustomP1Selector.Portrait;portrait.preserveAspect=true;portrait.raycastTarget=false;
        }
        private bool replacing;
        private void Apply(bool active)
        {
            if(artwork.activeSelf!=active)artwork.SetActive(active);
            if(!(side is MapEquipUICardFront))return;
            if(active && !replacing)RoseEquipmentCard.Load();
            bool replace=active && RoseEquipmentCard.FrontArtwork!=null;
            if(!replace && !replacing)return;
            for(int i=0;i<plates.Count;i++) {
                var plate=plates[i];
                if(plate.image==null)continue;
                if(!replacing) {
                    plate.enabled=plate.image.enabled;
                    plate.originalOverride=plate.image.overrideSprite==plate.image.sprite?null:plate.image.overrideSprite;
                    plates[i]=plate;
                }
                if(plate.background) {
                    if(replace) {
                        if(plate.image.overrideSprite!=RoseEquipmentCard.FrontArtwork)plate.image.overrideSprite=RoseEquipmentCard.FrontArtwork;
                    } else plate.image.overrideSprite=plate.originalOverride;
                } else if(plate.image.enabled!=(!replace && plate.enabled))plate.image.enabled=!replace && plate.enabled;
            }
            replacing=replace;
        }
        private void LateUpdate()
        {
            if(side==null || artwork==null)return;
            bool next=RoseEquipmentCard.Themed(side);
            if(next==themed) {
                if(replacing)Apply(true);
                return;
            }
            themed=next;Apply(next);
            var front=side as MapEquipUICardFront;
            if(front!=null)front.ChangeSelection(0);
            else {
                if(!next) {
                    var header=RoseEquipmentCard.back_header.GetValue(side) as LocalizationHelper;
                    var slot=(MapEquipUICard.Slot)AccessTools.Field(typeof(MapEquipUICardBackSelect),"slot").GetValue(side);
                    string[] keys={"ShotABackTitle","ShotBBackTitle","SuperBackTitle","CharmBackTitle"};
                    if(header!=null)header.ApplyTranslation(Localization.Find(keys[(int)slot]));
                }
                AccessTools.Method(typeof(MapEquipUICardBackSelect),"UpdateText").Invoke(side,null);
            }
        }
    }
}
