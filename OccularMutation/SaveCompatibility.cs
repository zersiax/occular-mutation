using System.Collections.Generic;
using HarmonyLib;
using Qud.API;
using XRL;

namespace OccularMutation
{
    // A save lists the IDs of the mods that were running. Up to version 0.7.5 this mod's ID was QudAccess, so Qud would
    // call older saves incomplete and offer first to restart with this mod turned off, which would leave the game silent.
    [HarmonyPatch(typeof(SaveGameInfo))]
    internal static class SaveCompatibility
    {
        internal const string FormerId = "QudAccess";

        [HarmonyPrefix, HarmonyPatch(nameof(SaveGameInfo.DifferentMods))]
        private static void BeforeCompare(SaveGameInfo __instance) => Rename(__instance.ModsEnabled, CurrentId);

        [HarmonyPrefix, HarmonyPatch(nameof(SaveGameInfo.TryRestoreModsAndLoadAsync))]
        private static void BeforeLoad(SaveGameInfo __instance) => Rename(__instance.ModsEnabled, CurrentId);

        private static string CurrentId => ModManager.GetMod(typeof(SaveCompatibility).Assembly)?.ID ?? "OccularMutation";

        // Replaces the former ID with the current one, once, in the save's own list.
        internal static void Rename(List<string> mods, string id)
        {
            if (mods == null) return;
            int index = mods.IndexOf(FormerId);
            if (index < 0) return;
            if (mods.Contains(id)) mods.RemoveAt(index);
            else mods[index] = id;
        }
    }
}
