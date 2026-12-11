using System;
using System.IO;
using System.Text;
using DeskPet;

namespace DeskPet.Tests
{
    internal static class NightRoundsTests
    {
        private static void Check(bool success, string label)
        {
            if (!success) throw new Exception(label);
        }

        public static void Main()
        {
            for (int resident = 0; resident < 2; ++resident)
                for (int site = 0; site < 3; ++site)
                {
                    var game = new NightInvestigation(resident, site);
                    Check(!game.TryChoice(-1) && !game.TryChoice(2), "Unknown choices must be ignored.");
                    Check(!game.TryChoice(1-game.Clue.Answer) && game.Stage == 0, "Scent and sound clues allow gentle retries.");
                    Check(game.TryChoice(game.Clue.Answer) && game.Stage == 1, "First clue did not advance.");
                    if (site == 1)
                    {
                        for (int option = 0; option < 2; option++)
                        {
                            var letter = new NightInvestigation(resident, site);
                            letter.TryChoice(letter.Clue.Answer);
                            Check(letter.TryChoice(option) && letter.Complete && letter.Decision == option, "Both delivery choices must count.");
                        }
                    }
                    else Check(!game.TryChoice(1-game.Clue.Answer) && game.Stage == 1, "Second clue allowed an incorrect guess.");
                    Check(game.TryChoice(game.Clue.Answer < 0 ? 1 : game.Clue.Answer), "Final action did not work.");
                    Check(!game.TryChoice(0) && game.Stage == 2, "Completed an encounter twice.");
                    Check(game.Find.Entry.Length >= 50, "Missing field note.");
                }
            const string address = "the old oak";
            const string signal = "a clear bell note";
            string dispatched = NightFind.Postscript(1,0,true,true);
            Check(dispatched.Contains(address) && dispatched.Contains(signal), "Dispatch must preserve both residents' decisions.");
            Check(NightFind.Postscript(1,-1,true,false).Contains("Pip"), "First half should direct players to Pip.");
            Check(NightFind.Postscript(-1,0,false,true).Contains("Yuzu"), "Hare-first path must point players to Yuzu.");
            Check(NightFind.Postscript(-1,-1,false,false).Contains("addressed to the moon"), "The moon postcard must be discoverable.");
            for (int i = 0; i < 3; ++i)
            {
                using (var cue = NightRoundsForm.NightCall(i))
                using (var reader = new BinaryReader(cue))
                {
                    Check(Encoding.ASCII.GetString(reader.ReadBytes(4)) == "RIFF", "Sound cue lacks WAV header.");
                    Check(reader.ReadInt32()+8 == cue.Length && cue.Length < 100000, "Invalid cue size.");
                }
            }
            Console.WriteLine("Passed all six Night rounds encounters, both delivery paths per resident, joint dispatch, and three local sound cues.");
        }
    }
}
