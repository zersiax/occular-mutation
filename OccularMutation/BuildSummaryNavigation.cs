using System;
using System.Collections.Generic;
using HarmonyLib;
using XRL.CharacterBuilds.Qud.UI;
using XRL.UI.Framework;

namespace OccularMutation
{
    [HarmonyPatch(typeof(QudBuildSummaryModuleWindow), nameof(QudBuildSummaryModuleWindow.AfterShow))]
    internal static class BuildSummaryNavigation
    {
        private static int lineIndex = -1;

        [HarmonyPostfix]
        private static void FocusCards(QudBuildSummaryModuleWindow __instance)
        {
            var list = __instance.prefabComponent.scrollContext;
            NavigationContext first = null;
            ResetLine();
            for (int i = 0; i < list.length; i++)
            {
                if (!(list.data[i] is SummaryBlockData card) ||
                    (string.IsNullOrWhiteSpace(card.Title) && string.IsNullOrWhiteSpace(card.Description))) continue;
                var context = list.GetContextAt(i);
                if (context == null) continue;
                context.disabled = false;
                var lines = SpokenText.Clean(card.Description).Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                if (context.axisHandlers == null) context.axisHandlers = new Dictionary<InputAxisTypes, Action>();
                context.axisHandlers[InputAxisTypes.NavigationYAxis] = () => ReadLine(context, lines);
                context.exitHandler -= ResetLine;
                context.exitHandler += ResetLine;
                if (first == null) first = context;
            }
            if (first != null)
            {
                // Read the cards in document order on wide and narrow layouts.
                list.calculateGridWidth = () => -1;
                list.SetAxis(InputAxisTypes.NavigationXAxis);
                first.Activate();
            }
        }

        private static void ResetLine() => lineIndex = -1;

        private static void ReadLine(NavigationContext context, string[] lines)
        {
            int direction = Math.Sign(context.currentEvent.axisValue ?? 0);
            int next = lineIndex < 0 && direction < 0 ? lines.Length - 1 : lineIndex + direction;
            // At either end, let Qud navigate to the controls above or below the card.
            if (direction == 0 || next < 0 || next >= lines.Length) return;
            lineIndex = next;
            SpeechWish.Announce(lines[next].Trim(), true);
            context.currentEvent.Handle();
        }
    }
}
