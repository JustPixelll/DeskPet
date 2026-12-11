using System;
using System.IO;

namespace DeskPet.Tests
{
    internal static class CompanionTests
    {
        private static int checks;
        private static void Equal<T>(T actual, T expected, string message)
        {
            checks++;
            if (!object.Equals(actual, expected))
                throw new InvalidOperationException(message + " (expected " + expected + ", got " + actual + ")");
        }

        private static void AnimalsAndFinds(string directory)
        {
            string file = Path.Combine(directory, "pre-animal.dat");
            // Captured v1-shaped save: the compatibility check never calls the new serializer to set it up.
            const string legacy = "DeskPet Journal 1\n"
                + "best=NzM=\n"
                + "bond=MTg=\n"
                + "note=c2t5IHRlYQ==\n"
                + "player=TmlraQ==\n"
                + "roam=MA==\n"
                + "sleep=MQ==\n"
                + "story=MQ==\n"
                + "sha256=3FmoyUZ99kZLcDsOC/u8GC1wSPIB5cS5LDwCYTm06I0=\n";
            File.WriteAllText(file, legacy);
            var utc = new DateTime(2026, 12, 9, 20, 0, 0, DateTimeKind.Utc);
            Func<DateTime> clock = delegate { return utc; };
            var p = new Companion(file, clock);
            Equal(p.PetId, "fox", "legacy resident");
            Equal(p.Name, "Yuzu", "legacy name");
            Equal(p.Bond, 18, "legacy friendship");
            Equal(p.Sleeping && !p.Roaming, true, "legacy sleep and roaming");
            Equal(p.PlayerName, "Niki", "legacy shared player name");
            Equal(p.LastMemory, "sky tea", "legacy shared note");
            Equal(p.BestScore, 73, "legacy shared score");
            string sequence = "", pose = "";
            p.Changed += delegate { sequence += "C"; };
            p.React += delegate(string a, string b) { pose = a; sequence += "R"; };
            p.SwitchPet("any-debris");
            p.SwitchPet("fox");
            Equal(sequence, "", "invalid selection and reselect are quiet");
            p.SwitchPet("hare");
            Equal(sequence, "CR", "new sprite is selected before its greeting");
            Equal(pose, "idle", "awake hare entrance");
            Equal(p.Name, "Pip", "hare identity");
            Equal(p.Bond, 0, "new pet has a new friendship");
            Equal(p.Mood, "Listening", "new hare mood");
            Equal(p.Sleeping, false, "fox nap independent");
            Equal(p.LastMemory, "sky tea", "desk note shared");
            Equal(p.Talk("Tell me a story").Contains("floorboards"), true, "hare owns a distinct first story page");
            Equal(p.Talk("Who are you?").Contains("Pip"), true, "active animal gives its own name");
            p.Act("tea");
            Equal(p.Mood, "Cozy", "hare's own recent mood");
            int hareBefore = p.Bond;
            p.SwitchPet("fox");
            Equal(p.Sleeping, true, "return to resting animal preserves its sleep");
            Equal(pose, "sleep", "sleeping entrance stays quiet");
            Equal(p.Bond, 18, "changing to hare preserves fox friendship");
            Equal(p.Talk("go on").Contains("luggage tag"), true, "old fox story resumes on its own page");
            p.Act("tea");
            Equal(p.Bond, 20, "care cooldowns independent for both animals");
            p.StartFocus(5);
            p.SwitchPet("hare");
            Equal(p.FocusActive, true, "shared timer follows the desk");
            Equal(pose, "read", "focus switch greets quietly");
            Equal(p.Talk("go on").Contains("moth"), true, "hare resumes own story");
            utc = utc.AddMinutes(6);
            p.Tick();
            Equal(p.FocusSessions, 1, "shared timer counted once");
            Equal(p.Bond, hareBefore, "switching late cannot duplicate timer credit");
            Equal(p.RecordFind(-1, 0) || p.RecordFind(1, 5), false, "invalid field find ignored");
            Equal(p.FindMask(5), 0, "invalid pet index is harmless");
            Equal(p.PostcardChoice(1), -1, "unopened postcard");
            Equal(p.RecordFind(1, 1, 7), false, "invalid postcard answer rejected");
            Equal(p.RecordFind(1, 1, 0), true, "new moon postcard stamped");
            Equal(p.RecordFind(1, 1, 1), false, "repeat cannot overwrite first delivery choice");
            Equal(p.RecordFind(1, 2), true, "second hare find");
            Equal(p.FindMask(1), 6, "hare field notes");
            Equal(p.FindMask(0), 0, "separate notebooks");
            Equal(p.Bond, hareBefore + 4, "only new discoveries earn bond");
            p = new Companion(file, clock);
            Equal(p.PetId, "hare", "active resident persisted");
            Equal(p.PostcardChoice(1), 0, "first postcard choice survived restart");
            Equal(p.FindMask(1), 6, "finds survived restart");
            p.RecordFind(0, 1, 1);
            p.SwitchPet("fox");
            Equal(p.Bond, 25, "focus belongs to starter and finding belongs to finder");
            Equal(p.PostcardChoice(0), 1, "animals can send their postcard differently");
            Equal(p.FindMask(0), 2, "fox has its own moon postcard");
            string mail = p.Talk("Tell me about the moon postcard.");
            Equal(mail.Contains("old oak") && mail.Contains("bell note"), true, "mail conversation remembers both choices");
        }

        public static int Main()
        {
            string dir = Path.Combine(Path.GetTempPath(), "deskpet-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try {
                string file = Path.Combine(dir, "journal.dat");
                DateTime now = new DateTime(2026, 9, 3, 10, 0, 0, DateTimeKind.Utc);
                Func<DateTime> clock = delegate { return now; };
                var p = new Companion(file, clock);
                Equal(p.Name, "Yuzu", "name");
                Equal(p.BondProgress, 0, "new friendship");
                Equal(p.SizeIndex, 1, "initial size");
                Equal(p.FocusLengthSeconds, 0, "inactive timer has no length");
                string pose = "", line = "";
                int reactions = 0;
                p.React += delegate(string a, string b) { pose = a; line = b; reactions++; };
                p.Act("pet");
                Equal(pose, "cheer", "head pat has a pose");
                Equal(p.Bond, 1, "first pet adds friendship");
                string firstPat = line;
                p.Act("pet");
                Equal(p.Bond, 1, "rapid clicks do not farm points");
                Equal(line != firstPat, true, "immediate repeats get a different line");
                now = now.AddMinutes(1);
                p.Act("pet");
                Equal(p.Bond, 2, "later interaction earns friendship");
                p.Act("nap");
                Equal(p.Mood, "Dreaming", "nap mood");
                p.Sleeping = false;
                Equal(p.Sleeping, false, "wake action");
                p.Act("tea");
                Equal(p.Mood, "Cozy", "tea mood");
                now = now.AddMinutes(9);
                Equal(p.Mood, "Curious", "mood settles");

                p.Talk("Call me Niki");
                Equal(p.Talk("what's my name?").Contains("Niki"), true, "recalls your name");
                p.Talk("Remember that crème brûlée goes with tea.");
                Equal(p.Talk("what do you remember?").Contains("crème brûlée"), true, "remembers UTF-8 note");
                Equal(p.Talk("a thesis").Contains("sunny spot"), false, "greeting match respects word boundaries");
                Equal(p.Talk("Tell me a story").Contains("train stop"), true, "starts story");
                p.DesktopX = -160;
                p.DesktopY = 250;
                p.Welcomed = true;
                p.SizeIndex = 99;
                p.Roaming = false;
                p.Save();
                p = new Companion(file, clock);
                Equal(p.Talk("go on").Contains("luggage tag"), true, "story continues across restart");
                Equal(p.PlayerName, "Niki", "name persisted");
                Equal(p.LastMemory.Contains("crème brûlée"), true, "note persisted");
                Equal(p.DesktopX, (int?)-160, "left-side monitor coordinates persist");
                Equal(p.DesktopY, (int?)250, "y persisted");
                Equal(p.Welcomed && !p.Roaming, true, "preferences persisted");
                Equal(p.SizeIndex, 2, "size bounded");
                p.Talk("forget my note");
                Equal(new Companion(file, clock).LastMemory, "", "forgotten note stays forgotten");
                File.WriteAllText(file, "invalid");
                p = new Companion(file, clock);
                Equal(p.LastMemory, "", "backup also respects explicit forgetting");
                p.Save();
                int bond = p.Bond;
                p.StartFocus(5);
                Equal(p.FocusStatus, "05:00", "initial duration");
                now = now.AddSeconds(1.3);
                Equal(p.FocusStatus, "04:59", "clock uses wall time");
                p.StartFocus(80);
                Equal(p.FocusLengthSeconds, 300, "active timer stays intact");
                now = now.AddMinutes(40);
                p = new Companion(file, clock);
                int celebrations = 0;
                p.React += delegate(string a, string b) { celebrations++; };
                p.Tick(); p.Tick();
                Equal(p.FocusActive, false, "overdue timer settles on first tick");
                Equal(p.FocusSessions, 1, "one session awarded");
                Equal(p.FocusMinutes, 5, "earns planned minutes, not elapsed downtime");
                Equal(p.Bond, bond + 3, "focus friendship awarded once");
                Equal(celebrations, 1, "one completion notification");
                p = new Companion(file, clock);
                p.Tick();
                Equal(p.FocusSessions, 1, "relaunch retains completion");
                p.StartFocus(-5);
                Equal(p.FocusStatus, "01:00", "minimum allowed focus duration");
                p.CancelFocus();
                Equal(p.FocusSessions, 1, "cancelling gives no extra session");
                p.FinishGame(12); p.FinishGame(4);
                Equal(p.GamesPlayed, 2, "end-game totals");
                Equal(p.BestScore, 12, "second score does not overwrite personal best");
                int beforeChart = p.Bond;
                p.ChartSolved(-1); p.ChartSolved(6);
                Equal(p.ChartMask, 0, "invalid charts ignored");
                p.ChartSolved(3);
                Equal(p.ChartMask, 8, "one stamp bit");
                int replayReactions = 0;
                p.React += delegate(string a, string b) { replayReactions++; };
                p.ChartSolved(3); p.ChartSolved(3);
                Equal(p.Bond, beforeChart + 2, "repeat charts grant no extra points");
                Equal(replayReactions, 1, "rapid repeat celebrations coalesce");
                for (int i = 0; i < 6; i++) p.ChartSolved(i);
                Equal(new Companion(file, clock).ChartMask, 63, "full atlas persists");
                Equal(p.Bond, beforeChart + 12, "one reward per unique chart");
                int previousProgress = p.Bond;
                for (int i = 0; i < 60; ++i) { now = now.AddMinutes(1); p.Act("snack"); }
                Equal(p.Bond, previousProgress + 60, "ongoing friendship");
                Equal(p.BondProgress, 100, "highest tier progress capped");
                Equal(p.MemoryPage.Contains("spare key"), true, "keepsake unlocked");
                Equal(File.Exists(file + ".bak"), true, "backup established");
                File.WriteAllText(file, "truncated");
                p = new Companion(file, clock);
                Equal(p.PlayerName, "Niki", "damaged primary restores previous snapshot");
                p.Save();
                Equal(new Companion(file, clock).BestScore, 12, "recovered journal can be saved");
                File.WriteAllText(file + ".bak", "corrupt");
                File.WriteAllText(file, "");
                Equal(new Companion(file, clock).Bond, 0, "two corrupted snapshots safely reset");
                // A regular file occupying the intended directory simulates failed persistent storage.
                var offline = new Companion(Path.Combine(file, "blocked.dat"), clock);
                offline.Act("pet");
                Equal(offline.SaveAvailable, false, "write failure reported");
                Equal(offline.Bond, 1, "companion still usable in memory");
                AnimalsAndFinds(dir);
                Console.WriteLine("Passed " + checks + " companion model checks.");
                return 0;
            } catch (Exception ex) {
                Console.Error.WriteLine(ex);
                return 1;
            } finally { Directory.Delete(dir, true); }
        }
    }
}
