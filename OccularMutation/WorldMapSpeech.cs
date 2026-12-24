using System;
using System.Collections.Generic;
using Qud.API;
using XRL.World;
using static OccularMutation.SpokenText;

namespace OccularMutation
{
    // The overworld is one zone of parasang-sized cells. Its landmarks are terrain
    // objects and revealed journal map notes, neither of which Qud lists as points
    // of interest.
    internal static class WorldMapSpeech
    {
        private static readonly HashSet<string> biomes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "desert canyons", "salt marsh", "salt dunes", "flower fields", "jungle", "deep jungle", "hills",
            "mountains", "banana grove", "water", "craters", "mountain stream"
        };

        internal static bool IsLandmark(string terrain) => !string.IsNullOrWhiteSpace(terrain) && !biomes.Contains(terrain.Trim());

        // Interior zones resolve to the world that contains them.
        internal static string World(Zone zone) => zone == null ? null : zone.IsWorldMap() ? zone.ZoneID : zone.ResolveZoneWorld();

        internal static List<JournalMapNote> Notes(string world)
        {
            var notes = new List<JournalMapNote>();
            if (world == null) return notes;
            foreach (var note in JournalAPI.MapNotes)
                if (note != null && note.Revealed && note.WorldID == world && !string.IsNullOrWhiteSpace(note.Text)) notes.Add(note);
            return notes;
        }

        internal static string Terrain(Cell cell) => ExplorationSpeech.TileName(cell, false);

        // A world-map cell: its terrain, then the known locations it contains.
        internal static string Describe(Cell cell) => Join(Terrain(cell), NotesAt(cell));

        // Journal locations in this parasang that the terrain name does not already give.
        // Qud's own "You pass by" message names the terrain on each world map step.
        internal static string NotesAt(Cell cell)
        {
            var names = new List<string> { Terrain(cell) };
            foreach (var note in Notes(World(cell?.ParentZone)))
            {
                string name = Clean(note.Text);
                if (note.ParasangX == cell.X && note.ParasangY == cell.Y && !names.Exists(n => n.Equals(name, StringComparison.OrdinalIgnoreCase)))
                    names.Add(name);
            }
            names.RemoveAt(0);
            return names.Count == 0 ? null : Join(names.ToArray());
        }

        internal static string ZoneOffset(int x, int y, int z)
        {
            string horizontal = x == 0 ? "" : Math.Abs(x) + (Math.Abs(x) == 1 ? " zone" : " zones") + (x < 0 ? " west" : " east");
            string vertical = y == 0 ? "" : Math.Abs(y) + (Math.Abs(y) == 1 ? " zone" : " zones") + (y < 0 ? " north" : " south");
            string depth = z == 0 ? "" : Math.Abs(z) + (Math.Abs(z) == 1 ? " level" : " levels") + (z > 0 ? " down" : " up");
            var parts = new List<string>();
            foreach (var part in new[] { horizontal, vertical, depth }) if (part.Length > 0) parts.Add(part);
            return parts.Count == 0 ? "this zone" : string.Join(", ", parts);
        }

        // Descending from the world map lands in the centre surface zone of the parasang.
        internal static string ArrivalHint(JournalMapNote note)
        {
            string key = KeyNames.For("CmdMoveD");
            string enter = "Move down" + (string.IsNullOrEmpty(key) ? "" : ", " + key) + ", to enter";
            if (note == null || (note.ZoneX == 1 && note.ZoneY == 1 && note.ZoneZ == 10)) return enter;
            return Join(enter, "Then " + ZoneOffset(note.ZoneX - 1, note.ZoneY - 1, note.ZoneZ - 10));
        }

        internal sealed class Place
        {
            public string Name;
            public int X, Y;
            public JournalMapNote Note;
        }

        // Revealed notes, then the nearest cell of each named landmark.
        internal static List<Place> Places(Zone world, Cell from)
        {
            var result = new List<Place>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var note in Notes(World(world)))
            {
                string name = Clean(note.Text);
                if (seen.Add(name + "@" + note.ParasangX + "," + note.ParasangY))
                    result.Add(new Place { Name = name, X = note.ParasangX, Y = note.ParasangY, Note = note });
            }
            var nearest = new Dictionary<string, Place>(StringComparer.OrdinalIgnoreCase);
            for (int y = 0; y < world.Height; y++)
            for (int x = 0; x < world.Width; x++)
            {
                var cell = world.GetCell(x, y);
                string name = Terrain(cell);
                if (!IsLandmark(name) || name == "clear" || seen.Contains(name + "@" + x + "," + y)) continue;
                int distance = Math.Max(Math.Abs(x - from.X), Math.Abs(y - from.Y));
                if (!nearest.TryGetValue(name, out var best) || distance < Math.Max(Math.Abs(best.X - from.X), Math.Abs(best.Y - from.Y)))
                    nearest[name] = new Place { Name = name, X = x, Y = y };
            }
            result.AddRange(nearest.Values);
            result.Sort((a, b) => Math.Max(Math.Abs(a.X - from.X), Math.Abs(a.Y - from.Y))
                .CompareTo(Math.Max(Math.Abs(b.X - from.X), Math.Abs(b.Y - from.Y))));
            return result;
        }

        // Known locations within a few zones of a local map, described by zone offset.
        internal static List<string> NearbyNotes(Zone zone, int reach = 3)
        {
            var result = new List<KeyValuePair<int, string>>();
            if (zone == null || zone.IsWorldMap() || zone is InteriorZone) return new List<string>();
            foreach (var note in Notes(World(zone)))
            {
                int dx = note.ResolvedX - zone.ResolvedX, dy = note.ResolvedY - zone.ResolvedY, dz = note.ZoneZ - zone.Z;
                if (Math.Abs(dx) > reach || Math.Abs(dy) > reach || (dx == 0 && dy == 0 && dz == 0)) continue;
                result.Add(new KeyValuePair<int, string>(Math.Max(Math.Abs(dx), Math.Abs(dy)) * 100 + Math.Abs(dz),
                    Join(Clean(note.Text), ZoneOffset(dx, dy, dz))));
            }
            result.Sort((a, b) => a.Key.CompareTo(b.Key));
            return result.ConvertAll(entry => entry.Value);
        }
    }
}
