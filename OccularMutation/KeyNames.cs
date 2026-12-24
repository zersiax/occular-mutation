using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine.InputSystem;
using XRL.UI;
using static OccularMutation.SpokenText;

namespace OccularMutation
{
    // Qud shows bindings as symbols such as "-" for numpad minus, which screen readers skip.
    [HarmonyPatch(typeof(TutorialManager), nameof(TutorialManager.hotkeyReplace))]
    internal static class KeyNames
    {
        private static readonly Dictionary<string, string> words = new Dictionary<string, string>
        {
            { "-", "minus" }, { "+", "plus" }, { "=", "equals" }, { ",", "comma" }, { ".", "period" }, { "/", "slash" }, { "\\", "backslash" },
            { ";", "semicolon" }, { ":", "colon" }, { "'", "apostrophe" }, { "`", "grave accent" }, { "Grave", "grave accent" },
            { "[", "left bracket" }, { "]", "right bracket" }, { "*", "asterisk" }, { "<", "less than" }, { ">", "greater than" }, { "?", "question mark" },
            // Qud's font has the arrows at these code points.
            { "\u0018", "Up arrow" }, { "\u0019", "Down arrow" }, { "\u001a", "Right arrow" }, { "\u001b", "Left arrow" },
            { "LMB", "left click" }, { "RMB", "right click" }, { "MMB", "middle click" }
        };

        // Tutorial text as Qud wrote it, by the text it became once "~CommandID" was replaced with keys.
        private static readonly Dictionary<string, string> sources = new Dictionary<string, string>();

        [HarmonyPostfix]
        private static void Replaced(string source, string __result)
        {
            if (source == null || __result == null || source == __result || sources.ContainsKey(__result)) return;
            if (sources.Count >= 64) sources.Clear();
            sources[__result] = source;
        }

        internal static bool Mentions(string shown, string command) =>
            shown != null && sources.TryGetValue(shown, out var source) && source.Contains("~" + command);

        internal static string Expand(string shown)
        {
            if (shown == null || !sources.TryGetValue(shown, out var source)) return shown;
            source = source.Replace("~Highlight", "Alt");
            foreach (var id in CommandBindingManager.CommandBindings.Keys.OrderByDescending(key => key.Length).ToList())
            {
                if (source.IndexOf('~') < 0 && source.IndexOf('%') < 0) break;
                if (!source.Contains("~" + id) && !source.Contains("%" + id)) continue;
                string keys = For(id);
                if (keys.Length == 0)
                    keys = (CommandBindingManager.CommandsByID.TryGetValue(id, out var command) ? command.DisplayText : id) + ", which has no key,";
                source = source.Replace("~" + id, keys).Replace("%" + id, keys);
            }
            // "You can click ~AdventureNavMouseLeftClick the square" names the mouse button after the verb.
            return source.Replace("click left click ", "click ").Replace("click right click ", "right-click ");
        }

        // Every key bound to a command. Numpad keys come last because screen readers use the numpad for review.
        internal static string For(string id)
        {
            if (ControlManager.activeControllerType == ControlManager.InputDeviceType.Gamepad)
                return Clean(ControlManager.getCommandInputDescription(id));
            var action = CommandBindingManager.CommandBindings != null && CommandBindingManager.CommandBindings.TryGetValue(id, out var binding)
                ? binding._inputAction : null;
            var names = new List<string>();
            if (action != null)
            {
                // Display names follow the keyboard layout but may only be asked for on the UI thread; Qud caches the first one.
                bool ui = GameManager.IsOnUIContext();
                var bindings = action.bindings;
                for (int i = 0; i < bindings.Count && (ui || names.Count == 0); i++)
                {
                    if (bindings[i].isPartOfComposite) continue;
                    // A key with modifiers is a composite: its parts, the key first, follow it.
                    string path = bindings[bindings[i].isComposite && i + 1 < bindings.Count ? i + 1 : i].effectivePath ?? "";
                    if (!path.StartsWith("<Keyboard>") && !path.StartsWith("<Mouse>")) continue;
                    string name = Name(ui ? action.GetBindingDisplayString(i) : ControlManager.getCommandInputDescription(id, mapGlyphs: false),
                        path.IndexOf("/numpad", StringComparison.OrdinalIgnoreCase) >= 0);
                    if (name.Length > 0 && !names.Contains(name)) names.Add(name);
                }
            }
            if (names.Count == 0) return Name(ControlManager.getCommandInputDescription(id, mapGlyphs: false), false);
            return List(names);
        }

        internal static string List(List<string> names)
        {
            names = names.OrderBy(name => name.Contains("numpad")).ToList();
            if (names.Count < 3) return string.Join(" or ", names);
            return string.Join(", ", names.Take(names.Count - 1)) + ", or " + names[names.Count - 1];
        }

        // "Shift+," becomes "Shift+comma"; a lone "+" is the plus key, not a separator.
        internal static string Name(string shown, bool numpad)
        {
            shown = ForOutput(ConsoleLib.Console.ColorUtility.StripFormatting(shown ?? "")).Trim(' ');
            int split = shown.Length > 1 ? shown.LastIndexOf('+', shown.Length - 2) : -1;
            string modifiers = shown.Substring(0, split + 1).Replace("Control", "Ctrl"), key = shown.Substring(split + 1);
            // With a dead-key layout such as US-International, Windows can prefix a pending accent to the
            // key Unity names next, so the comma key shows as "\",". Keep the key itself.
            if (key.Length == 2 && "'\"`~^\u00a8\u00b4".IndexOf(key[0]) >= 0) key = key.Substring(1);
            // Numpad keys show as "Num 9" or "NumEnter", or as a bare symbol.
            if (key.StartsWith("Num") && key.Length > 3 && !char.IsLower(key[3])) { numpad = true; key = key.Substring(3).TrimStart(); }
            if (words.TryGetValue(key, out var word)) key = word;
            if (numpad && key.Length > 0) key = "numpad " + key;
            return modifiers + key;
        }
    }
}
