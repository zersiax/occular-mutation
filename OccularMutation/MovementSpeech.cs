using System;
using HarmonyLib;
using XRL.UI;
using XRL.World;
using XRL.World.Capabilities;

namespace OccularMutation
{
    // Footsteps confirm the player's own steps, a splash marks open liquid, and a knock marks
    // a step that a wall or other solid object stopped. Qud often names the obstacle in its log as well.
    // Successful player steps on the world map are passed to TurnSpeech, which otherwise only runs at the start of a player turn.
    [HarmonyPatch(typeof(GameObject), nameof(GameObject.Move),
        new[] { typeof(string), typeof(GameObject), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool),
            typeof(GameObject), typeof(GameObject), typeof(bool), typeof(int?), typeof(string), typeof(int?), typeof(bool), typeof(bool),
            typeof(GameObject), typeof(GameObject), typeof(int) },
        new[] { ArgumentType.Normal, ArgumentType.Out, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal,
            ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal,
            ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal,
            ArgumentType.Normal })]
    internal static class MovementSpeech
    {
        internal const string SoundsOption = "OptionOccularMutationMovementSounds";
        private static Cell lastFrom, lastStep;
        private static DateTime lastSound;

        [HarmonyPrefix]
        private static void BeforeMove(GameObject __instance, out Cell __state) =>
            __state = __instance.IsPlayer() ? __instance.CurrentCell : null;

        [HarmonyPostfix]
        private static void AfterMove(GameObject __instance, string Direction, bool Forced, bool System, bool __result, Cell __state)
        {
            // Qud nests Move calls at varying depths (a world map step arrives at depth 2), so a
            // step is recognised by the player's cell changing, once for each pair of cells.
            if (__state == null || !__instance.IsPlayer()) return;
            var cell = __instance.CurrentCell;
            if (__result)
            {
                if (cell == null || cell == __state || (cell == lastStep && __state == lastFrom)) return;
                lastFrom = __state;
                lastStep = cell;
                bool world = cell.ParentZone?.IsWorldMap() == true;
                if (!Forced && !System) Play(!world && cell.HasOpenLiquidVolume() ? "occularmutation_splash" : "occularmutation_step", world ? 0.8f : 1f);
                if (world) TurnSpeech.ReadWorldStep();
                return;
            }
            if (Forced || System || AutoAct.IsActive() || cell != __state || cell?.ParentZone == null) return;
            var to = cell.GetCellFromDirection(Direction, BuiltOnly: true);
            if (to == null ? cell.ParentZone.IsWorldMap() : Blocks(to, __instance)) Play("occularmutation_bump", 1f);
        }

        // A solid square without a creature to attack; doors that the bump opened are no longer solid.
        private static bool Blocks(Cell to, GameObject player) =>
            to.ParentZone == player.CurrentCell.ParentZone && to.IsSolidFor(player) &&
            to.GetCombatTarget(player, IgnoreFlight: true, AllowInanimate: false) == null;

        private static void Play(string clip, float pitch)
        {
            if (!Options.Sound || !Options.GetOptionBool(SoundsOption)) return;
            // Fast automove can step more often than a footstep lasts.
            var now = DateTime.UtcNow;
            if ((now - lastSound).TotalMilliseconds < 45) return;
            lastSound = now;
            SoundManager.PlaySound(clip, PitchVariance: 0.06f, Volume: 0.6f, Pitch: pitch);
        }
    }
}
