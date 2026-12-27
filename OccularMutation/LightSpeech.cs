using System;
using System.Collections.Generic;
using XRL;
using XRL.World;
using XRL.World.Effects;
using XRL.World.Parts;
using static OccularMutation.SpokenText;
using Band = OccularMutation.SurroundingsText.Band;

namespace OccularMutation
{
    // How far the player can see before darkness, and what gives the light. This reads the game's own light map,
    // so torches, weather, night vision and blindness all count. Call it only after a redraw, which fills that map.
    internal static class LightSpeech
    {
        internal const string LightOption = "OptionOccularMutationLight";
        private const int SmallSpace = 10, DistantShown = 2;

        internal sealed class Lamp
        {
            public GameObject Object;
            public Cell Cell;
            public int Distance;
            public string Describe(Cell from) => Named(Object) + ", " + ExplorationSpeech.Offset(Cell.X - from.X, Cell.Y - from.Y);
        }

        internal sealed class Reading
        {
            public Band Band;
            public int Reach;
            public bool Enclosed, Outside, Underground;
            public int Daylight;
            public string Source;
            public Lamp Over; // the nearest fixed light that reaches the player
            public List<Lamp> Distant = new List<Lamp>();
        }

        private static Band? lastBand;
        private static bool? lastUnderground;
        private static bool lastLamp;
        private static int? lastDaylight; // while last outdoors

        internal static void Reset()
        {
            lastBand = null;
            lastUnderground = null;
            lastLamp = false;
            lastDaylight = null;
        }

        internal static int TurnOfDay => Calendar.CurrentDaySegment / 10;

        internal static Reading Measure(Cell cell, GameObject player)
        {
            var zone = cell.ParentZone;
            var reading = new Reading { Reach = -1, Outside = zone.IsOutside(), Underground = zone.IsInside() && zone.Z > 10 };
            int daylight = reading.Outside ? SurroundingsText.DaylightReach(TurnOfDay) : 0;
            reading.Daylight = daylight;
            if (player.HasEffect<Blind>())
            {
                reading.Band = Band.Blind;
                return reading;
            }
            if (!cell.IsLit()) reading.Reach = 0;
            else
            {
                int longest = 0;
                for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    if (dx == 0 && dy == 0) continue;
                    int squares = Lit(cell, dx, dy, out bool dark);
                    if (dx != 0 && dy != 0) squares = (int)Math.Round(squares * 1.4);
                    longest = Math.Max(longest, squares);
                    if (dark) reading.Reach = Math.Max(reading.Reach, squares);
                }
                reading.Enclosed = longest <= SmallSpace;
                // Every direction can be dark right away while the player's own square is lit.
                if (reading.Reach == 0) reading.Reach = 1;
            }
            reading.Band = SurroundingsText.LightBand(reading.Reach, reading.Enclosed, lastBand);

            foreach (var lamp in Lamps(zone, cell))
            {
                if (lamp.Distance <= Radius(lamp.Object) && cell.IsLit() && zone.CalculateLOS(lamp.Cell, cell))
                {
                    if (reading.Over == null) reading.Over = lamp;
                }
                else if (lamp.Cell.IsVisible() && lamp.Cell.IsLit() && lamp.Object.IsVisible()) reading.Distant.Add(lamp);
            }
            // Daylight that reaches as far as the player sees needs no other explanation.
            if (reading.Reach != 0 && daylight < Math.Max(1, reading.Reach - 1)) reading.Source = Carried(player) ?? reading.Over?.Describe(cell) ?? Sight(cell);
            return reading;
        }

        // Squares lit in one direction, and whether darkness rather than a wall or the zone edge ends them.
        private static int Lit(Cell cell, int dx, int dy, out bool dark)
        {
            dark = false;
            for (int step = 1; ; step++)
            {
                var next = cell.ParentZone.GetCell(cell.X + dx * step, cell.Y + dy * step);
                if (next == null) return step - 1;
                if (!next.IsLit())
                {
                    dark = true;
                    return step - 1;
                }
                if (next.IsOccluding()) return step;
            }
        }

        internal static ILightSource Source(GameObject obj)
        {
            foreach (var part in obj.PartsList)
                if (part is ILightSource source && !source.IsDarkvision() && source.IsActive()) return source;
            return null;
        }

        private static int Radius(GameObject obj) => Source(obj)?.GetRadius() ?? 0;

        // Lights that stand or lie in the zone, nearest first. Creatures that glow are left to the creature announcements.
        private static List<Lamp> Lamps(Zone zone, Cell from)
        {
            var lamps = new List<Lamp>();
            for (int y = 0; y < zone.Height; y++)
            for (int x = 0; x < zone.Width; x++)
            {
                var cell = zone.GetCell(x, y);
                foreach (var obj in cell.Objects)
                {
                    if (obj.Render == null || !obj.Render.Visible || obj.IsCreature || Source(obj) == null) continue;
                    int dx = x - from.X, dy = y - from.Y;
                    lamps.Add(new Lamp { Object = obj, Cell = cell, Distance = (int)Math.Ceiling(Math.Sqrt(dx * dx + dy * dy)) });
                }
            }
            lamps.Sort((a, b) => a.Distance.CompareTo(b.Distance));
            return lamps;
        }

        internal static string Named(GameObject obj) =>
            Clean(obj.GetDisplayName(Stripped: true, Short: true, BaseOnly: true));

        // The strongest light the player wears or holds.
        private static string Carried(GameObject player)
        {
            GameObject best = null;
            var equipped = player.GetEquippedObjects();
            if (equipped == null) return null;
            foreach (var obj in equipped)
                if (Source(obj) != null && (best == null || Radius(obj) > Radius(best))) best = obj;
            return best == null ? null : "your " + Named(best);
        }

        private static string Sight(Cell cell)
        {
            switch (cell.GetLight())
            {
                case LightLevel.Darkvision: return "your night vision";
                case LightLevel.Dimvision: return "your dark vision";
                case LightLevel.Radar:
                case LightLevel.LitRadar: return "your radar";
                default: return null;
            }
        }

        // The light and the time, whether or not they changed.
        internal static string Describe(Cell cell, GameObject player)
        {
            string period = SurroundingsText.Period(Calendar.GetTime());
            if (cell.ParentZone.IsWorldMap()) return SurroundingsText.Sentences(period);
            var now = Measure(cell, player);
            var lines = new List<string> { period, now.Underground ? "Underground, no daylight" : now.Outside ? "Outdoors" : "Indoors",
                SurroundingsText.LightLine(now.Band, now.Reach, now.Daylight > 0, now.Source) };
            if (now.Outside) lines.Add(SurroundingsText.Forecast(TurnOfDay));
            var equipped = player.GetEquippedObjects();
            if (equipped != null)
                foreach (var obj in equipped)
                    foreach (var part in obj.PartsList)
                        if (part is ILightSource source && !source.IsDarkvision())
                            lines.Add("Your " + Named(obj) + (source.IsActive() ? " is lit and reaches " + SurroundingsText.Squares(source.GetRadius()) : " is not lit"));
            return SurroundingsText.Sentences(lines);
        }

        // What changed about the light since the last call.
        internal static void Changes(Cell cell, GameObject player, SurroundingsText.Memory memory, long turn, List<string> lines)
        {
            var now = Measure(cell, player);
            if (now.Underground && lastUnderground != true) lines.Add("Underground, no daylight");
            else if (!now.Underground && lastUnderground == true) lines.Add("Above ground");
            bool nightfall = now.Outside && now.Daylight == 0 && lastDaylight > 0;
            bool firstLight = now.Outside && now.Daylight > 0 && lastDaylight == 0;
            bool changed = now.Band != lastBand || nightfall;
            if (nightfall) lines.Add("Night");
            else if (firstLight && now.Band < Band.Full) lines.Add("First light");
            if (changed) lines.Add(SurroundingsText.LightLine(now.Band, now.Reach, now.Daylight > 0, now.Source));
            // While daylight is what the player sees by, say what it does next.
            if (now.Outside && now.Band != Band.Blind && (firstLight || (changed && now.Daylight > 0 && now.Source == null && now.Band < Band.Full)))
                lines.Add(SurroundingsText.Forecast(TurnOfDay));
            bool partial = now.Band == Band.Near || now.Band == Band.Dim;
            if (now.Over != null)
            {
                memory.InRange(now.Over.Object, turn);
                if (partial && !changed && !lastLamp && memory.Fresh(now.Over.Object, turn)) lines.Add("Lit by " + now.Over.Describe(cell));
                if (partial) memory.Tell(now.Over.Object, turn);
            }
            if (now.Band == Band.Dark || partial)
            {
                int shown = 0;
                foreach (var lamp in now.Distant)
                {
                    memory.InRange(lamp.Object, turn);
                    if (shown == DistantShown || !memory.Fresh(lamp.Object, turn)) continue;
                    memory.Tell(lamp.Object, turn);
                    lines.Add("Light in the dark, " + ExplorationSpeech.Offset(lamp.Cell.X - cell.X, lamp.Cell.Y - cell.Y) + ", " + Named(lamp.Object));
                    shown++;
                }
            }
            lastBand = now.Band;
            lastUnderground = now.Underground;
            lastLamp = now.Over != null;
            if (now.Outside) lastDaylight = now.Daylight;
        }
    }
}
