using System.Runtime.CompilerServices;
using System.Collections.Generic;
using HarmonyLib;
using Qud.UI;
using UnityEngine;
using XRL.CharacterBuilds.UI;
using XRL.UI;
using XRL.UI.Framework;
using static OccularMutation.SpokenText;

namespace OccularMutation
{
    [HarmonyPatch]
    internal static class ItemMenuSpeech
    {
        private static readonly ConditionalWeakTable<NavigationContext, FrameworkUnityScrollChild> rows =
            new ConditionalWeakTable<NavigationContext, FrameworkUnityScrollChild>();
        private static readonly ConditionalWeakTable<NavigationContext, EmbarkBuilderModuleBackButton> buttons =
            new ConditionalWeakTable<NavigationContext, EmbarkBuilderModuleBackButton>();
        private static NavigationContext lastFocus;
        private static NavigationContext pendingFocus;
        private static string lastText;
        private static float nextRead;
        private static StatusScreensScreen statusWindow;
        private static string pendingTitle;
        private static WindowBase lastWindow;
        private static string lastView;
        private static string lastPanel;
        private static string lastTotals;
        private static string lastPoints;
        private static string lastMode;
        private static bool lastCybernetics;
        private static string lastFilter;
        private static BaseLineWithTooltip describedLine;
        private static int describedFrame;
        private static NavigationContext descriptionFocus;
        private static string pendingDescription;
        private static string pendingName;
        private static readonly List<UITextSkin> labels = new List<UITextSkin>();
        private static readonly List<string> parts = new List<string>();

        [HarmonyPostfix, HarmonyPatch(typeof(StatusScreensScreen), nameof(StatusScreensScreen.UpdateActiveScreen))]
        private static void StatusChanged(StatusScreensScreen __instance, IStatusScreen ___activeScreen)
        {
            statusWindow = __instance;
            pendingTitle = Clean(___activeScreen?.GetTabString());
            if (___activeScreen is CharacterStatusScreen sheet)
                pendingTitle = Join(pendingTitle, Label(sheet.nameText), Label(sheet.classText), Label(sheet.levelText).Replace(" ¯ ", ". ").Replace("#", " lb"));
            lastPoints = CharacterSheetSpeech.Points(___activeScreen);
            lastMode = CharacterSheetSpeech.Mode(___activeScreen);
            // Qud keeps the cybernetics view when the sheet closes, but may open on the carried items, so Read names it on a body part.
            lastCybernetics = ___activeScreen is InventoryAndEquipmentStatusScreen gear && gear.showCybernetics;
            if (___activeScreen is InventoryAndEquipmentStatusScreen) lastMode = "Equipment";
            lastFilter = CharacterSheetSpeech.Filter(__instance, ___activeScreen);
            pendingTitle = Join(pendingTitle, lastMode == "Equipment" ? null : lastMode, lastPoints, CharacterSheetSpeech.Load(___activeScreen));
            nextRead = 0;
        }

        [HarmonyPostfix, HarmonyPatch(typeof(EmbarkBuilderModuleBackButton), nameof(EmbarkBuilderModuleBackButton.Awake))]
        private static void ButtonReady(EmbarkBuilderModuleBackButton __instance)
        {
            var context = __instance.navigationContext;
            if (context == null) return;
            buttons.Remove(context);
            buttons.Add(context, __instance);
        }

        [HarmonyPostfix, HarmonyPatch(typeof(FrameworkUnityScrollChild), nameof(FrameworkUnityScrollChild.Setup))]
        private static void Bound(FrameworkUnityScrollChild __instance, ScrollChildContext scrollContext)
        {
            rows.Remove(scrollContext);
            rows.Add(scrollContext, __instance);
        }

        [HarmonyPostfix, HarmonyPatch(typeof(FrameworkUnityController), nameof(FrameworkUnityController.Update))]
        private static void Read(FrameworkUnityController __instance)
        {
            var active = __instance.controller.activeContext;
            var window = UIManager.instance?.currentWindow;
            var view = GameManager.Instance?.CurrentGameView;
            if (active == null || view == "EmbarkBuilder" || view == "PopupMessage" || view == "DynamicPopupMessage" ||
                (window is MainMenu main && active.IsInside(main.globalContext)))
            {
                lastWindow = null;
                lastFocus = null;
                pendingFocus = null;
                lastPanel = null;
                pendingDescription = null;
                return;
            }
            // Unity can move focus before a pooled row and its detail pane have rebound.
            if (active != pendingFocus)
            {
                pendingFocus = active;
                return;
            }
            if (active == lastFocus && Time.unscaledTime < nextRead) return;
            nextRead = Time.unscaledTime + 0.15f;
            string text = active is FrameworkSearchInput.SearchContext search
                ? Join("Search", string.IsNullOrEmpty(search.inputText) ? "Blank" : search.inputText) : "";
            if (buttons.TryGetValue(active, out var button) && button != null && button.navigationContext == active)
                text = Join(Clean(button.menuOption?.Description), "Button");
            var row = text.Length == 0 ? FocusedRow(active) : null;
            if (row != null)
            {
                var owner = row.GetComponentInParent<WindowBase>();
                if (owner != null) window = owner;
                text = DescribeRow(row.FrameworkControl, active);
                if (text.Length == 0) text = RowLabels(row);
            }
            bool status = statusWindow != null && active != null && active.IsInside(statusWindow.screenGlobalContext);
            var list = CharacterCreationSpeech.FocusedList(active);
            int index = list?.selectedPosition ?? -1;
            if (list != null && index >= 0 && index < list.length)
            {
                var data = list.data[index];
                if (data is ButtonBar.ButtonBarButtonData tab) text = Join(Clean(tab.label), "Tab");
                else if (data is SaveInfoData save && save.SaveGame != null)
                    text = Join(Clean(save.SaveGame.Name), Clean(save.SaveGame.Description), Clean(save.SaveGame.Info),
                        "Last saved " + save.SaveGame.SaveTime);
                else if (data is PickGameObjectLineData pick) text = DescribePick(pick);
                else if (text.Length == 0 && data is EquipmentLineData slot && slot.bodyPart != null) text = Equipment(slot);
                else if (data is CyberneticsTerminalLineData terminalRow) text = Clean(terminalRow.Text);
                else if (data is MenuOption action) text = CharacterCreationSpeech.Describe(action);
                else if (text.Length == 0) text = Clean(data?.Description);
                if (text.Length != 0 && !(window is BookScreen)) text += ", " + (index + 1) + " of " + list.length;
            }
            string panel = null;
            var number = AskNumberScreen.instance;
            var summary = GameSummaryScreen.instance;
            if (number != null && active.IsInside(number.navigationContext))
            {
                window = number;
                text = Join(Label(number.messageText), Label(number.numberText), text);
            }
            else if (summary != null && active.IsInside(summary.vertNav))
            {
                window = summary;
                panel = Join(Label(summary.nameText), Label(summary.causeText), Label(summary.detailsText));
            }
            else if (window is BookScreen book)
            {
                string title = book.Book?.Title;
                if (title == null && book.BookID != null && BookUI.Books.TryGetValue(book.BookID, out var volume)) title = volume.Title;
                panel = Join(Clean(title), "Page " + Label(book.leftPageNumber) + " of " + Label(book.rightPageNumber));
            }
            else if (window is PickGameObjectScreen picker) panel = Label(picker.titleText);
            else if (window is CyberneticsTerminalScreen terminal && terminal.displayScroller.choices.Count > 0 &&
                terminal.displayScroller.choices[0] is CyberneticsTerminalLineData intro) panel = Clean(intro.Text);
            string heading = status ? pendingTitle : null;
            if (lastWindow != window || panel != lastPanel) heading = Join(heading, panel);
            string totals = null, changedTotals = null;
            if (window is TradeScreen trade)
            {
                totals = TradeTotals(trade);
                if (window == lastWindow && lastTotals != null && totals != lastTotals) changedTotals = totals;
            }
            // Points are spent through a popup, so what a tab last said outlasts the reset that a popup causes above.
            var sheetTab = status ? CharacterSheetSpeech.Tab(statusWindow) : null;
            string points = status ? CharacterSheetSpeech.Points(sheetTab) : lastPoints;
            string mode = status ? CharacterSheetSpeech.Mode(sheetTab) : lastMode;
            bool cybernetics = lastCybernetics;
            if (sheetTab is InventoryAndEquipmentStatusScreen inventory)
            {
                cybernetics = inventory.showCybernetics;
                var bodyPart = Slot(active);
                mode = bodyPart == null && cybernetics == lastCybernetics ? lastMode
                    : bodyPart?.showCybernetics ?? cybernetics ? "Cybernetics" : "Equipment";
            }
            bool changedMode = mode != lastMode || cybernetics != lastCybernetics;
            string filters = status ? CharacterSheetSpeech.Filter(statusWindow, sheetTab) : lastFilter;
            string changedPoints = points != lastPoints ? points : null;
            string description = active != descriptionFocus || pendingDescription == null ? null
                // Most rows have just said the item's full name. An equipment slot leaves out its statistics.
                : text.Contains(pendingName) ? pendingDescription : Join(pendingName, pendingDescription);
            // A focused filter button already says that it was turned on. In the Journal, these buttons choose the section.
            bool turnedOn = row?.FrameworkControl is FilterBarCategoryButton filterButton && filterButton.categoryEnabled && text != lastText;
            string changedView = Join(changedMode && !(turnedOn && sheetTab is JournalStatusScreen) ? mode : null,
                filters != lastFilter && !turnedOn ? filters : null);
            if (window != lastWindow || active != lastFocus || text != lastText || !string.IsNullOrEmpty(heading) || changedTotals != null ||
                changedPoints != null || changedView.Length != 0 || description != null)
            {
                string phrase = Join(heading, changedView, text, changedTotals, changedPoints, description);
                if (phrase.Length > 0 && !SpeechWish.Announce(phrase, true)) return;
                if (status) pendingTitle = null;
            }
            descriptionFocus = null;
            pendingDescription = null;
            lastTotals = totals;
            lastPoints = points;
            lastMode = mode;
            lastCybernetics = cybernetics;
            lastFilter = filters;
            lastFocus = active;
            lastWindow = window;
            lastView = view;
            lastPanel = panel;
            lastText = text;
        }

        private static FrameworkUnityScrollChild FocusedRow(NavigationContext active)
        {
            for (var context = active; context != null; context = context.parentContext)
                if (rows.TryGetValue(context, out var row) && row != null && row.scrollContext == context) return row;
            return null;
        }

        // The focused body part on the Equipment tab, or null among the carried items.
        private static EquipmentLineData Slot(NavigationContext active)
        {
            if (FocusedRow(active)?.FrameworkControl is EquipmentLine line && line.GetNavigationContext() is EquipmentLine.Context slot &&
                slot.data?.bodyPart != null) return slot.data;
            var list = CharacterCreationSpeech.FocusedList(active);
            int index = list?.selectedPosition ?? -1;
            return list != null && index >= 0 && index < list.length ? list.data[index] as EquipmentLineData : null;
        }

        internal static string CurrentFocus()
        {
            if (lastFocus == null || lastFocus != NavigationController.instance.activeContext ||
                lastView != GameManager.Instance?.CurrentGameView) return null;
            string detail = null;
            string points = null;
            string view = null;
            if (statusWindow != null && lastFocus.IsInside(statusWindow.screenGlobalContext))
            {
                var tab = CharacterSheetSpeech.Tab(statusWindow);
                // Rows don't say which of the two views they are in.
                if (Slot(lastFocus)?.showCybernetics == true) view = "Cybernetics";
                // Only a row has details. On a tab, filter or search field, the panes still show the last row's.
                detail = CharacterSheetSpeech.Details(FocusedRow(lastFocus)?.FrameworkControl, tab);
                points = Join(CharacterSheetSpeech.Points(tab), CharacterSheetSpeech.Load(tab));
            }
            else if (lastWindow is AbilityManagerScreen abilities) detail = VisibleLabel(abilities.rightSideDescriptionArea);
            else if (lastWindow is TradeScreen trade) detail = TradeTotals(trade);
            return Join(lastPanel, view, lastText, detail, points);
        }

        // Holding Alt on an item opens its description, beside the equipped item it would replace.
        [HarmonyPrefix, HarmonyPatch(typeof(BaseLineWithTooltip), nameof(BaseLineWithTooltip.StartTooltip))]
        private static void TooltipOpening(XRL.World.GameObject go, ref XRL.World.GameObject compareGo)
        {
            if (compareGo != null && go != null && !CharacterSheetSpeech.Comparable(go)) compareGo = null;
        }

        [HarmonyPostfix, HarmonyPatch(typeof(BaseLineWithTooltip), nameof(BaseLineWithTooltip.StartTooltip))]
        private static void TooltipOpened(BaseLineWithTooltip __instance, XRL.World.GameObject go, XRL.World.GameObject compareGo, bool mousePosition)
        {
            // A tooltip under a resting mouse pointer is left alone, but doesn't keep Alt from reading the same row.
            if (mousePosition || __instance.tooltip == null || go == null) return;
            // On a gamepad, Qud asks for the tooltip again in every frame that the button is held.
            bool held = __instance == describedLine && Time.frameCount - describedFrame <= 1;
            describedLine = __instance;
            describedFrame = Time.frameCount;
            if (held) return;
            string other = XRL.World.GameObject.Validate(compareGo) && compareGo.HasPart<XRL.World.Parts.Description>() ? NamedDescription(compareGo) : null;
            var info = Look.GenerateTooltipInformation(go);
            string name = Clean(info.DisplayName);
            string description = Join(Described(info), other == null ? null : "Compared with", other);
            var active = NavigationController.instance.activeContext;
            if (active == lastFocus)
            {
                SpeechWish.Announce(Join(name, description), true);
                return;
            }
            // Moving with Alt held opens the tooltip just before the new row is read, which would cut it off.
            descriptionFocus = active;
            pendingDescription = description;
            pendingName = name;
        }

        private static string NamedDescription(XRL.World.GameObject item)
        {
            var info = Look.GenerateTooltipInformation(item);
            return Join(Clean(info.DisplayName), Described(info));
        }

        private static string Described(Look.TooltipInformation info)
        {
            return Join(Clean(info.SubHeader), Clean(info.WoundLevel), Clean(info.LongDescription));
        }

        private static string RowLabels(FrameworkUnityScrollChild row)
        {
            labels.Clear();
            parts.Clear();
            row.GetComponentsInChildren(false, labels);
            foreach (var label in labels)
            {
                string value = VisibleLabel(label);
                if (value == "[+]") value = "Collapsed";
                else if (value == "[-]") value = "Expanded";
                if (value.Length != 0 && !parts.Contains(value)) parts.Add(value);
            }
            return parts.Count == 0 ? "" : parts.Count == 1 ? parts[0] : Join(parts.ToArray());
        }

        private static string Equipment(EquipmentLineData slot)
        {
            var part = slot.bodyPart;
            var item = slot.showCybernetics ? part.Cybernetics : part.Equipped ?? part.DefaultBehavior;
            return Join(Clean(part.GetCardinalDescription()), part.Primary ? "Primary" : null,
                item == null ? "Empty" : item.DisplayNameOnlyStripped);
        }

        private static string DescribePick(PickGameObjectLineData data)
        {
            var item = data.go;
            if (item == null) return Join(Clean(data.category), data.collapsed ? "Collapsed" : "Expanded");
            return Join(item.DisplayNameOnlyStripped, PickGameObjectScreen.NotePlayerOwned && item.OwnedByPlayer ? "Owned by you" : null,
                PickGameObjectScreen.ShowContext ? Clean(item.GetListDisplayContext(XRL.The.Player)) : null, item.GetWeight() + " lb");
        }

        internal static string Label(UITextSkin text) => text == null ? "" : Clean(text.text);

        private static string DescribeRow(IFrameworkControl control, NavigationContext active)
        {
            if (control is InventoryLine item)
            {
                if (item.categoryMode.activeSelf)
                    return Join(Label(item.categoryLabel), Label(item.categoryExpandLabel) == "[+]" ? "Collapsed" : "Expanded",
                        Label(item.categoryWeightText).Replace('|', ' ').Trim());
                return Join(Label(item.text), Label(item.itemWeightText));
            }
            if (control is EquipmentLine gear && gear.GetNavigationContext() is EquipmentLine.Context equipment && equipment.data?.bodyPart != null)
                return Equipment(equipment.data);
            if (control is CharacterAttributeLine attribute && attribute.GetNavigationContext() is CharacterAttributeLine.Context stat)
                return Join(stat.data?.stat == "CP" ? "Compute Power" : Clean(stat.data?.data?.GetDisplayName() ?? stat.data?.stat), Label(attribute.valueText), VisibleLabel(attribute.modifierText));
            if (control is TinkeringBitsLine bits && bits.GetNavigationContext() is TinkeringBitsLine.Context bit &&
                bit.data != null && XRL.World.Tinkering.BitType.BitMap.TryGetValue(bit.data.cBit, out var bitType))
                return Join(Clean(bitType.Description), Label(bits.amountText));
            if (control is FactionsLine faction)
                return Join(Label(faction.barText), Label(faction.barReputationText), Label(faction.expanderText) == "+" ? "Collapsed" : "Expanded",
                    VisibleLabel(faction.detailsText), VisibleLabel(faction.detailsText2), VisibleLabel(faction.detailsText3));
            if (control is FilterBarCategoryButton filter)
                return Join(CharacterSheetSpeech.Category(filter.category), "Filter", filter.categoryEnabled ? "On" : "Off");
            if (control is KeybindRow bind && active is KeybindRow.KeybindRowSubContext box && box.contextType != KeybindRow.SubContextTypes.category)
            {
                int slot = (int)box.contextType;
                var binding = new[] { bind.box1, bind.box2, bind.box3, bind.box4 }[slot];
                return Join(Label(bind.description), "Binding " + (slot + 1), KeyNames.Name(binding.boxText, false));
            }
            if (control is TradeLine trade && trade.context.data != null)
            {
                var data = trade.context.data;
                // Qud flags only item rows as the trader's; a category row knows its column, the trader's being 0.
                bool theirs = data.type == TradeLineDataType.Category ? data.side == 0 : data.traderInventory;
                string side = theirs ? "Theirs" : "Yours";
                if (data.type == TradeLineDataType.Category)
                    return Join(side, Clean(data.category), data.collapsed ? "Collapsed" : "Expanded");
                return Join(side, Label(trade.text), Label(trade.rightFloatText),
                    data.numberSelected > 0 ? data.numberSelected + " selected" : null);
            }
            if (control is AbilityManagerLine ability && ability.GetNavigationContext() is AbilityManagerLine.Context entry)
            {
                var data = entry.data;
                if (data?.category != null) return Join(Clean(data.category), data.collapsed ? "Collapsed" : "Expanded");
                return Label(ability.text);
            }
            if (control is TinkeringLine recipe && recipe.GetNavigationContext() is TinkeringLine.Context schematic && schematic.data != null)
            {
                var data = schematic.data;
                if (data.category)
                    return data.categoryName == "~<none>" ? "You don't have any schematics."
                        : Join(Clean(data.categoryName), data.categoryExpanded ? "Expanded" : "Collapsed", data.categoryCount + " entries");
                if (data.mode == 1 && data.modObject == null) return "No applicable items";
                // The bits an item breaks down into are easily taken for the cost, which follows its name.
                string name = Clean(WithoutBits(data.mode == 1 ? data.modObject.DisplayName : data.data?.DisplayName));
                return Join(name, Bits(data.cost));
            }
            if (control is QuestsLine quest)
                return Join(Expander(Label(quest.titleText)), VisibleLabel(quest.giverText), VisibleLabel(quest.bodyText));
            if (control is JournalLine note)
                return note.GetNavigationContext() is JournalLine.Context journal && journal.data?.entry != null
                    ? CharacterSheetSpeech.Note(journal.data.entry) : Join(Expander(VisibleLabel(note.headerText)), VisibleLabel(note.text));
            if (control is MessageLogLine log) return Label(log.text);
            if (control is SkillsAndPowersLine skill && skill.GetNavigationContext() is SkillsAndPowersLine.Context skillEntry)
                return CharacterSheetSpeech.Skill(skillEntry.data);
            if (control is OptionsCheckboxControl check && check.data != null)
                return Join(Clean(check.data.Title), check.data.Value ? "Checked" : "Unchecked");
            if (control is OptionsSliderControl slider && slider.data != null)
                return Join(Clean(slider.data.Title), slider.data.Value + ", range " + slider.data.Min + " to " + slider.data.Max);
            if (control is OptionsCategoryControl category && category.data != null)
                return Join(Clean(category.data.Title), category.data.categoryExpanded ? "Expanded" : "Collapsed");
            if (control is OptionsButtonControl button && button.data != null)
                return Join(Clean(button.data.Title), "Button");
            if (control is OptionsComboBoxControl combo && combo.data != null)
            {
                var list = CharacterCreationSpeech.FocusedList(active);
                int index = list?.selectedPosition ?? -1;
                if (list != null && index >= 0 && index < list.length && list.data[index] is MenuOption option)
                    return Join(Clean(combo.data.Title), Clean(option.Description), option.Id == combo.data.Value ? "Selected" : null);
                int selected = System.Array.IndexOf(combo.data.Options, combo.data.Value);
                return Join(Clean(combo.data.Title), selected >= 0 && selected < combo.data.DisplayOptions.Length
                    ? Clean(combo.data.DisplayOptions[selected]) : Clean(combo.data.Value));
            }
            return "";
        }

        internal static string VisibleLabel(UITextSkin text) => text != null && text.isActiveAndEnabled ? Label(text) : "";

        internal static string Bits(XRL.World.Tinkering.BitCost cost)
        {
            if (cost == null || cost.Count == 0) return null;
            var counts = new List<string>();
            foreach (char bit in XRL.World.Tinkering.BitType.BitOrder)
                if (cost.TryGetValue(bit, out int count) && count > 0)
                    counts.Add(count + " " + BitName(bit));
            return counts.Count == 0 ? null : "Cost " + string.Join(", ", counts);
        }

        // The detail pane marks carried ingredients with a check glyph and missing ones with X.
        internal static string Ingredients(string pane)
        {
            int at = pane?.IndexOf("Ingredients", System.StringComparison.Ordinal) ?? -1;
            if (at < 0) return null;
            var items = new List<string>();
            foreach (var raw in pane.Substring(at + "Ingredients".Length).Split('\n'))
            {
                string line = raw.Trim().Trim('|').Trim();
                if (line.Length == 0) continue;
                if (line == "-or-") items.Add("or");
                else if (line.StartsWith("û ")) items.Add(line.Substring(2).Trim() + ", carried");
                else if (line.StartsWith("X ")) items.Add(line.Substring(2).Trim() + ", missing");
                else items.Add(line);
            }
            return items.Count == 0 ? null : "Ingredients: " + string.Join("; ", items);
        }

        // The totals describe the offer being put together; nothing changes hands until it is offered.
        internal static string TradeTotals(TradeScreen trade)
        {
            var totals = trade?.Totals;
            if (totals == null || totals.Length < 2) return null;
            string funds = "You have " + Drams(XRL.The.Player?.GetFreeDrams() ?? 0);
            if (totals[0] <= 0 && totals[1] <= 0) return Join("Nothing in the offer", funds);
            int net = TradeUI.CalculateTrade(totals[0], totals[1]);
            return Join("Offer: theirs " + TradeUI.FormatPrice(totals[0], TradeScreen.CostMultiple) + " drams, yours " +
                TradeUI.FormatPrice(totals[1], TradeScreen.CostMultiple) + " drams",
                net > 0 ? "You would pay " + Drams(net) : net < 0 ? "You would receive " + Drams(-net) : "Even trade", funds);
        }

        private static string Drams(int count) => count + (count == 1 ? " dram" : " drams");

        internal static string Expander(string title)
        {
            if (title.StartsWith("[+] ")) return Join(title.Substring(4), "Collapsed");
            if (title.StartsWith("[-] ")) return Join(title.Substring(4), "Expanded");
            return title;
        }
    }
}
