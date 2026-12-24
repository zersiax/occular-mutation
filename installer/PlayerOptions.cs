using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;

namespace OccularMutationInstaller
{
    /// <summary>
    /// Qud's own options file. Qud runs a mod that contains scripts, such as Occular Mutation, only while its
    /// "Allow scripting mods" option is on, and a player without speech can't reach that option yet.
    /// </summary>
    internal static class PlayerOptions
    {
        internal const string EnableMods = "OptionEnableMods";
        internal const string AllowScripting = "OptionAllowCSMods";

        /// <summary>Qud's data folder for the current Windows user: LocalLow\Freehold Games\CavesOfQud.</summary>
        internal static string DataFolder()
        {
            var localLow = new Guid("A520A1A4-1780-4FF6-BD18-167343C5AF16");
            if (SHGetKnownFolderPath(ref localLow, 0, IntPtr.Zero, out IntPtr path) != 0)
                throw new IOException("Windows didn't report the LocalLow folder, where Caves of Qud keeps its options.");
            try { return Path.Combine(Marshal.PtrToStringUni(path), "Freehold Games", "CavesOfQud"); }
            finally { Marshal.FreeCoTaskMem(path); }
        }

        /// <summary>The options file Qud reads when it is started from Steam.</summary>
        internal static string DefaultFile() => Path.Combine(DataFolder(), "Local", "PlayerOptions.json");

        private static Dictionary<string, object> Read(string file, out bool broken)
        {
            broken = false;
            if (!File.Exists(file)) return null;
            try
            {
                if (new JavaScriptSerializer().DeserializeObject(File.ReadAllText(file)) is Dictionary<string, object> values) return values;
            }
            catch (ArgumentException) { } catch (InvalidOperationException) { }
            broken = true;
            return null;
        }

        private static bool On(Dictionary<string, object> values) => values != null
            && values.TryGetValue(AllowScripting, out var scripting) && scripting as string == "Yes"
            && (!values.TryGetValue(EnableMods, out var mods) || mods as string == "Yes");

        /// <summary>How the option is set now, in words for the summary.</summary>
        internal static string Describe(string file)
        {
            var values = Read(file, out bool broken);
            if (On(values)) return "on";
            if (broken) return "unreadable, the installer will write a new options file";
            return values != null && values.ContainsKey(AllowScripting) ? "off, the installer will turn it on" : "not set yet, the installer will turn it on";
        }

        /// <summary>
        /// Turns on mods and scripting mods and keeps every other option. A file Qud couldn't read either is saved in the backup
        /// folder and replaced. Returns false when both options were already on.
        /// </summary>
        internal static bool Enable(string file, string backupFolder)
        {
            var values = Read(file, out bool broken);
            if (On(values)) return false;
            if (File.Exists(file))
            {
                Directory.CreateDirectory(backupFolder);
                File.Copy(file, Path.Combine(backupFolder, "PlayerOptions.json"), true);
            }
            values = values ?? new Dictionary<string, object>();
            values[EnableMods] = "Yes";
            values[AllowScripting] = "Yes";
            // The same layout Qud writes: one option per line.
            var serializer = new JavaScriptSerializer();
            string text = "{\n" + string.Join(",\n", values.Select(v => serializer.Serialize(v.Key) + ":" + serializer.Serialize(v.Value))) + "\n}";
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string temporary = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.WriteAllText(temporary, text, new UTF8Encoding(false));
            try
            {
                if (File.Exists(file)) File.Replace(temporary, file, null);
                else File.Move(temporary, file);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
            return true;
        }

        [DllImport("shell32.dll")]
        private static extern int SHGetKnownFolderPath(ref Guid id, uint flags, IntPtr token, out IntPtr path);
    }
}
