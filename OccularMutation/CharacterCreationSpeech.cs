using HarmonyLib;
using UnityEngine;
using XRL.CharacterBuilds;
using XRL.CharacterBuilds.Qud.UI;
using XRL.CharacterBuilds.UI;
using XRL.UI.Framework;
using static OccularMutation.SpokenText;

namespace OccularMutation
{
    [HarmonyPatch(typeof(EmbarkBuilderOverlayWindow), nameof(EmbarkBuilderOverlayWindow.Update))]
    internal static class CharacterCreationSpeech
    {
        private static EmbarkBuilderModuleWindowDescriptor lastStage;
        private static NavigationContext lastFocus;
        private static string lastRow;
        private static float nextRead;

        [HarmonyPostfix]
        private static void Read(EmbarkBuilderOverlayWindow __instance)
        {
            var stage = __instance.currentWindowDescriptor;
            var active = NavigationController.instance.activeContext;
            if (stage == null || active == null || !active.IsInside(__instance.globalContext))
            {
                lastStage = null;
                lastFocus = null;
                return;
            }
            if (active == lastFocus && Time.unscaledTime < nextRead) return;
            nextRead = Time.unscaledTime + 0.15f;
            var list = FocusedList(active);
            int index = list?.selectedPosition ?? -1;
            string row = null;
            if (list != null && index >= 0 && index < list.data.Count)
            {
                var choice = list.data[index];
                row = stage.window is QudPregenModuleWindow pregens && active.IsInside(pregens.GetNavigationContext())
                    && TutorialManager.currentStep is JoppaTutorial.IntroTutorialStart tutorial
                    ? DescribeTutorialPreset(choice, list, tutorial) : Describe(choice);
                if (choice is AttributeDataElement attribute && attribute.control != null)
                {
                    if (active.IsInside(attribute.control.addButton?.context)) row = Join(row, "Raise");
                    else if (active.IsInside(attribute.control.subtractButton?.context)) row = Join(row, "Lower");
                }
                if (!string.IsNullOrWhiteSpace(row))
                {
                    row += ", " + (index + 1) + " of " + list.data.Count;
                    if (list != __instance.menuBar?.scrollContext && __instance.menuBar != null)
                    {
                        foreach (var item in __instance.menuBar.choices)
                        {
                            if (item is MenuOption option && string.IsNullOrEmpty(option.InputCommand)
                                && !string.IsNullOrWhiteSpace(option.Description))
                                row += ". " + Clean(option.Description);
                        }
                    }
                }
            }
            else if (__instance.backButton != null && active.IsInside(__instance.backButton.navigationContext))
                row = "Back, button";
            else if (__instance.nextButton != null && active.IsInside(__instance.nextButton.navigationContext))
                row = "Next, button";

            bool entering = stage != lastStage;
            if (!entering && active == lastFocus && row == lastRow) return;
            string heading = entering ? Clean(stage.title) : null;
            if (entering && string.IsNullOrEmpty(heading)) heading = Clean(stage.window?.GetBreadcrumb()?.Title);
            string phrase = Join(heading, row);
            if (phrase.Length > 0 && !SpeechWish.Announce(phrase, true)) return;
            lastStage = stage;
            lastFocus = active;
            lastRow = row;
        }

        internal static ScrollContext<FrameworkDataElement, NavigationContext> FocusedList(NavigationContext context)
        {
            for (; context != null; context = context.parentContext)
                if (context is ScrollContext<FrameworkDataElement, NavigationContext> list) return list;
            return null;
        }

        internal static string DescribeTutorialPreset(FrameworkDataElement choice, ScrollContext<FrameworkDataElement, NavigationContext> list,
            JoppaTutorial.IntroTutorialStart tutorial)
        {
            if (!(choice is ChoiceWithColorIcon card) || tutorial.AllowOnSelected(choice)) return Describe(choice);
            var allowed = list.data.Find(item => item is ChoiceWithColorIcon && tutorial.AllowOnSelected(item)) as ChoiceWithColorIcon;
            return Join(Clean(card.Title), "Unavailable in the tutorial", allowed == null ? null : "Choose " + Clean(allowed.Title),
                Clean(card.Description));
        }

        internal static string Describe(FrameworkDataElement choice)
        {
            if (choice is AttributeDataElement attribute)
                return attribute.Attribute + ", " + attribute.Value + ", cost to raise " + attribute.APToRaise;
            if (choice is ChoiceWithColorIcon icon)
                return Join(Clean(icon.Title), icon.Chosen != null && icon.IsChosen() ? "Selected" : null, Clean(icon.Description));
            if (choice is PrefixMenuOption entry)
            {
                string prefix = Clean(entry.Prefix);
                // Qud encodes a mutation's selected rank and signed point cost as two brackets.
                int split = prefix.IndexOf("][", System.StringComparison.Ordinal);
                if (prefix.StartsWith("[") && split >= 1 && prefix.EndsWith("]") &&
                    int.TryParse(prefix.Substring(split + 2, prefix.Length - split - 3), out int cost))
                {
                    string rank = prefix.Substring(1, split - 1).Trim();
                    return Join(Clean(entry.Description), rank == "" ? "Unselected" : rank == "■" ? "Selected" : "Rank " + rank,
                        cost < 0 ? "Grants " + -cost + " points" : "Cost " + cost,
                        entry.Prefix.StartsWith("{{K|") ? "Unavailable" : null, Clean(entry.LongDescription));
                }
                prefix = prefix.Replace("[■]", "Selected").Replace("[ ]", "Unselected");
                return Join((prefix + " " + Clean(entry.Description)).Trim(), Clean(entry.LongDescription));
            }
            if (choice is SummaryBlockData summary) return Join(Clean(summary.Title), Clean(summary.Description));
            if (choice is StartingLocationData location) return Join(Clean(location.Name), Clean(location.Description));
            if (choice is CategoryMenuData category) return Clean(category.Title);
            if (choice is MenuOption menu) return Join(Clean(menu.Description), menu.KeyDescription, menu.disabled ? "Unavailable" : null);
            return Clean(choice?.Description);
        }
    }
}
