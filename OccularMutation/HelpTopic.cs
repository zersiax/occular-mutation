using System.Collections.Generic;
using HarmonyLib;
using Qud.UI;
using XRL;
using XRL.Help;

namespace OccularMutation
{
    // Help.xml adds a "Occular Mutation" topic to Qud's own Help (F1 by default). Mod topics load after
    // the base manual, so this moves it to the top, where Help opens.
    [HarmonyPatch(typeof(HelpScreen), nameof(HelpScreen.HelpMenu))]
    internal static class HelpTopic
    {
        internal const string Topic = "Occular Mutation";

        [HarmonyPrefix]
        private static void PutFirst()
        {
            var manual = The.Manual;
            if (manual == null || !manual.Pages.TryGetValue(Topic, out var page)) return;
            var reordered = new Dictionary<string, XRLManualPage> { [Topic] = page };
            foreach (var entry in manual.Pages)
                if (entry.Key != Topic) reordered[entry.Key] = entry.Value;
            manual.Pages = reordered;
            manual.Page.Remove(page);
            manual.Page.Insert(0, page);
        }
    }
}
