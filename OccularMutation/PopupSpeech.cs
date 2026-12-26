using System.Collections.Generic;
using System.Runtime.CompilerServices;
using ColorUtility = ConsoleLib.Console.ColorUtility;
using HarmonyLib;
using Qud.UI;
using UnityEngine;

namespace OccularMutation
{
    [HarmonyPatch(typeof(PopupMessage))]
    internal static class PopupSpeech
    {
        private sealed class State
        {
            public string Introduction;
            public bool ReadIntroduction = true;
            public string LastValue;
            public int LastIndex = int.MinValue;
            public float RetryAt;
        }

        private static readonly ConditionalWeakTable<PopupMessage, State> open = new ConditionalWeakTable<PopupMessage, State>();
        private static PopupMessage current;

        [HarmonyPostfix, HarmonyPatch(nameof(PopupMessage.ShowPopup))]
        private static void Opened(PopupMessage __instance, string title, string contextTitle, string message)
        {
            var parts = new List<string>();
            foreach (var part in new[] { title, contextTitle, message })
            {
                if (string.IsNullOrWhiteSpace(part)) continue;
                string text = ColorUtility.StripFormatting(SpokenText.NameBits(part)).Trim();
                if (text.Length != 0 && !parts.Contains(text)) parts.Add(text);
            }
            open.Remove(__instance);
            open.Add(__instance, new State { Introduction = string.Join(". ", parts) });
            current = __instance;
            Read(__instance);
        }

        [HarmonyPostfix, HarmonyPatch(nameof(PopupMessage.Hide))]
        private static void Closed(PopupMessage __instance)
        {
            open.Remove(__instance);
            if (current == __instance) current = null;
        }

        internal static string CurrentPrompt()
        {
            if (current == null || !current.isCurrentWindow() || !open.TryGetValue(current, out var state)) return null;
            return (state.Introduction + " " + CurrentChoice(current)).Trim();
        }

        // The menu row or button with this name in the open popup, worded as it is when focused.
        internal static string FindChoice(string name)
        {
            if (current == null || !current.isCurrentWindow()) return null;
            var items = current.controller.menuData;
            var buttons = current.controller.bottomContextOptions;
            int row = items?.FindIndex(item => string.Equals(item.simpleText, name, System.StringComparison.OrdinalIgnoreCase)) ?? -1;
            if (row >= 0) return DescribeChoice(row, 0, items, buttons, null);
            int button = buttons?.FindIndex(item => string.Equals(item.simpleText, name, System.StringComparison.OrdinalIgnoreCase)) ?? -1;
            return button < 0 ? null : DescribeChoice((items?.Count ?? 0) + button, 0, items, buttons, null);
        }

        private static string CurrentChoice(PopupMessage popup)
        {
            var controller = popup.controller;
            int fields = controller.inputFields?.Count ?? 0;
            int index = controller.selectedOption;
            string value = index >= 0 && index < fields ? popup.inputBox.text : null;
            string choice = DescribeChoice(index, fields, controller.menuData, controller.bottomContextOptions, value);
            if (choice.Length == 0 && controller.optionsCount == 0 && !popup.cancellationToken.CanBeCanceled)
                return "Press any key.";
            return choice;
        }

        [HarmonyPostfix, HarmonyPatch(nameof(PopupMessage.Update))]
        private static void Read(PopupMessage __instance)
        {
            if (!open.TryGetValue(__instance, out var state)) return;
            if (!__instance.isCurrentWindow())
            {
                state.LastIndex = int.MinValue;
                return;
            }
            var controller = __instance.controller;
            int index = controller.selectedOption;
            bool field = index >= 0 && index < (controller.inputFields?.Count ?? 0);
            bool number = field && __instance.inputBox.contentType == TMPro.TMP_InputField.ContentType.IntegerNumber;
            string value = field ? __instance.inputBox.text : null;
            if ((index == state.LastIndex && value == state.LastValue) || Time.unscaledTime < state.RetryAt) return;
            // Numbers are short enough to repeat whole; text fields echo the edit.
            string choice = field && !number && index == state.LastIndex && !state.ReadIntroduction
                ? Echo(state.LastValue, value) : CurrentChoice(__instance);
            string phrase = state.ReadIntroduction ? (state.Introduction + " " + choice).Trim() : choice;
            bool message = state.ReadIntroduction && (controller.menuData == null || controller.menuData.Count == 0) && !field;
            if (phrase.Length > 0 && !SpeechWish.Announce(phrase, true, unheardFirst: message))
            {
                state.RetryAt = Time.unscaledTime + 1.1f;
                return;
            }
            state.ReadIntroduction = false;
            state.LastIndex = index;
            state.LastValue = value;
        }

        internal static string Echo(string before, string after)
        {
            before = before ?? "";
            after = after ?? "";
            if (after.Length == 0) return "Blank";
            if (after.Length > before.Length && after.StartsWith(before, System.StringComparison.Ordinal))
                return Character(after.Substring(before.Length));
            if (before.Length > after.Length && before.StartsWith(after, System.StringComparison.Ordinal))
                return "Deleted " + Character(before.Substring(after.Length));
            return after;
        }

        private static string Character(string text) => text == " " ? "space" : text;

        internal static string DescribeChoice(int index, int fieldCount, List<QudMenuItem> items, List<QudMenuItem> buttons, string value)
        {
            if (index < 0) return "";
            if (index < fieldCount) return string.IsNullOrEmpty(value) ? "Edit field, blank." : "Edit field, " + value;
            index -= fieldCount;
            int count = items?.Count ?? 0;
            if (index < count)
            {
                var label = SpokenText.Clean(items[index].text);
                var separator = label.Length > 0 && ".!?".IndexOf(label[label.Length - 1]) >= 0 ? " " : ", ";
                return label + separator + (index + 1) + " of " + count;
            }
            index -= count;
            if (buttons == null || index >= buttons.Count) return "";
            return ColorUtility.StripFormatting(buttons[index].text) + ", button";
        }
    }
}
