using System;
using System.Collections.Generic;

namespace OccularMutation
{
    // Works out the shape of the space around a square, such as a corridor or a room, from a plan of what has been seen.
    // Like SurroundingsText, this uses none of the game's types.
    internal static class SpaceText
    {
        internal enum Tile { Open, Wall, Door, Unseen, Edge }
        internal enum Kind { Open, Gap, Corridor, DeadEnd, Doorway, Room, Chamber }

        internal sealed class Space
        {
            public Kind Kind;
            public string Text, Runs, Exits;
            public List<Way> Ways;
            public long Id; // tells one room from another
            public List<string> Openings = new List<string>();
        }

        // A way the player can go, as a range of directions clockwise from one to the other. Most are a single direction.
        internal struct Way
        {
            public int From, To;
            public int Width => (To - From + 8) % 8 + 1;
        }

        // How far, in steps, a way must lead to be one.
        private const int WayLength = 5;
        private const int CorridorLength = 5, CorridorWidth = 2, LargestRoom = 200, TinyRoom = 6, SmallRoom = 12, LargeRoom = 60, Sight = 80;
        private static readonly string[] names = { "north", "northeast", "east", "southeast", "south", "southwest", "west", "northwest" };
        private static readonly int[] dx = { 0, 1, 1, 1, 0, -1, -1, -1 };
        private static readonly int[] dy = { -1, -1, 0, 1, 1, 1, 0, -1 };

        private static bool Solid(Tile tile) => tile == Tile.Wall || tile == Tile.Door;

        internal static Space Read(Func<int, int, Tile> plan, int x, int y, bool outside)
        {
            bool Wall(int direction) => plan(x + dx[direction], y + dy[direction]) == Tile.Wall;
            bool narrowRow = Wall(0) && Wall(4), narrowColumn = Wall(2) && Wall(6);
            // The other half of a double door stands beside this one like a wall.
            bool betweenRows = Solid(plan(x, y - 1)) && Solid(plan(x, y + 1)), betweenColumns = Solid(plan(x - 1, y)) && Solid(plan(x + 1, y));
            if (plan(x, y) == Tile.Door)
                return new Space { Kind = Kind.Doorway, Text = "Doorway" + (betweenRows == betweenColumns ? "" : betweenRows ? ", east to west" : ", north to south") };

            var end = DeadEnd(plan, x, y);
            if (end != null) return end;
            int row = Corridor(plan, x, y, true), column = Corridor(plan, x, y, false);
            if (Math.Max(row, column) >= CorridorLength && row != column)
            {
                var corridor = new Space { Kind = Kind.Corridor, Runs = row > column ? "east to west" : "north to south" };
                corridor.Text = "Corridor, " + corridor.Runs;
                foreach (int side in row > column ? new[] { 0, 4 } : new[] { 2, 6 })
                    if (Opens(plan, x, y, side)) corridor.Openings.Add(names[side]);
                return corridor;
            }
            var space = narrowRow || narrowColumn ? new Space { Kind = Kind.Gap } : Room(plan, x, y, outside) ?? new Space { Kind = Kind.Open };
            if (space.Kind == Kind.Open || space.Kind == Kind.Gap)
            {
                space.Ways = Ways(plan, x, y);
                space.Text = Describe(space.Ways);
            }
            return space;
        }

        // One side to leave by, with nothing open anywhere else around.
        private static Space DeadEnd(Func<int, int, Tile> plan, int x, int y)
        {
            int back = -1;
            for (int i = 0; i < 8; i += 2)
            {
                if (plan(x + dx[i], y + dy[i]) == Tile.Wall) continue;
                if (back >= 0) return null;
                back = i;
            }
            if (back < 0) return null;
            for (int i = 1; i < 8; i += 2)
                if (plan(x + dx[i], y + dy[i]) != Tile.Wall && dx[i] * dx[back] + dy[i] * dy[back] <= 0) return null;
            return new Space { Kind = Kind.DeadEnd, Text = "Dead end. The way back is " + names[back] };
        }

        // How wide the space is across a corridor at one square, or more than a corridor's width.
        private static int Width(Func<int, int, Tile> plan, int x, int y, bool alongRow)
        {
            var here = plan(x, y);
            if (here != Tile.Open) return here == Tile.Door ? 1 : int.MaxValue;
            int stepX = alongRow ? 0 : 1, stepY = alongRow ? 1 : 0, width = 1;
            foreach (int sign in new[] { -1, 1 })
                for (int i = 1; !Solid(plan(x + stepX * sign * i, y + stepY * sign * i)); i++)
                    if (++width > CorridorWidth) return int.MaxValue;
            return width;
        }

        // The length of the corridor through a square. The squares where a side passage opens are wide, so one at a time is allowed.
        private static int Corridor(Func<int, int, Tile> plan, int x, int y, bool alongRow)
        {
            int stepX = alongRow ? 1 : 0, stepY = alongRow ? 0 : 1;
            bool Narrow(int i) => Width(plan, x + stepX * i, y + stepY * i, alongRow) <= CorridorWidth;
            bool here = Narrow(0);
            if (!here && !(Narrow(1) && Narrow(-1))) return 0;
            int length = 1;
            foreach (int sign in new[] { -1, 1 })
            {
                bool wide = !here;
                for (int i = 1; i < Sight; i++)
                {
                    var tile = plan(x + stepX * sign * i, y + stepY * sign * i);
                    if (tile == Tile.Wall || tile == Tile.Unseen || tile == Tile.Edge) break;
                    bool narrow = Narrow(sign * i);
                    if (!narrow && wide) break;
                    wide = !narrow;
                    length++;
                }
            }
            return length;
        }

        // Whether a side passage opens here, rather than the corridor being two squares wide.
        private static bool Opens(Func<int, int, Tile> plan, int x, int y, int side)
        {
            int i = 1;
            while (i <= CorridorWidth && plan(x + dx[side] * i, y + dy[side] * i) == Tile.Open) i++;
            return i > CorridorWidth;
        }

        private static Space Room(Func<int, int, Tile> plan, int startX, int startY, bool outside)
        {
            bool Narrow(int x, int y) => (Solid(plan(x, y - 1)) && Solid(plan(x, y + 1))) || (Solid(plan(x - 1, y)) && Solid(plan(x + 1, y)));
            // A narrow square with nothing beyond it is a nook of the room and not a way out.
            bool Leads(int x, int y, int fromX, int fromY)
            {
                for (int i = 0; i < 8; i += 2)
                    if ((x + dx[i] != fromX || y + dy[i] != fromY) && plan(x + dx[i], y + dy[i]) != Tile.Wall) return true;
                return false;
            }
            var found = new List<int[]> { new[] { startX, startY } };
            var seen = new HashSet<long> { Key(startX, startY) };
            var exits = new List<int[]>();
            int minX = startX, maxX = startX, minY = startY, maxY = startY, walls = 0, unseen = 0;
            for (int next = 0; next < found.Count; next++)
            {
                int x = found[next][0], y = found[next][1];
                minX = Math.Min(minX, x);
                maxX = Math.Max(maxX, x);
                minY = Math.Min(minY, y);
                maxY = Math.Max(maxY, y);
                for (int i = 0; i < 8; i += 2)
                {
                    int atX = x + dx[i], atY = y + dy[i];
                    if (!seen.Add(Key(atX, atY))) continue;
                    switch (plan(atX, atY))
                    {
                        case Tile.Edge: return null;
                        case Tile.Wall: walls++; break;
                        case Tile.Unseen: unseen++; break;
                        case Tile.Door: exits.Add(new[] { atX, atY, 1 }); break;
                        default:
                            if (Narrow(atX, atY) && Leads(atX, atY, x, y)) exits.Add(new[] { atX, atY, 0 });
                            else found.Add(new[] { atX, atY });
                            break;
                    }
                }
                if (found.Count > LargestRoom) return null;
            }
            // With much of its edge unseen, this could be anything.
            if (unseen * 3 > walls + unseen + exits.Count) return null;
            int width = maxX - minX + 1, height = maxY - minY + 1;
            // In a ragged cave, a few squares between narrow places are only part of the way through.
            if (found.Count < TinyRoom && !exits.Exists(exit => exit[2] == 1)) return new Space { Kind = Kind.Gap };
            // A winding passage fills little of the space it spans.
            if (found.Count * 20 < width * height * 11) return null;
            bool regular = found.Count * 4 >= width * height * 3;
            string noun = found.Count <= SmallRoom ? (regular ? "Small room" : "Small chamber")
                : found.Count > LargeRoom ? (regular ? "Large room" : "Large chamber") : regular ? "Room" : "Chamber";
            if (outside && !regular) noun = "Enclosed space";
            long id = long.MaxValue;
            foreach (var square in found) id = Math.Min(id, Key(square[0], square[1]));
            string ways = Exits(exits, (minX + maxX) / 2.0, (minY + maxY) / 2.0);
            return new Space { Id = id, Kind = regular ? Kind.Room : Kind.Chamber, Exits = ways,
                Text = noun + ", " + (unseen > 0 ? "at least " : "") + width + " by " + height + ". " + ways };
        }

        private static long Key(int x, int y) => ((long)x << 32) ^ (uint)y;

        private static string Exits(List<int[]> exits, double centreX, double centreY)
        {
            var parts = new List<string>();
            var doors = new Dictionary<string, int>();
            // Always in the same order, whichever way the player came in.
            exits.Sort((a, b) => Order(a).CompareTo(Order(b)));
            int Order(int[] exit) => (Sector(Math.Atan2(exit[0] - centreX, centreY - exit[1])) * 100 + exit[0]) * 100 + exit[1];
            for (int i = 0; i < exits.Count; i++)
            {
                // Both halves of a double door are one exit.
                bool half = false;
                for (int j = 0; j < i; j++)
                    half |= exits[j][2] == exits[i][2] && Math.Abs(exits[j][0] - exits[i][0]) + Math.Abs(exits[j][1] - exits[i][1]) == 1;
                if (half) continue;
                string exit = (exits[i][2] == 1 ? "door " : "gap ") + Side(exits[i][0] - centreX, exits[i][1] - centreY);
                doors.TryGetValue(exit, out int count);
                doors[exit] = count + 1;
                if (count == 0) parts.Add(exit);
            }
            // Several doors on one side are counted; gaps there are most likely one ragged opening.
            int total = 0;
            for (int i = 0; i < parts.Count; i++)
            {
                int count = parts[i].StartsWith("door", StringComparison.Ordinal) ? doors[parts[i]] : 1;
                total += count;
                if (count > 1) parts[i] = count + " doors" + parts[i].Substring(4);
            }
            if (parts.Count == 0) return "No way out in sight";
            return (total == 1 ? "One exit, " : total + " exits: ") + string.Join(", ", parts);
        }

        private static string Side(double x, double y)
        {
            int sector = (int)Math.Round(Math.Atan2(x, -y) / (Math.PI / 4));
            return names[(sector + 8) % 8];
        }

        // Where the player could be after a few steps, joined into the separate ways that lead there. Squares not seen yet
        // and the edge of the zone count as leading on.
        private static List<Way> Ways(Func<int, int, Tile> plan, int startX, int startY)
        {
            var steps = new Dictionary<long, int> { [Key(startX, startY)] = 0 };
            var queue = new Queue<int[]>();
            var ends = new List<int[]>();
            queue.Enqueue(new[] { startX, startY });
            while (queue.Count > 0)
            {
                var at = queue.Dequeue();
                int count = steps[Key(at[0], at[1])] + 1;
                for (int i = 0; i < 8; i++)
                {
                    int x = at[0] + dx[i], y = at[1] + dy[i];
                    var tile = plan(x, y);
                    if (tile == Tile.Wall || steps.ContainsKey(Key(x, y))) continue;
                    // A square out of sight beside a wall is most likely more of the wall.
                    if (tile == Tile.Unseen && (plan(x, y - 1) == Tile.Wall || plan(x, y + 1) == Tile.Wall || plan(x - 1, y) == Tile.Wall || plan(x + 1, y) == Tile.Wall)) continue;
                    steps[Key(x, y)] = count;
                    bool on = tile == Tile.Open || tile == Tile.Door;
                    if (count == WayLength || !on) ends.Add(new[] { x, y });
                    else queue.Enqueue(new[] { x, y });
                }
            }
            var ways = new List<Way>();
            while (ends.Count > 0)
            {
                // A pillar one square wide doesn't make two ways of one.
                var group = new List<int[]> { ends[ends.Count - 1] };
                ends.RemoveAt(ends.Count - 1);
                for (int i = 0; i < group.Count; i++)
                    for (int j = ends.Count - 1; j >= 0; j--)
                        if (Math.Max(Math.Abs(ends[j][0] - group[i][0]), Math.Abs(ends[j][1] - group[i][1])) <= 2)
                        {
                            group.Add(ends[j]);
                            ends.RemoveAt(j);
                        }
                ways.Add(Spread(group, startX, startY));
            }
            // Ways that overlap, or lie beside a wide one, are one to someone who can't see them.
            for (int i = 0; i < ways.Count; i++)
                for (int j = 0; j < ways.Count; j++)
                {
                    if (i == j || !Joins(ways[i], ways[j])) continue;
                    ways[i] = Joined(ways[i], ways[j]);
                    ways.RemoveAt(j);
                    i = -1;
                    break;
                }
            ways.Sort((a, b) => a.From.CompareTo(b.From));
            return ways;
        }

        // Whether the second way starts within the first, or just after it.
        private static bool Joins(Way first, Way second) =>
            (second.From - first.From + 8) % 8 < first.Width + (first.Width > 1 || second.Width > 1 ? 1 : 0);

        private static Way Joined(Way first, Way second)
        {
            int width = Math.Min(8, Math.Max(first.Width, (second.From - first.From + 8) % 8 + second.Width));
            return new Way { From = first.From, To = (first.From + width - 1) % 8 };
        }

        private static Way Spread(List<int[]> squares, int x, int y)
        {
            var angles = squares.ConvertAll(square => Math.Atan2(square[0] - x, y - square[1]));
            angles.Sort();
            // The widest gap between two squares is what this way doesn't cover.
            double widest = angles[0] + 2 * Math.PI - angles[angles.Count - 1], from = angles[0], to = angles[angles.Count - 1];
            for (int i = 1; i < angles.Count; i++)
            {
                if (angles[i] - angles[i - 1] <= widest) continue;
                widest = angles[i] - angles[i - 1];
                from = angles[i];
                to = angles[i - 1] + 2 * Math.PI;
            }
            // Less than a quarter turn is one direction, its middle.
            if (to - from < Math.PI / 2) from = to = (from + to) / 2;
            else if (widest < Math.PI / 2) to = from + 7 * Math.PI / 4;
            return new Way { From = Sector(from), To = Sector(to) };
        }

        private static int Sector(double angle) => ((int)Math.Round(angle / (Math.PI / 4)) % 8 + 8) % 8;

        internal static string Describe(List<Way> ways)
        {
            if (ways.Count == 0) return "Closed in";
            var narrow = new List<string>();
            var wide = new List<string>();
            foreach (var way in ways)
                if (way.Width >= 8) return "Open all round";
                else if (way.Width == 1) narrow.Add(names[way.From]);
                // "North to south" could be either side, so when most sides are open, name the wall.
                else if (way.Width > 4)
                {
                    // A wall on one side also blocks the corners beside it, unless there is a way through it.
                    int from = (way.To + 1) % 8, to = (way.From + 7) % 8;
                    wide.Add("Open, wall " + (way.Width == 5 && ways.Count == 1 ? names[(from + 1) % 8] : Arc(from, to)));
                }
                else wide.Add("Open " + Arc(way.From, way.To));
            if (wide.Count > 0) return string.Join(". ", wide) + (narrow.Count == 0 ? "" : ", way " + List(narrow));
            return narrow.Count == 1 ? "One way, " + narrow[0] : (narrow.Count == 2 ? "Passage, " : "Junction, ") + List(narrow);
        }

        private static string Arc(int from, int to) => from == to ? names[from] : names[from] + ((to - from + 8) % 8 == 1 ? " and " : " to ") + names[to];

        private static string List(List<string> parts) => parts.Count == 1 ? parts[0]
            : string.Join(", ", parts.GetRange(0, parts.Count - 1)) + " and " + parts[parts.Count - 1];

        // Walking shifts every direction a little, so only a larger turn or another number of ways is news.
        private static bool Same(List<Way> a, List<Way> b)
        {
            if (a == null || b == null || a.Count != b.Count) return false;
            int Turn(int from, int to) => Math.Min((to - from + 8) % 8, (from - to + 8) % 8);
            var left = new List<Way>(b);
            foreach (var way in a)
            {
                int match = left.FindIndex(other => (way.Width >= 8) == (other.Width >= 8) &&
                    (way.Width >= 8 || (Turn(way.From, other.From) <= 1 && Turn(way.To, other.To) <= 1)));
                if (match < 0) return false;
                left.RemoveAt(match);
            }
            return true;
        }

        // Turns the shapes met along a walk into announcements.
        internal sealed class Tracker
        {
            private bool started, left;
            private long room;
            private Kind last;
            private string lastRuns, before, pending, openings, exits, pendingExits;
            private List<Way> ways, pendingWays;

            internal void Reset()
            {
                started = left = false;
                room = -1;
                last = Kind.Open;
                lastRuns = before = pending = openings = exits = pendingExits = null;
                ways = pendingWays = null;
            }

            private static string State(Kind kind, string runs) => kind + "|" + runs;

            // What to say about the space the player is now in, or null. The most important shapes are kept at the brief level.
            internal string Enter(Space space, bool outside, bool brief)
            {
                bool first = !started;
                started = true;
                string opening = space.Openings.Count == 0 ? null : string.Join(" and ", space.Openings);
                bool opens = opening != null && opening != openings && !first && last == Kind.Corridor;
                openings = opening;
                if (space.Ways != null) return Follow(space, first, outside, brief);
                pendingWays = null;
                string state = State(space.Kind, space.Runs), current = State(last, lastRuns);
                bool enclosed = space.Kind == Kind.Room || space.Kind == Kind.Chamber;
                if (!first && state == current && !(enclosed && left))
                {
                    pending = null;
                    left = false;
                    if (enclosed && !brief) return NewExits(space);
                    return opens && !brief ? "Opening, " + opening : null;
                }
                // Back in the room announced last, after a step into its doorway or a narrow place.
                if (enclosed && left && space.Id == room)
                {
                    Settle(space);
                    return null;
                }
                // Natural caves are ragged, so most shapes must last for two steps.
                bool sure = first || (enclosed && left) || space.Kind == Kind.Room || space.Kind == Kind.Doorway || space.Kind == Kind.DeadEnd || state == pending;
                pending = state;
                if (!sure) return null;
                // Turning round at a dead end leads back to the corridor the player already knows.
                bool back = last == Kind.DeadEnd && state == before;
                before = space.Kind == Kind.DeadEnd ? current : null;
                Settle(space);
                if (enclosed) exits = space.Exits;
                if (back || (brief && space.Kind != Kind.Doorway && space.Kind != Kind.DeadEnd)) return null;
                return space.Text + (opening == null ? "" : ". Opening, " + opening);
            }

            // Where there is no corridor or room, such as in most caves, follow the ways the player can go.
            private string Follow(Space space, bool first, bool outside, bool brief)
            {
                pending = null;
                if (space.Kind == Kind.Gap) left = true;
                if (Same(space.Ways, ways))
                {
                    pendingWays = null;
                    return null;
                }
                bool sure = first || last == Kind.Doorway || Same(space.Ways, pendingWays);
                pendingWays = space.Ways;
                if (!sure) return null;
                Settle(space);
                bool open = space.Ways.Count == 1 && space.Ways[0].Width >= 8;
                return brief || (first && outside && open) ? null : space.Text;
            }

            // More of a room comes into view as the player walks through it, and with it more ways out.
            private string NewExits(Space space)
            {
                bool changed = space.Exits != exits, sure = changed && space.Exits == pendingExits;
                pendingExits = changed ? space.Exits : null;
                if (!sure) return null;
                pendingExits = null;
                return exits = space.Exits;
            }

            private void Settle(Space space)
            {
                last = space.Kind;
                if (space.Kind == Kind.Room || space.Kind == Kind.Chamber) room = space.Id;
                lastRuns = space.Runs;
                pending = null;
                pendingWays = null;
                pendingExits = null;
                // Turning round at a dead end, the player already knows where this leads.
                if (space.Kind != Kind.DeadEnd) ways = space.Ways;
                left = space.Kind == Kind.Doorway || space.Kind == Kind.Gap;
            }
        }
    }
}
