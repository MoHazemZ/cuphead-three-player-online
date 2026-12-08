// C# 7.3; Cuphead 1.3.4 GOG x64 with multiplayer assembly; BepInEx 5 on Unity 2017.4.9.
using System;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace CupheadOnline.Sync
{
    /// <summary>Adds the supplied character to the game's P1 character selection, per save slot.</summary>
    public static class CustomP1Selector
    {
        private static ConfigEntry<string> customSlots;
        private static SlotSelectScreenSlot activeSlot;
        private static int activeSlotNumber = -1;
        private static int choice;
        private static Image originalPortrait;
        private static Image customPortrait;
        private static Sprite portraitSprite;

        internal static Sprite Portrait {get {return portraitSprite;}}

        public static bool Selected
        {
            get
            {
                try { return IsCustom(PlayerData.CurrentSaveFileIndex); }
                catch (Exception) { return false; }
            }
        }

        public static bool IsSelecting
        {
            get
            {
                SlotSelectScreen screen = UnityEngine.Object.FindObjectOfType<SlotSelectScreen>();
                if (screen == null || activeSlot == null) return false;
                object state = AccessTools.Field(typeof(SlotSelectScreen), "state").GetValue(screen);
                return state != null && state.ToString() == "PlayerSelect";
            }
        }

        public static void Init()
        {
            customSlots = Plugin.Instance.Config.Bind("Character", "CustomP1Slots", "",
                "Comma-separated save slots (0, 1, 2) using the custom character as Player 1.");
            // Guests mirror the host's selector without entering their own save-slot menu.
            Texture2D sheet = ThirdPlayerSkin.Sheet;
            if (sheet != null)
            {
                int w = sheet.width / 4, h = sheet.height / 3;
                portraitSprite = Sprite.Create(sheet,
                    new Rect(w * 0.08f, 2 * h + h * 0.38f, w * 0.84f, h * 0.59f),
                    new Vector2(0.5f, 0.5f), 100f);
                portraitSprite.name = "CustomP1Portrait";
            }
        }

        public static bool IsCustom(int slot)
        {
            if (customSlots == null || slot < 0 || slot > 2) return false;
            string[] parts = customSlots.Value.Split(',');
            foreach (string part in parts) if (part.Trim() == slot.ToString()) return true;
            return false;
        }

        public static void SelectCustom()
        {
            if (activeSlot == null || activeSlotNumber < 0) return;
            if(Net.Session.Role==Net.Role.Host && !CharacterSelection.Choose(1,2))return;
            choice = 2;
            ApplyChoice();
        }

        internal static void SetOnlineChoice(int selected)
        {
            choice=selected;
            ApplyChoice();
        }

        private static void SetCustom(int slot, bool enabled)
        {
            bool[] selected = new bool[3];
            for (int i = 0; i < 3; i++) selected[i] = IsCustom(i);
            selected[slot] = enabled;
            string value = "";
            for (int i = 0; i < 3; i++)
                if (selected[i]) value += (value.Length == 0 ? "" : ",") + i;
            customSlots.Value = value;
        }

        private static int SlotNumber(SlotSelectScreenSlot slot)
        {
            SlotSelectScreen screen = UnityEngine.Object.FindObjectOfType<SlotSelectScreen>();
            if (screen == null) return -1;
            SlotSelectScreenSlot[] slots = AccessTools.Field(typeof(SlotSelectScreen), "slots").GetValue(screen) as SlotSelectScreenSlot[];
            if (slots == null) return -1;
            for (int i = 0; i < slots.Length; i++) if (slots[i] == slot) return i;
            return -1;
        }

        private static void EnsurePortrait()
        {
            if (activeSlot == null || ThirdPlayerSkin.Sheet == null) return;
            GameObject cuphead = AccessTools.Field(typeof(SlotSelectScreenSlot), "cuphead").GetValue(activeSlot) as GameObject;
            if (cuphead == null) return;
            Transform art = cuphead.transform.Find("CupheadSelect/Cuphead");
            if (art == null) { Plugin.Log.LogWarning("P1 selector portrait was not found"); return; }
            originalPortrait = art.GetComponent<Image>();
            if (originalPortrait == null) return;
            Transform old = art.parent.Find("CustomP1Portrait");
            if (old != null)
            {
                customPortrait = old.GetComponent<Image>();
                return;
            }
            GameObject obj = new GameObject("CustomP1Portrait", typeof(RectTransform), typeof(Image));
            RectTransform source = art as RectTransform;
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.SetParent(art.parent, false);
            rect.anchorMin = source.anchorMin;
            rect.anchorMax = source.anchorMax;
            rect.pivot = source.pivot;
            rect.anchoredPosition = source.anchoredPosition;
            rect.sizeDelta = source.sizeDelta;
            rect.localRotation = source.localRotation;
            rect.localScale = source.localScale;
            customPortrait = obj.GetComponent<Image>();
            customPortrait.sprite = portraitSprite;
            customPortrait.preserveAspect = true;
            customPortrait.raycastTarget = false;
        }

        private static void ApplyChoice()
        {
            if (activeSlot == null) return;
            GameObject cuphead = AccessTools.Field(typeof(SlotSelectScreenSlot), "cuphead").GetValue(activeSlot) as GameObject;
            GameObject mugman = AccessTools.Field(typeof(SlotSelectScreenSlot), "mugman").GetValue(activeSlot) as GameObject;
            AccessTools.Field(typeof(SlotSelectScreenSlot), "selectingMugman").SetValue(activeSlot, choice == 1);
            if (cuphead != null) cuphead.SetActive(choice != 1);
            if (mugman != null) mugman.SetActive(choice == 1);
            EnsurePortrait();
            if (originalPortrait != null) originalPortrait.enabled = choice != 2;
            if (customPortrait != null) customPortrait.enabled = choice == 2;
        }

        [HarmonyPatch(typeof(SlotSelectScreenSlot), "EnterSelectMenu")]
        private static class EnterPatch
        {
            private static void Postfix(SlotSelectScreenSlot __instance)
            {
                activeSlot = __instance;
                activeSlotNumber = SlotNumber(__instance);
                bool mugman = (bool)AccessTools.Field(typeof(SlotSelectScreenSlot), "selectingMugman").GetValue(__instance);
                choice = Net.Session.Role==Net.Role.Host ? CharacterSelection.Choice(1) :
                    IsCustom(activeSlotNumber) ? 2 : mugman ? 1 : 0;
                ApplyChoice();
                Plugin.Log.LogInfo("P1 character selector: slot " + activeSlotNumber + ", choice " + choice);
            }
        }

        [HarmonyPatch(typeof(SlotSelectScreenSlot), "SwapSprite")]
        private static class SwapPatch
        {
            private static bool Prefix(SlotSelectScreenSlot __instance)
            {
                if (activeSlot != __instance || ThirdPlayerSkin.Sheet == null) return true;
                choice = (choice + 1) % 3;
                if(Net.Session.Role==Net.Role.Host) {
                    for(int i=0;i<3;i++) { if(CharacterSelection.Choose(1,choice))break; choice=(choice+1)%3; }
                }
                ApplyChoice();
                Plugin.Log.LogInfo("P1 character choice " + choice);
                return false;
            }
        }

        [HarmonyPatch(typeof(SlotSelectScreenSlot), "PlayAnimation")]
        private static class PlayPatch
        {
            private static void Prefix(SlotSelectScreenSlot __instance, int slotNumber)
            {
                if (activeSlot != __instance) return;
                if(Net.Session.Role==Net.Role.Host && !CharacterSelection.Choose(1,choice))choice=CharacterSelection.Choice(1);
                SetCustom(slotNumber, choice == 2);
                AccessTools.Field(typeof(SlotSelectScreenSlot), "selectingMugman").SetValue(__instance, choice == 1);
                Plugin.Log.LogInfo("P1 selected " + (choice == 2 ? "custom" : choice == 1 ? "Mugman" : "Cuphead") + " for save " + slotNumber);
            }
        }

        [HarmonyPatch(typeof(PlayerData), "ClearSlot", new[] { typeof(int) })]
        private static class ClearSlotPatch
        {
            private static void Postfix(int slot)
            {
                if (slot >= 0 && slot < 3) SetCustom(slot, false);
            }
        }
    }
}
