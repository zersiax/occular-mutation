using System;
using System.Collections.Generic;

namespace OccularMutation
{
    // The wording and rules of the surroundings announcements. Nothing here uses the game's types,
    // so dev/SurroundingsChecks.csproj can check them without starting it.
    internal static class SurroundingsText
    {
        internal enum Band { Blind, Dark, Near, Dim, Full }
        internal enum Detail { Off, Brief, Standard, Full }
        internal enum Rank { Danger, Exit, Landmark, Goods, Furnishing, Background }

        // How many squares off each rank is worth naming, for Brief, Standard and Full. Zero leaves it out.
        private static readonly int[][] ranges =
        {
            new[] { 3, 3, 3 }, new[] { 6, 6, 12 }, new[] { 0, 12, 20 }, new[] { 0, 6, 12 }, new[] { 0, 3, 6 }, new[] { 0, 0, 12 }
        };
        private static readonly int[] limits = { 1, 3, 5 };
        private const int CrowdSize = 6;

        private const int NearReach = 10, DimReach = 40, Margin = 2;

        // Joins sentences, starting each with a capital letter.
        internal static string Sentences(params string[] parts) => Sentences((IEnumerable<string>)parts);

        internal static string Sentences(IEnumerable<string> parts)
        {
            var result = new List<string>();
            foreach (string part in parts)
            {
                string text = part?.Trim().TrimEnd('.');
                if (!string.IsNullOrEmpty(text)) result.Add(char.ToUpperInvariant(text[0]) + text.Substring(1));
            }
            return result.Count == 0 ? null : string.Join(". ", result) + ".";
        }

        private static Band ReachBand(int reach) => reach <= 0 ? Band.Dark : reach <= NearReach ? Band.Near : reach <= DimReach ? Band.Dim : Band.Full;

        // How light it is. The reach is the number of squares lit before darkness, or less than zero when every direction
        // ends at a wall first. In a small space that says nothing about the light, so the previous band stays.
        internal static Band LightBand(int reach, bool enclosed, Band? previous)
        {
            bool known = previous.HasValue && previous.Value > Band.Dark;
            if (reach < 0) return enclosed && known ? previous.Value : Band.Full;
            var band = ReachBand(reach);
            if (!known || band == Band.Dark || band == previous.Value) return band;
            // Two squares past the edge of a band, so that flickering light doesn't repeat it.
            return band > previous.Value ? Max(previous.Value, ReachBand(reach - Margin)) : Min(previous.Value, ReachBand(reach + Margin));
        }

        private static Band Max(Band a, Band b) => a > b ? a : b;
        private static Band Min(Band a, Band b) => a < b ? a : b;

        internal static string LightLine(Band band, int reach, bool daylight, string source)
        {
            switch (band)
            {
                case Band.Blind: return "Blind. You can't see anything";
                case Band.Dark: return "Darkness. You can't see around you";
                case Band.Full: return daylight ? "Full daylight" : "Well lit";
            }
            string by = source == null ? "" : ", lit by " + source;
            if (reach < 0) return "Lit as far as the walls" + (source == null ? "" : " by " + source);
            string squares = Squares(reach);
            return band == Band.Dim ? "Dim. You see about " + squares + by : "Dark beyond " + squares + by;
        }

        internal static string Squares(int count) => count + (count == 1 ? " square" : " squares");

        // Qud's daylight is a circle around the player that grows by a square each turn after dawn and shrinks again at dusk.
        internal static int DaylightReach(int turnOfDay)
        {
            if (turnOfDay < 250) return 0;
            if (turnOfDay < 913) return turnOfDay - 250;
            return Math.Max(0, 80 - (turnOfDay - 913));
        }

        // The turn at which daylight is wide enough to be called full, the last turn before it shrinks, and nightfall.
        private const int FirstLight = 251, FullDaylight = 293, DuskBegins = 913, Nightfall = 993;

        // The game's names for the parts of the day, in plain words.
        internal static string PlainTime(string period)
        {
            switch (period)
            {
                case "Beetle Moon Zenith": return "middle of the night";
                case "Waning Beetle Moon": return "late night";
                case "The Shallows": return "just before dawn";
                case "Harvest Dawn": return "early morning";
                case "Waxing Salt Sun": return "mid-morning";
                case "High Salt Sun": return "midday";
                case "Waning Salt Sun": return "early afternoon";
                case "Hindsun": return "mid-afternoon";
                case "Jeweled Dusk": return "early evening";
                case "Waxing Beetle Moon": return "night";
                default: return null;
            }
        }

        internal static string Period(string period)
        {
            string plain = PlainTime(period);
            return plain == null ? period : period + ", " + plain;
        }

        // What daylight is about to do outdoors, or null while nothing changes soon.
        internal static string Forecast(int turnOfDay)
        {
            if (turnOfDay > 150 && turnOfDay < FirstLight) return "First light " + In(FirstLight - turnOfDay);
            if (turnOfDay >= FirstLight && turnOfDay < FullDaylight) return "Full daylight " + In(FullDaylight - turnOfDay);
            if (turnOfDay > 900 && turnOfDay < DuskBegins)
                return "Light starts to fail " + In(DuskBegins - turnOfDay) + ". Full dark " + In(Nightfall - turnOfDay);
            return turnOfDay >= DuskBegins && turnOfDay < Nightfall ? "Full dark " + In(Nightfall - turnOfDay) : null;
        }

        private static string In(int turns) => turns < 5 ? "in a few turns" : "in about " + Math.Max(10, (turns + 5) / 10 * 10) + " turns";

        internal static Detail ParseDetail(string option) => Enum.TryParse(option, true, out Detail detail) ? detail : Detail.Standard;

        internal static Detail NextDetail(Detail detail) => detail == Detail.Full ? Detail.Off : detail + 1;

        internal static int Range(Rank rank, Detail detail) => detail == Detail.Off ? 0 : ranges[(int)rank][(int)detail - 1];

        // The most things to name in one step.
        internal static int Limit(Detail detail) => detail == Detail.Off ? 0 : limits[(int)detail - 1];

        internal static string Offset(int x, int y)
        {
            if (x == 0 && y == 0) return "here";
            return Pair(x == 0 ? null : Math.Abs(x) + (x < 0 ? " west" : " east"), y == 0 ? null : Math.Abs(y) + (y < 0 ? " north" : " south"));
        }

        private static string Pair(string horizontal, string vertical) =>
            horizontal == null ? vertical : vertical == null ? horizontal : horizontal + ", " + vertical;

        // Where a stretch of squares lies, leaving out a direction in which it reaches past the player on both sides.
        internal static string Extent(int minX, int maxX, int minY, int maxY) =>
            Pair(Span(minX, maxX, " west", " east"), Span(minY, maxY, " north", " south")) ?? "all around";

        private static string Span(int min, int max, string below, string above)
        {
            if (min <= 0 && max >= 0) return null;
            int near = Math.Min(Math.Abs(min), Math.Abs(max)), far = Math.Max(Math.Abs(min), Math.Abs(max));
            return (near == far ? near.ToString() : near + " to " + far) + (max < 0 ? below : above);
        }

        // Something in the zone, placed by its offset from the player.
        internal sealed class Sight
        {
            public Rank Rank;
            public string Name;
            public int X, Y;
            public object Key;
            public int Distance => Math.Max(Math.Abs(X), Math.Abs(Y));
        }

        // One thing to say, which can stand for several sights.
        internal sealed class Mention
        {
            public Rank Rank;
            public string Text;
            public int Distance;
            public List<object> Keys = new List<object>();
        }

        // What there is to say about the sights that haven't been mentioned yet, most important and nearest first.
        internal static List<Mention> Mentions(List<Sight> sights, Detail detail, Memory memory, long turn)
        {
            var result = new List<Mention>();
            var singles = new List<Sight>();
            var clusters = new List<Sight>();
            foreach (var sight in sights)
            {
                if (sight.Distance <= Range(sight.Rank, detail)) memory.InRange(sight.Key, turn);
                if (sight.Rank == Rank.Danger || sight.Rank == Rank.Background) clusters.Add(sight);
                else if (sight.Distance <= Range(sight.Rank, detail) && memory.Fresh(sight.Key, turn)) singles.Add(sight);
            }
            foreach (var cluster in Clusters(clusters))
            {
                var nearest = Nearest(cluster);
                if (nearest.Distance > Range(nearest.Rank, detail)) continue;
                bool danger = nearest.Rank == Rank.Danger;
                if (!danger && cluster.Count < CrowdSize) continue;
                // A danger is worth a second warning when it is one step away.
                bool close = danger && nearest.Distance <= 1;
                var mention = new Mention { Rank = nearest.Rank, Distance = nearest.Distance };
                bool told = false, warned = false;
                foreach (var sight in cluster)
                {
                    var near = Tuple.Create(sight.Key, "near");
                    memory.InRange(near, turn);
                    told |= !memory.Fresh(sight.Key, turn);
                    warned |= !memory.Fresh(near, turn);
                    mention.Keys.Add(sight.Key);
                    if (close) mention.Keys.Add(near);
                }
                if (close ? warned : told) continue;
                mention.Text = danger ? "Danger, " + nearest.Name + ", " + Offset(nearest.X, nearest.Y)
                    : nearest.Name + ", " + cluster.Count + " together, " + Extent(cluster);
                result.Add(mention);
            }
            var named = new Dictionary<string, List<Sight>>(StringComparer.OrdinalIgnoreCase);
            foreach (var sight in singles)
            {
                // Each way out and landmark gets its own place; several of the same item or furnishing share one.
                string name = sight.Rank < Rank.Goods ? result.Count + "|" + named.Count + "|" + sight.Name : sight.Rank + "|" + sight.Name;
                if (!named.TryGetValue(name, out var group)) named[name] = group = new List<Sight>();
                group.Add(sight);
            }
            foreach (var group in named.Values)
            {
                var nearest = Nearest(group);
                result.Add(new Mention { Rank = nearest.Rank, Distance = nearest.Distance, Keys = group.ConvertAll(sight => sight.Key),
                    Text = nearest.Name + ", " + (group.Count == 1 ? "" : group.Count + " of them, nearest ") + Offset(nearest.X, nearest.Y) });
            }
            result.Sort((a, b) =>
            {
                int order = a.Rank.CompareTo(b.Rank);
                if (order == 0) order = a.Distance.CompareTo(b.Distance);
                return order != 0 ? order : string.CompareOrdinal(a.Text, b.Text);
            });
            return result;
        }

        private static Sight Nearest(List<Sight> sights)
        {
            var nearest = sights[0];
            foreach (var sight in sights) if (sight.Distance < nearest.Distance) nearest = sight;
            return nearest;
        }

        private static string Extent(List<Sight> sights)
        {
            int minX = int.MaxValue, maxX = int.MinValue, minY = int.MaxValue, maxY = int.MinValue;
            foreach (var sight in sights)
            {
                minX = Math.Min(minX, sight.X);
                maxX = Math.Max(maxX, sight.X);
                minY = Math.Min(minY, sight.Y);
                maxY = Math.Max(maxY, sight.Y);
            }
            return Extent(minX, maxX, minY, maxY);
        }

        // Sights of the same name and rank that touch each other.
        private static List<List<Sight>> Clusters(List<Sight> sights)
        {
            var at = new Dictionary<string, Sight>();
            foreach (var sight in sights) at[Place(sight, 0, 0)] = sight;
            var clusters = new List<List<Sight>>();
            var used = new HashSet<Sight>();
            foreach (var first in at.Values)
            {
                if (!used.Add(first)) continue;
                var cluster = new List<Sight> { first };
                for (int i = 0; i < cluster.Count; i++)
                    for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                        if (at.TryGetValue(Place(cluster[i], dx, dy), out var next) && used.Add(next)) cluster.Add(next);
                clusters.Add(cluster);
            }
            return clusters;
        }

        private static string Place(Sight sight, int dx, int dy) => sight.Rank + "|" + sight.Name + "|" + (sight.X + dx) + "|" + (sight.Y + dy);

        // A path through one of its squares: the way it runs, and the sides on which another path leaves it.
        internal sealed class Path
        {
            public string Runs;
            public List<string> Branches = new List<string>();
            public List<string> Arms = new List<string>();
        }

        private const int PathLength = 5, PathSight = 12;

        internal static Path Trace(Func<int, int, bool> path, int x, int y)
        {
            int Run(int fromX, int fromY, int dx, int dy)
            {
                int run = 0;
                while (run < PathSight && path(fromX + dx * (run + 1), fromY + dy * (run + 1))) run++;
                return run;
            }
            var result = new Path();
            int north = Run(x, y, 0, -1), south = Run(x, y, 0, 1), east = Run(x, y, 1, 0), west = Run(x, y, -1, 0);
            int vertical = north + south + 1, horizontal = east + west + 1;
            int rising = Run(x, y, 1, -1) + Run(x, y, -1, 1) + 1, falling = Run(x, y, -1, -1) + Run(x, y, 1, 1) + 1;
            int longest = Math.Max(vertical, horizontal);
            if (longest < PathLength)
            {
                if (Math.Max(rising, falling) >= PathLength && rising != falling)
                    result.Runs = rising > falling ? "southwest to northeast" : "northwest to southeast";
                return result;
            }
            bool upright = vertical >= horizontal;
            Follow(upright);
            // Where a short road meets a longer one, only the short one shows that they cross.
            if (result.Branches.Count == 0 && Math.Min(vertical, horizontal) >= PathLength)
            {
                Follow(!upright);
                if (result.Branches.Count == 0) Follow(upright);
            }
            return result;

            void Follow(bool vertically)
            {
                result.Runs = vertically ? "north to south" : "east to west";
                // Another path leaves where this row or column reaches further to a side than those just before and after it.
                int back = 0, forth = 0;
                for (int step = -2; step <= 2; step++)
                {
                    int atX = vertically ? x : x + step, atY = vertically ? y + step : y;
                    if (step == 0 || !path(atX, atY)) continue;
                    back = Math.Max(back, vertically ? Run(atX, atY, -1, 0) : Run(atX, atY, 0, -1));
                    forth = Math.Max(forth, vertically ? Run(atX, atY, 1, 0) : Run(atX, atY, 0, 1));
                }
                bool backward = (vertically ? west : north) >= back + 2, forward = (vertically ? east : south) >= forth + 2;
                result.Branches.Clear();
                result.Arms.Clear();
                if (backward) result.Branches.Add(vertically ? "west" : "north");
                if (forward) result.Branches.Add(vertically ? "east" : "south");
                if (vertically ? north > 1 : backward) result.Arms.Add("north");
                if (vertically ? south > 1 : forward) result.Arms.Add("south");
                if (vertically ? forward : east > 1) result.Arms.Add("east");
                if (vertically ? backward : west > 1) result.Arms.Add("west");
            }
        }

        internal static string PathBranches(Path path) => path.Branches.Count == 0 ? null
            : path.Arms.Count > 3 ? "Path crosses here: " + string.Join(", ", path.Arms) : "Path branches " + string.Join(" and ", path.Branches);

        // What has been mentioned. A thing is mentioned again only after it has been out of range for a while.
        internal sealed class Memory
        {
            private const int Forgotten = 50;
            private readonly Dictionary<object, long> told = new Dictionary<object, long>();

            internal bool Fresh(object thing, long turn) => !told.TryGetValue(thing, out long last) || turn - last > Forgotten;

            internal void Tell(object thing, long turn) => told[thing] = turn;

            // Call for everything in range, so that the wait starts when a thing is left behind.
            internal void InRange(object thing, long turn)
            {
                if (!Fresh(thing, turn)) told[thing] = turn;
            }

            internal void Forget(object thing) => told.Remove(thing);

            internal void Clear() => told.Clear();
        }
    }
}
