using HarmonyLib;
using Qud.UI;
using UnityEngine;
using XRL.UI.Framework;

namespace OccularMutation
{
    [HarmonyPatch(typeof(MainMenu))]
    internal static class MainMenuSpeech
    {
        private static bool announced;
        private static object lastChoice;
        private static bool lastEnabled;
        private static float retryAt;

        [HarmonyPostfix, HarmonyPatch(nameof(MainMenu.Show))]
        private static void Shown(MainMenu __instance)
        {
            __instance.versionText.SetText(__instance.versionText.text + "   Occular Mutation active");
            lastChoice = null;
            retryAt = 0;
            Debug.Log("[OccularMutation] Active at main menu. Assembly " + typeof(MainMenuSpeech).Assembly.ManifestModule.ModuleVersionId);
        }

        [HarmonyPostfix, HarmonyPatch(nameof(MainMenu.Update))]
        private static void ReadFocus(MainMenu __instance)
        {
            var active = NavigationController.instance.activeContext;
            if (!__instance.isCurrentWindow() || active == null || !active.IsInside(__instance.globalContext))
            {
                lastChoice = null;
                return;
            }
            if (Time.unscaledTime < retryAt) return;

            var left = __instance.leftScroller;
            var right = __instance.rightScroller;
            FrameworkScroller list = null;
            if (active.IsInside(left.scrollContext)) list = left;
            else if (active.IsInside(right.scrollContext)) list = right;

            object choice;
            string label;
            bool enabled = true;
            if (list != null)
            {
                int index = list.scrollContext.selectedPosition;
                if (index < 0 || index >= list.choices.Count || !(list.choices[index] is MainMenuOptionData option)) return;
                choice = option;
                enabled = option.Enabled;
                if (lastChoice == choice && lastEnabled == enabled) return;
                label = DescribeOption(option, index, list.choices.Count);
            }
            else if (__instance.diasporaCardContext != null && active.IsInside(__instance.diasporaCardContext.context))
            {
                choice = __instance.diasporaCardContext;
                if (choice == lastChoice) return;
                label = "Diaspora expansion. " + __instance.diasporaText.text;
            }
            else
            {
                lastChoice = null;
                return;
            }

            string prefix = announced ? "" : "Occular Mutation active. Main menu. ";
            if (SpeechWish.Announce(prefix + label, true))
            {
                announced = true;
                lastChoice = choice;
                lastEnabled = enabled;
            }
            else retryAt = Time.unscaledTime + 1.1f;
        }

        internal static string DescribeOption(MainMenuOptionData option, int index, int count)
        {
            return option.Text + (option.Enabled ? "" : ", unavailable") + ", " + (index + 1) + " of " + count;
        }
    }
}
