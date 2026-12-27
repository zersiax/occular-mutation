using System;
using System.Collections.Generic;
using XRL.World;
using static OccularMutation.SpokenText;

namespace OccularMutation
{
    // Follows what the player walks on. Qud's "You pass by" leaves out floors, paths and water that is waded through.
    internal static class GroundSpeech
    {
        private const int BranchWait = 5;
        private static readonly Dictionary<string, bool> floors = new Dictionary<string, bool>();

        private static bool started;
        private static string current, runs, pending;
        private static bool currentPath;
        private static string lastBranches;
        private static long branchTurn;

        internal static void Reset()
        {
            started = false;
            current = runs = pending = lastBranches = null;
            currentPath = false;
            branchTurn = long.MinValue / 2;
        }

        // The name of the floor, path or bridge in a square, or null for plain ground.
        private static string Floor(Cell cell)
        {
            foreach (var obj in cell.Objects)
            {
                if (obj.Render == null || !obj.Render.Visible) continue;
                if (!floors.TryGetValue(obj.Blueprint, out bool floor))
                {
                    var blueprint = obj.GetBlueprint();
                    floors[obj.Blueprint] = floor = blueprint.DescendsFrom("Floor") || blueprint.DescendsFrom("Walkway");
                }
                if (!floor) continue;
                string name = LightSpeech.Named(obj);
                // Plain ground is called "[Ground]".
                if (name.Length > 0 && name[0] != '[') return name;
            }
            return null;
        }

        private static bool IsPath(string name) => name != null && (name.EndsWith("path", StringComparison.OrdinalIgnoreCase) ||
            name.EndsWith("walkway", StringComparison.OrdinalIgnoreCase));

        // Water deep enough to wade or swim in. The game announces wading and swimming themselves as effects.
        private static string Water(Cell cell, GameObject player)
        {
            if (player.IsFlying || cell.HasBridge()) return null;
            var water = cell.GetWadingDepthLiquid();
            return water == null ? null : Clean(water.LiquidVolume.GetLiquidName());
        }

        private static SurroundingsText.Path Trace(Cell cell, string name) => SurroundingsText.Trace((x, y) =>
        {
            var next = cell.ParentZone.GetCell(x, y);
            return next != null && next.IsExplored() && (Floor(next) == name || next.HasObjectWithPart("Door"));
        }, cell.X, cell.Y);

        private static string Line(string name, SurroundingsText.Path trace) => name + (trace?.Runs == null ? "" : ", " + trace.Runs);

        // The ground here, whether or not it changed.
        internal static void Describe(Cell cell, GameObject player, List<string> lines)
        {
            string water = Water(cell, player), name = water ?? Floor(cell);
            if (name == null) return;
            var trace = water == null && IsPath(name) ? Trace(cell, name) : null;
            lines.Add(Line(name, trace));
            if (trace != null) lines.Add(SurroundingsText.PathBranches(trace));
        }

        internal static void Changes(Cell cell, GameObject player, long turn, List<string> lines)
        {
            string water = Water(cell, player);
            string name = water ?? Floor(cell);
            bool path = water == null && IsPath(name);
            var trace = path ? Trace(cell, name) : null;
            string state = name + "|" + trace?.Runs;
            // A path that widens has no direction for a while, which is no news.
            if (state != current + "|" + runs && !(started && name == current && trace?.Runs == null))
            {
                // The edge of a path is ragged, so a change must last for two steps. Water and bridges can't wait.
                bool sure = !started || water != null || cell.HasBridge() || state == pending;
                pending = state;
                if (sure)
                {
                    if (name != null) lines.Add(Line(name, trace));
                    else if (currentPath) lines.Add("Off the path");
                    current = name;
                    runs = trace?.Runs;
                    currentPath = path;
                }
            }
            else pending = null;
            started = true;

            string branches = trace == null ? null : SurroundingsText.PathBranches(trace);
            if (branches != null && branches != lastBranches && turn - branchTurn > BranchWait)
            {
                lines.Add(branches);
                branchTurn = turn;
            }
            lastBranches = branches;
        }
    }
}
