using System.Text;
using System.Text.RegularExpressions;
using ConsoleLib.Console;

namespace OccularMutation
{
    internal static class SpokenText
    {
        // EmbarkModules.xml and genotype descriptions use tile 249 as a list bullet.
        // Match it only in its list-marker position so names and prose keep their accents.
        private static readonly Regex listBullet = new Regex(@"(?m)^([ \t]*)\u00f9[ \t]+");
        // Qud marks key names it inserts into text; a symbol there is a key, not punctuation.
        private static readonly Regex hotkey = new Regex(@"\{\{hotkey\|([^{}]+)\}\}");
        // Item names carry their stats as font glyphs: 0x04 armor (AV), a tab for dodge (DV), 0x1A penetration (PV)
        // with an optional strength cap, and 0x03 damage. Lesson text uses the Unicode diamond and circle.
        private static readonly Regex armorStats = new Regex(@"\s*[\u0004\u2666](-?\d+)(?:\s*[\t\u25cb](-?\d+))?");
        private static readonly Regex dodgeStat = new Regex(@"\u25cb(-?\d+)");
        private static readonly Regex penetration = new Regex(@"\s*\u001a(\u00f7)?([+-]?\d+)?(?:/(\d+|\u00ec))?");
        private static readonly Regex damage = new Regex(@"\s*\u0003(\S+)");
        private static readonly char[] statGlyphs = { '\u0004', '\u2666', '\u25cb', '\u001a', '\u0003' };
        private static readonly char[] keyboardIcons = { '\ue816', '\ue818', '\ue802', '\ue809', '\ue814' };

        internal static string ForOutput(string text)
        {
            if (text == null) return null;
            if (text.IndexOf('\u00f9') >= 0) text = listBullet.Replace(text, "$1");
            if (text.IndexOfAny(statGlyphs) >= 0) text = Stats(text);
            if (text.IndexOfAny(keyboardIcons) < 0) return text;
            return text.Replace("\ue816", "Ctrl").Replace("\ue818", "Alt").Replace("\ue802", "Shift")
                .Replace("\ue809", "left mouse button").Replace("\ue814", "right mouse button");
        }

        private static string Stats(string text)
        {
            text = armorStats.Replace(text, m => ", AV " + m.Groups[1].Value + (m.Groups[2].Success ? ", DV " + m.Groups[2].Value : ""));
            text = dodgeStat.Replace(text, "DV $1");
            text = penetration.Replace(text, m => !m.Groups[1].Success && !m.Groups[2].Success ? m.Value :
                ", PV " + (m.Groups[1].Success ? "adaptive " : "") + m.Groups[2].Value +
                (!m.Groups[3].Success ? "" : m.Groups[3].Value == "\u00ec" ? ", no strength cap" : ", up to " + m.Groups[3].Value));
            text = damage.Replace(text, ", damage $1");
            // A stat right after an opening bracket or at the start needs no comma.
            return text.Replace("(, ", "(").TrimStart(',', ' ');
        }

        internal static string Clean(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            if (text.IndexOf("{{hotkey|", System.StringComparison.Ordinal) >= 0)
                text = hotkey.Replace(text, match => KeyNames.Name(match.Groups[1].Value, false));
            return ForOutput(ColorUtility.StripFormatting(text)).Trim();
        }

        internal static string Join(params string[] parts)
        {
            var result = new StringBuilder();
            foreach (string part in parts)
            {
                if (string.IsNullOrWhiteSpace(part)) continue;
                if (result.Length > 0)
                    result.Append(".!?:".IndexOf(result[result.Length - 1]) >= 0 ? " " : ". ");
                result.Append(part.Trim());
            }
            return result.ToString();
        }
    }
}
