using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;

namespace OccularMutationInstaller
{
    /// <summary>
    /// A file to install, staged on disk with its SHA-256.
    /// </summary>
    internal sealed class PackageFile
    {
        /// <summary>Path inside the game folder, with forward slashes.</summary>
        internal string Relative;
        /// <summary>Staged copy to install from.</summary>
        internal string Source;
        /// <summary>Lowercase hexadecimal SHA-256 of the staged copy.</summary>
        internal string Hash;
    }

    /// <summary>
    /// What an installation changed.
    /// </summary>
    internal sealed class InstallResult
    {
        internal int Changed, Unchanged, Removed;
        /// <summary>Folder holding the replaced files and an installation record, or null when nothing changed.</summary>
        internal string BackupFolder;
    }

    /// <summary>
    /// Stages the embedded mod files, then installs them with backups and rollback.
    /// </summary>
    internal static class InstallEngine
    {
        private const string PayloadPrefix = "payload/";
        private const string ChecksumFile = "SHA256SUMS.txt";
        private static readonly string Mod = GameLocator.ModFolder + "/";
        private static readonly string Former = GameLocator.FormerModFolder + "/";
        private static readonly string[] RequiredPayload = { Mod + "manifest.json", Mod + "SpeechProbe.cs", Mod + "Native/prism.dll", Mod + "README.md" };

        internal static string Hash(string path)
        {
            using (var stream = File.OpenRead(path))
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }

        /// <summary>Rejects paths that could leave the game folder or name a device.</summary>
        internal static string SafeRelative(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Contains("\\") || value.Contains(":") || value.StartsWith("/") || value.EndsWith("/"))
                throw new InvalidDataException("Unsafe installation path: " + value);
            var parts = value.Split('/');
            if (parts.Any(p => p == "" || p == "." || p == ".." || p.EndsWith(".") || p.EndsWith(" ") || p.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
                || Regex.IsMatch(p, @"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(\.|$)", RegexOptions.IgnoreCase)))
                throw new InvalidDataException("Unsafe installation path: " + value);
            return value;
        }

        /// <summary>True for the only place the installer may write: the mod's own folder.</summary>
        internal static bool Allowed(string path) => path.StartsWith(Mod, StringComparison.OrdinalIgnoreCase);

        /// <summary>True for the places the installer may remove files from: the mod's folder and its former folder.</summary>
        internal static bool Removable(string path) => Allowed(path) || path.StartsWith(Former, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Every file in the installed mod folder that this version doesn't have, and the whole copy under the mod's former
        /// name. Qud compiles every script in the folder, so a script left over from an earlier version would still run.
        /// </summary>
        internal static List<string> Obsolete(string folder, IEnumerable<PackageFile> package)
        {
            var keep = new HashSet<string>(package.Select(f => f.Relative), StringComparer.OrdinalIgnoreCase);
            return Installed(folder).Where(f => !keep.Contains(f)).Concat(FormerCopy(folder)).ToList();
        }

        /// <summary>The files of the copy under the mod's former name, if the game folder has one.</summary>
        internal static List<string> FormerCopy(string folder) =>
            GameLocator.HasFormerCopy(folder) ? Installed(folder, GameLocator.FormerModFolder) : new List<string>();

        /// <summary>The files in an installed mod folder, relative to the game folder. Linked folders are not followed.</summary>
        internal static List<string> Installed(string folder, string modFolder = GameLocator.ModFolder)
        {
            var found = new List<string>();
            string root = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar);
            string mod = Path.Combine(root, modFolder.Replace('/', Path.DirectorySeparatorChar));
            var pending = new Stack<string>();
            if (Directory.Exists(mod)) pending.Push(mod);
            while (pending.Count > 0)
            {
                string current = pending.Pop();
                if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("The Occular Mutation folder contains a symbolic link or junction. Remove it by hand first: " + current);
                foreach (string file in Directory.GetFiles(current))
                    found.Add(file.Substring(root.Length + 1).Replace(Path.DirectorySeparatorChar, '/'));
                foreach (string directory in Directory.GetDirectories(current)) pending.Push(directory);
            }
            return found.OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>
        /// Writes the mod files embedded in the installer to the staging folder and checks them against the embedded checksum list.
        /// </summary>
        internal static List<PackageFile> StagePayload(Assembly assembly, string staging, CancellationToken token)
        {
            if (Directory.Exists(staging)) throw new IOException("The staging folder already exists.");
            Directory.CreateDirectory(staging);
            var files = new Dictionary<string, PackageFile>(StringComparer.OrdinalIgnoreCase);
            foreach (string name in assembly.GetManifestResourceNames().Where(n => n.StartsWith(PayloadPrefix, StringComparison.Ordinal)))
            {
                token.ThrowIfCancellationRequested();
                string relative = SafeRelative(name.Substring(PayloadPrefix.Length).Replace('\\', '/'));
                if (files.ContainsKey(relative)) throw new InvalidDataException("Duplicate file in the installer: " + relative);
                if (relative != ChecksumFile && !Allowed(relative)) throw new InvalidDataException("Unexpected file in the installer: " + relative);
                string destination = Path.Combine(staging, relative.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                using (var input = assembly.GetManifestResourceStream(name))
                using (var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    input.CopyTo(output);
                files.Add(relative, new PackageFile { Relative = relative, Source = destination, Hash = Hash(destination) });
            }
            if (files.Count == 0) throw new InvalidDataException("This installer contains no Occular Mutation files. Download it again from the release page.");
            if (!files.TryGetValue(ChecksumFile, out var manifest)) throw new InvalidDataException("The installer has no checksum list. Download it again from the release page.");
            var declared = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string line in File.ReadAllLines(manifest.Source).Where(l => !string.IsNullOrWhiteSpace(l)))
            {
                var match = Regex.Match(line, @"^([a-fA-F0-9]{64})  (.+)$");
                if (!match.Success) throw new InvalidDataException("The installer's checksum list is damaged.");
                string path = SafeRelative(match.Groups[2].Value);
                if (!declared.Add(path) || path.Equals(ChecksumFile, StringComparison.OrdinalIgnoreCase)
                    || !files.TryGetValue(path, out var file) || !file.Hash.Equals(match.Groups[1].Value, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("A file in the installer failed its checksum: " + path + ". Download the installer again.");
            }
            if (declared.Count != files.Count - 1) throw new InvalidDataException("Some files in the installer are missing from its checksum list.");
            foreach (string required in RequiredPayload)
                if (!files.ContainsKey(required)) throw new InvalidDataException("The installer is missing " + required + ".");
            files.Remove(ChecksumFile);
            return files.Values.OrderBy(f => f.Relative, StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>
        /// Removes the mod's folder, and its folder under its former name, from the game folder, after backing up the files.
        /// The game and other mods stay.
        /// </summary>
        internal static InstallResult Remove(string folder, string backupRoot, CancellationToken token, IProgress<string> progress, Func<bool> gameRunning = null) =>
            Apply(new List<PackageFile>(), folder, backupRoot, false, token, progress, Installed(folder).Concat(FormerCopy(folder)), null, gameRunning);

        /// <summary>
        /// Deletes empty folders left in the mod's folder and its former folder. Qud lists any folder in its Mods folder as a
        /// mod, so an empty one under the former name would still appear.
        /// </summary>
        private static void Prune(string root)
        {
            foreach (string relative in new[] { GameLocator.ModFolder, GameLocator.FormerModFolder })
            {
                string mod = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
                if (!Directory.Exists(mod) || (File.GetAttributes(mod) & FileAttributes.ReparsePoint) != 0) continue;
                foreach (string dir in Directory.GetDirectories(mod, "*", SearchOption.AllDirectories).OrderByDescending(d => d.Length).Concat(new[] { mod }))
                    try { if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }

        private static string Target(string root, string relative, bool removal = false)
        {
            SafeRelative(relative);
            if (!(removal ? Removable(relative) : Allowed(relative))) throw new InvalidDataException("Unsupported installation file: " + relative);
            string target = Path.GetFullPath(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));
            if (!target.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("A file would leave the game folder.");
            string current = target;
            while (current != null && current.Length >= root.Length)
            {
                if ((File.Exists(current) || Directory.Exists(current)) && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("An installation path is a symbolic link or junction. Choose a game folder with ordinary folders: " + current);
                if (current.Equals(root, StringComparison.OrdinalIgnoreCase)) break;
                current = Path.GetDirectoryName(current);
            }
            return target;
        }

        private sealed class Change
        {
            internal string Destination, Backup;
            internal bool Removed;
            internal DateTime LastWrite;
            internal FileAttributes Attributes;
        }

        /// <summary>
        /// Installs the staged files into the game folder. Only missing or different files are written unless reinstall is set.
        /// Replaced and removed files are backed up first. If anything fails or is canceled, the files already touched are restored.
        /// </summary>
        internal static InstallResult Apply(List<PackageFile> package, string folder, string backupRoot, bool reinstall,
            CancellationToken token, IProgress<string> progress, IEnumerable<string> obsolete = null,
            Action<string> beforeWrite = null, Func<bool> gameRunning = null)
        {
            string root = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar);
            var running = gameRunning ?? GameLocator.Running;
            if (!GameLocator.IsGame(root)) throw new IOException("Choose the Caves of Qud folder that contains CoQ.exe.");
            if (running()) throw new IOException("Close Caves of Qud first.");
            var planned = new List<Tuple<PackageFile, string>>();
            var removals = new List<Tuple<string, string>>();
            int unchanged = 0;
            foreach (var file in package)
            {
                token.ThrowIfCancellationRequested();
                string target = Target(root, file.Relative);
                if (!File.Exists(file.Source) || Hash(file.Source) != file.Hash) throw new InvalidDataException("A staged file changed: " + file.Relative);
                if (!reinstall && File.Exists(target) && Hash(target) == file.Hash) { unchanged++; continue; }
                // Fails early, before anything is written, when a file is locked.
                if (File.Exists(target)) using (new FileStream(target, FileMode.Open, FileAccess.ReadWrite, FileShare.Read)) { }
                planned.Add(Tuple.Create(file, target));
            }
            foreach (string relative in obsolete ?? Enumerable.Empty<string>())
            {
                string target = Target(root, relative, removal: true);
                if (!File.Exists(target)) continue;
                using (new FileStream(target, FileMode.Open, FileAccess.ReadWrite, FileShare.Read)) { }
                removals.Add(Tuple.Create(relative, target));
            }
            if (planned.Count == 0 && removals.Count == 0) return new InstallResult { Unchanged = unchanged };
            if (Directory.Exists(backupRoot)) throw new IOException("A backup folder with this name already exists.");
            Directory.CreateDirectory(backupRoot);
            var changes = new List<Change>();
            var directories = new List<string>();
            try
            {
                foreach (var item in planned)
                {
                    token.ThrowIfCancellationRequested();
                    if (running()) throw new IOException("Caves of Qud was started. Close it and try again.");
                    string target = Target(root, item.Item1.Relative);
                    var change = new Change { Destination = target };
                    if (File.Exists(target))
                    {
                        change.LastWrite = File.GetLastWriteTimeUtc(target); change.Attributes = File.GetAttributes(target);
                        change.Backup = Path.Combine(backupRoot, item.Item1.Relative.Replace('/', Path.DirectorySeparatorChar));
                        Directory.CreateDirectory(Path.GetDirectoryName(change.Backup)); File.Copy(target, change.Backup, false);
                    }
                    var missing = new Stack<string>();
                    for (string current = Path.GetDirectoryName(target); !Directory.Exists(current); current = Path.GetDirectoryName(current)) missing.Push(current);
                    while (missing.Count > 0) { string dir = missing.Pop(); Directory.CreateDirectory(dir); directories.Add(dir); }
                    changes.Add(change);
                    beforeWrite?.Invoke(target);
                    File.Copy(item.Item1.Source, target, true);
                    if (Hash(target) != item.Item1.Hash) throw new IOException("Checking the installed file failed: " + item.Item1.Relative);
                    progress?.Report("Installed " + item.Item1.Relative);
                }
                foreach (var item in removals)
                {
                    token.ThrowIfCancellationRequested();
                    var change = new Change { Destination = item.Item2, Removed = true, LastWrite = File.GetLastWriteTimeUtc(item.Item2), Attributes = File.GetAttributes(item.Item2) };
                    change.Backup = Path.Combine(backupRoot, item.Item1.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(change.Backup)); File.Copy(item.Item2, change.Backup, false);
                    changes.Add(change);
                    beforeWrite?.Invoke(item.Item2);
                    File.Delete(item.Item2);
                    progress?.Report("Removed " + item.Item1);
                }
                File.WriteAllLines(Path.Combine(backupRoot, "installation.txt"),
                    new[] { "Game folder: " + root, "Completed: " + DateTime.UtcNow.ToString("o") }
                    .Concat(planned.Select(p => p.Item1.Hash + "  " + p.Item1.Relative))
                    .Concat(removals.Select(r => "removed  " + r.Item1)));
                Prune(root);
                return new InstallResult { Changed = planned.Count, Unchanged = unchanged, Removed = removals.Count, BackupFolder = backupRoot };
            }
            catch (Exception original)
            {
                var errors = new List<string>();
                foreach (var change in changes.AsEnumerable().Reverse())
                {
                    try
                    {
                        if (change.Backup == null) { if (File.Exists(change.Destination)) File.Delete(change.Destination); }
                        else
                        {
                            File.Copy(change.Backup, change.Destination, true);
                            File.SetLastWriteTimeUtc(change.Destination, change.LastWrite); File.SetAttributes(change.Destination, change.Attributes);
                        }
                    }
                    catch (Exception error) { errors.Add(error.Message); }
                }
                foreach (string dir in directories.AsEnumerable().Reverse())
                    try { if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir); } catch (IOException) { }
                if (errors.Count != 0) throw new IOException("Installation failed and some files could not be restored. Keep the backup at " + backupRoot + ". " + string.Join("; ", errors), original);
                if (original is OperationCanceledException) throw;
                if (original is UnauthorizedAccessException) throw new UnauthorizedAccessException("Windows denied access. The previous files were restored. Restart the installer as administrator and try again.", original);
                throw new IOException("Installation failed. The previous files were restored. " + original.Message, original);
            }
        }
    }
}
