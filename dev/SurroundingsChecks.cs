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
