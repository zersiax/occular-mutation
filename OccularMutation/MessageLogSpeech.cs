using System.Collections.Generic;
using ConsoleLib.Console;
using XRL;
using XRL.Core;

namespace OccularMutation
{
    [HasModSensitiveStaticCache]
    internal static class MessageLogSpeech
    {
        private static readonly List<string> recent = new List<string>();

        [ModSensitiveCacheInit]
        public static void Register()
        {
            XRLCore.RegisterNewMessageLogEntryCallback(OnMessage);
        }

        private static void OnMessage(string message)
        {
            if (string.IsNullOrWhiteSpace(message) || message == "!clear") return;
            string text = VisibleText(message);
            lock (recent)
            {
                if (recent.Count >= 64) recent.RemoveAt(0);
                recent.Add(text);
            }
            GameManager.Instance?.uiQueue?.queueTask(() =>
            {
                SpeechWish.Announce(text, false);
            });
        }

        // Messages logged since the previous call, so turn summaries can avoid repeating them.
        internal static List<string> TakeRecent()
        {
            lock (recent)
            {
                var result = new List<string>(recent);
                recent.Clear();
                return result;
            }
        }

        internal static string VisibleText(string message)
        {
            // Qud uses a leading '#' to display a line without the usual log bullet.
            if (message.StartsWith("#")) message = message.Substring(1);
            return ColorUtility.StripFormatting(SpokenText.NameBits(message));
        }
    }
}
