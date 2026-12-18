// C# 7.3, Cuphead.exe GOG 1.3.4 x64, BepInEx 5 / Unity 2017.4.9f1
using System;
using System.Collections.Generic;
using System.Reflection;
using CupheadOnline.Sync;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace CupheadOnline.UI
{
    internal static class NativeShop
    {
        private static string loading,wanted;
        private static Scene shop;
        private static Camera camera;
        private static ShopScenePlayer player;
        private static ShopScenePig pig;
        private static ShopSceneItem[] anchors;
        private static RenderTexture screen;
        private static GameObject controls;
        private static Vector3 coinHome;
        private static readonly FieldInfo selected=AccessTools.Field(typeof(ShopScenePlayer),"index");
        private static readonly MethodInfo refresh=AccessTools.Method(typeof(ShopScenePlayer),"UpdateSelection");
        internal static bool Ready {get{return player!=null && camera!=null && screen!=null;}}
        private static T Field<T>(string name){return (T)AccessTools.Field(typeof(ShopScenePlayer),name).GetValue(player);}
        internal static bool IsPrivate(Scene scene,LoadSceneMode mode) {
            return mode==LoadSceneMode.Additive && (scene.name=="scene_shop" || scene.name=="scene_shop_DLC");
        }

        // Additive loading runs Awake before sceneLoaded. The normal shop would initialize a
        // second game, replace global listeners and start a shared eight-seat turn loop.
        [HarmonyPatch]
        private static class Isolate
        {
            private static IEnumerable<MethodBase> TargetMethods() {
                foreach(var type in new[]{typeof(ShopScene),typeof(ShopScenePlayer),typeof(CupheadShopCamera),
                    typeof(ControllerDisconnectedPrompt),typeof(AudioManagerComponent)})
                    yield return AccessTools.DeclaredMethod(type,"Awake");
                yield return AccessTools.DeclaredMethod(typeof(ControllerDisconnectedPrompt),"OnDestroy");
            }
            private static bool Prefix(Component __instance) {
                var scene=__instance.gameObject.scene;
                if(__instance is ControllerDisconnectedPrompt && loading!=null && scene.name==loading)
                    __instance.gameObject.SetActive(false);
                if(loading!=null && scene.name==loading || shop.IsValid() && scene==shop)return false;
                if(__instance is ControllerDisconnectedPrompt && (scene.name=="scene_shop" || scene.name=="scene_shop_DLC")
                    && scene!=SceneManager.GetActiveScene() && ControllerDisconnectedPrompt.Instance!=__instance)return false;
                return true;
            }
        }
        internal static void Open(bool dlc) {
            wanted=dlc?"scene_shop_DLC":"scene_shop";
            if(loading!=null)return;
            loading=wanted;
            try {
                if(SceneManager.LoadSceneAsync(loading,LoadSceneMode.Additive)==null)throw new InvalidOperationException("Shop scene unavailable");
            } catch {loading=null;throw;}
        }
        internal static bool Loaded(Scene scene,LoadSceneMode mode) {
            if(!IsPrivate(scene,mode) || scene.name!=loading)return false;
            loading=null;shop=scene;
            try {
                if(wanted!=scene.name || !PersonalMenus.IsMap) {
                    foreach(var obj in scene.GetRootGameObjects())obj.SetActive(false);
                    string next=wanted;Close();
                    if(next!=null && PersonalMenus.IsMap)Open(next=="scene_shop_DLC");
                    return true;
                }
                var root=scene.GetRootGameObjects()[0];
                var buttons=root.GetComponentInChildren<HorizontalLayoutGroup>(true);
                if(buttons!=null && buttons.GetComponentInChildren<CupheadGlyph>(true)!=null)controls=buttons.gameObject;
                var counter=root.GetComponentInChildren<ShopScene>(true);
                counter.enabled=false;
                counter.playerTwo.gameObject.SetActive(false);
                player=counter.playerOne;player.enabled=false;
                player.player=(PlayerId)(PersonalMenus.Seat-1);
                anchors=player.items.ToArray();
                foreach(var a in anchors)a.gameObject.SetActive(false);
                player.items.Clear();
                foreach(var b in root.GetComponentsInChildren<MonoBehaviour>(true))
                    if(b is ParallaxLayer || b is ControllerDisconnectedPrompt || b is CupheadShopCamera || b is AudioManagerComponent)b.enabled=false;
                foreach(var listener in root.GetComponentsInChildren<AudioListener>(true))listener.enabled=false;
                foreach(var a in root.GetComponentsInChildren<AudioSource>(true))a.enabled=false;
                camera=root.GetComponentInChildren<Camera>(true);camera.enabled=false;
                camera.gameObject.tag="Untagged";
                // The scene's own camera, counter and world-space canvases move together.
                // A disabled camera never enters the host's replicated Camera.allCameras.
                root.transform.position+=new Vector3(40000,0,0);
                camera.orthographic=true;camera.orthographicSize=360;camera.aspect=16f/9f;
                camera.rect=new Rect(0,0,1,1);
                int ratio=Mathf.Clamp(Mathf.Min(Screen.width/16,Screen.height/9),80,120);
                screen=new RenderTexture(16*ratio,9*ratio,24);
                camera.targetTexture=screen;
                foreach(var c in root.GetComponentsInChildren<Canvas>(true)) {
                    c.worldCamera=camera;
                    c.additionalShaderChannels|=AdditionalCanvasShaderChannels.TexCoord1 |
                        AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
                }
                var fonts=Localization.Instance.fonts[(int)Localization.language];
                Field<TMPro.TextMeshProUGUI>("displayNameText").font=fonts[41].fontAsset;
                Field<TMPro.TextMeshProUGUI>("subText").font=fonts[41].fontAsset;
                Field<TMPro.TextMeshProUGUI>("descriptionText").font=fonts[11].fontAsset;
                coinHome=Field<Image>("coinImage").transform.position;
                pig=root.GetComponentInChildren<ShopScenePig>(true);
                PersonalCard.ShopLoaded();
                if(pig!=null)pig.animator.Play("Welcome");
            } catch(Exception error){PersonalCard.Failed(error);}
            return true;
        }
        internal static void Refresh(MapInventory data,int index,bool bought) {
            if(!Ready)return;
            foreach(var old in player.items) {
                old.gameObject.SetActive(false);Object.Destroy(old.gameObject);
                if(old.spriteShadowObject!=null)Object.Destroy(old.spriteShadowObject.gameObject);
            }
            player.items.Clear();
            using(new NativeInventory.Scope(data)) {
                int gun=0,charm=0;
                for(int i=0;i<data.StockCount;i++) {
                    int id=data.Stock[i];bool weapon=id<=9;
                    var template=weapon?Array.Find(player.GetWeaponItemPrefabs(),t=>t.weapon==MapInventory.Weapons[id-1]):
                        Array.Find(player.GetCharmItemPrefabs(),t=>t.charm==MapInventory.Charms[id-13]);
                    var anchor=anchors[weapon?2*gun++:2*(charm++)+1];
                    var item=Object.Instantiate(template,player.transform,false);
                    item.transform.position=anchor.transform.position;
                    item.spriteShadowObject.transform.SetParent(player.transform,true);
                    item.Init(player.player);player.items.Add(item);
                }
                var coins=Field<List<Sprite>>("coinSprites");
                player.currencyNbImage.sprite=coins[Mathf.Clamp(data.Coins,0,coins.Count-1)];
                player.currencyNbImage.color=Cuphead8Mod.GetPlayerColor(player.player);
                Field<Image>("coinImage").transform.position=data.Coins>=10?Field<Transform>("doubleDigitCoinPosition").position:coinHome;
                Select(data,index);
                if(bought && pig!=null)pig.animator.Play("Nod");
            }
        }
        internal static void Select(MapInventory data,int index) {
            using(new NativeInventory.Scope(data)) {
                selected.SetValue(player,index);
                refresh.Invoke(player,null);
            }
        }
        internal static void Draw() {
            if(!Ready)return;
            if(controls!=null && controls.activeSelf==LocalSettings.CustomKeys)controls.SetActive(!LocalSettings.CustomKeys);
            camera.Render();
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.blackTexture);
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),screen,ScaleMode.ScaleToFit,false);
        }
        internal static void Close() {
            wanted=null;
            if(camera!=null)camera.targetTexture=null;
            if(screen!=null){screen.Release();Object.Destroy(screen);}
            camera=null;screen=null;anchors=null;player=null;pig=null;controls=null;
            if(shop.IsValid() && shop.isLoaded)SceneManager.UnloadSceneAsync(shop);
            shop=default(Scene);
        }
    }
}
