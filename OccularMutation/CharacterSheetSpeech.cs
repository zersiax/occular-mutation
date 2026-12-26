using System.Collections.Generic;
using Qud.API;
using Qud.UI;
using XRL;
using XRL.UI;
using XRL.UI.Framework;
using XRL.World;
using XRL.World.Parts;
using XRL.World.Skills;
using XRL.World.Tinkering;
using static OccularMutation.ItemMenuSpeech;
using static OccularMutation.SpokenText;

namespace OccularMutation
{
    // What the character sheet's tabs show around their lists. ItemMenuSpeech reads the lists themselves.
    internal static class CharacterSheetSpeech
    {
        internal static IStatusScreen Tab(StatusScreensScreen sheet) =>
            sheet == null || sheet.Screens.Count == 0 ? null : sheet.Screens[sheet.CurrentScreen % sheet.Screens.Count]?.GetComponent<IStatusScreen>();

        // The points left to spend on this tab.
        internal static string Points(IStatusScreen tab)
        {
            if (tab is CharacterStatusScreen attributes)
                // For True Kin without mutations, Qud hides the mutation panel but still fills it in.
                return Join(VisibleLabel(attributes.attributePointsText),
                    StatusScreensScreen.GO != null && StatusScreensScreen.GO.IsTrueKin() && StatusScreen.GetMutationList(StatusScreensScreen.GO).Count == 0
                        ? null : VisibleLabel(attributes.mutationPointsText));
            if (tab is SkillsAndPowersStatusScreen skills) return Label(skills.spText).Replace(" (SP)", "");
            return "";
        }

        // The totals above the Equipment tab's item list.
        internal static string Load(IStatusScreen tab)
        {
            var player = (tab as InventoryAndEquipmentStatusScreen)?.GO;
            if (player == null) return null;
            int drams = player.GetFreeDrams();
            return Join("Carrying " + player.GetCarriedWeight() + " of " + player.GetMaxCarriedWeight() + " lb", drams + (drams == 1 ? " dram" : " drams") + " of water");
        }

        // The part of a tab that its list is showing, where the tab has more than one.
        internal static string Mode(IStatusScreen tab)
        {
            if (tab is JournalStatusScreen journal) return Clean(JournalScreen.GetTabDisplayName(journal.currentInfo.Name));
            if (tab is TinkeringStatusScreen tinkering) return tinkering.CurrentCategory == 0 ? "Build" : "Modifications";
            if (tab is InventoryAndEquipmentStatusScreen inventory) return inventory.showCybernetics ? "Cybernetics" : "Equipment";
            return "";
        }

        // The categories an item list is limited to. The Journal uses the same bar to choose its section, which Mode names.
        internal static string Filter(StatusScreensScreen sheet, IStatusScreen tab)
        {
            if (!(tab is InventoryAndEquipmentStatusScreen) && !(tab is TinkeringStatusScreen)) return "";
            var names = new List<string>();
            foreach (var category in sheet.filterBar.enabledCategories) names.Add(Category(category));
            return "Filter: " + string.Join(", ", names);
        }

        internal static string Category(string name) => name == "*All" ? "All" : Clean(name);

        // The focused row's own details. The sheet shows a pane for each list side by side, and does not always refresh
        // the pane when its first row changes, so this refreshes the row's pane and reads only that one.
        internal static string Details(IFrameworkControl row, IStatusScreen tab)
        {
            if (row is CharacterAttributeLine attribute && tab is CharacterStatusScreen sheet &&
                attribute.GetNavigationContext() is CharacterAttributeLine.Context stat && stat.data != null)
            {
                // Which of the three panes is used depends on the window's size; the other two are cleared.
                sheet.HandleHighlightAttribute(stat.data);
                return Join(Label(sheet.primaryAttributesDetails), Label(sheet.secondaryAttributesDetails), Label(sheet.resistanceAttributesDetails));
            }
            if (row is CharacterMutationLine mutation && tab is CharacterStatusScreen powers &&
                mutation.GetNavigationContext() is CharacterMutationLine.Context power && power.data?.mutation != null)
            {
                powers.HandleHighlightMutation(power.data);
                // Shown as "[Physical Mutation]" and "RANK 3/10".
                return Join(Label(powers.mutationTypeText).Trim('[', ']'), Label(powers.mutationRankText).Replace("RANK", "Rank").Replace("/", " of "),
                    Label(powers.mutationsDetails));
            }
            if (row is SkillsAndPowersLine skill && tab is SkillsAndPowersStatusScreen skills &&
                skill.GetNavigationContext() is SkillsAndPowersLine.Context node && node.data?.entry != null)
            {
                skills.UpdateDetailsFromNode(node.data.entry);
                // The row itself already says what the rest of the pane shows.
                return Label(skills.detailsText);
            }
            if (row is TinkeringLine recipe && tab is TinkeringStatusScreen tinkering && tinkering.detailsLine != null &&
                recipe.GetNavigationContext() is TinkeringLine.Context schematic && schematic.data != null)
            {
                bool costed = !schematic.data.category && (schematic.data.mode == 0 || schematic.data.modObject != null);
                string bits = OwnedBits(costed ? schematic.data.cost : null);
                if (schematic.data.category) return bits;
                var pane = tinkering.detailsLine;
                // A modification without an applicable item has no cost, and Qud logs an error each time the pane asks for it.
                if (costed) pane.setData(schematic.data);
                return Join(VisibleLabel(pane.descriptionText), VisibleLabel(pane.modDescriptionText), Ingredients(VisibleLabel(pane.modBitCostText)), bits);
            }
            return null;
        }

        // The bits the player has: those a recipe needs, or all of them. The list on screen can't be reached with the keyboard.
        private static string OwnedBits(BitCost cost)
        {
            var counts = new List<string>();
            foreach (char bit in BitType.BitOrder)
            {
                int count = BitLocker.GetBitCount(StatusScreensScreen.GO, bit);
                if (cost == null ? count > 0 : cost.TryGetValue(bit, out int needed) && needed > 0)
                    counts.Add(count + " " + (BitType.BitMap.TryGetValue(bit, out var type) ? Clean(type.Description) : bit.ToString()));
            }
            return counts.Count > 0 ? "You have " + string.Join(", ", counts) : cost == null ? "You have no bits" : null;
        }

        // Qud puts a dollar sign before every note and shows only by its colour whether the note can be traded.
        // It also cuts notes short in a small window.
        internal static string Note(IBaseJournalEntry entry)
        {
            if (entry is JournalRecipeNote recipe && recipe.Recipe != null)
                return Join(Clean(recipe.Recipe.GetDisplayName()), "Ingredients: " + Clean(recipe.Recipe.GetIngredients()),
                    "Effects: " + Clean(recipe.Recipe.GetDescription()));
            return Join(entry.Has("sultanTombPropaganda") ? "Tomb engraving" : null, Clean(entry.GetDisplayText()),
                entry is JournalMapNote place ? place.Tracked ? "Tracked" : "Not tracked" : null, entry.Tradable ? "Tradable" : null);
        }

        // Qud shows only by colour whether a skill is learned, affordable and allowed.
        internal static string Skill(SkillsAndPowersLineData data)
        {
            var node = data?.entry;
            var player = data?.go;
            if (node == null || player == null) return "";
            bool learned = node.IsLearned(player) == SPNode.LearnedStatus.Learned;
            string state = learned ? "Learned" : "Not learned";
            if (node.Skill == null)
                return Join(Clean(node.Name), state, learned ? null : Cost(node.Power.Cost, node.Power.IsSkillInitiatory, player),
                    learned ? null : Requirements(node.Power, player));
            int powers = 0, known = 0;
            foreach (var power in node.powers)
            {
                powers++;
                if (power.IsLearned(player) == SPNode.LearnedStatus.Learned) known++;
            }
            return Join(Clean(node.Name), node.Expand ? "Expanded" : "Collapsed", state,
                learned ? null : Cost(node.Skill.Cost, node.Skill.Initiatory, player),
                learned || known > 0 ? known + " of " + powers + " powers learned" : null);
        }

        private static string Cost(int cost, bool initiation, GameObject player) =>
            initiation ? "Learned only by initiation" : "Cost " + cost + (player.Stat("SP") >= cost ? ", affordable" : ", not enough points");

        private static string Requirements(PowerEntry power, GameObject player)
        {
            var needs = new List<string>();
            // Until the player has the skill, Qud offers that in place of the power.
            if (power.ParentSkill != null && !power.IsSkillInitiatory && !player.HasSkill(power.ParentSkill.Class))
                needs.Add("the " + Clean(power.ParentSkill.Name) + " skill" + Met(false));
            // Any one of these sets of attributes is enough.
            var sets = new List<string>();
            foreach (var set in power.requirements)
            {
                var attributes = new List<string>();
                for (int i = 0; i < set.Attributes.Count; i++)
                    // Some powers list a minimum of 0.
                    if (set.Minimums[i] > 0) attributes.Add(set.Minimums[i] + " " + set.Attributes[i] + Met(player.BaseStat(set.Attributes[i]) >= set.Minimums[i]));
                if (attributes.Count > 0) sets.Add(string.Join(" and ", attributes));
            }
            if (sets.Count > 0) needs.Add(string.Join(", or ", sets));
            if (!string.IsNullOrEmpty(power.Requires))
                foreach (var name in power.Requires.CachedCommaExpansion())
                {
                    // Powers learned by initiation come in order, which Qud doesn't list as a requirement.
                    int index = power.IsSkillInitiatory ? power.ParentSkill.PowerList.IndexOf(power) : 0;
                    if (index > 0 && SkillFactory.Factory.TryGetFirstEntry(name, out var before) && power.ParentSkill.PowerList[index - 1] == before) continue;
                    needs.Add(Named(name, player, out bool has) + Met(has));
                }
            var excluded = new List<string>();
            if (!string.IsNullOrEmpty(power.Exclusion))
                foreach (var name in power.Exclusion.CachedCommaExpansion())
                    excluded.Add(Named(name, player, out bool has) + (has ? ", which you have" : ""));
            return Join(needs.Count == 0 ? null : "Requires " + string.Join("; ", needs),
                excluded.Count == 0 ? null : "Not allowed with " + string.Join("; ", excluded));
        }

        private static string Met(bool met) => met ? ", met" : ", not met";

        // A requirement names a skill, a power or a mutation.
        private static string Named(string id, GameObject player, out bool has)
        {
            if (SkillFactory.Factory.TryGetFirstEntry(id, out var skill))
            {
                has = player.HasSkill(id);
                return Clean(skill.Name);
            }
            if (MutationFactory.TryGetMutationEntry(id, out var mutation))
            {
                has = player.HasPart(mutation.Class);
                return Clean(mutation.Name);
            }
            has = false;
            return id;
        }

        // Qud compares an item it has no slot for with whatever is in the off hand, so a waterskin would be read with a torch.
        // Any item can be swung as an improvised weapon; like Qud's own equipment lists, this leaves those out.
        // Food has its own weak damage, so it doesn't count as improvised.
        internal static bool Comparable(GameObject item) =>
            item.IsThrownWeapon || item.HasPart<Armor>() || item.HasPart<Shield>() || item.HasPart<MissileWeapon>() ||
            item.HasPartDescendedFrom<ILightSource>() || item.GetPart<MeleeWeapon>()?.IsImprovisedWeapon() == false && !item.GetBlueprint().DescendsFrom("Food");
    }
}
