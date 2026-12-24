using System.Threading.Tasks;
using HarmonyLib;
using XRL;
using XRL.UI;
using XRL.World;
using static OccularMutation.SpokenText;

namespace OccularMutation
{
    [HarmonyPatch(typeof(TutorialManager))]
    internal static class TutorialSpeech
    {
        private static TutorialManager owner;
        private static TutorialStep step;
        private static TaskCompletionSource<bool> popup;
        private static string body;
        private static string button;
        private static string phrase;
        private static string control;
        private static string choice;
        private static bool delivered, interrupting;
        private static Zone targetZone;
        private static int targetX, targetY;
        // Snapshot the visible callout on the UI thread for the game-thread travel menu.
        internal static volatile Cell MapDestination;
        // The side of the map a callout points past, when it asks the player to walk into the next zone.
        internal static volatile string MapEdge;
        private static float modalSeen = -1;
        private static string saidEdge, keyHint, keyHintControl;
        private static float keyHintUntil;

        [HarmonyPostfix, HarmonyPatch(nameof(TutorialManager.HighlightCell), new[] { typeof(int), typeof(int), typeof(string),
            typeof(string), typeof(float), typeof(float), typeof(float) })]
        private static void MapHighlight(TutorialManager __instance, int x, int y, bool ___ShowingPopup)
        {
            // A missing UI control also falls back to HighlightCell(0,0). Only
            // a real map callout has a cell location during a modal instruction.
            targetZone = ___ShowingPopup && __instance.PopupCellLocation == null ? null : The.PlayerCell?.ParentZone;
            targetX = x;
            targetY = y;
            control = null;
        }

        // HighlightByCID calls Highlight itself, so the control's name is recorded after that call clears it.
        [HarmonyPrefix, HarmonyPatch(nameof(TutorialManager.Highlight))]
        private static void ControlCleared() => control = null;

        [HarmonyPostfix, HarmonyPatch(nameof(TutorialManager.HighlightByCID))]
        private static void ControlHighlight(string CID) => control = CID;

        // Lessons frame the menu row or button to use, often without saying which one or which key it has.
        private static string Pointer(TutorialManager manager)
        {
            const string row = "QudTextMenuItem:";
            if (control != null && control.StartsWith(row, System.StringComparison.Ordinal))
            {
                string label = PopupSpeech.FindChoice(control.Substring(row.Length));
                return string.IsNullOrEmpty(label) ? null : "Tutorial choice: " + label;
            }
            bool campfire = control == null && manager.highlightStyle == "cell" && TutorialManager.currentStep is JoppaTutorial.MakeCamp camp &&
                camp.step == 300 && camp.campfire != null;
            string key = campfire ? "campfire" : control;
            if (key == null) return null;
            if (key != keyHintControl || UnityEngine.Time.unscaledTime > keyHintUntil)
            {
                keyHintControl = key;
                keyHintUntil = UnityEngine.Time.unscaledTime + 1;
                keyHint = campfire ? "Stand next to it and press " + KeyNames.For("CmdUse") : KeyHint(key, manager.highlightText?.text);
            }
            return keyHint;
        }

        private static string KeyHint(string id, string shown)
        {
            if (id == "Trade:Offer") return "Press " + KeyNames.For("CmdTradeOffer");
            if (id == "TAKE_ALL") return "Press " + KeyNames.For("Take All");
            const string button = "AbilityBar:Button:";
            if (!id.StartsWith(button, System.StringComparison.Ordinal)) return null;
            string command = id.Substring(button.Length);
            foreach (var slot in Qud.UI.AbilityBar.hotkeyAbilityCommands)
                if (slot.Value?.Command == command)
                    return KeyNames.Mentions(shown, slot.Key) ? null : "Press " + KeyNames.For(slot.Key) + " for " + Clean(slot.Value.DisplayName);
            string own = KeyNames.For(command);
            return "Press " + (own.Length > 0 ? own : KeyNames.For("CmdAbilities") + " for the ability list");
        }

        internal static string Edge(int x, int y, int width, int height) =>
            y < 0 ? "north" : y >= height ? "south" : x < 0 ? "west" : x >= width ? "east" : null;

        // Qud answers a menu choice the lesson does not allow with a warning sound at most.
        [HarmonyPostfix, HarmonyPatch(nameof(TutorialManager.AllowSelectedPopupCommand))]
        private static void Refused(bool __result, TutorialManager ___instance)
        {
            if (__result || ___instance == null || Traverse.Create(___instance).Field("ShowingPopup").GetValue<bool>()) return;
            SpeechWish.Announce(Join("Not available in this lesson", CurrentPrompt()), true);
        }

        internal static string Guidance(Cell from)
        {
            if (targetZone == null || from == null || from.ParentZone != targetZone || !Visible(owner) || owner.highlightStyle != "cell" ||
                !TutorialManager.IsActive || phrase == null || !OnMap(GameManager.Instance?.CurrentGameView)) return null;
            string edge = MapEdge;
            return "Tutorial target, " + ExplorationSpeech.Offset(targetX - from.X, targetY - from.Y) + (edge == null ? "" : ", past the " + edge + " edge");
        }

        // Look reads cursor offsets from the player too, so the target's offset tells where to move the cursor.
        private static bool OnMap(string view) => view == Options.StageViewID || view == "Looker";

        private static bool Visible(TutorialManager manager) =>
            manager != null && manager.isActiveAndEnabled && manager.windowRect != null &&
            manager.windowRect.gameObject.activeInHierarchy && manager.highlightText != null &&
            manager.highlightText.isActiveAndEnabled;

        internal static string CurrentPrompt()
        {
            if (phrase == null || !(TutorialManager.IsActive || popup != null) || (choice == null && !Visible(owner))) return null;
            return owner.highlightStyle == "cell" ? Join(phrase, Guidance(The.PlayerCell)) : phrase;
        }

        [HarmonyPostfix, HarmonyPatch("Update")]
        private static void Read(TutorialManager __instance, bool ___ShowingPopup, TaskCompletionSource<bool> ___PopupCompletion)
        {
            // After Update, both the HUD and map callouts have their resolved key
            // names and the Continue button has its visibility for this frame.
            // A frame without text hides the callout, but still points at a menu row.
            string pointed = ___ShowingPopup ? null : Pointer(__instance);
            bool visible = Visible(__instance);
            if ((!TutorialManager.IsActive && !___ShowingPopup) || (!visible && pointed == null))
            {
                MapDestination = null;
                owner = null;
                phrase = null;
                choice = null;
                return;
            }
            string text = visible ? __instance.highlightText.text : null;
            string action = ___ShowingPopup && __instance.PopupAcceptButton != null &&
                __instance.PopupAcceptButton.activeInHierarchy ? __instance.buttonText?.text : null;
            // The callout can move to the edge of the map without a change in its text.
            string edge = MapEdge;
            var currentPopup = ___ShowingPopup ? ___PopupCompletion : null;
            // Continue leads straight from one popup to the next, which may replace it. Any other popup is
            // a comment on what the player just opened or looked at, so it waits for that description.
            bool replaces = ___ShowingPopup && UnityEngine.Time.unscaledTime - modalSeen < 0.5f && (popup != currentPopup || interrupting);
            if (___ShowingPopup) modalSeen = UnityEngine.Time.unscaledTime;
            bool changed = owner != __instance || step != TutorialManager.currentStep || popup != currentPopup || body != text || button != action ||
                choice != pointed || (edge != null && edge != saidEdge);
            if (changed)
            {
                owner = __instance;
                step = TutorialManager.currentStep;
                popup = currentPopup;
                body = text;
                button = action;
                choice = pointed;
                interrupting = replaces;
                saidEdge = edge;
                phrase = Describe(KeyNames.Expand(text), action, pointed);
                delivered = false;
            }
            bool map = phrase != null && TutorialManager.IsActive && __instance.highlightStyle == "cell" &&
                GameManager.Instance?.CurrentGameView == Options.StageViewID;
            // Lessons that lead into the next zone point just past the edge of this one.
            var zone = map ? targetZone : null;
            MapEdge = zone == null ? null : Edge(targetX, targetY, zone.Width, zone.Height);
            MapDestination = zone?.GetCell(System.Math.Min(System.Math.Max(targetX, 0), zone.Width - 1), System.Math.Min(System.Math.Max(targetY, 0), zone.Height - 1));
            if (!changed && !delivered && phrase != null)
                delivered = SpeechWish.Announce(CurrentPrompt(), interrupting);
        }

        internal static string Describe(string text, string action, string choice = null)
        {
            if (string.IsNullOrWhiteSpace(text) || text.Contains("<noframe>") ||
                text.Contains("<no message>") || text.Contains("<nohighlight>")) return choice;
            string message = Clean(text);
            return message.Length == 0 ? choice : Join(message, choice, Clean(action));
        }
    }
}
