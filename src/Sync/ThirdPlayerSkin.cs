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
        private struct Owner { public Component root; public PlayerId slot; }
        private struct Swap { public SpriteRenderer renderer; public Sprite source, art; public bool replacedTint; public Color tint; }
        private static readonly Color originalP3Tint = new Color32(0x33, 0xc6, 0x53, 255);
        // Online seats already have distinct characters. White is the neutral sprite multiplier.
        // Leave explicitly selected colors, damage flashes and offline play alone.
        [HarmonyPatch(typeof(Cuphead8Mod),"GetDefaultPlayerColor")]
        private static class NativePalette
        {
            private static bool Prefix(PlayerId id,ref Color __result) {
                if(Session.Role==Role.None || id!=PlayerId.PlayerThree)return true;
                __result=Color.white;return false;
            }
        }
        private static bool SameRgb(Color left, Color right)
        {
            const float tolerance = 1f / 255f;
            return Mathf.Abs(left.r-right.r)<tolerance && Mathf.Abs(left.g-right.g)<tolerance && Mathf.Abs(left.b-right.b)<tolerance;
        }
        private static readonly List<Owner> owners = new List<Owner>();
        private static readonly List<Swap> swaps = new List<Swap>();
        private static readonly List<SpriteRenderer> renderers = new List<SpriteRenderer>();
        private static readonly bool trace = !String.IsNullOrEmpty(Environment.GetEnvironmentVariable("CUPHEAD_ROSE_TRACE"));
        private static readonly Dictionary<int, string> previous = new Dictionary<int, string>();

        public static void Load()
        {
            string portrait = Path.Combine(Path.Combine(Paths.PluginPath, "CupheadOnline3P"), "third-player-sprite-sheet.png");
            if (Sheet == null && File.Exists(portrait))
            {
                Texture2D candidate = null;
                try
                {
                    byte[] bytes = File.ReadAllBytes(portrait);
                    candidate = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (!candidate.LoadImage(bytes) || candidate.width < 4 || candidate.height < 3)
                        throw new IOException("Invalid portrait sheet");
                    Sheet = candidate;
                }
                catch (Exception error)
                {
                    // The portrait is optional. Continue loading the animation
                    // library and multiplayer hooks even if the file is locked.
                    if (candidate != null) UnityEngine.Object.Destroy(candidate);
                    Plugin.Log.LogWarning("Mercy portrait unavailable: " + error.Message);
                }
            }
            CustomAnimationLibrary.Load();
            MercyArt.Load();
        }

        internal static void Track(Component root, PlayerId slot)
        {
            if (root == null || (uint)slot >= 3) return;
            PlayerPresentation.Track(root,slot);
            var entry = new Owner { root = root, slot = slot };
            for (int i = owners.Count - 1; i >= 0; --i)
                if (owners[i].root == root) { owners[i] = entry; return; }
            owners.Add(entry);
        }

        public static void Restore()
        {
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
            RoseResults.Tick();
            MercyArt.Advance();
            MercyEffects.Begin();

            for (int i = owners.Count - 1; i >= 0; --i)
            {
                Owner owner = owners[i];
                if (owner.root == null) { owners.RemoveAt(i); continue; }
                if (Session.Role == Role.Client)continue;
                if (!CharacterSelection.Custom(owner.slot)) continue;
                owner.root.GetComponentsInChildren<SpriteRenderer>(false, renderers);
                foreach (SpriteRenderer renderer in renderers)
                {
                    Sprite source = renderer.sprite, art;
                    if (!renderer.enabled || source == null || !CustomAnimationLibrary.TryGet(source, out art)) continue;
                    int phase;
                    art=MercyArt.Resolve(art,out phase);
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
                    if(phase!=0)MercyEffects.Frame(owner.root,renderer,phase);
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

        // A heart steal or late join plays on its own object, outside the player's hierarchy.
        [HarmonyPatch(typeof(PlayerJoinEffect), "Create")]
        private static class ReviveJoin { private static void Postfix(PlayerJoinEffect __result, PlayerId playerId) { Track(__result, playerId); } }

        // The cookie actor is created outside the player hierarchy. Both call sites are
        // synchronous, but only the caller knows which player owns this effect.
        [ThreadStatic] private static LevelPlayerController cookieOwner;

        [HarmonyPatch(typeof(LevelPlayerAnimationController), "StartChaliceIntroHold")]
        private static class CookieHold
        {
            private static void Prefix(LevelPlayerAnimationController __instance, out LevelPlayerController __state)
            {
                __state = cookieOwner;
                cookieOwner = __instance.player;
            }
            private static void Finalizer(LevelPlayerController __state) { cookieOwner = __state; }
        }

        [HarmonyPatch(typeof(LevelPlayerAnimationController), "ScaredChalice")]
        private static class CookieScared
        {
            private static void Prefix(LevelPlayerAnimationController __instance, out LevelPlayerController __state)
            {
                __state = cookieOwner;
                cookieOwner = __instance.player;
            }
            private static void Finalizer(LevelPlayerController __state) { cookieOwner = __state; }
        }

        [HarmonyPatch(typeof(LevelPlayerChaliceIntroAnimation), "Create")]
        private static class CookieActor
        {
            private static void Prefix(ref bool isMugman)
            {
                // Both tracks exist on this prefab. Mercy's portal follows the Cuphead track.
                if (cookieOwner != null && CharacterSelection.Custom(cookieOwner.id)) isMugman = false;
            }
            private static void Postfix(LevelPlayerChaliceIntroAnimation __result)
            {
                if (cookieOwner != null) Track(__result, cookieOwner.id);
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
        private static class Ghost { private static void Postfix(PlayerDeathEffect __result, PlayerId playerId) { Track(__result, playerId); GhostWatch.Track(__result,playerId); } }

        [HarmonyPatch(typeof(LevelPlayerDeathEffect), "Init", new Type[] { typeof(Vector2), typeof(PlayerId), typeof(bool) })]
        private static class DeathBody { private static void Postfix(LevelPlayerDeathEffect __instance, PlayerId id) { Track(__instance, id); } }
    }
}
