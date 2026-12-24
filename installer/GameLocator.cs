using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace OccularMutationInstaller
{
    /// <summary>
    /// Finds Caves of Qud in the Steam libraries and reports what is installed in a game folder.
    /// </summary>
    internal static class GameLocator
    {
        private const string SteamAppId = "333640";
        private const string DefaultFolderName = "Caves of Qud";

        /// <summary>Where the mod goes, relative to the game folder. Qud loads the mods in this folder before the player's own.</summary>
        internal const string ModFolder = "CoQ_Data/StreamingAssets/Mods/OccularMutation";

        /// <summary>
        /// Where versions up to 0.7.5 went, when the mod was called Qud Access. Its ID differs, so Qud would load both copies.
        /// </summary>
        internal const string FormerModFolder = "CoQ_Data/StreamingAssets/Mods/QudAccess";
        internal const string FormerName = "Qud Access";
        private const string FormerId = "QudAccess";

        /// <summary>True when the folder holds CoQ.exe and the game's data folder.</summary>
        internal static bool IsGame(string folder) => !string.IsNullOrWhiteSpace(folder)
            && File.Exists(Path.Combine(folder, "CoQ.exe"))
            && File.Exists(Path.Combine(folder, "CoQ_Data", "Managed", "Assembly-CSharp.dll"));

        /// <summary>True while Caves of Qud is running.</summary>
        internal static bool Running() => Process.GetProcessesByName("CoQ").Any(p => { p.Dispose(); return true; });

        /// <summary>The installed Occular Mutation version, or a short explanation when there is none.</summary>
        internal static string InstalledVersion(string folder)
        {
            string version = ManifestValue(Path.Combine(folder, ModFolder.Replace('/', '\\'), "manifest.json"), "Version");
            if (version != null) return version.Length > 0 ? version : "version unavailable";
            if (!HasFormerCopy(folder)) return "not installed";
            string former = ManifestValue(Path.Combine(folder, FormerModFolder.Replace('/', '\\'), "manifest.json"), "Version");
            return "not installed, but " + FormerName + " " + former + ", its former name, is. The installer replaces it";
        }

        /// <summary>True when the game folder still holds this mod under its former name.</summary>
        internal static bool HasFormerCopy(string folder) =>
            ManifestValue(Path.Combine(folder, FormerModFolder.Replace('/', '\\'), "manifest.json"), "ID") == FormerId;

        /// <summary>A string value from a mod manifest: null when the file is missing, empty when it can't be read.</summary>
        internal static string ManifestValue(string manifest, string name)
        {
            if (!File.Exists(manifest)) return null;
            try
            {
                var match = Regex.Match(File.ReadAllText(manifest), "\"" + name + "\"\\s*:\\s*\"([^\"]+)\"");
                return match.Success ? match.Groups[1].Value : "";
            }
            catch (IOException) { return ""; }
            catch (UnauthorizedAccessException) { return ""; }
        }

        /// <summary>The Steam library folders listed by a Steam installation, starting with Steam's own folder.</summary>
        internal static IEnumerable<string> Libraries(string steam)
        {
            yield return steam;
            string file = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
            if (!File.Exists(file)) yield break;
            string text;
            try { text = File.ReadAllText(file); } catch (IOException) { yield break; } catch (UnauthorizedAccessException) { yield break; }
            foreach (Match match in Regex.Matches(text, "\"(?:path|[0-9]+)\"\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase))
            {
                string path = match.Groups[1].Value.Replace("\\\\", "\\");
                if (Path.IsPathRooted(path)) yield return path;
            }
        }

        /// <summary>The game folder that a Steam library would use for Caves of Qud, from its app manifest when present.</summary>
        internal static string ManifestFolder(string library)
        {
            string manifest = Path.Combine(library, "steamapps", "appmanifest_" + SteamAppId + ".acf");
            string name = DefaultFolderName;
            if (File.Exists(manifest))
            {
                var match = Regex.Match(File.ReadAllText(manifest), "\"installdir\"\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase);
                if (match.Success) name = match.Groups[1].Value;
            }
            string common = Path.GetFullPath(Path.Combine(library, "steamapps", "common"));
            string target = Path.GetFullPath(Path.Combine(common, name));
            return target.StartsWith(common + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ? target : null;
        }

        /// <summary>Every Caves of Qud installation found in the Steam libraries.</summary>
        internal static string[] Find()
        {
            var roots = new List<string> { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam") };
            foreach (var location in new[] { new[] { "HKEY_CURRENT_USER\\Software\\Valve\\Steam", "SteamPath" }, new[] { "HKEY_LOCAL_MACHINE\\SOFTWARE\\WOW6432Node\\Valve\\Steam", "InstallPath" } })
            {
                string value = Registry.GetValue(location[0], location[1], null) as string;
                if (!string.IsNullOrWhiteSpace(value)) roots.Add(value.Replace('/', '\\'));
            }
            var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string library in roots.Where(Directory.Exists).SelectMany(Libraries).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                try { string folder = ManifestFolder(library); if (IsGame(folder)) found.Add(folder); }
                catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { }
            }
            return found.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToArray();
        }
    }
}
