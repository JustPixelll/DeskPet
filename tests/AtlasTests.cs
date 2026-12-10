using System;
using DeskPet;

namespace DeskPet.Tests
{
    internal static class AtlasTests
    {
        private static void Check(bool success, string label)
        {
            if (!success) throw new Exception(label);
        }

        public static void Main()
        {
            Check(StarChart.All.Length == 6, "Six album pages expected.");
            foreach (var chart in StarChart.All)
            {
                var game = new AtlasRound(chart, new Random(11));
                var keys = (int[])game.Keys.Clone();
                Array.Sort(keys);
                for (int i = 0; i < keys.Length; i++) Check(keys[i] == i, "Keys must map to different stars.");
                Check(!game.Pick(chart.Route[0]), "Input during the preview.");
                game.Advance(AtlasRound.Lead);
                Check(game.Visible == 1, "First star did not illuminate.");
                game.Advance(45000);
                Check(game.Phase == AtlasPhase.Tracing, "Trace phase did not start.");
                Check(!game.Pick(-1) && game.Traced == 0, "Incorrect input advanced the path.");
                foreach (int i in chart.Route)
                {
                    Check(i >= 0 && i < chart.Stars.Length, "Route leaves the star field.");
                    Check(game.Pick(i), "Correct star rejected.");
                }
                Check(game.Phase == AtlasPhase.Complete && !game.Pick(chart.Route[0]), "Completion fired twice.");
                game.Replay();
                Check(game.Phase == AtlasPhase.Watching && game.Visible == 0 && game.Traced == 0, "Replay did not reset.");
            }
            Console.WriteLine("All six atlas charts passed preview, tracing, completion and replay checks.");
        }
    }
}
