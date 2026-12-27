using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using XRL;
using XRL.Wish;

namespace OccularMutation
{
    [HasWishCommand]
    public static class SpeechWish
    {
        private static SpeechProbe session;
        private static DateTime retryAfter;
        private static bool quitting;
        private static string lastPhrase;
        private static readonly List<KeyValuePair<DateTime, string>> queued = new List<KeyValuePair<DateTime, string>>();
        private static readonly TimeSpan unheardFor = TimeSpan.FromSeconds(0.4);

        [WishCommand(Command = "occularmutation-speech-test")]
        public static void TestSpeech()
        {
            GameManager.Instance.uiQueue.queueTask(() => Announce(SpeechProbe.TestPhrase, true));
        }

        // All callers deliver on Qud's UI thread, including queued game-log callbacks.
        // A line that stops mattering once anything else is said, such as world generation progress, is not carried.
        // A message popup reads what came just before it first, so that its button is heard last.
        internal static bool Announce(string phrase, bool interrupt, bool carry = true, bool unheardFirst = false)
        {
            if (quitting || string.IsNullOrWhiteSpace(phrase) || DateTime.UtcNow < retryAfter) return false;
            try
            {
                if (session == null)
                {
                    SpeechProbe.Load(Path.Combine(ModManager.GetMod(typeof(SpeechWish).Assembly).Path, "Native"));
                    session = new SpeechProbe();
                    Application.quitting -= Shutdown;
                    Application.quitting += Shutdown;
                    Debug.Log("[OccularMutation] Speech backend: " + session.Backend);
                }
                phrase = SpokenText.ForOutput(phrase);
                var now = DateTime.UtcNow;
                queued.RemoveAll(line => now - line.Key > unheardFor);
                if (interrupt) phrase = WithUnheard(phrase, queued.ConvertAll(line => line.Value), unheardFirst);
                session.Speak(phrase, interrupt);
                // An urgent line must be heard out, so nothing about the surroundings may cut it off.
                if (interrupt) otherSince = DateTime.MinValue;
                else if (otherSince == null) otherSince = now;
                if (!interrupt && carry) queued.Add(new KeyValuePair<DateTime, string>(now, phrase));
                lastPhrase = phrase;
                return true;
            }
            catch (Exception error)
            {
                session?.Dispose();
                session = null;
                retryAfter = DateTime.UtcNow.AddSeconds(1);
                Debug.LogWarning("[OccularMutation] Speech unavailable: " + error.Message);
                return false;
            }
        }

        // When something else was first said after the last line about the surroundings, or null if nothing was.
        private static DateTime? otherSince = DateTime.MinValue;

        // Each step can describe the surroundings anew. The new line cuts off the last one, which is about a square the
        // player has left, but waits its turn behind anything else that may still be being read.
        // A line about danger or the shape of the place is heard out, unless another of them replaces it.
        internal static void AnnounceSurroundings(string phrase, bool important)
        {
            var now = DateTime.UtcNow;
            bool cut = (otherSince == null || now - otherSince.Value <= unheardFor) && (important || now >= importantUntil);
            if (!Announce(phrase, cut, carry: false, unheardFirst: true)) return;
            otherSince = null;
            if (important) importantUntil = now + TimeSpan.FromSeconds(Math.Min(3, phrase.Length / 20.0));
        }

        // When the last important line has most likely been read, at about 20 letters a second.
        private static DateTime importantUntil;

        // One action often logs a message or shows a tutorial prompt and then moves focus a few
        // milliseconds later. The focus line interrupts, so it carries what nobody had time to hear.
        internal static string WithUnheard(string phrase, List<string> unheard, bool first)
        {
            string before = null, after = phrase;
            foreach (var line in unheard)
                if (phrase.IndexOf(line.Trim(), StringComparison.OrdinalIgnoreCase) < 0)
                {
                    if (first) before = SpokenText.Join(before, line);
                    else after = SpokenText.Join(after, line);
                }
            return SpokenText.Join(before, after);
        }

        [HarmonyLib.HarmonyPatch(typeof(XRL.UI.Framework.FrameworkUnityController), nameof(XRL.UI.Framework.FrameworkUnityController.Update))]
        internal static class SpeechReview
        {
            [HarmonyLib.HarmonyPostfix]
            private static void Repeat()
            {
                if (!Application.isFocused || !ControlManager.GetButtonDown("OccularMutationRepeat", skipTutorialCheck: true)) return;
                var tutorial = TutorialSpeech.CurrentPrompt();
                var dialog = PopupSpeech.CurrentPrompt();
                var guidance = GameManager.Instance?.CurrentGameView == XRL.UI.Options.StageViewID ? NearbyNavigation.Review(XRL.The.PlayerCell) : null;
                var message = SpokenText.Join(tutorial, dialog, dialog == null ? ItemMenuSpeech.CurrentFocus() : null, guidance,
                    dialog == null ? SifrahSpeech.CurrentPrompt() : null);
                Announce(message.Length > 0 ? message : lastPhrase, true);
            }
        }
        private static void Shutdown()
        {
            quitting = true;
            session?.Dispose();
            session = null;
        }
    }
}
