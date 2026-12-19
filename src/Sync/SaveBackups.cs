// C# 7.3, Cuphead.exe GOG 1.3.4 x64, BepInEx 5, Unity 2017.4.9f1.
using System;
using System.Globalization;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using UnityEngine;

namespace CupheadOnline.Sync
{
    /// <summary>
    /// Copies Cuphead's save files to BepInEx/CupheadOnline/SaveBackups/&lt;date-time&gt;/ when an online session
    /// starts, keeping the newest few. Online play writes the host's slot exactly like local co-op; this is a cheap
    /// safety net in case anything goes wrong. A backup identical to the newest one is skipped.
    /// To restore: quit Cuphead and copy a backup's .sav files back into the save folder (logged on each backup).
    /// </summary>
    public static class SaveBackups
    {
        public static string BackupRoot
        {
            get { return Path.Combine(Path.Combine(BepInEx.Paths.BepInExRootPath, "CupheadOnline"), "SaveBackups"); }
        }

        /// <summary>The folder the game itself saves to (OnlineInterfaceSteam.SavePath), or the same rule rebuilt.</summary>
        public static string SaveFolder
        {
            get
            {
                try
                {
                    object iface = OnlineManager.Instance != null ? OnlineManager.Instance.Interface : null;
                    if (iface != null)
                    {
                        System.Reflection.PropertyInfo p = AccessTools.Property(iface.GetType(), "SavePath");
                        string path = p != null ? p.GetValue(iface, null) as string : null;
                        if (!string.IsNullOrEmpty(path)) return path;
                    }
                }
                catch (Exception) { } // fall back below
                if (Application.platform == RuntimePlatform.OSXPlayer)
                {
                    return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Library/Application Support/unity.Studio MDHR.Cuphead/Cuphead/");
                }
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Cuphead");
            }
        }

        public static void BackUp()
        {
            if (!Plugin.BackupSaves.Value) return;
            try
            {
                string folder = SaveFolder;
                if (!Directory.Exists(folder)) return;
                string[] saves = SaveFiles(folder);
                if (saves.Length == 0) return;
                Directory.CreateDirectory(BackupRoot);
                if (SameAsNewest(saves))
                {
                    Plugin.Log.LogInfo("Saves unchanged since the last backup");
                    return;
                }
                // A second guest may arrive in the same second. Publish only a
                // complete directory, never overwrite or merge an earlier snapshot.
                string stage = Path.Combine(BackupRoot, ".pending-" + Guid.NewGuid().ToString("N"));
                string target;
                Directory.CreateDirectory(stage);
                try
                {
                    foreach (string save in saves)
                        File.Copy(save, Path.Combine(stage, Path.GetFileName(save)));
                    // The cloud sync client may have rewritten a slot during
                    // the copy. Do not publish or prune until the set matches.
                    if (!MatchesFolder(SaveFiles(folder), stage))
                        throw new IOException("Save files changed while being copied. Previous backups were kept.");
                    DateTime stamp = DateTime.Now;
                    do
                    {
                        target = Path.Combine(BackupRoot, stamp.ToString(Stamp, CultureInfo.InvariantCulture));
                        stamp = stamp.AddTicks(1);
                    } while (Directory.Exists(target));
                    Directory.Move(stage, target);
                }
                catch
                {
                    // Only files staged by this attempt can be removed here.
                    foreach (string save in saves)
                        File.Delete(Path.Combine(stage, Path.GetFileName(save)));
                    Directory.Delete(stage);
                    throw;
                }
                Prune(target);
                Plugin.Log.LogInfo("Backed up " + saves.Length + " save file(s) from " + folder + " to " + target);
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning("Could not back up the saves: " + ex.Message);
            }
        }

        private static string[] SaveFiles(string folder)
        {
            // On older .NET runtimes "*.sav" can also match longer extensions.
            var files = new List<string>();
            foreach (string file in Directory.GetFiles(folder))
                if (string.Equals(Path.GetExtension(file), ".sav", StringComparison.OrdinalIgnoreCase))
                    files.Add(file);
            return files.ToArray();
        }

        private static bool SameAsNewest(string[] saves)
        {
            List<string> backups = Backups();
            return backups.Count != 0 && MatchesFolder(saves, backups[backups.Count - 1]);
        }

        private static bool MatchesFolder(string[] saves, string folder)
        {
            if (SaveFiles(folder).Length != saves.Length) return false;
            byte[] left = new byte[8192], right = new byte[8192];
            foreach (string save in saves)
            {
                string copy = Path.Combine(folder, Path.GetFileName(save));
                if (!File.Exists(copy)) return false;
                using (var source = File.OpenRead(save))
                using (var backup = File.OpenRead(copy))
                {
                    if (source.Length != backup.Length) return false;
                    long remaining = source.Length;
                    while (remaining > 0)
                    {
                        int n = (int)Math.Min(remaining, left.Length);
                        ReadBlock(source, left, n);
                        ReadBlock(backup, right, n);
                        for (int i = 0; i < n; i++) if (left[i] != right[i]) return false;
                        remaining -= n;
                    }
                }
            }
            return true;
        }

        /// <summary>Backup folders, oldest first (their names sort by time).</summary>
        private static List<string> Backups()
        {
            var folders = new List<string>();
            foreach (string folder in Directory.GetDirectories(BackupRoot))
                if (BackupFiles(folder) != null) folders.Add(folder);
            folders.Sort(StringComparer.Ordinal);
            return folders;
        }

        private const string Stamp = "yyyy-MM-dd_HH-mm-ss_fffffff";
        private static readonly string[] Formats = { Stamp, "yyyy-MM-dd_HH-mm-ss" };

        private static string[] BackupFiles(string folder)
        {
            DateTime stamp;
            if (!DateTime.TryParseExact(Path.GetFileName(folder), Formats, CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out stamp) ||
                (File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0) return null;
            string[] entries = Directory.GetFileSystemEntries(folder);
            if (entries.Length == 0) return null;
            foreach (string path in entries)
                if (!string.Equals(Path.GetExtension(path), ".sav", StringComparison.OrdinalIgnoreCase) ||
                    (File.GetAttributes(path) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
                    return null;
            return entries;
        }

        private static void Prune(string current)
        {
            List<string> folders = Backups();
            // Protect this successful backup even if the system clock moved back.
            folders.Remove(current);
            int keep = Mathf.Max(1, Plugin.BackupsToKeep.Value) - 1;
            for (int i = 0; i < folders.Count - keep; i++)
            {
                try
                {
                    string[] files = BackupFiles(folders[i]);
                    if (files == null) continue;
                    foreach (string file in files) File.Delete(file);
                    Directory.Delete(folders[i]);
                }
                catch (Exception ex) { Plugin.Log.LogWarning("Could not remove old backup " + folders[i] + ": " + ex.Message); }
            }
        }

        private static void ReadBlock(Stream source, byte[] bytes, int length)
        {
            int offset = 0;
            while (offset < length)
            {
                int n = source.Read(bytes, offset, length - offset);
                if (n == 0) throw new EndOfStreamException("Save file changed during comparison");
                offset += n;
            }
        }
    }
}
