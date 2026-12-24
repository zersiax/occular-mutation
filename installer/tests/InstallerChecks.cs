using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using OccularMutationInstaller;

internal static class InstallerChecks
{
    private static int _failed;

    private static void Check(string name, bool passed)
    {
        Console.WriteLine((passed ? "ok      " : "FAILED  ") + name);
        if (!passed) _failed++;
    }

    private static string Error(Action action)
    {
        try { action(); return null; } catch (Exception error) { return error.Message; }
    }

    private static int Main(string[] args)
    {
        string root = Path.Combine(Path.GetTempPath(), "OccularMutation-Checks-" + Guid.NewGuid().ToString("N"));
        string game = Path.Combine(root, "game");
        Directory.CreateDirectory(Path.Combine(game, "CoQ_Data", "Managed"));
        try
        {
            File.WriteAllText(Path.Combine(game, "CoQ.exe"), "game");
            Check("an incomplete game folder is refused", !GameLocator.IsGame(game));
            File.WriteAllText(Path.Combine(game, "CoQ_Data", "Managed", "Assembly-CSharp.dll"), "code");
            Check("a game folder is recognised", GameLocator.IsGame(game));
            string InGame(string path) => Path.Combine(game, path.Replace('/', '\\'));
            string mod = InGame(GameLocator.ModFolder);
            var token = CancellationToken.None;
            Func<bool> closed = () => false;
            var package = InstallEngine.StagePayload(Assembly.LoadFrom(Path.GetFullPath(args[0])), Path.Combine(root, "payload"), token);
            Check("the payload holds only the mod folder", package.All(f => f.Relative.StartsWith(GameLocator.ModFolder + "/")));
            int backup = 0;
            string Backup() => Path.Combine(root, "backup" + ++backup);
            InstallResult Install(Action<string> beforeWrite = null, Func<bool> running = null) =>
                InstallEngine.Apply(package, game, Backup(), false, token, null, InstallEngine.Obsolete(game, package), beforeWrite, running ?? closed);

            Check("a running game is refused", Error(() => Install(null, () => true)) != null && !Directory.Exists(mod));
            int writes = 0;
            Check("a failed install leaves nothing behind", Error(() => Install(p => { if (++writes == 5) throw new IOException("test"); })) != null
                && !Directory.Exists(Path.Combine(game, "CoQ_Data", "StreamingAssets")));

            var first = Install();
            Check("every file is installed", first.Changed == package.Count && package.All(f => InstallEngine.Hash(InGame(f.Relative)) == f.Hash));
            Check("the installed version is read", GameLocator.InstalledVersion(game) == FileVersion(args[0]));
            Check("a second install changes nothing", Install().Changed == 0);
            File.WriteAllText(Path.Combine(mod, "Native", "prism.dll"), "damaged");
            Check("a damaged file is repaired", Install().Changed == 1);
            File.WriteAllText(Path.Combine(mod, "OldFeature.cs"), "// from an earlier version");
            Directory.CreateDirectory(Path.Combine(mod, "Old"));
            File.WriteAllText(Path.Combine(mod, "Old", "Gone.cs"), "// from an earlier version");
            var update = Install();
            Check("scripts from an earlier version are removed", update.Removed == 2 && !File.Exists(Path.Combine(mod, "OldFeature.cs")) && !Directory.Exists(Path.Combine(mod, "Old")));

            string former = InGame(GameLocator.FormerModFolder);
            void MakeFormer(string id)
            {
                Directory.CreateDirectory(Path.Combine(former, "Sounds"));
                File.WriteAllText(Path.Combine(former, "manifest.json"), "{\n  \"ID\": \"" + id + "\",\n  \"Version\": \"0.7.5\"\n}");
                File.WriteAllText(Path.Combine(former, "SpeechWish.cs"), "// the former mod");
                File.WriteAllText(Path.Combine(former, "Sounds", "step.wav"), "sound");
            }
            MakeFormer("SomethingElse");
            Check("a folder of that name with another mod's ID is not a former copy", !GameLocator.HasFormerCopy(game) && Install().Removed == 0 && File.Exists(Path.Combine(former, "SpeechWish.cs")));
            Directory.Delete(former, true);
            MakeFormer("QudAccess");
            Directory.Delete(mod, true);
            Check("the former copy is reported", GameLocator.InstalledVersion(game).Contains("Qud Access 0.7.5"));
            writes = 0;
            Check("a failed update keeps the former copy", Error(() => Install(p => { if (++writes == package.Count + 2) throw new IOException("test"); })) != null
                && File.ReadAllText(Path.Combine(former, "SpeechWish.cs")) == "// the former mod" && File.Exists(Path.Combine(former, "manifest.json")) && !Directory.Exists(mod));
            var renamed = Install();
            Check("the former copy is replaced", renamed.Changed == package.Count && renamed.Removed == 3 && !Directory.Exists(former)
                && GameLocator.InstalledVersion(game) == FileVersion(args[0]));

            string options = Path.Combine(root, "data", "Local", "PlayerOptions.json");
            Check("missing options are described", PlayerOptions.Describe(options).StartsWith("not set yet"));
            Check("missing options are created", PlayerOptions.Enable(options, Backup()) && PlayerOptions.Describe(options) == "on");
            Check("options that are on stay as they are", !PlayerOptions.Enable(options, Backup()));
            File.WriteAllText(options, "{\n\"OptionEnableMods\":\"Yes\",\n\"OptionAllowCSMods\":\"No\",\n\"OptionMasterVolume\":\"40\",\n\"AbilityListOrder\":\"A,B\"\n}");
            Check("scripting turned off is described", PlayerOptions.Describe(options).StartsWith("off"));
            string kept = Backup();
            Check("scripting is turned on", PlayerOptions.Enable(options, kept) && PlayerOptions.Describe(options) == "on");
            string text = File.ReadAllText(options);
            Check("other options are kept", text.Contains("\"OptionMasterVolume\":\"40\"") && text.Contains("\"AbilityListOrder\":\"A,B\"") && text.StartsWith("{\n\"OptionEnableMods\""));
            Check("the earlier options are backed up", File.ReadAllText(Path.Combine(kept, "PlayerOptions.json")).Contains("\"OptionAllowCSMods\":\"No\""));
            File.WriteAllText(options, "{ not json");
            Check("unreadable options are described", PlayerOptions.Describe(options).StartsWith("unreadable"));
            Check("unreadable options are replaced", PlayerOptions.Enable(options, Backup()) && PlayerOptions.Describe(options) == "on");

            File.WriteAllText(Path.Combine(game, "CoQ_Data", "StreamingAssets", "Mods", "Other.txt"), "another mod");
            MakeFormer("QudAccess");
            var removed = InstallEngine.Remove(game, Backup(), token, null, closed);
            Check("uninstall removes only the mod, under both names", removed.Removed == package.Count + 3 && !Directory.Exists(mod) && !Directory.Exists(former)
                && File.Exists(Path.Combine(game, "CoQ_Data", "StreamingAssets", "Mods", "Other.txt")));
            Check("uninstall leaves the options alone", PlayerOptions.Describe(options) == "on");
        }
        finally { Directory.Delete(root, true); }
        return _failed;
    }

    private static string FileVersion(string installer)
    {
        var version = Version.Parse(System.Diagnostics.FileVersionInfo.GetVersionInfo(installer).ProductVersion);
        return version.Major + "." + version.Minor + "." + version.Build;
    }
}
