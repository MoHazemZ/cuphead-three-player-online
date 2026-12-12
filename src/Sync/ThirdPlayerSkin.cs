// C# 7.3; Cuphead 1.3.4 GOG x64, BepInEx 5, Unity 2017.4.9.
using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using BepInEx;
using HarmonyLib;
using CupheadOnline.Net;

namespace CupheadOnline.Sync
{
    public static class ThirdPlayerSkin
    {
        public static Texture2D Sheet { get; private set; }
        private struct Owner { public Component root; public PlayerId slot; public bool results; }
        private struct Swap { public SpriteRenderer renderer; public Sprite source, art; public bool replacedTint; public Color tint; }
        private static readonly Color originalP3Tint = new Color32(0x33, 0xc6, 0x53, 255);
        private static bool SameRgb(Color left, Color right)
        {
            const float tolerance = 1f / 255f;
            return Mathf.Abs(left.r-right.r)<tolerance && Mathf.Abs(left.g-right.g)<tolerance && Mathf.Abs(left.b-right.b)<tolerance;
        }
        private static readonly List<Owner> owners = new List<Owner>();
        private static readonly List<Swap> swaps = new List<Swap>();
        private static readonly List<SpriteRenderer> flippedPlanes=new List<SpriteRenderer>(3);
        private static readonly List<SpriteRenderer> renderers = new List<SpriteRenderer>();
        private static readonly bool trace = !String.IsNullOrEmpty(Environment.GetEnvironmentVariable("CUPHEAD_ROSE_TRACE"));
        private static readonly Dictionary<int, string> previous = new Dictionary<int, string>();

        public static void Load()
        {
            string portrait = Path.Combine(Path.Combine(Paths.PluginPath, "CupheadOnline3P"), "third-player-sprite-sheet.png");
            if (File.Exists(portrait))
            {
                Sheet = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                Sheet.LoadImage(File.ReadAllBytes(portrait));
            }
            CustomAnimationLibrary.Load();
        }

        internal static void Track(Component root, PlayerId slot, bool results = false)
        {
            if(!results)PlayerPresentation.Track(root,slot);
            if (root != null && ((int)slot >= 0 && (int)slot < 3))
                owners.Add(new Owner { root = root, slot = slot, results = results });
        }

        public static void Restore()
        {
            foreach(var sprite in flippedPlanes)if(sprite!=null)sprite.flipX=!sprite.flipX;
            flippedPlanes.Clear();
            foreach (Swap swap in swaps)
            {
                if (swap.renderer == null) continue;
                if (swap.replacedTint && SameRgb(swap.renderer.color, Color.white))
                {
                    Color tint = swap.tint;
                    tint.a = swap.renderer.color.a;
                    swap.renderer.color = tint;
                }
                if (swap.renderer.sprite == swap.art)
                    swap.renderer.sprite = swap.source;
            }
            swaps.Clear();
        }

        public static void LateUpdate()
        {
            Restore();
            
            for (int i = owners.Count - 1; i >= 0; --i)
            {
                Owner owner = owners[i];
                if (owner.root == null) { owners.RemoveAt(i); continue; }
                if (Session.Role == Role.Client)continue;
                var plane=owner.root as PlanePlayerController;
                if(plane!=null && plane.levelStarted && !plane.IsDead && plane.gameObject.activeInHierarchy) {
                    float angle;
                    var sprite=plane.animationController.spriteRenderer;
                    if(sprite!=null && MouseAim.Angle(owner.slot,plane.center,out angle) && Mathf.Abs(angle)>90f) {
                        sprite.flipX=!sprite.flipX;
                        flippedPlanes.Add(sprite);
                    }
                }
                if (!CharacterSelection.Custom(owner.slot)) continue;
                owner.root.GetComponentsInChildren<SpriteRenderer>(false, renderers);
                Sprite blink = null;
                if (owner.results)
                {
                    foreach (SpriteRenderer layer in renderers)
                    {
                        if (layer.enabled && layer.sprite != null && layer.sprite.name.StartsWith("winscreen_ch_blink_", StringComparison.Ordinal) &&
                            CustomAnimationLibrary.TryGet(layer.sprite, out blink)) break;
                    }
                }
                foreach (SpriteRenderer renderer in renderers)
                {
                    Sprite source = renderer.sprite, art;
                    if (!renderer.enabled || source == null || !CustomAnimationLibrary.TryGet(source, out art)) continue;
                    if (owner.results && blink != null)
                    {
                        if (source.name.StartsWith("winscreen_ch_blink_", StringComparison.Ordinal)) art = null;
                        else if (source.name.StartsWith("winscreen_ch_", StringComparison.Ordinal)) art = blink;
                    }
                    var swap = new Swap { renderer = renderer, source = source, art = art };
                    // The stock multiplayer slot color multiplies the authored palette. Keep flashes, fades and chosen colors.
                    if (art != null && owner.slot == PlayerId.PlayerThree && SameRgb(renderer.color,originalP3Tint) &&
                        !Cuphead8Mod.HasCustomPlayerColor(owner.slot))
                    {
                        swap.tint = renderer.color;
                        swap.replacedTint = true;
                        renderer.color = new Color(1f,1f,1f,swap.tint.a);
                    }
                    swaps.Add(swap);
                    renderer.sprite = art;
                    if (trace && art != null)
                    {
                        int id = renderer.GetInstanceID();
                        string old;
                        if (!previous.TryGetValue(id, out old) || old != art.name)
                            Plugin.Log.LogInfo("RoseFrame " + Time.frameCount + " " + owner.slot + " " + source.name + " => " + art.name + " t=" + Time.time.ToString("F4", System.Globalization.CultureInfo.InvariantCulture));
                        previous[id] = art.name;
                    }
                }
                renderers.Clear();
            }
        }

        [HarmonyPatch(typeof(AbstractPlayerController), "Create")]
        private static class GroundOrPlane { private static void Postfix(AbstractPlayerController __result, PlayerId id) { Track(__result, id); } }

        // The multiplayer level can request P3's plane tint before the sprite exists on the first update.
        [HarmonyPatch(typeof(PlanePlayerAnimationController), "SetColor")]
        private static class PlaneTint
        {
            private static bool Prefix(PlanePlayerAnimationController __instance)
            {
                return __instance.spriteRenderer != null && __instance.player != null;
            }
        }

        [HarmonyPatch(typeof(WinScreen), "Awake")]
        private static class SoloResults
        {
            private static void Postfix(GameObject ___OnePlayerCuphead)
            {
                if (___OnePlayerCuphead != null && ___OnePlayerCuphead.activeSelf)
                    Track(___OnePlayerCuphead.transform, PlayerId.PlayerOne, true);
            }
        }

        [HarmonyPatch(typeof(MapPlayerController), "Create")]
        private static class WorldMap { private static void Postfix(MapPlayerController __result, PlayerId playerId) { Track(__result, playerId); } }

        [HarmonyPatch(typeof(AbstractParryEffect), "Create")]
        private static class Parry { private static void Postfix(AbstractParryEffect __result, AbstractPlayerController player) { Track(__result, player.id); } }

        [HarmonyPatch(typeof(AbstractPlayerSuper), "Create")]
        private static class Super { private static void Postfix(AbstractPlayerSuper __result, LevelPlayerController player) { Track(__result, player.id); } }

        [HarmonyPatch(typeof(AbstractPlaneSuper), "Create")]
        private static class PlaneSuper { private static void Postfix(AbstractPlaneSuper __result, PlanePlayerController player) { Track(__result, player.id); } }

        [HarmonyPatch(typeof(PlayerDeathEffect), "Create")]
        private static class Ghost { private static void Postfix(PlayerDeathEffect __result, PlayerId playerId) { Track(__result, playerId); } }

        [HarmonyPatch(typeof(LevelPlayerDeathEffect), "Init", new Type[] { typeof(Vector2), typeof(PlayerId), typeof(bool) })]
        private static class DeathBody { private static void Postfix(LevelPlayerDeathEffect __instance, PlayerId id) { Track(__instance, id); } }
    }
}
