using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using HarmonyLib;
using Qud.UI;
using XRL;
using XRL.Rules;
using XRL.UI;
using XRL.World;
using static OccularMutation.SpokenText;

namespace OccularMutation
{
    [HarmonyPatch(typeof(PlayerStatusBar), nameof(PlayerStatusBar.Update))]
    internal static class ExplorationSpeech
    {
        private static readonly string[] compass = { "North", "Northeast", "East", "Southeast", "South", "Southwest", "West", "Northwest" };
        private static readonly int[] dx = { 0, 1, 1, 1, 0, -1, -1, -1 };
        private static readonly int[] dy = { -1, -1, 0, 1, 1, 1, 0, -1 };

        [HarmonyPostfix]
        private static void ReadCommands(PlayerStatusBar __instance)
        {
            var manager = GameManager.Instance;
            if (manager == null || manager.CurrentGameView != Options.StageViewID ||
                !UnityEngine.Application.isFocused) return;
            if (ControlManager.isCommandDown("OccularMutationToggleSounds", skipTutorialCheck: true))
            {
                bool enabled = !Options.GetOptionBool(MovementSpeech.SoundsOption);
                Options.SetOption(MovementSpeech.SoundsOption, enabled);
                SpeechWish.Announce(enabled ? "Movement sounds on" : "Movement sounds off", true);
                return;
            }
            if (Down("OccularMutationDetail"))
            {
                SpeechWish.Announce("Surroundings: " + SurroundingsSpeech.NextDetail(), true);
                return;
            }
            string command = Down("OccularMutationStatus") ? "status" : Down("OccularMutationSurroundings") ? "adjacent"
                : Down("OccularMutationScan") ? "scan" : Down("OccularMutationCreatures") ? "creatures"
                : Down("OccularMutationDescribe") ? "describe" : Down("OccularMutationLight") ? "light" : null;
            if (command == null) return;
            string vitals = null, details = null;
            if (command == "status")
            {
                vitals = Hud(__instance.HPBar?.text?.text);
                details = Join(Hud(__instance.FoodStatusText?.text), Hud(__instance.XPBar?.text?.text), Hud(__instance.WeightText?.text),
                    Hud(__instance.TempText?.text), Hud(__instance.TimeText?.GetComponent<UITextSkin>()?.text));
            }

            manager.gameQueue.queueTask(() =>
            {
                var cell = The.PlayerCell;
                if (cell?.ParentZone == null || manager.CurrentGameView != Options.StageViewID) return;
                string text = command == "status" ? Join(Location(cell), vitals, Effects(The.Player), details)
                    : command == "adjacent" ? Adjacent(cell) : command == "scan" ? Scan(cell)
                    : command == "describe" ? SurroundingsSpeech.Describe(cell, The.Player) : command == "light" ? LightSpeech.Describe(cell, The.Player)
                    : Creatures(cell);
                manager.uiQueue.queueTask(() =>
                {
                    if (manager.CurrentGameView == Options.StageViewID) SpeechWish.Announce(text, true);
                });
            });
        }

        // These only read, so Qud's tutorial filter does not apply to them.
        private static bool Down(string command) => ControlManager.isCommandDown(command, skipTutorialCheck: true);

        internal static string Location(Cell cell, bool named = true)
        {
            var zone = cell.ParentZone;
            return Join(named ? Clean(zone.DisplayName) : null, "Column " + (cell.X + 1) + ", row " + (cell.Y + 1),
                zone.IsWorldMap() ? WorldMapSpeech.Describe(cell) : null);
        }

        // Status bar text uses # for pounds, $ for drams and ø for degrees.
        internal static string Hud(string text)
        {
            text = Clean(text);
            if (text.Length == 0) return text;
            text = Regex.Replace(text, @"^LVL:\s*(\d+)\s*Exp:\s*(\d+)\s*/\s*(\d+)$", "Level $1. Experience $2 of $3");
            text = Regex.Replace(text, @"^HP:\s*(\d+)\s*/\s*(\d+)$", "HP $1 of $2");
            text = Regex.Replace(text, @"^T:\s*(-?\d+)\s*ø$", "Temperature $1 degrees");
            text = Regex.Replace(text, @"(\d+)\s*/\s*(\d+)#", "$1 of $2 lb,");
            text = Regex.Replace(text, @"(-?\d+)\$", "$1 drams");
            return text.Trim().TrimEnd(',');
        }

        internal static List<string> EffectNames(GameObject player)
        {
            var names = new List<string>();
            if (player?.Effects == null) return names;
            foreach (var effect in player.Effects)
            {
                if (effect == null || effect.SuppressInStageDisplay() || effect.Duration <= 0) continue;
                string name = Clean(effect.GetDescription());
                if (name.Length > 0 && !names.Contains(name)) names.Add(name);
            }
            return names;
        }

        internal static string Effects(GameObject player)
        {
            var names = EffectNames(player);
            return names.Count == 0 ? "No active effects" : "Effects: " + string.Join(", ", names);
        }

        internal static string Offset(int x, int y) => SurroundingsText.Offset(x, y);

        internal static string VisibleTile(Cell cell) => TileName(cell, true);

        // The world map is drawn in full, so its terrain is named without a sight check.
        internal static string TileName(Cell cell, bool requireSight)
        {
            if (cell == null) return "zone edge";
            if (requireSight && (!cell.IsVisible() || !cell.IsLit())) return Unseen(cell);
            var shown = cell.GetHighestRenderLayerObject(obj => (!requireSight || obj.IsVisible()) && obj.HasPart("Description") && !obj.IsPlayer());
            return shown == null ? "clear" : Clean(shown.DisplayName);
        }

        // Why a square can't be seen: nothing lights it, or something is in the way.
        private static string Unseen(Cell cell)
        {
            var from = The.PlayerCell;
            return from != null && from.ParentZone == cell.ParentZone && !cell.IsLit() &&
                cell.ParentZone.CalculateLOS(from, cell.X, cell.Y) ? "dark" : "out of sight";
        }

        private static string Adjacent(Cell cell)
        {
            var tiles = new string[compass.Length];
            for (int i = 0; i < tiles.Length; i++)
                tiles[i] = compass[i] + ", " + VisibleTile(cell.ParentZone.GetCell(cell.X + dx[i], cell.Y + dy[i]));
            return string.Join(". ", tiles);
        }

        // Walk each compass line until something stops sight or movement.
        internal static string Scan(Cell cell)
        {
            var player = The.Player;
            var zone = cell.ParentZone;
            var lines = new string[compass.Length];
            for (int i = 0; i < compass.Length; i++)
            {
                int open = 0;
                string end = "zone edge";
                for (int step = 1; ; step++)
                {
                    var next = zone.GetCell(cell.X + dx[i] * step, cell.Y + dy[i] * step);
                    if (next == null) break;
                    if (!next.IsVisible() || !next.IsLit())
                    {
                        end = next.IsExplored() && next.IsSolidFor(player) ? Solid(next, player, false) : Unseen(next);
                        break;
                    }
                    var creature = next.GetCombatTarget(player, IgnoreFlight: true, AllowInanimate: false);
                    if (creature != null && creature.IsVisible())
                    {
                        end = creature.DisplayNameOnlyStripped;
                        break;
                    }
                    if (next.IsSolidFor(player))
                    {
                        end = Solid(next, player, true);
                        break;
                    }
                    open++;
                }
                lines[i] = ScanLine(compass[i], open, end);
            }
            return string.Join(". ", lines);
        }

        internal static string ScanLine(string direction, int open, string end) =>
            direction + ", " + (open == 0 ? end : open + " open, then " + end);

        internal static string Solid(Cell cell, GameObject player, bool visible)
        {
            foreach (var obj in cell.Objects)
                if (obj != player && obj.ConsiderSolidFor(player) && (!visible || obj.IsVisible()))
                    return Clean(obj.DisplayName);
            return "blocked";
        }

        private static string Creatures(Cell cell)
        {
            const int radius = 8;
            var player = The.Player;
            var nearby = cell.ParentZone.FastSquareVisibility(cell.X, cell.Y, radius, "Brain", player,
                VisibleToPlayerOnly: true, IncludeWalls: true, skip: player);
            var entries = new List<GameObject>(nearby);
            entries.RemoveAll(obj => obj.CurrentCell == null || !obj.CurrentCell.IsLit());
            entries.Sort((left, right) => left.DistanceTo(player).CompareTo(right.DistanceTo(player)));
            var lines = new List<string>();
            var target = Sidebar.CurrentTarget;
            if (target?.CurrentCell?.ParentZone == cell.ParentZone && target.IsVisible())
            {
                var about = target.GetPart<XRL.World.Parts.Description>();
                lines.Add(Join("Target " + target.DisplayNameOnlyStripped, Clean(Strings.WoundLevel(target)), Clean(about?.GetFeelingDescription()),
                    Offset(target.CurrentCell.X - cell.X, target.CurrentCell.Y - cell.Y)));
            }
            if (entries.Count == 0)
            {
                lines.Add("No visible creatures within eight tiles");
                return string.Join(". ", lines) + ".";
            }
            lines.Add(entries.Count + (entries.Count == 1 ? " visible creature" : " visible creatures") + " within eight tiles");
            foreach (var obj in entries)
            {
                var description = obj.GetPart<XRL.World.Parts.Description>();
                lines.Add(Join(Clean(obj.DisplayName) + ", " + Offset(obj.CurrentCell.X - cell.X, obj.CurrentCell.Y - cell.Y),
                    Clean(Strings.WoundLevel(obj)), Clean(description?.GetFeelingDescription())));
            }
            return string.Join(". ", lines);
        }
    }
}
