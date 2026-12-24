using HarmonyLib;
using XRL.UI;
using static OccularMutation.SpokenText;

namespace OccularMutation
{
    // World generation takes several seconds with no focusable control.
    [HarmonyPatch(typeof(WorldCreationProgress), nameof(WorldCreationProgress.NextStep))]
    internal static class LoadingSpeech
    {
        [HarmonyPostfix]
        private static void Step(string Text)
        {
            string text = Clean(Text);
            if (text.Length == 0) return;
            GameManager.Instance?.uiQueue?.queueTask(() => SpeechWish.Announce(text, false, carry: false));
        }
    }
}
