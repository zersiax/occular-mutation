using System;
using System.Collections.Generic;

namespace OccularMutation
{
    // The wording and rules of the surroundings announcements. Nothing here uses the game's types,
    // so dev/SurroundingsChecks.csproj can check them without starting it.
    internal static class SurroundingsText
    {
        internal enum Band { Blind, Dark, Near, Dim, Full }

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
            string squares = reach + (reach == 1 ? " square" : " squares");
            return band == Band.Dim ? "Dim. You see about " + squares + by : "Dark beyond " + squares + by;
        }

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

            internal void Clear() => told.Clear();
        }
    }
}
