using System;
using System.Collections.Generic;
using HarmonyLib;
using XRL;
using XRL.Core;
using XRL.UI;
using XRL.World;
using XRL.World.Capabilities;
using static OccularMutation.SpokenText;

namespace OccularMutation
{
    // The locator follows the layout other screen reader mods use: Page Up and Page Down step
    // through nearby targets, Ctrl with them changes the category, Home toggles walking guidance,
    // End speaks the way to the target, and Delete autowalks. F3 opens the category as a menu; Insert is left to screen readers.
    [HarmonyPatch(typeof(CommandEvent), nameof(CommandEvent.Send), new[] { typeof(GameObject), typeof(string),
        typeof(GameObject), typeof(Cell), typeof(int), typeof(bool), typeof(bool), typeof(GameObject) })]
    internal static class NearbyNavigation
    {
        internal const string MenuCommand = "OccularMutationNearby";
        internal static readonly string[] SpeechOnlyCommands =
        {
            "OccularMutationNext", "OccularMutationPrevious", "OccularMutationNextCategory", "OccularMutationPreviousCategory", "OccularMutationGuide", "OccularMutationWhere"
        };

        internal enum Kind { Tutorial, Creature, Item, Exit, Point, Note, Place }

        internal static readonly string[] Categories = { "Everything", "Creatures", "Items", "Doors and stairs", "Points of interest", "Map notes" };
        private const string WorldCategory = "Known locations";

        private sealed class Destination
        {
            public string Name, Hint;
            public Kind Kind;
            public Cell Goal, ObjectCell;
            public GameObject Object, Player;
            public int Radius;

            public bool Navigable => Goal != null;
            public int Distance(Cell from) => Goal == null ? 0 : Math.Max(Math.Abs(Goal.X - from.X), Math.Abs(Goal.Y - from.Y));
            public string Bearing(Cell from) => ExplorationSpeech.Offset(Goal.X - from.X, Goal.Y - from.Y);

            // Creatures move; follow them while they stay in view.
            public void Refresh(Cell from)
            {
                if (Object?.IsCreature != true || !Object.IsValid()) return;
                var at = Object.CurrentCell;
                if (at?.ParentZone == from?.ParentZone && at.IsVisible() && at.IsLit() && Object.IsVisible()) ObjectCell = Goal = at;
            }

            public bool Available(Cell from) => Player == The.Player && (Goal == null || (from?.ParentZone == Goal.ParentZone &&
                (Object == null || (Object.IsValid() && Object.CurrentCell == ObjectCell))));

            public string Report(Cell from) => Goal == null ? Name : Distance(from) > 0 && Distance(from) <= Radius
                ? Join(Name + " within reach", Bearing(from)) : Name + ", " + Bearing(from);

            public string Arrival(Cell from) => Join("Arrived", Report(from), Hint);

            public bool Same(Destination other) => other != null && Kind == other.Kind &&
                (Object != null ? Object == other.Object : Goal == other.Goal && Name == other.Name);
        }

        private static volatile Destination tracked;
        private static Destination selected;
        private static Destination offered;
        private static int category;
        private static DateTime walkInterrupted;

        [HarmonyPatch(typeof(JoppaTutorial.FightSnapjaw), nameof(JoppaTutorial.FightSnapjaw.AllowCommand))]
        internal static class InspectionCommand
        {
            [HarmonyPrefix]
            private static bool Allow(JoppaTutorial.FightSnapjaw __instance, string id, ref bool __result)
            {
                if (__instance.step != 200 || (id != MenuCommand && id != "Command:" + MenuCommand)) return true;
                // In this lesson the nearby menu only offers the required Look action.
                __result = true;
                return false;
            }
        }

        // Autowalk stops on any key, Delete included; remembering when lets Delete stop a walk rather than restart it.
        [HarmonyPatch]
        internal static class WalkInterrupted
        {
            private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
            {
                foreach (var method in typeof(AutoAct).GetMethods())
                    if (method.Name == nameof(AutoAct.Interrupt)) yield return method;
            }

            [HarmonyPrefix]
            private static void Note()
            {
                if (Walking()) walkInterrupted = DateTime.UtcNow;
            }
        }

        // A lesson can clear a walk that was paused to pick something up. Qud then still reports the paused part as movement.
        internal static bool Walking() => AutoAct.IsActive() && AutoAct.IsAnyMovement();

        // Qud's tutorial refuses unfamiliar commands during some lessons; reading the map is always allowed.
        [HarmonyPatch(typeof(TutorialManager), nameof(TutorialManager.AllowCommand))]
        internal static class ReadOnlyCommands
        {
            private static readonly HashSet<string> allowed = new HashSet<string>(SpeechOnlyCommands)
                { "OccularMutationStatus", "OccularMutationSurroundings", "OccularMutationScan", "OccularMutationCreatures", "OccularMutationToggleSounds", "OccularMutationDetail",
                    "OccularMutationDescribe", "OccularMutationLight" };
            private static readonly System.Reflection.FieldInfo instance = AccessTools.Field(typeof(TutorialManager), "instance");
            private static readonly System.Reflection.FieldInfo showingPopup = AccessTools.Field(typeof(TutorialManager), "ShowingPopup");

            [HarmonyPrefix]
            private static bool Allow(string Command, ref bool __result)
            {
                string id = Command != null && Command.StartsWith("Command:", StringComparison.Ordinal) ? Command.Substring(8) : Command;
                if (id == null || !allowed.Contains(id)) return true;
                var manager = instance?.GetValue(null);
                if (manager != null && showingPopup?.GetValue(manager) is bool showing && showing) return true;
                __result = true;
                return false;
            }
        }

        [HarmonyPrefix]
        private static bool Open(GameObject Actor, string Command, ref bool __result)
        {
            if (Command == null || !Command.StartsWith("OccularMutation", StringComparison.Ordinal) || Actor != The.Player) return true;
            var from = Actor.CurrentCell;
            switch (Command)
            {
                case MenuCommand: if (from != null) Choose(Actor, from); break;
                case "OccularMutationNext": if (from != null) Step(Actor, from, 1); break;
                case "OccularMutationPrevious": if (from != null) Step(Actor, from, -1); break;
                case "OccularMutationNextCategory": if (from != null) ChangeCategory(Actor, from, 1); break;
                case "OccularMutationPreviousCategory": if (from != null) ChangeCategory(Actor, from, -1); break;
                case "OccularMutationGuide": if (from != null) ToggleGuidance(Actor, from); break;
                case "OccularMutationWhere": if (from != null) Where(Actor, from); break;
                case "OccularMutationAutowalk": if (from != null) Autowalk(Actor, from); break;
                default: return true;
            }
            __result = true;
            return false;
        }

        private static string CategoryName(Cell from) => from.ParentZone.IsWorldMap() ? WorldCategory : Categories[category];

        private static List<Destination> Current(GameObject player, Cell from)
        {
            if (from.ParentZone.IsWorldMap()) return WorldPlaces(from, player);
            string name = Categories[category];
            if (name == "Map notes")
                return WorldMapSpeech.NearbyNotes(from.ParentZone).ConvertAll(note => new Destination { Name = note, Kind = Kind.Note, Player = player });
            var all = Find(from, player);
            if (name == "Everything") return all;
            var wanted = name == "Creatures" ? Kind.Creature : name == "Items" ? Kind.Item : name == "Doors and stairs" ? Kind.Exit : Kind.Point;
            return all.FindAll(item => item.Kind == wanted || (wanted == Kind.Point && item.Kind == Kind.Tutorial));
        }

        private static string Entry(Destination item, Cell from, int index, int count) =>
            item.Report(from) + ", " + (index + 1) + " of " + count;

        private static void Step(GameObject player, Cell from, int direction)
        {
            var list = Current(player, from);
            if (list.Count == 0)
            {
                selected = null;
                Speak(CategoryName(from) + ": nothing found");
                return;
            }
            int index = list.FindIndex(item => item.Same(selected));
            // A new tutorial target comes up first, wherever the selection was.
            bool tutorial = list[0].Kind == Kind.Tutorial;
            if (tutorial && !list[0].Same(offered)) index = 0;
            else index = index < 0 ? (direction > 0 ? 0 : list.Count - 1) : (index + direction + list.Count) % list.Count;
            if (tutorial) offered = list[0];
            selected = list[index];
            Speak(Entry(selected, from, index, list.Count));
        }

        private static void ChangeCategory(GameObject player, Cell from, int direction)
        {
            if (!from.ParentZone.IsWorldMap()) category = (category + direction + Categories.Length) % Categories.Length;
            var list = Current(player, from);
            selected = list.Count > 0 ? list[0] : null;
            Speak(list.Count == 0 ? CategoryName(from) + ", nothing found"
                : Join(CategoryName(from) + ", " + list.Count + " found", Entry(selected, from, 0, list.Count)));
        }

        // The selection, or the first entry of the category when nothing is selected yet.
        private static Destination Target(GameObject player, Cell from)
        {
            if (selected != null)
            {
                selected.Refresh(from);
                if (selected.Available(from)) return selected;
            }
            var list = Current(player, from);
            selected = list.Count > 0 ? list[0] : null;
            return selected;
        }

        private static void ToggleGuidance(GameObject player, Cell from)
        {
            var current = tracked;
            if (current != null && current.Available(from) && (selected == null || current.Same(selected)))
            {
                tracked = null;
                Speak("Guidance stopped");
                return;
            }
            var target = Target(player, from);
            if (target == null) { Speak(CategoryName(from) + ": nothing found"); return; }
            Guide(target, from, false);
        }

        private static void Where(GameObject player, Cell from)
        {
            var current = tracked;
            if (current != null)
            {
                current.Refresh(from);
                if (current.Available(from)) { Speak(current.Report(from)); return; }
            }
            if (selected != null)
            {
                selected.Refresh(from);
                if (selected.Available(from)) { Speak(selected.Report(from)); return; }
            }
            string key = KeyNames.For("OccularMutationNext");
            Speak(TutorialSpeech.Guidance(from) ?? Join("Nothing selected", string.IsNullOrEmpty(key) ? null : key + " chooses a target"));
        }

        private static void Autowalk(GameObject player, Cell from)
        {
            if (Walking())
            {
                AutoAct.Interrupt();
                Speak("Autowalk stopped");
                return;
            }
            if ((DateTime.UtcNow - walkInterrupted).TotalMilliseconds < 400)
            {
                Speak("Autowalk stopped");
                return;
            }
            var target = Target(player, from);
            if (target == null) { Speak(CategoryName(from) + ": nothing found"); return; }
            Guide(target, from, true);
        }

        private static void Guide(Destination target, Cell from, bool walk)
        {
            if (!target.Navigable)
            {
                Speak(Join(target.Name, "Travel there on the world map"));
                return;
            }
            if (target.Distance(from) <= target.Radius) { tracked = null; Speak(Join(target.Report(from), target.Hint)); return; }
            tracked = target;
            if (walk)
            {
                // Use the same entry point and avoidance reset as Qud's Backspace menu.
                bool creature = target.Object?.IsCreature == true;
                XRLCore.Core.PlayerAvoid.Clear();
                new PointOfInterest { DisplayName = target.Name, Object = creature ? target.Object : null,
                    Location = creature ? null : target.Goal.Location, Radius = target.Radius }.NavigateTo(target.Player);
            }
            Speak(Join(walk ? "Autowalk" : "Guidance on", target.Report(from)));
        }

        private static void Choose(GameObject player, Cell from)
        {
            if (TutorialManager.currentStep is JoppaTutorial.FightSnapjaw inspection && inspection.step == 200 &&
                inspection.snapjaw?.CurrentCell is Cell seen && seen.ParentZone == from.ParentZone)
            {
                string entry = "Look at " + inspection.snapjaw.DisplayNameOnlyStripped + ", " + ExplorationSpeech.Offset(seen.X - from.X, seen.Y - from.Y);
                if (Popup.PickOption("Nearby destinations", Options: new[] { entry }, AllowEscape: true, ForceNewPopup: true) == 0)
                    LookAt(player, seen);
                return;
            }
            var choices = Current(player, from);
            var labels = choices.ConvertAll(item => item.Report(from));
            if (tracked != null && tracked.Available(from)) labels.Add("Stop guidance to " + tracked.Name);
            if (labels.Count == 0)
            {
                Popup.Show(CategoryName(from) + ": nothing found.");
                return;
            }
            int chosen = Popup.PickOption(CategoryName(from), Options: labels, AllowEscape: true, ForceNewPopup: true);
            if (chosen < 0) return;
            if (chosen == choices.Count)
            {
                tracked = null;
                Speak("Guidance stopped");
                return;
            }
            var target = choices[chosen];
            selected = target;
            if (!target.Navigable) { Speak(target.Name); return; }
            bool creature = target.Object?.IsCreature == true;
            var actions = creature ? new[] { "Look", "Guide my steps", "Autowalk" } : new[] { "Autowalk", "Guide my steps" };
            int action = Popup.PickOption(target.Name, Options: actions, AllowEscape: true, ForceNewPopup: true);
            if (action < 0) return;
            from = player.CurrentCell;
            target.Refresh(from);
            if (!target.Available(from)) { Speak("That destination is no longer available."); return; }
            if (actions[action] == "Look") LookAt(player, target.ObjectCell);
            else Guide(target, from, actions[action] == "Autowalk");
        }

        private static void LookAt(GameObject player, Cell cell)
        {
            if (!TutorialManager.AllowCommand("CmdLook")) return;
            if (player.GetTotalConfusion() > 0) ConsoleLib.Console.Keyboard.PushCommand("CmdLook");
            else Look.ShowLooker(0, cell.X, cell.Y);
        }

        // Everything the player can see in the zone, plus remembered doors, stairs and containers.
        private static List<Destination> Find(Cell from, GameObject player)
        {
            var result = new List<Destination>();
            var zone = from.ParentZone;
            var marked = TutorialSpeech.MapDestination;
            var chest = (TutorialManager.currentStep as JoppaTutorial.MoveToChest)?.chest;
            Destination tutorial = null;
            // Next to the stairs the lesson points at the Ascend button instead of the map.
            if (marked == null && TutorialManager.currentStep is JoppaTutorial.ExploreStairs climb && climb.stairsUp?.CurrentCell is Cell stairs &&
                stairs.ParentZone == zone && stairs.IsExplored()) marked = stairs;
            if (marked?.ParentZone == zone)
            {
                var at = chest?.CurrentCell;
                bool chestLesson = at?.ParentZone == zone && Math.Max(Math.Abs(at.X - marked.X), Math.Abs(at.Y - marked.Y)) <= 1;
                tutorial = new Destination { Name = chestLesson ? (at == marked ? "Tutorial chest" : "Tutorial chest approach") : "Tutorial target",
                    Kind = Kind.Tutorial, Goal = marked, Player = player, Object = chestLesson ? chest : null, ObjectCell = chestLesson ? at : null,
                    Radius = chestLesson && at == marked ? 1 : 0 };
                string edge = TutorialSpeech.MapEdge;
                if (edge != null)
                {
                    tutorial.Name = "Tutorial target, " + edge + " edge";
                    tutorial.Hint = "Walk " + edge + " into the next area";
                }
                var fight = TutorialManager.currentStep as JoppaTutorial.FightSnapjaw;
                if (fight?.step >= 200 && fight.step <= 400 && fight.snapjaw?.CurrentCell == marked)
                {
                    tutorial.Name = fight.snapjaw.DisplayNameOnlyStripped;
                    tutorial.Object = fight.snapjaw;
                    tutorial.ObjectCell = marked;
                    tutorial.Radius = 1;
                }
            }
            var listed = new HashSet<GameObject>();
            if (tutorial?.Object != null) listed.Add(tutorial.Object);
            var points = GetPointsOfInterestEvent.GetFor(player);
            if (points != null)
                foreach (var point in points)
                {
                    var obj = point.Object;
                    var cell = point.Location == null ? obj?.CurrentCell : zone.GetCell(point.Location);
                    if (cell?.ParentZone != zone || !Seen(cell, obj, obj?.IsCreature == true)) continue;
                    if (obj == player || (obj != null && (obj.CurrentCell?.ParentZone != zone || !listed.Add(obj)))) continue;
                    result.Add(new Destination { Name = Join(Clean(point.DisplayName), Clean(point.Explanation)),
                        Kind = obj == null ? Kind.Point : Classify(obj) ?? Kind.Point,
                        Goal = cell, ObjectCell = obj?.CurrentCell, Object = obj, Player = player,
                        Radius = Math.Max(obj?.IsCreature == true ? 1 : 0, point.GetAppropriateRadius(player)) });
                }
            for (int y = 0; y < zone.Height; y++)
            for (int x = 0; x < zone.Width; x++)
            {
                var cell = zone.GetCell(x, y);
                if (cell == null || !cell.IsExplored()) continue;
                foreach (var obj in cell.Objects)
                {
                    if (obj == player || listed.Contains(obj) || obj.Render == null) continue;
                    var kind = Classify(obj);
                    if (kind == null || !Seen(cell, obj, kind == Kind.Creature || kind == Kind.Item)) continue;
                    result.Add(new Destination { Name = Name(obj, player), Kind = kind.Value, Player = player, Object = obj,
                        Goal = cell, ObjectCell = cell, Radius = kind == Kind.Item || (kind == Kind.Exit && !obj.HasPart("Door")) ? 0 : 1 });
                }
            }
            result.Sort((a, b) =>
            {
                int order = a.Distance(from).CompareTo(b.Distance(from));
                return order != 0 ? order : string.CompareOrdinal(a.Name, b.Name);
            });
            if (tutorial != null) result.Insert(0, tutorial);
            return result;
        }

        internal static Kind? Classify(GameObject obj)
        {
            if (obj.IsCreature) return Kind.Creature;
            if (obj.HasPart("StairsUp") || obj.HasPart("StairsDown") || obj.HasPart("Door")) return Kind.Exit;
            if (obj.HasPart("Container")) return Kind.Point;
            if (obj.Physics?.Takeable == true) return Kind.Item;
            return null;
        }

        // Moving things count only while in view; fixtures stay listed once their square has been seen.
        internal static bool Seen(Cell cell, GameObject obj, bool needsSight)
        {
            if (cell.IsVisible() && cell.IsLit()) return obj == null || obj.IsVisible();
            if (needsSight || !cell.IsExplored()) return false;
            return obj == null || (obj.Render?.Visible == true && obj.GetPart<XRL.World.Parts.Hidden>()?.Found != false);
        }

        private static string Name(GameObject obj, GameObject player)
        {
            string name = obj.DisplayNameOnlyStripped;
            return obj.IsCreature && obj.IsHostileTowards(player) ? name + ", hostile" : name;
        }

        private static List<Destination> WorldPlaces(Cell from, GameObject player)
        {
            var result = new List<Destination>();
            foreach (var place in WorldMapSpeech.Places(from.ParentZone, from))
            {
                var goal = from.ParentZone.GetCell(place.X, place.Y);
                if (goal == null) continue;
                result.Add(new Destination { Name = place.Name, Kind = Kind.Place, Goal = goal, Player = player,
                    Hint = WorldMapSpeech.ArrivalHint(place.Note) });
            }
            var marked = TutorialSpeech.MapDestination;
            if (marked != null && marked != from && marked.ParentZone == from.ParentZone)
            {
                var known = result.Find(place => place.Goal == marked);
                result.Remove(known);
                result.Insert(0, new Destination { Name = "Tutorial target" + (known == null ? "" : ", " + known.Name), Kind = Kind.Tutorial,
                    Goal = marked, Player = player, Hint = known?.Hint });
            }
            return result;
        }

        internal static bool Guiding(Cell from) => tracked?.Available(from) == true;

        internal static string Review(Cell from)
        {
            var target = tracked;
            return target != null && target.Available(from) ? target.Report(from) : null;
        }

        // While guiding, each manual step reads the remaining offset; the name was given when guidance started.
        internal static string OnTurn(Cell from, bool moved)
        {
            var target = tracked;
            if (target == null) return null;
            target.Refresh(from);
            if (!target.Available(from))
            {
                tracked = null;
                return target.Player == The.Player ? "Guidance ended. Destination no longer available." : null;
            }
            if (target.Distance(from) <= target.Radius)
            {
                tracked = null;
                return target.Arrival(from);
            }
            return moved && !Walking() ? target.Bearing(from) : null;
        }

        private static void Speak(string message) =>
            GameManager.Instance.uiQueue.queueTask(() => SpeechWish.Announce(message, true));
    }
}
