using System;
using System.Drawing;

namespace DeskPet.Tests
{
    internal static class FireflyTagTests
    {
        private static void Check(bool success, string label)
        {
            if (!success) throw new Exception(label);
        }

        public static void Main()
        {
            const int size = 160;
            var meadow = new Rectangle(-1100, 40, 1000, 650);
            var home = new Point(-720, 340);
            var first = new Point(-600, 400);
            foreach (bool hare in new[] { false, true })
            {
                var session = new FireflyRound(meadow, home, first, size, hare, 0);
                int now = 0;
                for (; now < 1900; now += 40) session.Step(first, now, 40);
                Check(session.Tags == 0 && session.Position == home, "Starting without leading the firefly awarded a tag.");
                for (int i = 0; i < 3; i++)
                {
                    var dest = i % 2 == 0 ? new Point(-870, 240) : new Point(-330, 490);
                    int arrived = now;
                    for (; now < arrived + 5500 && session.Tags == i; now += 40)
                    {
                        session.Step(dest, now, 40);
                        Check(meadow.Contains(new Rectangle(session.Position, new Size(size,size))), "Pet escaped its work area.");
                        Check(meadow.Contains(session.Light), "Firefly escaped its work area.");
                    }
                    Check(session.Tags == i+1, "Could not tag a resting firefly.");
                    if (i < 2)
                    {
                        for (int tick = 0; tick < 25; tick++, now += 40) session.Step(dest, now, 40);
                        Check(session.Tags == i+1, "Stationary pointer farmed another tag.");
                    }
                }
                Check(session.Done && session.Home == home, "Third tag did not finish the round at its original home.");
            }

            var clock = new FireflyRound(meadow, home, first, size, false, 400);
            clock.Step(first, FireflyRound.Limit + 400, 40);
            Check(clock.Done && clock.Tags == 0, "Time limit failed.");
            var boundary = new FireflyRound(meadow, home, first, size, false, 0);
            boundary.Step(new Point(130,100), 200, 80);
            Check(boundary.Done && boundary.Position == home, "Switched monitor during play.");
            var fox = new FireflyRound(meadow, home, first, size, false, 0);
            var rabbit = new FireflyRound(meadow, home, first, size, true, 0);
            var target = new Point(-450, 160);
            fox.Step(target, 100, 100);
            rabbit.Step(target, 100, 100);
            Check(rabbit.Position != fox.Position, "Hare and fox gait must differ.");
            Console.WriteLine("Firefly tag: both gaits, leading and settling, repeat prevention, home, bounds and deadline passed.");
        }
    }
}
