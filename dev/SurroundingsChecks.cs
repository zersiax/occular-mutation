using System;
using System.Collections.Generic;
using OccularMutation;
using Band = OccularMutation.SurroundingsText.Band;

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
        Memory();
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
}
