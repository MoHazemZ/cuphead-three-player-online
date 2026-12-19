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
        private static string parsedSlots;
        private static int selectedMask;
        private static SlotSelectScreenSlot activeSlot;
        private static int activeSlotNumber = -1;
        private static int choice;
        private static int leftFrame = -1;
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
                "Comma-separated save slots (0, 1, 2) using " + CharacterSelection.CustomName + " as Player 1.");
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
            else portraitSprite = CustomAnimationLibrary.IdlePortrait;
        }

        public static bool IsCustom(int slot)
        {
            if (customSlots == null || slot < 0 || slot > 2) return false;
            string value = customSlots.Value ?? "";
            if (value != parsedSlots)
            {
                selectedMask = 0;
                foreach (string part in value.Split(','))
                {
                    string key = part.Trim();
                    if (key.Length == 1 && key[0] >= '0' && key[0] <= '2')
                        selectedMask |= 1 << (key[0] - '0');
                }
                parsedSlots = value;
            }
            return (selectedMask & (1 << slot)) != 0;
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
            if (customSlots == null || (uint)slot >= 3) return;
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
            if (activeSlot == null || portraitSprite == null) return;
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

        // The game's two-character switch uses the same parameterless method
        // for either direction. Remember the actual menu event for this frame,
        // including remapped actions and gamepad presses.
        [HarmonyPatch(typeof(SlotSelectScreen), "GetButtonDown")]
        private static class NavigationPatch
        {
            private static void Postfix(CupheadButton button, bool __result)
            {
                if (__result && button == CupheadButton.MenuLeft) leftFrame = Time.frameCount;
            }
        }

        [HarmonyPatch(typeof(SlotSelectScreenSlot), "SwapSprite")]
        private static class SwapPatch
        {
            private static bool Prefix(SlotSelectScreenSlot __instance)
            {
                if (activeSlot != __instance || portraitSprite == null) return true;
                int step = leftFrame == Time.frameCount ? 2 : 1;
                int next = choice >= 0 ? (choice + step) % 3 : (step == 2 ? 2 : 0);
                if (Net.Session.Role == Net.Role.Host)
                {
                    // Choose updates the display only after the host accepts.
                    for (int i = 0; i < 3; i++)
                    {
                        if (CharacterSelection.Choose(1, next)) break;
                        next = (next + step) % 3;
                    }
                }
                else
                {
                    choice = next;
                    ApplyChoice();
                }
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
                Plugin.Log.LogInfo("P1 selected " + CharacterSelection.DisplayName(choice) + " for save " + slotNumber);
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
