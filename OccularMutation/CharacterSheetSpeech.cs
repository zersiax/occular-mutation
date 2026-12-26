using Qud.UI;
using XRL.UI.Framework;
using XRL.World;
using XRL.World.Parts;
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
                return Join(VisibleLabel(attributes.attributePointsText), VisibleLabel(attributes.mutationPointsText));
            if (tab is SkillsAndPowersStatusScreen skills) return Label(skills.spText).Replace(" (SP)", "");
            return "";
        }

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
                return Label(powers.mutationsDetails);
            }
            if (row is SkillsAndPowersLine skill && tab is SkillsAndPowersStatusScreen skills &&
                skill.GetNavigationContext() is SkillsAndPowersLine.Context node && node.data?.entry != null)
            {
                skills.UpdateDetailsFromNode(node.data.entry);
                return Join(Label(skills.learnedText), Label(skills.requirementsText), Label(skills.requiredSkillsText), Label(skills.detailsText));
            }
            if (row is TinkeringLine recipe && tab is TinkeringStatusScreen tinkering && tinkering.detailsLine != null &&
                recipe.GetNavigationContext() is TinkeringLine.Context schematic && schematic.data != null && !schematic.data.category)
            {
                var pane = tinkering.detailsLine;
                // A modification without an applicable item has no cost, and Qud logs an error each time the pane asks for it.
                if (schematic.data.mode == 0 || schematic.data.modObject != null) pane.setData(schematic.data);
                return Join(VisibleLabel(pane.descriptionText), VisibleLabel(pane.modDescriptionText), Ingredients(VisibleLabel(pane.modBitCostText)));
            }
            return null;
        }

        // Qud compares an item it has no slot for with whatever is in the off hand, so a waterskin would be read with a torch.
        // Any item can be swung as an improvised weapon; like Qud's own equipment lists, this leaves those out.
        internal static bool Comparable(GameObject item) =>
            item.IsThrownWeapon || item.HasPart<Armor>() || item.HasPart<Shield>() || item.HasPart<MissileWeapon>() ||
            item.HasPartDescendedFrom<ILightSource>() || item.GetPart<MeleeWeapon>()?.IsImprovisedWeapon() == false;
    }
}
