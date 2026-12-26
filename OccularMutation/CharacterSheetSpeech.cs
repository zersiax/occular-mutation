using Qud.UI;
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
    }
}
