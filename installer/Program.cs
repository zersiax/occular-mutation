using System;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace QudAccessInstaller
{
    /// <summary>
    /// Entry point of the Qud Access installer.
    /// </summary>
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            // Use the current Windows Forms accessibility behaviour, including UI Automation notifications.
            AppContext.SetSwitch("Switch.UseLegacyAccessibilityFeatures", false);
            AppContext.SetSwitch("Switch.UseLegacyAccessibilityFeatures.2", false);
            AppContext.SetSwitch("Switch.UseLegacyAccessibilityFeatures.3", false);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var mutex = new Mutex(false, @"Local\QudAccessInstaller"))
            {
                bool acquired;
                try { acquired = mutex.WaitOne(TimeSpan.FromSeconds(5)); }
                catch (AbandonedMutexException) { acquired = true; }
                if (!acquired)
                {
                    MessageBox.Show("The Qud Access installer is already running.", InstallerForm.Title);
                    return;
                }
                try
                {
                    // An administrator restart passes the chosen game folder and the player's own options file along,
                    // because the administrator account can be a different user with options of its own.
                    string folder = null, options = null;
                    for (int i = 0; i + 1 < args.Length; i += 2)
                    {
                        string value;
                        try { value = Encoding.UTF8.GetString(Convert.FromBase64String(args[i + 1])); } catch (FormatException) { continue; }
                        if (args[i] == "--folder64") folder = value;
                        else if (args[i] == "--options64") options = value;
                    }
                    Application.Run(new InstallerForm(folder, options));
                }
                finally { mutex.ReleaseMutex(); }
            }
        }
    }
}
