// C# 7.3; Cuphead 1.3.4 GOG x64, BepInEx 5, Unity 2017.4.9.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BepInEx;
using UnityEngine;

namespace CupheadOnline.Sync
{
    public static class CustomAnimationLibrary
    {
        private static readonly Dictionary<string, Sprite> frames = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        private static readonly CultureInfo invariant = CultureInfo.InvariantCulture;
        internal static Sprite IdlePortrait
        {
            get
            {
                Sprite idle;
                return frames.TryGetValue("cuphead_idle_0001", out idle) ? idle : null;
            }
        }
        internal static bool HasResults { get { return frames.ContainsKey("winscreen_ch_0001"); } }

        public static bool TryGet(Sprite original, out Sprite art)
        {
            art = null;
            if (original == null) return false;
            string key = original.name;
            if (String.IsNullOrEmpty(key) || key.StartsWith("Rose_", StringComparison.Ordinal)) return false;
            if (key.EndsWith("(Clone)", StringComparison.Ordinal)) key = key.Substring(0,key.Length-7).TrimEnd();
            // The beam and its caster share frame names. Never paint Mercy over the long beam.
            if (key.IndexOf("super_beam_", StringComparison.Ordinal) >= 0)
            {
                int width = Mathf.RoundToInt(original.rect.width);
                if (width > 800) return false;
                if (frames.TryGetValue(key + "#" + width, out art)) return art != null;
            }
            return frames.TryGetValue(key, out art) && art != null;
        }

        // Two back-facing idle strips include walking poses and a turn to a
        // different direction. Keep both soles down and the same view through
        // the loop. Do this before resolving aliases for the other rig.
        private static void SetStandingPose(string direction,int from,int to)
        {
            string key="cuphead_world_map_"+direction+"_idle_000";
            Sprite old,pose;
            if (!frames.TryGetValue(key+from,out old) || !frames.TryGetValue(key+to,out pose)) return;
            frames[key+from]=pose;
            UnityEngine.Object.Destroy(old);
        }

        // In the DLC swap intro the departing character is baked into the portal.
        // Keep Mercy's hand in the opening, then close it along the native sprite's
        // measured path. The shatter effect starting at 0065 still belongs to the game.
        private static void AddPortalFrames()
        {
            const string prefix = "mc_reg_intro_cuphead_";
            Sprite portal;
            if (!frames.TryGetValue(prefix + "0046", out portal)) return;
            int[] heights = {156,128,90,55,31,31,25};
            for (int i=47; i<=64; i++)
            {
                string key = prefix + i.ToString("D4",invariant);
                if (frames.ContainsKey(key)) continue;
                if (i < 58) { frames.Add(key,portal); continue; }
                float ppu = portal.pixelsPerUnit * 171f / heights[i-58];
                var rect = portal.rect;
                var pivot = new Vector2(.5f + 44f*ppu/rect.width, .5f - 318f*ppu/rect.height);
                var closing = Sprite.Create(portal.texture,rect,pivot,ppu,0,SpriteMeshType.FullRect);
                closing.name = "Rose_" + key;
                frames.Add(key,closing);
            }
        }

        public static void Load()
        {
            if (frames.Count != 0) return;
            string dir = Path.Combine(Path.Combine(Paths.PluginPath, "CupheadOnline3P"), "RoseFrames");
            var textures = new Dictionary<string, Texture2D>();
            try
            {
                foreach (string line in File.ReadAllLines(Path.Combine(dir, "frames.tsv")))
                {
                    string[] f = line.Split('\t');
                    if (f.Length != 9) throw new IOException("Invalid frame record");
                    if (f[0].Length == 0 || frames.ContainsKey(f[0]) || Path.GetFileName(f[1]) != f[1] ||
                        !f[1].EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                        throw new IOException("Invalid or duplicate frame " + f[0]);
                    Texture2D tex;
                    if (!textures.TryGetValue(f[1], out tex))
                    {
                        tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                        textures.Add(f[1], tex); // Own the texture before the first read or decode can fail.
                        if (!tex.LoadImage(File.ReadAllBytes(Path.Combine(dir, f[1])), true))
                            throw new IOException(f[1]);
                        tex.name = "Rose_" + f[1];
                        tex.filterMode = FilterMode.Bilinear;
                        tex.wrapMode = TextureWrapMode.Clamp;
                    }
                    Rect rect = new Rect(int.Parse(f[2]), int.Parse(f[3]), int.Parse(f[4]), int.Parse(f[5]));
                    Vector2 pivot = new Vector2(float.Parse(f[6], invariant), float.Parse(f[7], invariant));
                    float ppu = float.Parse(f[8], invariant);
                    if (rect.width <= 0 || rect.height <= 0 || rect.x < 0 || rect.y < 0 ||
                        rect.xMax > tex.width || rect.yMax > tex.height ||
                        !(ppu > 0) || float.IsInfinity(ppu) || float.IsNaN(pivot.x) || float.IsNaN(pivot.y) ||
                        float.IsInfinity(pivot.x) || float.IsInfinity(pivot.y))
                        throw new IOException("Invalid bounds, pivot or scale for " + f[0]);
                    Sprite sprite = Sprite.Create(tex, rect, pivot, ppu, 0, SpriteMeshType.FullRect);
                    sprite.name = "Rose_" + f[0];
                    frames.Add(f[0], sprite);
                }
                SetStandingPose("up",4,2);
                SetStandingPose("up",5,1);
                SetStandingPose("diag_up",1,3);
                SetStandingPose("diag_up",2,3);
                SetStandingPose("diag_up",5,4);
                AddPortalFrames();
                foreach (string line in File.ReadAllLines(Path.Combine(dir, "aliases.tsv")))
                {
                    string[] fields = line.Split('\t');
                    if (fields.Length != 2 || fields[0].Length == 0 || frames.ContainsKey(fields[0]) || !frames.ContainsKey(fields[1]))
                        throw new IOException("Invalid or duplicate alias " + fields[0]);
                    frames.Add(fields[0], frames[fields[1]]);
                }
                Plugin.Log.LogInfo("Mercy animation library loaded " + frames.Count + " bindings from " + textures.Count + " pages");
            }
            catch (Exception ex)
            {
                foreach (Sprite sprite in new HashSet<Sprite>(frames.Values)) UnityEngine.Object.Destroy(sprite);
                frames.Clear();
                foreach (var tex in textures.Values) UnityEngine.Object.Destroy(tex);
                Plugin.Log.LogError("Could not load Mercy character art: " + ex);
            }
        }
    }
}
