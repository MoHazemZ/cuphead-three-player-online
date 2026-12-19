// C# 7.3, Cuphead.exe GOG 1.3.4 x64, BepInEx 5, Unity 2017.4.9f1. Synthetic saves only.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using CupheadOnline.Sync;

namespace BepInEx { internal static class Paths { public static string BepInExRootPath; } }
namespace HarmonyLib
{
    internal static class AccessTools
    {
        public static PropertyInfo Property(Type type, string name) { return type.GetProperty(name); }
    }
}
namespace UnityEngine
{
    internal enum RuntimePlatform { WindowsPlayer, OSXPlayer }
    internal static class Application { public static readonly RuntimePlatform platform = RuntimePlatform.WindowsPlayer; }
    internal static class Mathf { public static int Max(int a, int b) { return Math.Max(a, b); } }
}
internal sealed class OnlineManager
{
    public static readonly OnlineManager Instance = new OnlineManager();
    public object Interface { get { return this; } }
    public string SavePath { get; set; }
}
namespace CupheadOnline
{
    internal static class Plugin
    {
        public static class BackupSaves { public static bool Value = true; }
        public static class BackupsToKeep { public static int Value = 2; }
        public static class Log
        {
            public static int Warnings;
            public static void LogInfo(string message) {}
            public static void LogWarning(string message) { Warnings++; }
        }
    }
}
internal static class Program
{
    static void Require(bool ok, string reason) { if (!ok) throw new Exception(reason); }

    static void Main()
    {
        var root = Directory.CreateTempSubdirectory("cuphead-backup-check-");
        try
        {
            BepInEx.Paths.BepInExRootPath = root.FullName;
            string folder = Directory.CreateDirectory(Path.Combine(root.FullName, "fixture")).FullName;
            OnlineManager.Instance.SavePath = folder;
            string save = Path.Combine(folder, "slot.sav");
            string second = Path.Combine(folder, "extra.sav");
            string backups = SaveBackups.BackupRoot;
            string manual = Path.Combine(backups, "000-my-manual-backup");
            string mixed = Path.Combine(backups, "2000-01-01_12-00-00");
            string legacy = Path.Combine(backups, "2000-01-02_12-00-00");
            foreach (string path in new[]{manual, mixed, legacy})
            {
                Directory.CreateDirectory(path);
                File.WriteAllText(Path.Combine(path,"slot.sav"), "old");
            }
            File.WriteAllText(Path.Combine(mixed,"notes.txt"), "keep");
            File.WriteAllText(save, "first");
            File.WriteAllText(second, "same");
            SaveBackups.BackUp();
            Require(Directory.Exists(manual) && Directory.Exists(mixed), "cleanup touched an unrelated folder");
            SaveBackups.BackUp();
            Require(Directory.GetDirectories(backups).Length == 4, "unchanged saves should not rotate");
            File.WriteAllText(save, "second");
            SaveBackups.BackUp();
            Require(!Directory.Exists(legacy), "old dated backups should rotate");
            File.WriteAllText(save, "third");
            SaveBackups.BackUp();
            var versions = Directory.GetDirectories(backups).Where(path => path != manual && path != mixed)
                .Select(path => File.ReadAllText(Path.Combine(path,"slot.sav"))).OrderBy(value => value).ToArray();
            Require(versions.SequenceEqual(new[]{"second","third"}), "rapid writes did not retain two distinct versions");
            Require(File.ReadAllText(Path.Combine(manual,"slot.sav")) == "old" &&
                File.ReadAllText(Path.Combine(mixed,"notes.txt")) == "keep", "manual files changed");
            Require(CupheadOnline.Plugin.Log.Warnings == 0, "unexpected backup failure");
            File.WriteAllText(save, "fourth");
            using (File.Open(second, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                SaveBackups.BackUp();
            Require(CupheadOnline.Plugin.Log.Warnings == 1 && Directory.GetDirectories(backups).Length == 4,
                "unreadable input affected the last complete snapshot");
            // Keep an empty save and a mixed-case extension, but never rotate a .sav.old file.
            string mixedCase = Path.Combine(folder, "mixed.SAV");
            File.WriteAllText(mixedCase, "");
            File.WriteAllText(Path.Combine(folder, "notes.sav.old"), "not a save");
            byte[] blocks = new byte[8192 * 3 + 1];
            File.WriteAllBytes(save, blocks);
            SaveBackups.BackUp();
            var first = Directory.GetDirectories(backups).OrderBy(x=>x).ToArray();
            SaveBackups.BackUp();
            Require(first.SequenceEqual(Directory.GetDirectories(backups).OrderBy(x=>x)), "large unchanged save rotated");
            blocks[blocks.Length - 1] = 3;
            File.WriteAllBytes(save, blocks);
            SaveBackups.BackUp();
            var last = Directory.GetDirectories(backups).Except(first).Single();
            Require(File.ReadAllBytes(Path.Combine(last,"slot.sav")).SequenceEqual(blocks), "tail change was lost");
            Require(File.Exists(Path.Combine(last,"mixed.SAV")) && Directory.GetFiles(last).Length==3,
                "incorrect extension matching or missing zero-length file");
            Require(CupheadOnline.Plugin.Log.Warnings == 1, "extra backup warning");
            Console.WriteLine("PASS isolated rotation, deduplication, locked saves, multiblock comparisons, empty files and extension filtering");
        }
        finally { root.Delete(true); }
    }
}
