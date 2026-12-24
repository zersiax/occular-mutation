using System;
using System.Collections.Generic;
using HarmonyLib;
using XRL;
using XRL.Rules;
using XRL.World;
using XRL.World.Parts;
using static OccularMutation.SpokenText;

namespace OccularMutation
{
    // Firing and throwing use MissileWeapon.ShowPicker, a targeting loop separate
    // from PickTarget. It recomputes the line to the reticle every frame.
    [HarmonyPatch]
    internal static class MissileSpeech
    {
        internal const string View = "FireMissileWeapon";

        private sealed class Session
        {
            public string Introduction;
            public int Range;
            public int X = int.MinValue, Y;
        }

        private static volatile Session session;
        private static int throwing;

        [HarmonyPrefix, HarmonyPatch(typeof(Combat), nameof(Combat.ThrowWeapon))]
        private static void StartThrow() => throwing++;

        private const int UnlimitedRange = 999;

        [HarmonyFinalizer, HarmonyPatch(typeof(Combat), nameof(Combat.ThrowWeapon))]
        private static void EndThrow() => throwing = Math.Max(0, throwing - 1);

        [HarmonyPrefix, HarmonyPatch(typeof(MissileWeapon), nameof(MissileWeapon.ShowPicker))]
        private static void StartFire(int Range, GameObject Projectile)
        {
            // Firing passes the loaded projectile, or the shooter when the weapon has none; then the weapons are named.
            string item = Projectile == null || Projectile.IsPlayer() ? (throwing > 0 ? null : Weapons()) : Projectile.DisplayNameOnlyStripped;
            string action = Join(throwing > 0 ? "Throw" : "Fire", item);
            // Bows and guns report 999, Qud's unlimited range.
            session = new Session { Introduction = Join(action, Range < UnlimitedRange ? "Range " + Range : null), Range = Range };
        }

        [HarmonyFinalizer, HarmonyPatch(typeof(MissileWeapon), nameof(MissileWeapon.ShowPicker))]
        private static void EndFire() => session = null;

        private static string Weapons()
        {
            var weapons = The.Player?.GetMissileWeapons();
            if (weapons == null || weapons.Count == 0) return null;
            return string.Join(" and ", weapons.ConvertAll(weapon => weapon.DisplayNameOnlyStripped));
        }

        [HarmonyTranspiler, HarmonyPatch(typeof(MissileWeapon), nameof(MissileWeapon.ShowPicker))]
        internal static IEnumerable<CodeInstruction> ObserveFire(IEnumerable<CodeInstruction> instructions)
        {
            var line = AccessTools.Method(typeof(Zone), nameof(Zone.Line),
                new[] { typeof(int), typeof(int), typeof(int), typeof(int), typeof(bool) });
            var observer = AccessTools.Method(typeof(MissileSpeech), nameof(AimLine));
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(line)) instruction.operand = observer;
                yield return instruction;
            }
        }

        private static List<Point> AimLine(int fromX, int fromY, int x, int y, bool readOnly)
        {
            var points = Zone.Line(fromX, fromY, x, y, readOnly);
            var current = session;
            if (current == null || (x == current.X && y == current.Y)) return points;
            current.X = x;
            current.Y = y;
            try { Describe(current, points); }
            catch (Exception error) { UnityEngine.Debug.LogWarning("[OccularMutation] Aim description failed: " + error.Message); }
            return points;
        }

        private static void Describe(Session current, List<Point> points)
        {
            var player = The.Player;
            var from = player?.CurrentCell;
            var zone = from?.ParentZone;
            var cell = zone?.GetCell(current.X, current.Y);
            if (cell == null) return;
            int distance = Math.Max(0, points.Count - 1);
            string blocker = null;
            for (int i = 1; i < points.Count - 1 && blocker == null; i++)
            {
                var step = zone.GetCell(points[i].X, points[i].Y);
                if (step == null || !step.IsVisible()) continue;
                var obstacle = step.GetCombatTarget(player, IgnoreFlight: true, Phase: 5, AllowInanimate: false);
                if (obstacle != null && obstacle.IsVisible()) blocker = "In the way: " + obstacle.DisplayNameOnlyStripped;
            }
            float cover = 0f;
            if (distance > 0)
            {
                var path = MissileWeapon.CalculateMissilePath(zone, from.X, from.Y, cell.X, cell.Y, IncludeStart: false,
                    IncludeCover: true, MapCalculated: true, Actor: player);
                if (path?.Cover != null && path.Cover.Count > 0) cover = path.Cover[Math.Min(path.Cover.Count - 1, distance - 1)];
            }
            string text = Join(current.Introduction, ExplorationSpeech.Offset(cell.X - from.X, cell.Y - from.Y), Aimed(cell, player),
                distance > current.Range ? "Out of range" : null, blocker, distance > 0 ? CoverBand(cover) : null);
            current.Introduction = null;
            GameManager.Instance.uiQueue.queueTask(() =>
            {
                if (session == current && GameManager.Instance.CurrentGameView == View) SpeechWish.Announce(text, true);
            });
        }

        internal static string Aimed(Cell cell, GameObject player)
        {
            var target = cell.IsVisible() ? cell.GetCombatTarget(player, IgnoreFlight: true, Phase: 5, AllowInanimate: false) : null;
            if (target == null || !target.IsVisible()) return ExplorationSpeech.VisibleTile(cell);
            var description = target.GetPart<Description>();
            return Join(target.DisplayNameOnlyStripped, Clean(Strings.WoundLevel(target)), Clean(description?.GetFeelingDescription()),
                Clean(description?.GetDifficultyDescription()));
        }

        // The picker colours the path by cumulative cover with these thresholds.
        internal static string CoverBand(float cover) =>
            cover >= 1f ? "Blocked" : cover >= 0.8f ? "Heavy cover" : cover >= 0.5f ? "Partial cover" : cover >= 0.2f ? "Light cover" : "Clear shot";
    }
}
