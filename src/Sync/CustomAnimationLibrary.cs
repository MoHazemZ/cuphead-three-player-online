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

        public static bool TryGet(Sprite original, out Sprite art)
        {
            if (original.rect.width > 800 && original.name.StartsWith("mugman_super_beam_", StringComparison.OrdinalIgnoreCase)) { art = null; return false; }
            if (frames.TryGetValue(original.name, out art)) return true;
            if (original.name.IndexOf("super_beam_", StringComparison.OrdinalIgnoreCase) < 0) return false;
            return frames.TryGetValue(original.name + "#" + Mathf.RoundToInt(original.rect.width), out art);
        }

        public static void Load()
        {
            string dir = Path.Combine(Path.Combine(Paths.PluginPath, "CupheadOnline3P"), "RoseFrames");
            var textures = new Dictionary<string, Texture2D>();
            try
            {
                foreach (string line in File.ReadAllLines(Path.Combine(dir, "frames.tsv")))
                {
                    string[] f = line.Split('\t');
                    if (f.Length != 9) throw new IOException("Invalid frame record");
                    Texture2D tex;
                    if (!textures.TryGetValue(f[1], out tex))
                    {
                        tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                        if (!tex.LoadImage(File.ReadAllBytes(Path.Combine(dir, f[1])), true))
                            throw new IOException(f[1]);
                        tex.name = "Rose_" + f[1];
                        tex.filterMode = FilterMode.Bilinear;
                        tex.wrapMode = TextureWrapMode.Clamp;
                        textures.Add(f[1], tex);
                    }
                    Rect rect = new Rect(int.Parse(f[2]), int.Parse(f[3]), int.Parse(f[4]), int.Parse(f[5]));
                    Vector2 pivot = new Vector2(float.Parse(f[6], invariant), float.Parse(f[7], invariant));
                    Sprite sprite = Sprite.Create(tex, rect, pivot, float.Parse(f[8], invariant), 0, SpriteMeshType.FullRect);
                    sprite.name = "Rose_" + f[0];
                    frames.Add(f[0], sprite);
                }
                foreach (string line in File.ReadAllLines(Path.Combine(dir, "aliases.tsv")))
                {
                    string[] fields = line.Split('\t');
                    frames.Add(fields[0], frames[fields[1]]);
                }
                Plugin.Log.LogInfo("Rose animation library loaded " + frames.Count + " bindings from " + textures.Count + " pages");
            }
            catch (Exception ex)
            {
                foreach (Sprite sprite in frames.Values) UnityEngine.Object.Destroy(sprite);
                frames.Clear();
                foreach (var tex in textures.Values) UnityEngine.Object.Destroy(tex);
                Plugin.Log.LogError("Could not load Rose character art: " + ex);
            }
        }
    }
}
