using System;
using System.Collections.Generic;
using ConsoleLib.Console;
using UnityEngine;
using XRL;
using XRL.Core;
using XRL.UI;
using XRL.World;
using Detail = OccularMutation.SurroundingsText.Detail;
using GameObject = XRL.World.GameObject;

namespace OccularMutation
{
    // Describes the world as the player moves through it, by saying what changed since the last step.
    // TurnSpeech runs before Qud works out light and sight for the turn, so it only marks a reading as due.
    // The reading itself happens right after the next redraw, when both are current.
    [HasModSensitiveStaticCache]
    internal static class SurroundingsSpeech
    {
        internal const string DetailOption = "OptionOccularMutationSurroundings";
        internal const string TimeOption = "OptionOccularMutationTime";
        private static bool registered, due;
        private static string lastPeriod;
        private static bool lastWorld;
        private static int lastX, lastY, walked;

        // While steps follow each other this closely, wait for a pause, but no longer than the second time.
        private static readonly TimeSpan pause = TimeSpan.FromSeconds(0.25), longestWait = TimeSpan.FromSeconds(0.5);
        // The shortest automatic walk, in steps, that ends with a summary.
        private const int SummaryAfter = 2;
        // A line cut off sooner than this wasn't heard.
        private static readonly TimeSpan unheardFor = TimeSpan.FromSeconds(0.4);
        private static DateTime lastDue, lastRead;
        private static bool hurried;
        private static readonly SpaceText.Tracker space = new SpaceText.Tracker();
        private static readonly Dictionary<string, bool> walls = new Dictionary<string, bool>();
        private static readonly List<object> justTold = new List<object>();
        private static Zone lastZone;
        private static GameObject lastPlayer;
        private static readonly SurroundingsText.Memory memory = new SurroundingsText.Memory();

        [ModSensitiveCacheInit]
        public static void Register()
        {
            // Qud offers no way to remove this callback, so add it once.
            if (!registered) XRLCore.RegisterAfterRenderCallback(AfterRender);
            registered = true;
            Reset();
        }

        private static void Reset()
        {
            due = false;
            lastZone = null;
            lastPlayer = null;
            lastPeriod = null;
            lastWorld = false;
            lastX = lastY = -1;
            walked = 0;
            justTold.Clear();
            memory.Clear();
            LightSpeech.Reset();
            GroundSpeech.Reset();
            space.Reset();
        }

        internal static void Due()
        {
            var now = DateTime.UtcNow;
            hurried = now - lastDue < pause;
            lastDue = now;
            due = true;
        }

        private static Detail Level => SurroundingsText.ParseDetail(Options.GetOption(DetailOption, "Standard"));

        internal static Detail NextDetail()
        {
            var next = SurroundingsText.NextDetail(Level);
            Options.SetOption(DetailOption, next.ToString());
            return next;
        }

        private static void AfterRender(XRLCore core, ScreenBuffer buffer)
        {
            if (!due || GameManager.Instance?.CurrentGameView != Options.StageViewID) return;
            var player = The.Player;
            var cell = player?.CurrentCell;
            if (cell?.ParentZone == null || cell.ParentZone != The.ActiveZone) return;
            var now = DateTime.UtcNow;
            // Held arrow keys would otherwise start a new line on every step and finish none of them.
            if (hurried && !NearbyNavigation.Walking() && now - lastDue < pause && now - lastRead < longestWait) return;
            due = false;
            // An error here would stop the game from drawing.
            try
            {
                Read(player, cell, now);
            }
            catch (Exception error)
            {
                Debug.LogError("[OccularMutation] Surroundings: " + error);
            }
        }

        private static void Read(GameObject player, Cell cell, DateTime now)
        {
            var zone = cell.ParentZone;
            if (player != lastPlayer) Reset();
            bool arrived = zone != lastZone;
            if (arrived)
            {
                memory.Clear();
                GroundSpeech.Reset();
                space.Reset();
            }
            else if (now - lastRead < unheardFor) justTold.ForEach(memory.Forget);
            justTold.Clear();
            lastRead = now;
            int movedX = arrived || lastX < 0 ? 0 : cell.X - lastX, movedY = arrived || lastX < 0 ? 0 : cell.Y - lastY;
            lastPlayer = player;
            lastZone = zone;
            long turn = Calendar.TotalTimeTicks;
            var lines = new List<string>();
            bool important = false;
            // The world map is always drawn in full, so coming down from it starts afresh.
            if (zone.IsWorldMap() || !Options.GetOptionBool(LightSpeech.LightOption)) LightSpeech.Reset();
            else LightSpeech.Changes(cell, player, memory, turn, lines);
            bool moved = arrived || movedX != 0 || movedY != 0;
            bool walking = NearbyNavigation.Walking();
            if (!zone.IsWorldMap())
            {
                // After an automatic walk, one summary stands in for what each of its steps would have said.
                bool ended = !walking && walked >= SummaryAfter && Level != Detail.Off;
                var steps = ended ? new List<string>() : lines;
                if (moved)
                {
                    important = ReadSpace(cell, steps);
                    ReadGround(cell, player, turn, steps);
                }
                important |= ReadThings(cell, player, movedX, movedY, turn, moved && !ended, lines) || ended;
                if (ended) Summarise(cell, player, turn, lines);
            }
            if (!walking) walked = 0;
            else if (moved) walked++;
            ReadTime(zone, lines);
            lastX = cell.X;
            lastY = cell.Y;
            lastWorld = zone.IsWorldMap();
            Say(SurroundingsText.Sentences(lines), player, important);
        }

        // Everything about this place, whether or not it was announced before.
        internal static string Describe(Cell cell, GameObject player)
        {
            if (cell.ParentZone.IsWorldMap()) return ExplorationSpeech.Location(cell);
            var lines = new List<string>();
            DescribePlace(cell, player, Detail.Full, int.MaxValue, lines);
            var light = LightSpeech.Measure(cell, player);
            lines.Add(SurroundingsText.LightLine(light.Band, light.Reach, light.Daylight > 0, light.Source));
            return SurroundingsText.Sentences(lines);
        }

        // The shape, the ground and the nearest things. Returns what was named.
        private static List<object> DescribePlace(Cell cell, GameObject player, Detail detail, int limit, List<string> lines)
        {
            var here = SpaceAt(cell);
            lines.Add(here.Text);
            if (here.Openings.Count > 0) lines.Add("Opening, " + string.Join(" and ", here.Openings));
            if (detail > Detail.Brief) GroundSpeech.Describe(cell, player, lines);
            var keys = new List<object>();
            var things = SurroundingsText.Mentions(ThingSpeech.Sights(cell, player, detail, 0, 0, allWater: true), detail, new SurroundingsText.Memory(), 0);
            for (int i = 0; i < things.Count && i < limit; i++)
            {
                lines.Add(things[i].Text);
                keys.AddRange(things[i].Keys);
            }
            return keys;
        }

        private static void Summarise(Cell cell, GameObject player, long turn, List<string> lines)
        {
            var place = new List<string>();
            foreach (var key in DescribePlace(cell, player, Level, SurroundingsText.Limit(Level), place))
            {
                memory.Tell(key, turn);
                justTold.Add(key);
            }
            // A danger just announced is in the summary as well.
            foreach (string line in place) if (!lines.Contains(line)) lines.Add(line);
        }

        // Returns whether there was anything to say.
        private static bool ReadSpace(Cell cell, List<string> lines)
        {
            var detail = Level;
            bool outside = cell.ParentZone.IsOutside();
            string text = space.Enter(SpaceAt(cell), outside, detail == Detail.Brief || NearbyNavigation.Guiding(cell));
            if (text == null || detail == Detail.Off || NearbyNavigation.Walking()) return false;
            lines.Add(text);
            return true;
        }

        internal static SpaceText.Space SpaceAt(Cell cell) =>
            SpaceText.Read((x, y) => Tile(cell.ParentZone.GetCell(x, y)), cell.X, cell.Y, cell.ParentZone.IsOutside());

        private static SpaceText.Tile Tile(Cell cell)
        {
            if (cell == null) return SpaceText.Tile.Edge;
            if (!cell.IsExplored()) return SpaceText.Tile.Unseen;
            var tile = SpaceText.Tile.Open;
            foreach (var obj in cell.Objects)
            {
                if (obj.Render?.Visible != true) continue;
                if (obj.HasPart("Door")) return SpaceText.Tile.Door;
                if (!walls.TryGetValue(obj.Blueprint, out bool wall))
                {
                    var blueprint = obj.GetBlueprint();
                    // Solid trees count as walls in the game, but a wood is open ground.
                    walls[obj.Blueprint] = wall = blueprint.IsWall() && !ThingSpeech.IsPlant(blueprint);
                }
                if (wall) tile = SpaceText.Tile.Wall;
            }
            return tile;
        }

        private static void ReadGround(Cell cell, GameObject player, long turn, List<string> lines)
        {
            // Keep following the ground when nothing is said, so that the next change is a real one.
            var said = new List<string>();
            GroundSpeech.Changes(cell, player, turn, said);
            if (Level >= Detail.Standard && !NearbyNavigation.Guiding(cell) && !NearbyNavigation.Walking()) lines.AddRange(said);
        }

        // Returns whether there is danger.
        private static bool ReadThings(Cell cell, GameObject player, int movedX, int movedY, long turn, bool moved, List<string> lines)
        {
            var detail = Level;
            if (detail == Detail.Off) return false;
            // Guidance reads the remaining distance after each step, so leave room for it.
            if (NearbyNavigation.Guiding(cell)) detail = Detail.Brief;
            // Danger can come closer while the player waits, and matters on an automatic walk too.
            bool dangerOnly = !moved || NearbyNavigation.Walking();
            var dangers = new List<string>();
            int left = SurroundingsText.Limit(detail);
            foreach (var mention in SurroundingsText.Mentions(ThingSpeech.Sights(cell, player, detail, movedX, movedY), detail, memory, turn))
            {
                bool danger = mention.Rank == SurroundingsText.Rank.Danger;
                if (left-- <= 0 || (dangerOnly && !danger)) break;
                (danger ? dangers : lines).Add(mention.Text);
                foreach (var key in mention.Keys)
                {
                    memory.Tell(key, turn);
                    justTold.Add(key);
                }
            }
            lines.InsertRange(0, dangers);
            return dangers.Count > 0;
        }

        // Each new part of the day, and the plain word for it when the player arrives in a place.
        // Qud logs the name itself on arrival, and underground the time of day changes nothing.
        private static void ReadTime(Zone zone, List<string> lines)
        {
            bool world = zone.IsWorldMap();
            // The last period stays as it was underground, so that a new one is announced on the way out.
            if (!world && !zone.IsOutside() && Level != Detail.Full) return;
            string period = Calendar.GetTime();
            bool arrived = lastPeriod == null || (lastWorld && !world);
            bool changed = !arrived && period != lastPeriod;
            lastPeriod = period;
            if (!Options.GetOptionBool(TimeOption)) return;
            if (arrived && !world) lines.Add(SurroundingsText.PlainTime(period));
            if (changed) lines.Add(SurroundingsText.Period(period));
            if (!zone.IsOutside() || world || (!arrived && !changed)) return;
            string forecast = SurroundingsText.Forecast(LightSpeech.TurnOfDay);
            if (!lines.Contains(forecast)) lines.Add(forecast);
        }

        private static void Say(string text, GameObject player, bool important)
        {
            if (text == null) return;
            var manager = GameManager.Instance;
            manager?.uiQueue?.queueTask(() =>
            {
                if (manager.CurrentGameView == Options.StageViewID && player == The.Player) SpeechWish.AnnounceSurroundings(text, important);
            });
        }
    }
}
