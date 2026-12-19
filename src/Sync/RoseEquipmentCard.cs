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
            if(!File.Exists(path)){Plugin.Log.LogWarning("Mercy equipment artwork is missing: "+path);return;}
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
                Plugin.Log.LogWarning("Could not load Mercy equipment artwork: "+error.Message);
            }
        }
        private static readonly MethodInfo owner_getter=AccessTools.PropertyGetter(typeof(AbstractMapEquipUICardSide),"playerID");
        internal static PlayerId Owner(AbstractMapEquipUICardSide side) {return (PlayerId)owner_getter.Invoke(side,null);}
        internal static int Character(PlayerId id)
        {
            if((uint)id>=3)return -1;
            if(Session.Role==Role.Client)return (int)id+1==PersonalMenus.Seat?CharacterSelection.Choice((int)id+1):-1;
            if(Session.Role==Role.Host)return CharacterSelection.Choice((int)id+1);
            return CharacterSelection.Custom(id)?2:-1;
        }
        [HarmonyPatch(typeof(Cuphead8Mod),"GetPlayerName")]
        private static class CharacterLabel
        {
            private static bool Prefix(PlayerId id,ref string __result)
            {
                int character=Character(id);
                if(character<0)return true;
                __result=CharacterSelection.DisplayName(character);
                return false;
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
            if((Session.Role==Role.Client && !UI.NativeInventory.Active) || (int)Owner(side)<0 || (int)Owner(side)>=3)return;
            var decoration=side.GetComponent<RoseCardDecoration>();
            if(decoration==null)decoration=side.gameObject.AddComponent<RoseCardDecoration>();
            decoration.Initialize(side);
        }
        // Leave all item names, EX subtitles, descriptions and locked states to Cuphead's localization.
    }

    public sealed class RoseCardDecoration : MonoBehaviour
    {
        private AbstractMapEquipUICardSide side;
        private GameObject artwork;
        private int character=-2;
        private MapEquipUICard card;
        private GameObject thirdBadge;
        private int shownSeat;
        private static readonly FieldInfo cupChaos=AccessTools.Field(typeof(MapEquipUICard),"cupheadChaos");
        private static readonly FieldInfo mugChaos=AccessTools.Field(typeof(MapEquipUICard),"mugmanChaos");
        private static readonly FieldInfo cupSecond=AccessTools.Field(typeof(MapEquipUICard),"cuphead2POverlay");
        private static readonly FieldInfo mugFirst=AccessTools.Field(typeof(MapEquipUICard),"mugman1POverlay");
        private float firstShown;
        private void OnEnable(){firstShown=Time.unscaledTime;}
        private struct Plate {public Image image,expression;public Sprite originalOverride;public bool enabled,background;}
        private readonly List<Plate> plates=new List<Plate>();
        internal void Initialize(AbstractMapEquipUICardSide owner)
        {
            side=owner;
            if(side is MapEquipUICardFront)
                for(var parent=side.transform;parent!=null && card==null;parent=parent.parent)card=parent.GetComponent<MapEquipUICard>();
            if(artwork==null)Build();
            SetCharacter(RoseEquipmentCard.Character(RoseEquipmentCard.Owner(side)));
        }
        private static void Enable(Behaviour[] images,bool value)
        {
            foreach(var image in images)if(image!=null && image.gameObject.activeSelf!=value)image.gameObject.SetActive(value);
        }
        private void SetCharacter(int next)
        {
            character=next;
            if(card!=null && next>=0) {
                // Native Init assumes P2 is the opposite of P1 and P3 always uses the red card.
                // Change only the artwork. Input, equipment and inventory belong to the actual seat.
                shownSeat=Session.Number((int)RoseEquipmentCard.Owner(side)+1);
                var seat=(PlayerId)(shownSeat-1);
                bool mug=next==1;
                Enable(card.cupheadImages,!mug);
                Enable(card.mugmanImages,mug);
                bool localized=Localization.language>Localization.Languages.English && next!=2;
                ((GameObject)cupChaos.GetValue(card)).SetActive(localized && !mug);
                ((GameObject)mugChaos.GetValue(card)).SetActive(localized && mug);
                ((GameObject)cupSecond.GetValue(card)).SetActive(next==0 && seat==PlayerId.PlayerTwo);
                ((GameObject)mugFirst.GetValue(card)).SetActive(mug && seat==PlayerId.PlayerOne);
                if(thirdBadge!=null)thirdBadge.SetActive(next!=2 && seat==PlayerId.PlayerThree);
            }
            Apply(next==2);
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
                if(RoseEquipmentCard.Owner(side)!=PlayerId.PlayerOne) {
                    var tag=Element("Third player ribbon",transform,new Vector2(.804f,.759f),new Vector2(.942f,.95f));
                    thirdBadge=tag.gameObject;
                    var background=thirdBadge.AddComponent<Image>();background.raycastTarget=false;
                    background.color=new Color(.19f,.14f,.13f,1);
                    Color gold=new Color(.94f,.76f,.42f,1);
                    Band(tag,"Top stitch",new Vector2(.09f,.903f),new Vector2(.91f,.923f),gold);
                    Band(tag,"Bottom stitch",new Vector2(.09f,.077f),new Vector2(.91f,.097f),gold);
                    var label=Element("Seat",tag,new Vector2(.05f,.1f),new Vector2(.95f,.9f)).gameObject.AddComponent<Text>();
                    label.font=ClientMirror.FontForSdf("CupheadVogue-ExtraBold-merged");label.text="3P";
                    label.fontSize=42;label.resizeTextForBestFit=true;label.resizeTextMaxSize=42;
                    label.color=new Color(1f,.88f,.64f,1);label.alignment=TextAnchor.MiddleCenter;label.raycastTarget=false;
                    thirdBadge.SetActive(false);
                }
                return;
            }
            Color ink=new Color(.25f,.08f,.19f,1),rose=new Color(.67f,.26f,.42f,1);
            Band(rect,"Rose header wash",new Vector2(.025f,.82f),new Vector2(.975f,.957f),new Color(.35f,.04f,.28f,.18f));
            Band(rect,"Rose top rule",new Vector2(.07f,.957f),new Vector2(.93f,.965f),rose);
            Band(rect,"Rose bottom rule",new Vector2(.07f,.055f),new Vector2(.93f,.063f),rose);
            var title=Element("Rose arsenal heading",rect,new Vector2(.2f,.875f),new Vector2(.8f,.95f)).gameObject.AddComponent<Text>();
            title.text=CharacterSelection.CustomName.ToUpperInvariant()+"'S ARSENAL";title.font=ClientMirror.FontForSdf("CupheadMemphis-Medium-merged");title.fontSize=25;title.resizeTextForBestFit=true;title.resizeTextMinSize=14;title.resizeTextMaxSize=25;title.alignment=TextAnchor.MiddleCenter;title.color=ink;title.raycastTarget=false;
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
                    bool portrait=replace && MercyArt.Portrait(0)!=null;
                    if(portrait && plate.expression==null) {
                        // Stay on the actual native front plate. Its mask, animation,
                        // order and scaling also apply while the book turns over.
                        var face=Element("Mercy expression",plate.image.transform,new Vector2(.102f,.273f),new Vector2(.898f,.886f));
                        plate.expression=face.gameObject.AddComponent<Image>();plate.expression.raycastTarget=false;plates[i]=plate;
                    }
                    if(plate.expression!=null) {
                        if(plate.expression.enabled!=portrait)plate.expression.enabled=portrait;
                        if(portrait) {
                            var cel=MercyArt.Portrait(Time.unscaledTime-firstShown);
                            if(plate.expression.sprite!=cel)plate.expression.sprite=cel;
                        }
                    }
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
            int next=RoseEquipmentCard.Character(RoseEquipmentCard.Owner(side));
            if(next!=character || (card!=null && next>=0 && shownSeat!=Session.Number((int)RoseEquipmentCard.Owner(side)+1)))SetCharacter(next);
            else if(replacing)Apply(true);
        }
    }
}
