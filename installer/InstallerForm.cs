using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Forms.Automation;

namespace OccularMutationInstaller
{
    /// <summary>
    /// Read-only status field whose changes screen readers announce politely.
    /// </summary>
    internal sealed class StatusBox : TextBox, IAutomationLiveRegion
    {
        public AutomationLiveSetting LiveSetting { get; set; } = AutomationLiveSetting.Polite;

        internal void AnnounceChange()
        {
            AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1);
            if (!AccessibilityObject.RaiseAutomationNotification(AutomationNotificationKind.Other, AutomationNotificationProcessing.MostRecent, Text))
                AccessibilityObject.RaiseLiveRegionChanged();
        }
    }

    /// <summary>
    /// The installer window: choose the game folder, then install, reinstall or uninstall.
    /// </summary>
    internal sealed class InstallerForm : Form
    {
        internal const string Title = "Occular Mutation Installer";
        private const string ManualUrl = "https://github.com/zersiax/occular-mutation#readme";

        private readonly ComboBox _folder = new ComboBox { Dock = DockStyle.Fill, AccessibleName = "Caves of Qud game folder", TabIndex = 1 };
        private readonly Button _browse = new Button { Text = "&Browse...", AutoSize = true, TabIndex = 2 };
        private readonly Button _detect = new Button { Text = "&Detect Steam folders", AutoSize = true, TabIndex = 3 };
        private readonly Label _summary = new Label { AutoSize = true, MaximumSize = new Size(760, 0) };
        private readonly Button _install = new Button { Text = "&Install or update", AutoSize = true, TabIndex = 0 };
        private readonly Button _reinstall = new Button { Text = "&Reinstall all files", AutoSize = true, TabIndex = 1 };
        private readonly Button _remove = new Button { Text = "&Uninstall", AutoSize = true, TabIndex = 2 };
        private readonly StatusBox _status = new StatusBox { ReadOnly = true, Multiline = true, Height = 52, Dock = DockStyle.Fill, AccessibleName = "Installation status", TabIndex = 3 };
        private readonly ProgressBar _progress = new ProgressBar { Dock = DockStyle.Fill, AccessibleName = "Progress", Height = 22 };
        private readonly ListBox _log = new ListBox { Dock = DockStyle.Fill, AccessibleName = "Progress log", HorizontalScrollbar = true, TabIndex = 4 };
        private readonly Button _manual = new Button { Text = "Open the &manual", AutoSize = true, TabIndex = 0 };
        private readonly Button _openLog = new Button { Text = "Open &log file", AutoSize = true, TabIndex = 1 };
        private readonly Button _admin = new Button { Text = "Restart as &administrator", AutoSize = true, Visible = false, TabIndex = 2 };
        private readonly Button _close = new Button { Text = "Close", AutoSize = true, TabIndex = 3 };
        private readonly string _dataRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OccularMutation", "Installer");
        private readonly string _version = Application.ProductVersion;
        private readonly string _options;
        private readonly string _optionsProblem;
        private string _logPath;
        private bool _busy;
        private CancellationTokenSource _cancellation;

        internal InstallerForm(string initialFolder, string optionsFile)
        {
            try { _options = optionsFile ?? PlayerOptions.DefaultFile(); }
            catch (Exception error) { _optionsProblem = error.Message; }
            Text = Title;
            AccessibleName = Text;
            Font = new Font("Segoe UI", 10);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(800, 590);
            MinimumSize = new Size(700, 580);
            StartPosition = FormStartPosition.CenterScreen;
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 1, RowCount = 9 };
            for (int row = 0; row < 5; row++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.Controls.Add(new Label { Text = "Install or update Occular Mutation " + _version, Font = new Font(Font, FontStyle.Bold), AutoSize = true }, 0, 0);
            layout.Controls.Add(new Label
            {
                Text = "Installs the screen reader mod into your Caves of Qud folder, and turns on Qud's \"Allow scripting mods\" option,\r\n"
                    + "which the mod needs to run. Close the game before you start. Your saves are not touched.",
                AutoSize = true,
                Margin = new Padding(3, 8, 3, 12)
            }, 0, 1);
            var actions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, TabIndex = 1 };
            actions.Controls.AddRange(new Control[] { _install, _reinstall, _remove });
            var pathRow = new TableLayoutPanel { ColumnCount = 4, AutoSize = true, Dock = DockStyle.Fill, TabIndex = 0 };
            pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            pathRow.Controls.Add(new Label { Text = "&Game folder:", AutoSize = true, Anchor = AnchorStyles.Left, TabIndex = 0 }, 0, 0);
            pathRow.Controls.Add(_folder, 1, 0); pathRow.Controls.Add(_browse, 2, 0); pathRow.Controls.Add(_detect, 3, 0);
            layout.Controls.Add(pathRow, 0, 2);
            layout.Controls.Add(_summary, 0, 3);
            layout.Controls.Add(actions, 0, 4);
            layout.Controls.Add(_status, 0, 5); layout.Controls.Add(_progress, 0, 6); layout.Controls.Add(_log, 0, 7);
            var footer = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, TabIndex = 5 };
            footer.Controls.AddRange(new Control[] { _manual, _openLog, _admin, _close });
            layout.Controls.Add(footer, 0, 8);
            Controls.Add(layout);
            AcceptButton = _install;
            CancelButton = _close;
            _folder.AccessibleDescription = "Choose a detected Steam installation or type the folder that contains CoQ.exe. Alt+G moves here.";
            _install.AccessibleDescription = "Installs Occular Mutation with the Prism speech library and turns on scripting mods. Only missing or changed files are written. Replaced files are backed up.";
            _reinstall.AccessibleDescription = "Writes every Occular Mutation file again, even those that already match. Use it to repair an installation.";
            _remove.AccessibleDescription = "Removes Occular Mutation from the game folder. Your saves and Qud's options are not touched.";
            _status.AccessibleDescription = "The current step and the result. Ctrl+A and Ctrl+C copy the text.";
            _log.AccessibleDescription = "Up and Down review the installation steps.";
            _install.Click += async (s, e) => await Run(t => Install(false, t));
            _reinstall.Click += async (s, e) => await Run(t => Install(true, t));
            _remove.Click += async (s, e) => await Run(Uninstall);
            _browse.Click += (s, e) => Browse();
            _detect.Click += (s, e) => Detect(true);
            _folder.TextChanged += (s, e) => RefreshSummary();
            _close.Click += (s, e) => { if (_busy) _cancellation.Cancel(); else Close(); };
            _manual.Click += (s, e) => Open(ManualUrl);
            _openLog.Click += (s, e) => { if (_logPath != null) Open(_logPath); };
            _admin.Click += (s, e) => RestartElevated();
            FormClosing += (s, e) =>
            {
                if (!_busy) return;
                e.Cancel = true; _cancellation.Cancel();
                SetStatus("Canceling. Waiting for the current step and any file restoration to finish.");
            };
            Shown += (s, e) =>
            {
                Detect(false);
                if (!string.IsNullOrWhiteSpace(initialFolder)) _folder.Text = initialFolder;
                Log(GameLocator.IsGame(Folder)
                    ? "Caves of Qud found in " + Folder + ". " + _summary.Text + " Press Enter to install."
                    : "Caves of Qud wasn't found in your Steam libraries. Type the folder that contains CoQ.exe, or choose Browse.");
                if (_install.Enabled) _install.Focus(); else _folder.Focus();
            };
            RefreshSummary();
        }

        private string Folder => _folder.Text.Trim().Trim('"');

        private void SetStatus(string message)
        {
            _status.Text = message;
            _status.AnnounceChange();
        }

        /// <summary>Adds a line to the log list and file, and announces it in the status field.</summary>
        private void Log(string message)
        {
            Record(message);
            SetStatus(message);
        }

        /// <summary>Adds a line to the log list and file without announcing it, for per-file steps.</summary>
        private void Record(string message)
        {
            string line = DateTime.Now.ToString("HH:mm:ss") + " " + message;
            _log.Items.Add(line);
            if (!_log.Focused) _log.TopIndex = Math.Max(0, _log.Items.Count - 1);
            if (_logPath != null) try { File.AppendAllText(_logPath, line + Environment.NewLine); } catch (IOException) { }
        }

        private string ScriptingSummary()
        {
            if (_options == null) return "Scripting mods: unknown. " + _optionsProblem;
            try { return "Scripting mods: " + PlayerOptions.Describe(_options) + "."; }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException) { return "Scripting mods: unknown, the options file couldn't be read."; }
        }

        private void RefreshSummary()
        {
            bool valid = false, installed = false;
            string text = "Choose the Caves of Qud folder.";
            try
            {
                valid = GameLocator.IsGame(Folder);
                if (valid)
                {
                    string current = GameLocator.InstalledVersion(Folder);
                    installed = current != "not installed";
                    text = "Occular Mutation in this folder: " + current + ". This installer: " + _version + ". " + ScriptingSummary();
                }
                else if (Folder.Length > 0) text = "This folder doesn't contain CoQ.exe.";
            }
            catch (ArgumentException) { } catch (IOException) { } catch (UnauthorizedAccessException) { text = "Access to this folder was denied."; }
            _summary.Text = text;
            _summary.AccessibleName = "Summary: " + text;
            _install.Enabled = _reinstall.Enabled = !_busy && valid;
            _remove.Enabled = !_busy && valid && installed;
            _browse.Enabled = _detect.Enabled = _folder.Enabled = !_busy;
            _openLog.Enabled = !_busy && _logPath != null;
        }

        private void Detect(bool announce)
        {
            try
            {
                var paths = GameLocator.Find(); _folder.Items.Clear(); _folder.Items.AddRange(paths);
                if (paths.Length > 0 && (!GameLocator.IsGame(Folder) || announce)) _folder.Text = paths[0];
                if (announce) Log(paths.Length == 0 ? "No Steam copy of Caves of Qud found. Type the game folder or choose Browse."
                    : "Found " + paths.Length + (paths.Length == 1 ? " Caves of Qud installation." : " Caves of Qud installations. Choose one in the game folder list."));
            }
            catch (Exception error) { Log("Automatic detection failed. Choose Browse to pick the game folder. " + error.Message); }
            RefreshSummary();
        }

        private void Browse()
        {
            using (var dialog = new FolderBrowserDialog { Description = "Choose the Caves of Qud folder, the one that contains CoQ.exe", ShowNewFolderButton = false, SelectedPath = Directory.Exists(Folder) ? Folder : "" })
                if (dialog.ShowDialog(this) == DialogResult.OK) _folder.Text = dialog.SelectedPath;
            Log(GameLocator.IsGame(Folder) ? _summary.Text : "Choose the game folder itself, the one that contains CoQ.exe.");
            _folder.Focus();
        }

        private async Task Run(Func<CancellationToken, Task> action)
        {
            if (_busy) return;
            _busy = true; _cancellation = new CancellationTokenSource(); _close.Text = "Cancel"; _admin.Visible = false;
            RefreshSummary();
            try
            {
                if (_logPath == null)
                {
                    string directory = Path.Combine(_dataRoot, "Logs"); Directory.CreateDirectory(directory);
                    _logPath = Path.Combine(directory, DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N") + ".log");
                }
                await action(_cancellation.Token);
            }
            catch (OperationCanceledException) { Log("Canceled. Any files this attempt replaced were restored."); _status.Focus(); }
            catch (Exception error)
            {
                Log(error.Message);
                _admin.Visible = error is UnauthorizedAccessException || error is SecurityException;
                MessageBox.Show(this, error.Message, Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
                _status.Focus();
            }
            finally { _busy = false; _cancellation.Dispose(); _cancellation = null; _close.Text = "Close"; RefreshSummary(); }
        }

        private async Task Install(bool reinstall, CancellationToken token)
        {
            string target = Folder;
            if (!GameLocator.IsGame(target)) throw new IOException("Choose the Caves of Qud folder first. It contains CoQ.exe.");
            if (GameLocator.Running()) throw new IOException("Close Caves of Qud first.");
            if (_options == null) throw new IOException("Qud's options folder couldn't be found, so scripting mods can't be turned on. " + _optionsProblem);
            _progress.Value = 0;
            await WithWorkFolder(async work =>
            {
                Log("Checking the Occular Mutation files in this installer.");
                var package = await Task.Run(() => InstallEngine.StagePayload(typeof(InstallEngine).Assembly, Path.Combine(work, "payload"), token), token);
                string backup = Path.Combine(_dataRoot, "Backups", DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N"));
                Log("Installing Occular Mutation " + _version + " into " + target + ".");
                var steps = new Progress<string>(Record);
                bool former = GameLocator.HasFormerCopy(target);
                var result = await Task.Run(() => InstallEngine.Apply(package, target, backup, reinstall, token, steps, InstallEngine.Obsolete(target, package)), token);
                if (former) Record("Removed " + GameLocator.FormerName + ", the earlier name of this mod, from the game folder.");
                if (result.BackupFolder != null) Record("Previous files and the installation record: " + result.BackupFolder);
                bool enabled;
                try { enabled = await Task.Run(() => PlayerOptions.Enable(_options, Path.Combine(backup, "options")), token); }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
                {
                    throw new IOException("The Occular Mutation files are installed, but Allow scripting mods couldn't be turned on in " + _options
                        + ", so the mod won't run yet. Run the installer again. " + error.Message, error);
                }
                Record(enabled ? "Turned on Allow scripting mods in " + _options + "." : "Allow scripting mods was already on.");
                foreach (string copy in OtherCopies(false))
                    Record("Another copy of Occular Mutation is in " + copy + ". Caves of Qud uses the copy in the game folder and skips that one. You can delete it.");
                string[] formerCopies = OtherCopies(true);
                foreach (string copy in formerCopies)
                    Record("A copy of " + GameLocator.FormerName + ", the earlier name of this mod, is in " + copy + ". Caves of Qud would load it as well and speak everything twice. Delete that folder.");
                string message = result.Changed == 0 && result.Removed == 0 && !enabled
                    ? "Occular Mutation " + _version + " is already installed and every file matches. Nothing needed to change."
                    : "Occular Mutation " + _version + " is installed. " + result.Changed + " files written, " + result.Unchanged + " already matched"
                        + (result.Removed > 0 ? ", " + result.Removed + " from an earlier version removed." : ".")
                        + " Start your screen reader, then start Caves of Qud through Steam.";
                _progress.Value = 100;
                Log(message);
                if (formerCopies.Length > 0)
                    message += " Also delete " + string.Join(" and ", formerCopies) + ", an old copy of " + GameLocator.FormerName + ", or you'll hear everything twice.";
                MessageBox.Show(this, message, "Occular Mutation installed", MessageBoxButtons.OK,
                    formerCopies.Length > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
                _status.Focus();
            });
        }

        /// <summary>
        /// Copies of the mod in the player's own Mods folders, which a manual installation may have left: under its current
        /// name, or under its former name.
        /// </summary>
        private string[] OtherCopies(bool former)
        {
            try
            {
                string data = Path.GetDirectoryName(Path.GetDirectoryName(_options));
                string name = Path.GetFileName((former ? GameLocator.FormerModFolder : GameLocator.ModFolder).Replace('/', Path.DirectorySeparatorChar));
                return new[] { Path.Combine(data, "Mods", name), Path.Combine(data, "Local", "Mods", name) }.Where(Directory.Exists).ToArray();
            }
            catch (Exception error) when (error is IOException || error is ArgumentException || error is UnauthorizedAccessException) { return new string[0]; }
        }

        /// <summary>Runs an action with a temporary folder that is deleted afterwards.</summary>
        private static async Task WithWorkFolder(Func<string, Task> action)
        {
            string workRoot = Path.Combine(Path.GetTempPath(), "OccularMutation-Installer");
            string work = Path.Combine(workRoot, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(work);
            try { await action(work); }
            finally
            {
                // The work folder was created by this attempt and holds no links.
                string full = Path.GetFullPath(work);
                if (full.StartsWith(Path.GetFullPath(workRoot) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    try { Directory.Delete(full, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }

        private async Task Uninstall(CancellationToken token)
        {
            string target = Folder;
            if (MessageBox.Show(this, "Remove Occular Mutation from " + target + "?", Title, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            string backup = Path.Combine(_dataRoot, "Backups", DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N"));
            Log("Removing Occular Mutation from " + target + ".");
            var steps = new Progress<string>(Record);
            var result = await Task.Run(() => InstallEngine.Remove(target, backup, token, steps), token);
            string message = result.Removed == 0 ? "No Occular Mutation files were found. Nothing was changed."
                : "Occular Mutation is removed. Qud's Allow scripting mods option was left as it was.";
            if (result.BackupFolder != null) Record("The removed files were saved in: " + result.BackupFolder);
            Log(message);
            MessageBox.Show(this, message, Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
            _status.Focus();
        }

        private void RestartElevated()
        {
            string Encode(string value) => Convert.ToBase64String(Encoding.UTF8.GetBytes(value));
            string arguments = "--folder64 " + Encode(Folder) + (_options != null ? " --options64 " + Encode(_options) : "");
            try
            {
                Process.Start(new ProcessStartInfo(Application.ExecutablePath, arguments) { UseShellExecute = true, Verb = "runas" });
                Close();
            }
            catch (System.ComponentModel.Win32Exception error) { Log("The administrator restart was canceled or isn't available. " + error.Message); }
        }

        private void Open(string path)
        {
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
            catch (Exception error) { MessageBox.Show(this, error.Message, "Can't open", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }
    }
}
