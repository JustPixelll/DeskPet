using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace DeskPet
{
    // All changes are made on the UI thread. The desktop and journal share one instance.
    public sealed class Companion
    {
        private readonly string path;
        private readonly Func<DateTime> clock;
        private readonly Dictionary<string, string> data;
        private bool keepExistingBackup;
        private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;
        private const string Signature = "DeskPet Journal 1";
        private static readonly int[] Thresholds = { 0, 8, 24, 55 };
        private static readonly string[] Titles = { "New neighbors", "Tea buddies", "Kindred spirits", "Chosen family" };
        private static readonly string[] Pages = {
            "A ticket stub is tucked inside the cover. Where it says destination, Yuzu has drawn a tiny desk.",
            "A tea ring circles the first good page. Yuzu has turned it into a little moon and drawn two chairs underneath.",
            "Pressed between the pages is a paper star. One corner is a little crooked. Yuzu says that is how you tell it is yours.",
            "The back cover has a pocket now. Inside is a spare key with a note in Yuzu's handwriting: for whenever you come back."
        };
        public event Action Changed;
        public event Action<string, string> React;
        public bool SaveAvailable { get; private set; }

        public Companion() : this(DefaultJournalPath(), delegate { return DateTime.UtcNow; }) { }

        private static string DefaultJournalPath()
        {
            string root = Environment.GetEnvironmentVariable("DESKPET_DATA_DIR");
            if (string.IsNullOrWhiteSpace(root)) root = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DeskPet");
            return Path.Combine(root, "journal.dat");
        }

        internal Companion(string savePath, Func<DateTime> utcNow)
        {
            path = savePath;
            clock = utcNow;
            var primary = LoadSnapshot(path);
            var backup = primary == null ? LoadSnapshot(path + ".bak") : null;
            keepExistingBackup = backup != null;
            data = primary ?? backup ?? new Dictionary<string, string>(StringComparer.Ordinal);
            SaveAvailable = true;
        }

        public string Name { get { return "Yuzu"; } }
        public string PlayerName { get { return Value("player", ""); } }
        public string LastMemory { get { return Value("note", ""); } }
        public int Bond { get { return Number("bond"); } }
        public int BestScore { get { return Number("best"); } }
        public int GamesPlayed { get { return Number("games"); } }
        public int ChartMask { get { return Number("charts") & 63; } }
        public int FocusSessions { get { return Number("sessions"); } }
        public int FocusMinutes { get { return Number("minutes"); } }
        private int Tier
        {
            get {
                for (int i = Thresholds.Length - 1; i > 0; --i) if (Bond >= Thresholds[i]) return i;
                return 0;
            }
        }
        public string BondTitle { get { return Titles[Tier]; } }
        public string MemoryPage { get { return Pages[Tier]; } }
        public int BondProgress {
            get {
                int i = Tier;
                return i == Thresholds.Length - 1 ? 100 : (Bond - Thresholds[i]) * 100 / (Thresholds[i + 1] - Thresholds[i]);
            }
        }
        public bool Roaming {
            get { return Value("roam", "1") != "0"; }
            set { SetPreference("roam", value ? "1" : "0"); }
        }
        public int SizeIndex {
            get { return Math.Min(2, Number("size", 1)); }
            set { SetPreference("size", Math.Max(0, Math.Min(2, value)).ToString(Culture)); }
        }
        public bool Sleeping {
            get { return Value("sleep", "0") == "1"; }
            set { if (value != Sleeping) Act(value ? "nap" : "wake"); }
        }
        // Position values are committed together on the next Save call.
        public int? DesktopX { get { return Coordinate("x"); } set { StoreCoordinate("x", value); } }
        public int? DesktopY { get { return Coordinate("y"); } set { StoreCoordinate("y", value); } }
        public bool Welcomed { get { return Value("welcomed", "0") == "1"; } set { data["welcomed"] = value ? "1" : "0"; } }
        public bool FocusActive { get { return Deadline > 0; } }
        private long Deadline { get { return Ticks("focusEnd"); } }
        public int FocusLengthSeconds { get { return FocusActive ? Math.Max(1, Math.Min(120, Number("focusLength", 1))) * 60 : 0; } }
        public int FocusRemainingSeconds {
            get {
                if (!FocusActive) return 0;
                long remaining = (Deadline - clock().Ticks + TimeSpan.TicksPerSecond - 1) / TimeSpan.TicksPerSecond;
                return (int)Math.Max(0, Math.Min(FocusLengthSeconds, remaining));
            }
        }
        public string FocusStatus {
            get {
                if (!FocusActive) return "Ready";
                int seconds = FocusRemainingSeconds;
                return (seconds / 60).ToString("00", Culture) + ":" + (seconds % 60).ToString("00", Culture);
            }
        }
        public string Mood {
            get {
                if (Sleeping) return "Dreaming";
                if (FocusActive) return "Focusing";
                if (clock().Ticks < Ticks("moodEnd")) return Value("mood", "Curious");
                return "Curious";
            }
        }

        public void Act(string action)
        {
            string key = (action ?? "").Trim().ToLowerInvariant();
            string pose, line, mood;
            switch (key)
            {
                case "pet":
                    pose = "cheer"; mood = "Delighted";
                    line = Pick("pet", "Hehe. My hair's going to stick up on that side.", "Okay, one more. Then I'll be very dignified.", "Oh! You found a very good head-pat spot.");
                    break;
                case "snack":
                    pose = "snack"; mood = "Content";
                    line = Pick("snack", "Half for me, half for you. I measured with my eyes.", "Crumbs! Quick, look scholarly while I find a napkin.", "Tiny snack break. Big improvement.");
                    break;
                case "tea":
                    pose = "tea"; mood = "Cozy";
                    line = Pick("tea", "I warmed your cup first. My grandma swears by it.", "Two cups. The chipped one is mine; it pours better.", "This one smells like the peel of a little orange.");
                    break;
                case "read":
                    pose = "read"; mood = "Absorbed";
                    line = Pick("read", "Scoot over. This chapter deserves two readers.", "Wait. That tiny drawing in the margin was a clue!", "I'll hold the page. You do the dramatic voice.");
                    break;
                case "nap":
                    if (Sleeping) return;
                    data["sleep"] = "1"; pose = "sleep"; mood = "Cozy";
                    line = Pick("nap", "Just five more little minutes…", "Save my place. I was right at the good bit.", "This corner is exactly blanket-shaped.");
                    break;
                case "wake":
                    if (!Sleeping) return;
                    pose = "wave"; mood = "Rested";
                    line = Pick("wake", "Oh! I dreamed we lived in a teacup.", "Morning! Or whatever time the blanket says it is.", "I'm up. Give my hair a minute.");
                    break;
                case "greet":
                    pose = "wave"; mood = "Glad";
                    line = Greeting();
                    break;
                default: return;
            }
            if (key != "nap") data["sleep"] = "0";
            if (key != "nap" && key != "wake" && key != "greet") EarnFriendship(key, 1);
            RememberMood(mood);
            CommitReaction(pose, line);
        }

        public void StartFocus(int minutes)
        {
            Tick();
            if (FocusActive) return;
            minutes = Math.Max(1, Math.Min(120, minutes));
            Put("focusLength", minutes);
            Put("focusEnd", clock().AddMinutes(minutes).Ticks);
            data["sleep"] = "0";
            CommitReaction("read", "I'll keep the time. Pick one small place to start.");
        }

        public void CancelFocus()
        {
            Tick();
            if (!FocusActive) return;
            data.Remove("focusEnd");
            data.Remove("focusLength");
            CommitReaction("wave", "Bookmark in. We can come back whenever you like.");
        }

        public void Tick()
        {
            long end = Deadline;
            if (end == 0 || clock().Ticks < end) return;
            int minutes = Math.Max(1, Math.Min(120, Number("focusLength", 1)));
            data.Remove("focusEnd");
            data.Remove("focusLength");
            Add("minutes", minutes);
            Add("sessions", 1);
            Add("bond", 3);
            RememberMood("Proud");
            CommitReaction(Sleeping ? "sleep" : "cheer", "Time! " + minutes + (minutes == 1 ? " minute" : " minutes") + " together. Stretch with me?");
        }

        public void ChartSolved(int chartId)
        {
            if (chartId < 0 || chartId >= 6) return;
            int bit = 1 << chartId;
            bool newStamp = (ChartMask & bit) == 0;
            if (newStamp) {
                Put("charts", ChartMask | bit);
                Add("bond", 2);
            } else {
                long previous = Ticks("chartReplay"), now = clock().Ticks;
                if (previous != 0 && now >= previous && now - previous < 5 * TimeSpan.TicksPerSecond) return;
                Put("chartReplay", now);
            }
            data["sleep"] = "0";
            RememberMood("Starstruck");
            string message = newStamp ? (ChartMask == 63 ? "All six! Look, we made a whole little sky." :
                "Another star for our atlas. Hold still while I stamp the page!") :
                "There it is again! We know that patch of sky by heart.";
            CommitReaction("cheer", message);
        }

        public void FinishGame(int score)
        {
            score = Math.Max(0, score);
            bool best = score > BestScore;
            if (best) Put("best", score);
            Add("games", 1);
            EarnFriendship("game", 2);
            data["sleep"] = "0";
            RememberMood("Playful");
            string line = best ? "A new best! I'm writing " + score + " in our star chart." :
                Pick("game", "I liked that round. My favorite was the wobbly star.", "Next time, let's name them as we catch them.", "Phew! These stars have places to be.");
            CommitReaction("cheer", line);
        }

        public string Talk(string input)
        {
            string raw = Clean(input, 300);
            if (raw.Length == 0) return "";
            string q = raw.ToLowerInvariant().Replace('’', '\'');
            string pose = "wave";
            string reply;
            bool erased = false;
            Match name = Regex.Match(raw, @"^(?:please\s+)?(?:call me|my name is)\s+(.+)$", RegexOptions.IgnoreCase);
            Match note = Regex.Match(raw, @"^(?:please\s+)?remember(?:\s+that)?\s+(.+)$", RegexOptions.IgnoreCase);
            bool continueStory = Flags(q, @"go on|keep going|then what|what happened next|tell me more|continue|next chapter");
            bool story = Flags(q, @"story|stories|fairy tale");
            if (Flags(q, @"forget my name|clear my name")) {
                erased = data.Remove("player");
                reply = "All right. You can tell me what to call you anytime.";
            } else if (Flags(q, @"forget my note|forget that|clear my note|forget my memory")) {
                erased = data.Remove("note");
                reply = "The note is gone. There's a fresh page for another day.";
            } else if (name.Success) {
                string player = Clean(name.Groups[1].Value.TrimEnd('.', '!', '?'), 32);
                if (player.Length == 0) reply = "What would you like me to call you?";
                else {
                    data["player"] = player;
                    reply = player + ". Got it! I'll save you the seat by the window.";
                }
            } else if (Flags(q, @"my name|who am i|what do you call me")) {
                reply = PlayerName.Length == 0 ? "Tell me 'call me' and the name you'd like." : "You're " + PlayerName + ". Your seat is right here.";
            } else if (Flags(q, @"what do you remember|what did i (?:ask|tell) you|what did you remember|my note|read my note|remember me")) {
                reply = LastMemory.Length == 0 ? "My little notebook is open. Say 'remember' and tell me something to keep." : "Here's the note you left me: “" + LastMemory + "”";
                pose = "read";
            } else if (note.Success) {
                string memory = Clean(note.Groups[1].Value, 120);
                if (memory.Length == 0) reply = "What shall I write down?";
                else { data["note"] = memory; pose = "read"; reply = "Into the notebook it goes. Ask me for your note whenever you like."; }
            } else if (story || continueStory) {
                pose = "read";
                int page = Number("story");
                if (!continueStory && page >= 4) page = 0;
                string[] storyLines = {
                    "At the last train stop, a girl found a lost-and-found drawer labeled 'yesterday's stars.' Want the next bit?",
                    "Inside lay a warm little star with a luggage tag. The address was a kitchen window, three streets over.",
                    "The girl held it up to the kitchen glass. Inside, an old woman was teaching her grandson to draw the night sky.",
                    "The little boy drew one extra star. Outside, his new friend finally lit up. I think that's where our story ends."
                };
                if (page >= storyLines.Length) reply = "That's the last page. Ask for a story and we can read it from the beginning.";
                else { reply = storyLines[page]; Put("story", page + 1); }
            } else if (Flags(q, @"how are you|how do you feel|your mood")) {
                reply = "A little " + Mood.ToLowerInvariant() + ", honestly. " + (FocusActive ? "I'm keeping an eye on our timer." : "It's nice having a corner here with you.");
            } else if (Flags(q, @"focus|timer|studying|study|work|working")) {
                pose = "read";
                reply = FocusActive ? "We've got " + FocusStatus + " left. I'll keep our place." :
                    (FocusSessions > 0 ? "We've finished " + FocusSessions + (FocusSessions == 1 ? " session" : " sessions") + " together. Want another? The timer's in our journal." :
                     "Pick a small first step. We can start the timer in our journal and work side by side.");
            } else if (Flags(q, @"tired|exhausted|sleepy|long day|rough day")) {
                reply = Pick("tired", "Long day? I'll mind this corner. You can put everything down for a minute.", "I saved the soft chair for you. Sitting quietly counts, too.");
                pose = "tea";
            } else if (Flags(q, @"sad|lonely|upset|stress(?:ed)?|overwhelmed|anxious|bad day")) {
                reply = Pick("comfort", "I'm here. Would you like a little story, or shall we sit quietly with our tea?", "We can take a small breather together. I'll keep you company.");
                pose = "tea";
            } else if (Flags(q, @"tea|coffee|cocoa|drink|orange|citrus")) {
                reply = Pick("drink", "My favorite tea is roasted rice with orange peel. It smells like someone just came home.", "If you pour the tea, I'll do the important job of choosing the biscuits.");
                pose = "tea";
            } else if (Flags(q, @"game|games|catch|stars?|score|play|bored")) {
                pose = "play";
                reply = GamesPlayed == 0 ? "Let's catch a few stars! You can open the game from our journal." :
                    "Our best is " + BestScore + ". I have a good feeling about the next sky.";
            } else if (Flags(q, @"books?|manga|reading|read")) {
                pose = "read";
                reply = Pick("books", "I love a background detail that changes the whole chapter on a second read.", "My bookmark keeps falling out. I'm starting to think it prefers adventures of its own.");
            } else if (Flags(q, @"hello|hey|hi|good morning|good evening|hallo|servus")) {
                reply = Greeting();
            } else if (Flags(q, @"thank you|thanks|danke|love you|cute")) {
                pose = "cheer";
                reply = Pick("thanks", "Hehe. I'm very glad this is my desk.", "I'll be smiling about that for a while.");
            } else if (Flags(q, @"who are you|your name|about yourself")) {
                reply = "I'm Yuzu. I collect crooked paper stars and I take my tea breaks remarkably seriously.";
            } else if (Flags(q, @"help|what can you do|talk about|commands")) {
                reply = "Try 'call me Niki', 'remember …', 'tell me a story', or ask about tea, games, and our focus timer.";
            } else {
                reply = Pick("other", "I lost the thread a little. Want to tell me your name, leave me a note, or hear a tiny story?", "That one's outside my little phrasebook. I do have strong opinions on tea and stories.", "I'm still learning that expression. Try 'tell me a story' or 'what do you remember?'");
            }
            data["sleep"] = "0";
            EarnFriendship("chat", 1);
            // Rotate the journal twice after an explicit forget so recovery can
            // never restore the information the user just removed.
            if (erased) Save();
            CommitReaction(pose, reply);
            return reply;
        }

        private string Greeting()
        {
            int hour = clock().ToLocalTime().Hour;
            string hello = hour < 5 ? "Still up" : hour < 12 ? "Good morning" : hour < 18 ? "Hi there" : "Good evening";
            return hello + (PlayerName.Length == 0 ? "" : ", " + PlayerName) +
                Pick("hello", "! I saved you the sunny spot.", "! Your usual seat is free.", "! I was hoping you'd stop by.");
        }

        private static bool Flags(string text, string pattern)
        {
            return Regex.IsMatch(text, @"\b(?:" + pattern + @")\b", RegexOptions.CultureInvariant);
        }

        private string Pick(string key, params string[] choices)
        {
            string field = "line." + key;
            int index = Number(field) % choices.Length;
            Put(field, (index + 1) % choices.Length);
            return choices[index];
        }

        private void EarnFriendship(string key, int points)
        {
            long now = clock().Ticks, previous = Ticks("earned." + key);
            if (previous != 0 && now >= previous && now - previous < TimeSpan.TicksPerMinute) return;
            Add("bond", points);
            Put("earned." + key, now);
        }

        private void RememberMood(string mood)
        {
            data["mood"] = mood;
            Put("moodEnd", clock().AddMinutes(8).Ticks);
        }

        private void CommitReaction(string pose, string line)
        {
            Save();
            var changed = Changed;
            if (changed != null) changed();
            var react = React;
            if (react != null) react(pose, line);
        }

        private void SetPreference(string key, string value)
        {
            if (Value(key, "") == value) return;
            data[key] = value;
            Save();
            var changed = Changed;
            if (changed != null) changed();
        }

        private string Value(string key, string fallback)
        {
            string value;
            return data.TryGetValue(key, out value) ? value : fallback;
        }
        private int Number(string key, int fallback = 0)
        {
            int n;
            return int.TryParse(Value(key, ""), NumberStyles.Integer, Culture, out n) && n >= 0 ? n : fallback;
        }
        private long Ticks(string key)
        {
            long n;
            return long.TryParse(Value(key, ""), NumberStyles.Integer, Culture, out n) && n > 0 && n <= DateTime.MaxValue.Ticks ? n : 0;
        }
        private void Put(string key, long n) { data[key] = n.ToString(Culture); }
        private void Add(string key, int amount) { Put(key, Math.Min(int.MaxValue, (long)Number(key) + amount)); }
        private int? Coordinate(string key)
        {
            int n;
            return int.TryParse(Value(key, ""), NumberStyles.Integer, Culture, out n) ? (int?)n : null;
        }
        private void StoreCoordinate(string key, int? value)
        {
            if (value.HasValue) Put(key, value.Value); else data.Remove(key);
        }
        private static string Clean(string text, int limit)
        {
            string clean = Regex.Replace(text ?? "", @"\s+|[\p{Cc}]", " ").Trim();
            if (clean.Length <= limit) return clean;
            int length = char.IsHighSurrogate(clean[limit - 1]) ? limit - 1 : limit;
            return clean.Substring(0, length).TrimEnd();
        }

        public void Save()
        {
            string temp = path + ".tmp";
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
                var builder = new StringBuilder(Signature + "\n");
                foreach (var pair in new SortedDictionary<string, string>(data, StringComparer.Ordinal))
                    builder.Append(pair.Key).Append('=').Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(pair.Value))).Append('\n');
                string payload = builder.ToString();
                byte[] bytes = Encoding.UTF8.GetBytes(payload + "sha256=" + Digest(payload) + "\n");
                using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None)) {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                if (File.Exists(path)) File.Replace(temp, path, keepExistingBackup ? null : path + ".bak", true);
                else File.Move(temp, path);
                keepExistingBackup = false;
                SaveAvailable = true;
            } catch (IOException) { SaveAvailable = false; }
              catch (UnauthorizedAccessException) { SaveAvailable = false; }
              catch (SecurityException) { SaveAvailable = false; }
        }

        private static string Digest(string payload)
        {
            using (var sha = SHA256.Create()) return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(payload)));
        }

        private static Dictionary<string, string> LoadSnapshot(string file)
        {
            try {
                if (!File.Exists(file) || new FileInfo(file).Length > 128 * 1024) return null;
                string text = File.ReadAllText(file, Encoding.UTF8);
                int marker = text.LastIndexOf("\nsha256=", StringComparison.Ordinal);
                if (!text.StartsWith(Signature + "\n", StringComparison.Ordinal) || marker < 0) return null;
                string payload = text.Substring(0, marker + 1);
                if (text.Substring(marker + 8).TrimEnd('\n', '\r') != Digest(payload)) return null;
                var restored = new Dictionary<string, string>(StringComparer.Ordinal);
                string[] lines = payload.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 1; i < lines.Length; i++) {
                    int split = lines[i].IndexOf('=');
                    if (split <= 0) return null;
                    string key = lines[i].Substring(0, split);
                    if (restored.ContainsKey(key)) return null;
                    restored[key] = Encoding.UTF8.GetString(Convert.FromBase64String(lines[i].Substring(split + 1)));
                }
                return restored;
            } catch (IOException) { return null; }
              catch (UnauthorizedAccessException) { return null; }
              catch (SecurityException) { return null; }
              catch (FormatException) { return null; }
        }
    }
}
