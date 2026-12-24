using HarmonyLib;
using Qud.UI;
using static OccularMutation.SpokenText;

namespace OccularMutation
{
    [HarmonyPatch(typeof(ModManagerUI))]
    internal static class ModMenuSpeech
    {
        private static int lastIndex = -1;
        private static string lastText;
        private static float nextRead;

        [HarmonyPostfix, HarmonyPatch(nameof(ModManagerUI.Show))]
        private static void Shown() => lastIndex = -1;

        [HarmonyPostfix, HarmonyPatch(nameof(ModManagerUI.Update))]
        private static void Read(ModManagerUI __instance)
        {
            var menu = __instance.ms1;
            if (!__instance.IsCurrentWindow() || menu?.mods == null)
            {
                lastIndex = -1;
                return;
            }
            int index = menu.selectedOption;
            if (index < 0) return;
            if (index == lastIndex && UnityEngine.Time.unscaledTime < nextRead) return;
            nextRead = UnityEngine.Time.unscaledTime + 0.15f;
            string text;
            if (index < menu.mods.Count)
            {
                var mod = menu.mods[index];
                text = Join(Clean(mod.DisplayTitle), mod.State.ToString(), Clean(mod.Manifest.Author), Clean(mod.Manifest.Description));
            }
            else
            {
                int button = index - menu.mods.Count;
                if (button >= menu.bottomContextOptions.Count) return;
                text = Clean(menu.bottomContextOptions[button].text);
            }
            if ((index != lastIndex || lastText != text) && SpeechWish.Announce(Join(lastIndex < 0 ? "Mods" : null, text), true))
            {
                lastIndex = index;
                lastText = text;
            }
        }
    }
}
