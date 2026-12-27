using System;
using System.Collections.Generic;
using OccularMutation;
using Band = OccularMutation.SurroundingsText.Band;
using Detail = OccularMutation.SurroundingsText.Detail;
using Rank = OccularMutation.SurroundingsText.Rank;
using Sight = OccularMutation.SurroundingsText.Sight;

internal static class SurroundingsChecks
{
    private static int failed;

    private static void Check(string name, bool passed)
    {
        Console.WriteLine((passed ? "ok      " : "FAILED  ") + name);
        if (!passed) failed++;
    }

    private static void Same(string name, object expected, object actual)
    {
        bool passed = Equals(expected, actual);
        Check(name, passed);
        if (!passed) Console.WriteLine("        expected: " + expected + "\n        actual:   " + actual);
    }

    private static int Main()
    {
        Sentences();
        Light();
        Time();
        Memory();
        Places();
        Things();
        Paths();
        Spaces();
        Console.WriteLine(failed == 0 ? "All checks passed." : failed + " failed.");
        return failed == 0 ? 0 : 1;
    }

    private static void Sentences()
    {
        Same("sentences are capitalised and separated", "Door, 1 east. Bridge.", SurroundingsText.Sentences("door, 1 east", null, " ", "Bridge."));
        Same("nothing to say is null", null, SurroundingsText.Sentences(null, ""));
    }

    private static void Light()
    {
        Same("own square unlit is dark", Band.Dark, SurroundingsText.LightBand(0, false, Band.Full));
        Same("a torch is near light", Band.Near, SurroundingsText.LightBand(4, false, Band.Full));
        Same("no darkness in a large space is full light", Band.Full, SurroundingsText.LightBand(-1, false, Band.Near));
        Same("a small space keeps the band", Band.Near, SurroundingsText.LightBand(-1, true, Band.Near));
        Same("a small lit space after darkness is lit", Band.Full, SurroundingsText.LightBand(-1, true, Band.Dark));

        // Walk through a whole day outdoors without any other light.
        var changes = new List<string>();
        Band? band = null;
        for (int turn = 240; turn < 1010; turn++)
        {
            int reach = SurroundingsText.DaylightReach(turn);
            // From the middle of the zone, darkness more than 40 squares off is past its edge.
            var next = SurroundingsText.LightBand(reach > 40 ? -1 : reach, false, band);
            if (band.HasValue && next != band) changes.Add(turn + " " + next);
            band = next;
        }
        Same("daylight changes band at fixed turns", "251 Near, 263 Dim, 291 Full, 955 Dim, 985 Near, 993 Dark", string.Join(", ", changes));

        band = Band.Dim;
        bool steady = true;
        foreach (int reach in new[] { 10, 11, 10, 11, 10 }) steady &= (band = SurroundingsText.LightBand(reach, false, band)) == Band.Dim;
        Check("a reach that wavers at an edge stays quiet", steady);

        Same("daylight is widest before dusk", 80, SurroundingsText.DaylightReach(913));
        Same("night has no daylight", 0, SurroundingsText.DaylightReach(1100) + SurroundingsText.DaylightReach(100));

        Same("torchlight", "Dark beyond 4 squares, lit by your torch", SurroundingsText.LightLine(Band.Near, 4, false, "your torch"));
        Same("one square", "Dark beyond 1 square", SurroundingsText.LightLine(Band.Near, 1, false, null));
        Same("dusk", "Dim. You see about 38 squares", SurroundingsText.LightLine(Band.Dim, 38, true, null));
        Same("daylight", "Full daylight", SurroundingsText.LightLine(Band.Full, -1, true, null));
        Same("a small space", "Lit as far as the walls by your torch", SurroundingsText.LightLine(Band.Near, -1, false, "your torch"));
        Same("lamps", "Well lit", SurroundingsText.LightLine(Band.Full, -1, false, null));
    }

    // The periods as Qud's Calendar.GetTime names them, by the turn they start.
    private static readonly SortedList<int, string> periods = new SortedList<int, string>
    {
        { 0, "Beetle Moon Zenith" }, { 26, "Waning Beetle Moon" }, { 151, "The Shallows" }, { 301, "Harvest Dawn" }, { 451, "Waxing Salt Sun" },
        { 576, "High Salt Sun" }, { 626, "Waning Salt Sun" }, { 751, "Hindsun" }, { 901, "Jeweled Dusk" }, { 1051, "Waxing Beetle Moon" }, { 1176, "Beetle Moon Zenith" }
    };

    private static void Time()
    {
        foreach (var period in periods) Check(period.Value + " has a plain name", SurroundingsText.PlainTime(period.Value) != null);
        Same("a period reads both names", "Hindsun, mid-afternoon", SurroundingsText.Period("Hindsun"));
        Same("an unknown period reads its own name", "Zero Hour", SurroundingsText.Period("Zero Hour"));
        Same("before dawn", "First light in about 100 turns", SurroundingsText.Forecast(151));
        Same("dawn", "Full daylight in about 40 turns", SurroundingsText.Forecast(251));
        Same("dusk begins", "Light starts to fail in about 10 turns. Full dark in about 90 turns", SurroundingsText.Forecast(901));
        Same("dusk", "Full dark in about 40 turns", SurroundingsText.Forecast(955));
        Same("the end of dusk", "Full dark in a few turns", SurroundingsText.Forecast(990));
        foreach (int turn in new[] { 0, 150, 301, 600, 900, 993, 1199 }) Same("no forecast at turn " + turn, null, SurroundingsText.Forecast(turn));
    }

    private static void Memory()
    {
        var memory = new SurroundingsText.Memory();
        object door = new object();
        Check("a new thing is fresh", memory.Fresh(door, 0));
        memory.Tell(door, 0);
        for (int turn = 1; turn <= 200; turn++) memory.InRange(door, turn);
        Check("a thing that stays in range isn't repeated", !memory.Fresh(door, 200));
        Check("nor soon after it is left behind", !memory.Fresh(door, 250));
        Check("but it is after 50 turns away", memory.Fresh(door, 251));
    }

    private static void Places()
    {
        Same("a place on both axes", "3 east, 2 north", SurroundingsText.Offset(3, -2));
        Same("the player's square", "here", SurroundingsText.Offset(0, 0));
        Same("a stretch to one side", "4 to 11 west", SurroundingsText.Extent(-11, -4, -3, 5));
        Same("a stretch on both axes", "1 east, 2 to 4 south", SurroundingsText.Extent(1, 1, 2, 4));
        Same("a stretch around the player", "all around", SurroundingsText.Extent(-3, 3, -3, 3));
    }

    private static Sight See(Rank rank, string name, int x, int y) => new Sight { Rank = rank, Name = name, X = x, Y = y, Key = new object() };

    // Says what one step would, and remembers it.
    private static string Step(List<Sight> sights, Detail detail, SurroundingsText.Memory memory, long turn)
    {
        var said = new List<string>();
        foreach (var mention in SurroundingsText.Mentions(sights, detail, memory, turn))
        {
            if (said.Count == SurroundingsText.Limit(detail)) break;
            said.Add(mention.Text);
            foreach (var key in mention.Keys) memory.Tell(key, turn);
        }
        return SurroundingsText.Sentences(said);
    }

    // The middle of Qud's Joppa map, columns 27 to 47 and rows 5 to 16: # is a wall, + a door and _ the dirt path.
    private static readonly string[] joppa =
    {
        "##____#...#___####...",
        ".######.##+##........",
        "..........___________",
        "........______..##...",
        "...##f#.______..#ooo#",
        "..##__#.._____..#ooo_",
        "..#___+_________+..._",
        "..##__#.______..##__#",
        "...####.._____...#...",
        ".........____........",
        "...####.._____...o...",
        "..##__#.._____......."
    };

    private static char At(string[] map, int x, int y) => y < 0 || y >= map.Length || x < 0 || x >= map[y].Length ? ' ' : map[y][x];

    private static void Paths()
    {
        Func<int, int, bool> path = (x, y) => At(joppa, x, y) == '_' || At(joppa, x, y) == '+';
        var road = SurroundingsText.Trace(path, 11, 9);
        Same("the road runs north to south", "north to south", road.Runs);
        Same("without branches", null, SurroundingsText.PathBranches(road));
        Same("the crossing between the huts", "Path crosses here: north, south, east, west", SurroundingsText.PathBranches(SurroundingsText.Trace(path, 11, 6)));
        string[] turn = { "..........", ".________.", "........_.", "........_.", "........_.", "........_.", "........_." };
        Func<int, int, bool> lane = (x, y) => At(turn, x, y) == '_';
        Same("a lane along a row", "east to west", SurroundingsText.Trace(lane, 3, 1).Runs);
        Same("and down a column", "north to south", SurroundingsText.Trace(lane, 8, 5).Runs);
        string[] tee = { "...._....", "...._....", "...._....", "_________" , "........." };
        Func<int, int, bool> fork = (x, y) => At(tee, x, y) == '_';
        Same("a side path", "Path branches north", SurroundingsText.PathBranches(SurroundingsText.Trace(fork, 4, 3)));
        string[] slope = { "_.....", "._....", ".._...", "..._..", "...._.", "....._" };
        Same("a sloping path", "northwest to southeast", SurroundingsText.Trace((x, y) => At(slope, x, y) == '_', 2, 2).Runs);
        Same("a patch has no direction", null, SurroundingsText.Trace((x, y) => x >= 0 && x < 3 && y >= 0 && y < 3, 1, 1).Runs);
    }

    private static SpaceText.Tile Plan(string[] map, int x, int y)
    {
        switch (At(map, x, y))
        {
            case ' ': return SpaceText.Tile.Edge;
            case 'f': // a fence
            case '#': return SpaceText.Tile.Wall;
            case '+': return SpaceText.Tile.Door;
            case '?': return SpaceText.Tile.Unseen;
            default: return SpaceText.Tile.Open;
        }
    }

    private static SpaceText.Space Space(string[] map, int x, int y, bool outside = false) => SpaceText.Read((a, b) => Plan(map, a, b), x, y, outside);

    // Walks along a row and lists what is said, with the column it is said in.
    private static string Walk(string[] map, int row, int from, int to, bool outside, bool brief = false)
    {
        var tracker = new SpaceText.Tracker();
        var said = new List<string>();
        for (int x = from; x != to + Math.Sign(to - from); x += Math.Sign(to - from))
        {
            string text = tracker.Enter(Space(map, x, row, outside), outside, brief);
            if (text != null) said.Add(x + " " + text);
        }
        return string.Join(" | ", said);
    }

    // Walks along a row and back in one go.
    private static string Back(string[] map, int row, int from, int to)
    {
        var tracker = new SpaceText.Tracker();
        var said = new List<string>();
        for (int i = 0; i <= 2 * (to - from); i++)
        {
            int x = to - Math.Abs(to - from - i);
            string text = tracker.Enter(Space(map, x, row), false, false);
            if (text != null) said.Add(x + " " + text);
        }
        return string.Join(" | ", said);
    }

    private static readonly string[] hall0 = { "########", "#......#", "+......?", "#......#", "########" };

    private static void Spaces()
    {
        Same("from the Joppa road into the west hut", "6 Doorway, east to west | 5 Small room, 3 by 3. One exit, door east", Walk(joppa, 6, 11, 4, true));
        Same("and out again", "4 Small room, 3 by 3. One exit, door east | 6 Doorway, east to west | 7 Open, wall west | 11 Open all round", Walk(joppa, 6, 4, 11, true));

        string[] cave =
        {
            "####################",
            "######.#############",
            "######.######......#",
            "#...........%......#".Replace('%', '.'),
            "#############......#",
            "####################"
        };
        Same("a corridor with a side passage into a room",
            "2 Corridor, east to west | 6 Opening, north | 13 Room, 6 by 3. One exit, gap west", Walk(cave, 3, 2, 17, false));
        Same("its dead end", "Dead end. The way back is east", Space(cave, 1, 3).Text);
        Same("a side passage ends", "Dead end. The way back is south", Space(cave, 6, 1).Text);
        Same("turning round at a dead end", "4 Corridor, east to west | 1 Dead end. The way back is east", Walk(cave, 3, 4, 1, false));
        Same("Brief keeps dead ends", "1 Dead end. The way back is east", Walk(cave, 3, 4, 1, false, true));

        string[] dark = { "???????", "?.....?", "?.....?", "?.....?", "???????" };
        Same("a space whose edges are dark", "Open all round", Space(dark, 3, 2).Text);
        string[] bend =
        {
            "###############",
            "#......########",
            "######..#######",
            "#######..######",
            "########..#####",
            "########..#####",
            "########..#####",
            "########..#####",
            "#####.......###",
            "###############"
        };
        Same("a winding cave leads on both ways", "Passage, south and west", Space(bend, 7, 2).Text);
        string[] fork3 =
        {
            "########.#######",
            "########.#######",
            "#######..#######",
            "########..######",
            "#...........####",
            "###..###..######",
            "########...#####",
            "#########..#####",
            "#########..#####",
            "################"
        };
        Same("a corridor crossing another", "Corridor, north to south; east and west", Space(fork3, 8, 4).Text + "; " + string.Join(" and ", Space(fork3, 8, 4).Openings));
        SpaceText.Way Way(int from, int to) => new SpaceText.Way { From = from, To = to };
        Same("a fork names each way", "Junction, north, south and west", SpaceText.Describe(new List<SpaceText.Way> { Way(0, 0), Way(4, 4), Way(6, 6) }));
        Same("one side open", "Open north to southeast, way west", SpaceText.Describe(new List<SpaceText.Way> { Way(0, 3), Way(6, 6) }));
        Same("a gap in a wall", "Open, wall northeast to southeast, way east", SpaceText.Describe(new List<SpaceText.Way> { Way(4, 0), Way(2, 2) }));
        string[] side = { "#.........", "#.........", "#.........", "#.........", "#.........", "#.........", "#........." };
        Same("beside a wall in the open", "Open, wall west", Space(side, 1, 3, true).Text);
        // The part beyond the bend is only seen on the way, as in a cave by torchlight.
        string[] later = (string[])hall0.Clone();
        var walk = new SpaceText.Tracker();
        Same("a room half seen", "Room, at least 6 by 3. One exit, door west", walk.Enter(Space(later, 2, 2), false, false));
        later[2] = "+......+";
        Same("another way out waits a step", null, walk.Enter(Space(later, 3, 2), false, false));
        Same("and is then announced", "2 exits: door east, door west", walk.Enter(Space(later, 4, 2), false, false));
        Same("once", null, walk.Enter(Space(later, 5, 2), false, false));
        string[] hall = { "########", "#......#", "#......?", "#......#", "########" };
        Same("a room with an unseen corner", "Room, at least 6 by 3. No way out in sight", Space(hall, 3, 2).Text);
        string[] twoDoors = { "##++##", "#....#", "#....#", "#....#", "##+###" };
        Same("a double door is one exit", "Small room, 4 by 3. 2 exits: door north, door south", Space(twoDoors, 2, 2).Text);
        Same("each half of it leads the same way", "Doorway, north to south", Space(twoDoors, 2, 0).Text);
        string[] sides = { "#######", "#.....+", "#.....#", "#.....+", "#######" };
        Same("doors on one side are counted", "Room, 5 by 3. 2 exits: 2 doors east", Space(sides, 2, 2).Text);
        string[] bent = { "########", "#..#####", "#..#####", "#..#####", "#......#", "#......+", "########" };
        Same("an irregular hut outdoors", "Enclosed space, 6 by 5. One exit, door southeast", Space(bent, 1, 1, true).Text);
        Same("stepping into the doorway and back names the room once", "2 Room, 5 by 3. 2 exits: 2 doors east | 6 Doorway, east to west", Back(sides, 1, 2, 6));

        string[] field = { "......", "......", "......" };
        Same("outdoors", "Open all round", Space(field, 2, 1, true).Text);
        Same("walking outdoors says nothing", "", Walk(field, 1, 0, 5, true));
    }

    private static void Things()
    {
        var sights = new List<Sight> { See(Rank.Goods, "chest", 0, -6), See(Rank.Landmark, "sign", 4, 0), See(Rank.Exit, "door", -5, -2), See(Rank.Furnishing, "chair", 9, 9) };
        for (int x = -11; x <= -4; x++) sights.Add(See(Rank.Background, "watervine", x, 0));
        Same("Brief names the way out", "Door, 5 west, 2 north.", Step(sights, Detail.Brief, new SurroundingsText.Memory(), 0));
        Same("Standard adds landmarks and goods", "Door, 5 west, 2 north. Sign, 4 east. Chest, 6 north.", Step(sights, Detail.Standard, new SurroundingsText.Memory(), 0));
        Same("Full adds the background", "Door, 5 west, 2 north. Sign, 4 east. Chest, 6 north. Watervine, 8 together, 4 to 11 west.",
            Step(sights, Detail.Full, new SurroundingsText.Memory(), 0));
        Same("Off says nothing", null, Step(sights, Detail.Off, new SurroundingsText.Memory(), 0));

        var memory = new SurroundingsText.Memory();
        var chairs = new List<Sight> { See(Rank.Furnishing, "chair", 2, 0), See(Rank.Furnishing, "chair", 0, 1), See(Rank.Furnishing, "chair", 3, 3) };
        for (int i = 0; i < 3; i++) chairs.Add(See(Rank.Exit, "door", i + 1, -3));
        Same("a step says at most three things", "Door, 1 east, 3 north. Door, 2 east, 3 north. Door, 3 east, 3 north.", Step(chairs, Detail.Standard, memory, 0));
        Same("the rest follow on the next step", "Chair, 3 of them, nearest 1 south.", Step(chairs, Detail.Standard, memory, 1));
        Same("and nothing is said twice", null, Step(chairs, Detail.Standard, memory, 2));

        memory = new SurroundingsText.Memory();
        var acid = new List<Sight>();
        for (int x = 3; x <= 6; x++) acid.Add(See(Rank.Danger, "acid", x, 0));
        acid.Add(See(Rank.Exit, "door", 1, 1));
        Same("danger comes first, once for a pool", "Danger, acid, 3 east.", Step(acid, Detail.Brief, memory, 0));
        foreach (var sight in acid) sight.X--;
        Same("then the rest", "Door, 1 south.", Step(acid, Detail.Brief, memory, 1));
        foreach (var sight in acid) sight.X--;
        Same("and again one step away", "Danger, acid, 1 east.", Step(acid, Detail.Brief, memory, 2));
        Same("but only once", null, Step(acid, Detail.Brief, memory, 3));

        Same("an unknown setting is Standard", Detail.Standard, SurroundingsText.ParseDetail("?"));
        Same("the levels go round", Detail.Off, SurroundingsText.NextDetail(Detail.Full));
    }
}
