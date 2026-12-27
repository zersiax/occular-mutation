using System;
using System.Collections.Generic;
using XRL.World;
using XRL.World.Parts;
using static OccularMutation.SpokenText;
using Rank = OccularMutation.SurroundingsText.Rank;
using Sight = OccularMutation.SurroundingsText.Sight;

namespace OccularMutation
{
    // Finds what is around the player and ranks it. Only what the player can see counts, and fixtures seen before.
    internal static class ThingSpeech
    {
        // The game's pathfinding gives a square this weight or more when it goes out of its way to avoid the gas there.
        private const int AvoidedGas = 10;

        // The part of the ranking that depends only on the kind of object.
        private static readonly Dictionary<string, Rank?> kinds = new Dictionary<string, Rank?>();

        internal static List<Sight> Sights(Cell from, GameObject player, SurroundingsText.Detail detail, int towardsX, int towardsY, bool allWater = false)
        {
            var sights = new List<Sight>();
            var zone = from.ParentZone;
            for (int y = 0; y < zone.Height; y++)
            for (int x = 0; x < zone.Width; x++)
            {
                var cell = zone.GetCell(x, y);
                if (cell == null || cell == from || !cell.IsExplored()) continue;
                // Deep water matters while walking towards it, or when the player asks.
                bool ahead = allWater || (x - from.X) * towardsX + (y - from.Y) * towardsY > 0;
                foreach (var obj in cell.Objects)
                {
                    if (obj == player || obj.Render == null || !obj.Render.Visible || obj.IsCreature) continue;
                    var sight = Danger(cell, obj, player, ahead);
                    bool needsSight = sight != null || obj.Physics?.Takeable == true;
                    if (sight == null)
                    {
                        var rank = RankOf(obj);
                        if (rank == null) continue;
                        // Naming an object takes the game a while, so leave out what is too far off. Plants are named
                        // further away, because a group is measured as a whole.
                        int range = SurroundingsText.Range(rank.Value, detail);
                        if (range == 0 || (rank != Rank.Background && Math.Max(Math.Abs(x - from.X), Math.Abs(y - from.Y)) > range)) continue;
                        sight = new Sight { Rank = rank.Value, Key = obj, Name = needsSight ? obj.DisplayNameOnlyStripped : LightSpeech.Named(obj) };
                    }
                    if (string.IsNullOrWhiteSpace(sight.Name) || !NearbyNavigation.Seen(cell, obj, needsSight)) continue;
                    sight.X = x - from.X;
                    sight.Y = y - from.Y;
                    sights.Add(sight);
                }
            }
            return sights;
        }

        // Fire and gas spread from square to square, so they are remembered by name rather than as single objects.
        private static Sight Danger(Cell cell, GameObject obj, GameObject player, bool ahead)
        {
            string name = null;
            object key = obj;
            if (obj.IsAflame())
            {
                name = "fire, " + LightSpeech.Named(obj);
                key = "fire";
            }
            else if (obj.HasPart<Gas>())
            {
                if (cell.GetNavigationWeightFor(player, IgnoreCreatures: true) >= AvoidedGas) key = name = LightSpeech.Named(obj);
            }
            else if (!player.IsFlying)
            {
                if (obj.IsOpenLiquidVolume() && !cell.HasBridge())
                {
                    if (obj.IsDangerousOpenLiquidVolume()) name = Clean(obj.LiquidVolume.GetLiquidName());
                    else if (ahead && obj.IsSwimmingDepthLiquid()) name = "deep water, " + Clean(obj.LiquidVolume.GetLiquidName());
                }
                else if (obj.GetPart<StairsDown>()?.PullDown == true) name = LightSpeech.Named(obj);
            }
            return name == null ? null : new Sight { Rank = Rank.Danger, Name = name, Key = key };
        }

        private static Rank? RankOf(GameObject obj)
        {
            switch (NearbyNavigation.Classify(obj))
            {
                case NearbyNavigation.Kind.Exit: return obj.GetPart<StairsDown>()?.PullDown == true ? (Rank?)null : Rank.Exit;
                case NearbyNavigation.Kind.Item: return Rank.Goods;
            }
            if (obj.GetPart<Harvestable>()?.Ripe == true) return Rank.Furnishing;
            if (!kinds.TryGetValue(obj.Blueprint, out var rank)) kinds[obj.Blueprint] = rank = Kind(obj);
            return rank;
        }

        internal static bool IsPlant(GameObjectBlueprint blueprint) => blueprint.DescendsFrom("Plant") || blueprint.DescendsFrom("Fungus");

        private static Rank? Kind(GameObject obj)
        {
            var blueprint = obj.GetBlueprint();
            if (IsPlant(blueprint)) return Rank.Background;
            if (obj.IsWall() || blueprint.DescendsFrom("Walkway")) return null;
            if (blueprint.DescendsFrom("Sign") || obj.HasPart<Shrine>() || obj.HasPart<Campfire>() || obj.HasPart<SmartuseLooks>()) return Rank.Landmark;
            if (obj.HasPart<Container>()) return Rank.Goods;
            return blueprint.DescendsFrom("Furniture") || blueprint.DescendsFrom("Statue") ? Rank.Furnishing : (Rank?)null;
        }
    }
}
