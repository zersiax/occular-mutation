using System;
using System.Collections.Generic;
using ConsoleLib.Console;
using UnityEngine;
using XRL;
using XRL.Core;
using XRL.UI;
using XRL.World;
using GameObject = XRL.World.GameObject;

namespace OccularMutation
{
    // Describes the world as the player moves through it, by saying what changed since the last step.
    // TurnSpeech runs before Qud works out light and sight for the turn, so it only marks a reading as due.
    // The reading itself happens right after the next redraw, when both are current.
    [HasModSensitiveStaticCache]
    internal static class SurroundingsSpeech
    {
        private static bool registered, due;
        private static Zone lastZone;
        private static GameObject lastPlayer;
        private static readonly SurroundingsText.Memory memory = new SurroundingsText.Memory();

        [ModSensitiveCacheInit]
        public static void Register()
        {
            // Qud offers no way to remove this callback, so add it once.
            if (!registered) XRLCore.RegisterAfterRenderCallback(AfterRender);
            registered = true;
            Reset();
        }

        private static void Reset()
        {
            due = false;
            lastZone = null;
            lastPlayer = null;
            memory.Clear();
            LightSpeech.Reset();
        }

        internal static void Due() => due = true;

        private static void AfterRender(XRLCore core, ScreenBuffer buffer)
        {
            if (!due || GameManager.Instance?.CurrentGameView != Options.StageViewID) return;
            var player = The.Player;
            var cell = player?.CurrentCell;
            if (cell?.ParentZone == null || cell.ParentZone != The.ActiveZone) return;
            due = false;
            // An error here would stop the game from drawing.
            try
            {
                Read(player, cell);
            }
            catch (Exception error)
            {
                Debug.LogError("[OccularMutation] Surroundings: " + error);
            }
        }

        private static void Read(GameObject player, Cell cell)
        {
            var zone = cell.ParentZone;
            if (player != lastPlayer) Reset();
            if (zone != lastZone) memory.Clear();
            lastPlayer = player;
            lastZone = zone;
            long turn = Calendar.TotalTimeTicks;
            var lines = new List<string>();
            // The world map is always drawn in full, so coming down from it starts afresh.
            if (zone.IsWorldMap() || !Options.GetOptionBool(LightSpeech.LightOption)) LightSpeech.Reset();
            else LightSpeech.Changes(cell, player, memory, turn, lines);
            Say(SurroundingsText.Sentences(lines), player);
        }

        private static void Say(string text, GameObject player)
        {
            if (text == null) return;
            var manager = GameManager.Instance;
            manager?.uiQueue?.queueTask(() =>
            {
                if (manager.CurrentGameView == Options.StageViewID && player == The.Player) SpeechWish.Announce(text, false);
            });
        }
    }
}
