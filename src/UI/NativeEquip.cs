// C# 7.3, Cuphead.exe GOG 1.3.4 x64, BepInEx 5 / Unity 2017.4.9f1
using System;
using CupheadOnline.Sync;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace CupheadOnline.UI
{
    internal static class NativeEquip
    {
        private static Canvas canvas;
        private static MapEquipUICard card;
        private static MapEquipUICardBackSelect grid;
        private static MapEquipUIChecklist list;
        private static int island;
        private static readonly System.Reflection.FieldInfo unlockedIslands=AccessTools.Field(typeof(MapEquipUIChecklist),"selectableLength");
        private static readonly System.Reflection.FieldInfo skipTab=AccessTools.Field(typeof(MapEquipUIChecklist),"skippedOver");
        private static void ShowIsland() {
            // Opening the DLC-aware checklist leaves skippedOver set. Clear it on each
            // direct jump so the previous label returns to dark ink on light paper.
            skipTab.SetValue(list,false);
            list.SetCursorPosition(island,true);
        }
        private static readonly System.Reflection.FieldInfo selection=AccessTools.Field(typeof(MapEquipUICardBackSelect),"index");
        internal static void Close() {
            if(canvas!=null){canvas.gameObject.SetActive(false);Object.Destroy(canvas.gameObject);}
            canvas=null;card=null;grid=null;list=null;
        }
        internal static void Visible(bool visible) {
            if(canvas!=null)canvas.enabled=visible;
        }
        internal static void Open(MapInventory data) {
            var ui=AbstractEquipUI.Current;
            if(ui==null)throw new InvalidOperationException("Map equipment is unavailable");
            // The unused fourth card has the game's untouched component tree and no added portrait.
            var source=(MapEquipUICard)AccessTools.Field(typeof(AbstractEquipUI),"playerFour").GetValue(ui);
            var go=new GameObject("Local equipment",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
            Object.DontDestroyOnLoad(go);
            canvas=go.GetComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            // The signed-distance text shader needs glyph UVs and scale in the second UV channel.
            canvas.additionalShaderChannels=AdditionalCanvasShaderChannels.TexCoord1 |
                AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
            canvas.sortingOrder=31000;
            var scale=go.GetComponent<CanvasScaler>();
            scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution=new Vector2(1280,720);
            scale.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            var dim=new GameObject("Shade",typeof(RectTransform),typeof(Image));
            var bounds=(RectTransform)dim.transform;
            bounds.SetParent(go.transform,false);bounds.anchorMin=Vector2.zero;bounds.anchorMax=Vector2.one;
            bounds.offsetMin=bounds.offsetMax=Vector2.zero;
            dim.GetComponent<Image>().color=new Color(0,0,0,.57f);
            card=Object.Instantiate(source,go.transform,false);
            grid=card.GetComponentInChildren<MapEquipUICardBackSelect>(true);
            list=card.GetComponentInChildren<MapEquipUIChecklist>(true);
            using(new NativeInventory.Scope(data)) {
                card.gameObject.SetActive(true);
                card.Init((PlayerId)(PersonalMenus.Seat-1),ui);
                card.PrepareEquipmentTurn(true);
                card.transform.localScale*=.92f;
                card.front.ChangeSelection(-(int)card.front.Slot);
                Canvas.ForceUpdateCanvases();
            }
        }
        internal static void Front(MapInventory data,int slot,bool flip) {
            using(new NativeInventory.Scope(data)) {
                if(flip)AccessTools.Method(typeof(MapEquipUICard),"RotateToFront").Invoke(card,null);
                card.front.Refresh();
                card.front.ChangeSelection(slot-(int)card.front.Slot);
            }
        }
        internal static int Turn(MapInventory data,int slot) {
            using(new NativeInventory.Scope(data)) {
                if(slot==4) {
                    string scene=NativeMenus.DisplayScene;
                    island=scene.EndsWith("_DLC") && data.DlcMap?4:scene.EndsWith("_4")?3:scene.EndsWith("_3")?2:scene.EndsWith("_2")?1:0;
                    ShowIsland();
                    AccessTools.Method(typeof(MapEquipUICard),"RotateToCheckList").Invoke(card,null);
                    return 0;
                }
                AccessTools.Method(typeof(MapEquipUICard),"RotateToBackSelect").Invoke(card,new object[]{(MapEquipUICard.Slot)slot});
                return (int)selection.GetValue(grid);
            }
        }
        internal static int ChangeSlot(MapInventory data,int delta) {
            using(new NativeInventory.Scope(data)) {
                card.front.ChangeSelection(((int)card.front.Slot+delta+4)%4-(int)card.front.Slot);
                grid.ChangeSlot(delta);
                return (int)selection.GetValue(grid);
            }
        }
        internal static int Move(MapInventory data,int slot,int x,int y) {
            using(new NativeInventory.Scope(data)) {
                if(slot==4) {
                    // The DLC tab moves the other four labels. Choose by island ID instead of
                    // reusing a tab position from a different player's saved map.
                    int last=Mathf.Clamp((int)unlockedIslands.GetValue(list)-1,0,3);
                    int step=x!=0?x:y;
                    if(island==4 && step<0)island=last;
                    else if(island>=last && step>0 && data.DlcMap)island=4;
                    else island=Mathf.Clamp(island+step,0,last);
                    ShowIsland();
                    return 0;
                }
                grid.ChangeSelection(new Trilean2(x,x==0?-y:0));
                return (int)selection.GetValue(grid);
            }
        }
    }
}
