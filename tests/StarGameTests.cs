using System;

namespace DeskPet.Tests
{
    internal static class StarGameTests
    {
        private static int checkedCount;
        private static void Check(bool condition, string description)
        {
            if (!condition) throw new Exception(description);
            checkedCount++;
        }

        private static StarRound Fresh()
        {
            return new StarRound(new Random(425));
        }

        private static void Drop(StarRound round, StarKind kind, bool caught)
        {
            round.Items.Add(new FallingStar { Kind = kind, X = caught ? round.PlayerX : 49, Y = StarRound.CatchY - .2f, Speed = 120 });
            round.Advance(.005, round.PlayerX);
        }

        public static int Main()
        {
            var r = Fresh();
            Check(r.PlayerX == StarRound.Width / 2 && r.Score == 0 && !r.Finished, "fresh round");
            int hitEvents = 0;
            r.Catch += delegate { hitEvents++; };
            for (int i = 0; i < 3; i++) Drop(r, StarKind.Star, true);
            Check(r.Score == 30 && r.Streak == 3 && r.Multiplier == 1, "first catches");
            Drop(r, StarKind.Star, true);
            Check(r.Score == 50 && r.Multiplier == 2, "four-star multiplier");
            Drop(r, StarKind.Sunstar, true);
            Check(r.Score == 100 && r.Caught == 5, "sunstar scoring");
            for (int i = 0; i < 3; i++) Drop(r, StarKind.Star, true);
            Check(r.Score == 170 && r.Multiplier == 3 && hitEvents == 8, "eight-star multiplier");
            Drop(r, StarKind.Cloud, false);
            Check(r.Streak == 8 && hitEvents == 8, "dodging rain preserves streak");
            Drop(r, StarKind.Cloud, true);
            Check(r.Score == 160 && r.Caught == 8 && r.Streak == 0 && r.BestStreak == 8, "cloud penalty");
            Drop(r, StarKind.Star, true);
            Drop(r, StarKind.Sunstar, false);
            Check(r.Score == 170 && r.Streak == 0 && hitEvents == 10, "missed star breaks streak once");
            r.Reset();
            Drop(r, StarKind.Cloud, true);
            Check(r.Score == 0 && r.BestStreak == 0, "fresh score cannot be negative");
            float start = r.PlayerX;
            r.Advance(.05, 0);
            Check(r.PlayerX < start && start - r.PlayerX < 27, "bounded movement speed");
            r.Advance(1, -99999);
            Check(r.PlayerX == 44, "left clamp");
            r.Advance(2, 99999);
            Check(r.PlayerX == StarRound.Width - 44, "right clamp");
            r.Advance(44, 310);
            Check(r.Finished && r.Elapsed == StarRound.Duration, "exact round deadline");
            int previous = r.Score;
            float previousX = r.PlayerX;
            r.Advance(10, 0);
            Check(r.Score == previous && r.PlayerX == previousX && r.Elapsed == StarRound.Duration, "finished rounds immutable");
            r.Reset();
            Check(!r.Finished && r.Items.Count == 0 && r.Elapsed == 0 && r.Score == 0 && r.Caught == 0, "replay reset");

            // Check a generated, playable full round with realistic tick intervals.
            var generated = Fresh();
            for (int frame = 0; frame < 2500 && !generated.Finished; ++frame)
            {
                float target = generated.PlayerX;
                float nearest = -1;
                foreach (FallingStar item in generated.Items)
                {
                    if (item.Kind != StarKind.Cloud && item.Y < StarRound.CatchY && item.Y > nearest)
                    {
                        nearest = item.Y;
                        target = item.X;
                    }
                }
                generated.Advance(1.0 / 60, target);
            }
            Check(generated.Finished && generated.Caught >= 20 && generated.Score >= 200, "full simulated playthrough");
            Console.WriteLine("Starcatch: " + checkedCount + " checks passed.");
            return 0;
        }
    }
}
