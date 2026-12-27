using System;
using System.Collections.Generic;
using XRL;
using XRL.Core;
using XRL.UI;
using XRL.World;
using XRL.World.Capabilities;
using static OccularMutation.SpokenText;

namespace OccularMutation
{
    [HasModSensitiveStaticCache]
    internal static class TurnSpeech
    {
        private static GameObject lastPlayer;
        private static Zone lastZone;
        private static int lastX, lastY;
        private static int lastHealthBand;
        private static List<string> lastEffects = new List<string>();

        [ModSensitiveCacheInit]
        public static void Register()
        {
            XRLCore.RemoveOnBeginPlayerTurnCallback(ReadTurn);
            XRLCore.RegisterOnBeginPlayerTurnCallback(ReadTurn);
            lastPlayer = null;
            lastZone = null;
            lastEffects = new List<string>();
            lastSeen = new HashSet<GameObject>();
            hostiles.Clear();
        }

        internal static int HealthBand(int value, int maximum)
        {
            if (maximum <= 0 || value <= 0) return 0;
            if (4L * value <= maximum) return 2;
            return 2L * value <= maximum ? 1 : 0;
        }

        // Effects the log has not already announced in this turn's messages.
        internal static string EffectChanges(List<string> before, List<string> after, List<string> messages)
        {
            var parts = new List<string>();
            foreach (var name in after)
                if (!before.Contains(name) && !Mentioned(name, messages)) parts.Add("Now " + name);
            foreach (var name in before)
                if (!after.Contains(name) && !Mentioned(name, messages)) parts.Add("No longer " + name);
            return parts.Count == 0 ? null : Join(parts.ToArray());
        }

        private static bool Mentioned(string effect, List<string> messages)
        {
            string word = effect.Split(' ', '(')[0];
            foreach (var message in messages)
                if (message.IndexOf(effect, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (word.Length >= 4 && message.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0)) return true;
            return false;
        }

        // World map steps leave the player with energy, so Qud stays inside one player turn
        // and the begin-turn callback does not fire; MovementSpeech reports those steps here.
        internal static void ReadWorldStep() => ReadTurn(XRLCore.Core);

        // Climbing onto the world map makes it the active zone without starting a turn; read the arrival then.
        [HarmonyLib.HarmonyPatch(typeof(ZoneManager), nameof(ZoneManager.SetActiveZone), new[] { typeof(Zone) })]
        internal static class WorldArrival
        {
            [HarmonyLib.HarmonyPostfix]
            private static void Arrive(Zone Z)
            {
                if (Z != null && Z.IsWorldMap() && The.Player?.CurrentCell?.ParentZone == Z) ReadTurn(XRLCore.Core);
            }
        }

        private static void ReadTurn(XRLCore core)
        {
            var player = The.Player;
            var cell = player?.CurrentCell;
            var messages = MessageLogSpeech.TakeRecent();
            if (cell?.ParentZone == null) return;
            SurroundingsSpeech.Due();
            bool newPlayer = player != lastPlayer;
            bool newZone = newPlayer || cell.ParentZone != lastZone;
            bool moved = !newZone && (cell.X != lastX || cell.Y != lastY);
            bool world = cell.ParentZone.IsWorldMap();
            bool walking = NearbyNavigation.Walking();
            string where = null, here = null;
            if (newZone)
            {
                // Qud usually logs the name of the zone as you arrive, and the log is read as well.
                string name = Clean(cell.ParentZone.DisplayName);
                bool logged = name.Length > 0 && messages.Exists(line => line.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0);
                where = ExplorationSpeech.Location(cell, !logged);
            }
            else if (moved && world && !walking)
                where = WorldMapSpeech.NotesAt(cell);
            else if (moved && !world && !walking)
                here = Underfoot(cell, player);

            // Analgesia replaces the numeric HUD readout with wound descriptions.
            int band = player.GetIntProperty("Analgesia") > 0 ? 0 : HealthBand(player.hitpoints, player.baseHitpoints);
            string health = null;
            if (band > (newPlayer ? 0 : lastHealthBand))
                health = (band == 2 ? "Critical health, " : "Low health, ") + player.hitpoints + " of " + player.baseHitpoints;
            var effects = ExplorationSpeech.EffectNames(player);
            string changes = newPlayer ? null : EffectChanges(lastEffects, effects, messages);
            string sighted = world ? null : Sightings(cell, player, newZone, messages);
            // Reaching the world map does not start a turn, so its first step can arrive as a zone change.
            string guidance = NearbyNavigation.OnTurn(cell, moved || newZone);
            lastPlayer = player;
            lastZone = cell.ParentZone;
            lastX = cell.X;
            lastY = cell.Y;
            lastHealthBand = band;
            lastEffects = effects;
            if (where == null && here == null && health == null && guidance == null && changes == null && sighted == null) return;
            var manager = GameManager.Instance;
            // Keep alerts separate so rapid travel cannot overwrite a health warning or a sighting.
            string channel = health != null ? "OccularMutation.Health" : newZone ? "OccularMutation.Zone" : sighted != null ? "OccularMutation.Sighting"
                : changes != null ? "OccularMutation.Effects" : "OccularMutation.Step";
            manager?.uiQueue?.queueSingletonTask(channel, () =>
            {
                if (manager.CurrentGameView == Options.StageViewID && player == The.Player && cell.ParentZone == The.PlayerCell?.ParentZone)
                    SpeechWish.Announce(Join(health, where, sighted, guidance, here, changes), health != null);
            }, OverwritePrevious: true);
        }

        internal const string SightingsOption = "OptionOccularMutationSightings";
        private static HashSet<GameObject> lastSeen = new HashSet<GameObject>();
        // Where each hostile creature in view was last seen.
        private static readonly Dictionary<GameObject, Cell> hostiles = new Dictionary<GameObject, Cell>();

        // Creatures that came into view since the last turn. Qud names a creature itself when it
        // stops autoexplore or autowalk, so those already in this turn's messages are left out.
        private static string Sightings(Cell cell, GameObject player, bool newZone, List<string> messages)
        {
            string mode = Options.GetOption(SightingsOption, "Hostile");
            var seen = new HashSet<GameObject>();
            var arrivals = new List<GameObject>();
            foreach (var obj in cell.ParentZone.FastSquareVisibility(cell.X, cell.Y, 80, "Brain", player,
                VisibleToPlayerOnly: true, IncludeWalls: true, skip: player))
            {
                if (obj.CurrentCell == null || !obj.CurrentCell.IsLit() || !obj.IsCreature) continue;
                seen.Add(obj);
                if ((newZone || !lastSeen.Contains(obj)) && (mode == "All" || (mode == "Hostile" && obj.IsHostileTowards(player))) &&
                    !messages.Exists(line => line.IndexOf(obj.DisplayNameOnlyStripped, StringComparison.OrdinalIgnoreCase) >= 0))
                    arrivals.Add(obj);
            }
            lastSeen = seen;
            string lost = mode == "Off" ? null : Lost(cell, seen, newZone, messages);
            hostiles.Clear();
            foreach (var obj in seen) if (obj.IsHostileTowards(player)) hostiles[obj] = obj.CurrentCell;
            if (arrivals.Count == 0) return lost;
            arrivals.Sort((a, b) => a.DistanceTo(player).CompareTo(b.DistanceTo(player)));
            return Join(lost, Sighting(arrivals.ConvertAll(obj => obj.DisplayNameOnlyStripped + (obj.IsHostileTowards(player) ? ", hostile, " : ", ") +
                ExplorationSpeech.Offset(obj.CurrentCell.X - cell.X, obj.CurrentCell.Y - cell.Y))));
        }

        // Hostile creatures that are still about but can't be seen any more. Qud says so itself about the current target.
        private static string Lost(Cell cell, HashSet<GameObject> seen, bool newZone, List<string> messages)
        {
            if (newZone) return null;
            var lost = new List<string>();
            foreach (var entry in hostiles)
            {
                var obj = entry.Key;
                if (seen.Contains(obj) || obj == Sidebar.CurrentTarget || !obj.IsValid() || obj.IsInGraveyard() ||
                    obj.CurrentCell?.ParentZone != cell.ParentZone) continue;
                string name = obj.DisplayNameOnlyStripped;
                if (messages.Exists(line => line.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0)) continue;
                lost.Add(name + ", last " + ExplorationSpeech.Offset(entry.Value.X - cell.X, entry.Value.Y - cell.Y));
            }
            return LostSight(lost);
        }

        internal static string LostSight(List<string> creatures)
        {
            const int shown = 3;
            if (creatures.Count == 0) return null;
            var parts = creatures.GetRange(0, Math.Min(shown, creatures.Count));
            if (creatures.Count > shown) parts.Add((creatures.Count - shown) + " more");
            return "Lost sight of " + string.Join("; ", parts);
        }

        internal static string Sighting(List<string> creatures)
        {
            const int shown = 4;
            if (creatures.Count == 0) return null;
            var parts = creatures.GetRange(0, Math.Min(shown, creatures.Count));
            if (creatures.Count > shown) parts.Add((creatures.Count - shown) + " more");
            return "In view: " + string.Join("; ", parts);
        }

        // Items, stairs and containers in the square the player just stepped onto. Qud says
        // "You pass by ..." for these itself unless its terse messages option is on.
        private static string Underfoot(Cell cell, GameObject player)
        {
            if (!IComponent<GameObject>.TerseMessages) return null;
            var names = new List<string>();
            foreach (var obj in cell.Objects)
            {
                if (obj == player || obj.Render == null || !obj.IsVisible() || obj.IsCreature) continue;
                if (obj.Physics?.Takeable == true || obj.HasPart("StairsUp") || obj.HasPart("StairsDown") || obj.HasPart("Container"))
                    names.Add(Clean(obj.DisplayName));
            }
            return Here(names);
        }

        internal static string Here(List<string> names)
        {
            const int shown = 5;
            names = names.FindAll(name => !string.IsNullOrWhiteSpace(name));
            if (names.Count == 0) return null;
            var parts = names.GetRange(0, Math.Min(shown, names.Count));
            if (names.Count > shown) parts.Add((names.Count - shown) + " more");
            return "Here: " + string.Join(", ", parts);
        }
    }
}
