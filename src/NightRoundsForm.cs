using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Media;
using System.Windows.Forms;

namespace DeskPet
{
    internal sealed class NightClue
    {
        internal readonly string Prompt, Hint;
        internal readonly string[] Choices;
        internal readonly int Answer;

        internal NightClue(string prompt, string hint, int answer, params string[] choices)
        {
            Prompt = prompt;
            Hint = hint;
            Answer = answer; // -1 admits either postcard decision.
            Choices = choices;
        }
    }

    internal sealed class NightFind
    {
        internal readonly string Title, Entry;
        internal readonly NightClue First, Second;

        private NightFind(string title, NightClue first, NightClue second, string entry)
        {
            Title = title; First = first; Second = second; Entry = entry;
        }

        internal static readonly string[] Sites = { "Alder lantern", "Post window", "Reed pond" };
        internal static readonly NightFind[,] Cases =
        {
            {
                new NightFind("A lantern wick for a moth",
                    new NightClue("There’s a smell of oranges in the wind. Yuzu lifts her nose. It gets stronger just beneath the lantern.", "Up by the bark it smells damp. The sweet smell is lower.", 1, "Circle the trunk", "Sniff the lamp shelf"),
                    new NightClue("A roll of orange peel is caught in the brass lip. A moth tugs one end, backing towards the cold spare lamp.", "The moth is pulling towards the lamp. Leave it a long enough wick.", 0, "Uncurl the peel", "Put it in the postbox"),
                    "A moth borrowed a strip of orange peel for a wick. For the rest of the night, the smallest lamp in the wood smelled of marmalade."),
                new NightFind("Return address stamp",
                    new NightClue("A postcard addressed to the moon is on the windowsill. Yuzu smells beeswax at one corner. A little metal shape has stuck underneath.", "The writing is dry. Warm wax still clings to the bottom corner.", 0, "Follow the wax", "Sniff the ink"),
                    new NightClue("A return stamp! Its two faces show a dome and an oak. If the moon writes back, where should the reply go?", "", -1, "The observatory", "The old oak"),
                    "Yuzu eased a little brass stamp out of the wax on the moon postcard. It makes a dome on one side and an oak on the other."),
                new NightFind("The ripple courier’s satchel",
                    new NightClue("Mint, mud, wet wool. Yuzu puts her nose over the pond. The wool smell lifts each time a bent reed bobs up.", "The mud smells of yesterday’s rain. The wet wool moves with the reed.", 1, "Follow the muddy bank", "Follow the bent reed"),
                    new NightClue("A kingfisher’s woollen mailbag is caught on a twig. Tugging the strap snags it tighter. The reed bends if Yuzu leans on it.", "The twig and strap need a little space between them.", 0, "Lower the reed", "Pull the strap"),
                    "A kingfisher shook three drops out of a woollen satchel and took the morning mail upriver. One wet letter was for a frog who liked his mail that way.")
            },
            {
                new NightFind("Rain clock",
                    new NightClue("The lantern gives two little ticks, then a long plink. Pip turns one ear up. The plink arrives just after a drop falls.", "The wick barely whispers. Something up under the eaves catches the rain.", 0, "Listen to the gutter", "Listen to the wick"),
                    new NightClue("Two brass cups tip the rain into a third. The lowest cup is jammed with a beech husk, right where the long note should ring.", "The first two cups already sound clear.", 1, "Lift the first cup", "Free the bottom cup"),
                    "Pip cleared the last cup in a three-note rain clock. At the next shower, the alder told the time in drops."),
                new NightFind("Moonrise signal",
                    new NightClue("The moon postcard rustles at the post window. Between the loud ticks of the station clock comes a tiny reply from the dome.", "There’s a soft answer in the silence after each tick.", 1, "Follow the loud ticks", "Listen between ticks"),
                    new NightClue("A lunar mail sail is waiting above the roof. It accepts a bell or a flash as its signal. How shall Pip call it down?", "", -1, "Ring the bell", "Flash the lantern"),
                    "Between two ticks of the station clock, Pip heard the lunar mail sail brush the roof. Now the post window has its very own moonrise signal."),
                new NightFind("The frogs’ third note",
                    new NightClue("A low croak and a high chirrup cross the pond. Then a small, hollow click. Pip’s drooping ear points down at the water.", "The click comes from lower down than either frog.", 0, "Listen below the reeds", "Listen above the alders"),
                    new NightClue("A tiny frog taps the underside of an upturned shell. It can’t turn it alone. The older frogs leave a gap for its note.", "The frog has a voice already. Give it a way out from under the shell.", 1, "Tap the beat for it", "Tilt the empty shell"),
                    "The smallest frog’s note was almost a hiccup. The other two waited, and all three notes carried clean across the pond.")
            }
        };

        internal static string Address(int choice)
        {
            return choice == 0 ? "the observatory" : choice == 1 ? "the old oak" : "the post window";
        }

        internal static string Signal(int choice)
        {
            return choice == 0 ? "a clear bell note" : choice == 1 ? "a lantern flash" : "the moonrise signal";
        }

        internal static string Postscript(int foxChoice, int hareChoice, bool foxDone, bool hareDone)
        {
            if (foxDone && hareDone)
                return "Dispatched. With " + Signal(hareChoice) + ", the moon sail lifts. A reply is due at " + Address(foxChoice) + ".";
            if (foxDone)
                return "Return address: " + Address(foxChoice) + ". The sail needs a signal. Pip might hear one.";
            if (hareDone)
                return "Signal booked: " + Signal(hareChoice) + ". Before it leaves, Yuzu can find a return address.";
            return "A postcard addressed to the moon is waiting on the sill.";
        }
    }

    internal sealed class NightInvestigation
    {
        internal readonly int Resident, Site;
        internal readonly NightFind Find;
        internal int Stage { get; private set; }
        internal int Decision { get; private set; }
        internal bool Complete { get { return Stage == 2; } }
        internal NightClue Clue { get { return Stage == 0 ? Find.First : Find.Second; } }

        internal NightInvestigation(int resident, int site)
        {
            Resident = resident; Site = site; Find = NightFind.Cases[resident, site]; Decision = -1;
        }

        internal bool TryChoice(int choice)
        {
            if (Complete || choice < 0 || choice >= Clue.Choices.Length) return false;
            if (Clue.Answer >= 0 && choice != Clue.Answer) return false;
            if (Stage == 1 && Site == 1) Decision = choice;
            Stage++;
            return true;
        }
    }

    internal sealed class NightRoundsForm : Form
    {
        private readonly Companion model;
        private int resident;
        private readonly NightMap map;
        private readonly Label title = new Label(), passage = new Label(), count = new Label(), folioTitle = new Label();
        private readonly Button back = new Button(), notebook = new Button(), listen = new Button(), saveCard = new Button();
        private readonly Button[] answers = { new Button(), new Button() };
        private readonly Panel center = new Panel();
        private readonly TableLayoutPanel field = new TableLayoutPanel(), actions = new TableLayoutPanel();
        private readonly ListBox entries = new ListBox();
        private readonly Label entryText = new Label();
        private readonly Font heading, reading, text;
        private NightInvestigation outing;
        private int site = -1;
        private bool notes, changingEntries;
        private SoundPlayer player;
        private MemoryStream audio;
        private static readonly Color Ink = Color.FromArgb(29, 51, 59), Green = Color.FromArgb(29, 78, 76);
        private static readonly Color Paper = Color.FromArgb(250,246,233), Earth = Color.FromArgb(109,79,49);

        internal NightRoundsForm(Companion model, Func<string, Image> art)
        {
            this.model = model;
            resident = CurrentPet();
            heading = new Font("Georgia", 19f, FontStyle.Bold);
            reading = new Font("Georgia", 11.5f);
            text = new Font("Segoe UI", 10f);
            Font = text;
            Text = "Night rounds · " + model.Name;
            AccessibleName = "Night rounds";
            BackColor = Paper; ForeColor = Ink;
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            ClientSize = new Size(770, 565);
            MinimumSize = new Size(615, 490);
            KeyPreview = true;

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(12,6,12,10) };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,49));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,110));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,44));
            Controls.Add(layout);

            var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = Padding.Empty };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var h = LabelStyle("Night rounds", heading, Ink);
            header.Controls.Add(h,0,0);
            ButtonStyle(back, "Return to map", false);
            ButtonStyle(notebook, "Field notes", false);
            back.Click += delegate { Home(); };
            notebook.Click += delegate { ShowNotes(); };
            header.Controls.Add(back,1,0); header.Controls.Add(notebook,2,0);
            layout.Controls.Add(header,0,0);

            center.Dock = DockStyle.Fill; center.Margin = Padding.Empty;
            layout.Controls.Add(center,0,1);
            map = new NightMap(art, text);
            map.Visit += Visit;
            center.Controls.Add(map);
            BuildNotebook();
            center.Controls.Add(field);

            var lower = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Margin = new Padding(3,3,3,0) };
            lower.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            lower.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            lower.RowStyles.Add(new RowStyle(SizeType.Absolute,30));
            lower.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            SetLabel(title, reading, Green);
            SetLabel(count, text, Earth);
            count.AutoSize = true;
            count.TextAlign = ContentAlignment.MiddleRight;
            SetLabel(passage, reading, Ink);
            passage.TextAlign = ContentAlignment.MiddleLeft;
            lower.Controls.Add(title,0,0); lower.Controls.Add(count,1,0);
            lower.Controls.Add(passage,0,1); lower.SetColumnSpan(passage,2);
            layout.Controls.Add(lower,0,2);

            actions.Dock = DockStyle.Fill; actions.Margin = Padding.Empty; actions.RowCount = 1; actions.ColumnCount = 3;
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,38));
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,38));
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,24));
            for (int i = 0; i < answers.Length; ++i)
            {
                int choice = i;
                ButtonStyle(answers[i], "", true);
                answers[i].AutoSize = false;
                answers[i].Click += delegate { Answer(choice); };
                actions.Controls.Add(answers[i], i, 0);
            }
            ButtonStyle(listen,"Hear clue", false);
            listen.AutoSize = false;
            listen.Click += delegate { HearClue(); };
            actions.Controls.Add(listen,2,0);
            ButtonStyle(saveCard,"Save moon postcard…",true);
            saveCard.AutoSize = false;
            saveCard.Click += delegate { MoonPostcard.SaveCopy(this,model,PostcardStatus()); };
            var footer = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
            footer.Controls.Add(actions);
            footer.Controls.Add(saveCard);
            layout.Controls.Add(footer,0,3);
            model.Changed += OnModelChanged;
            Home();
        }

        private static Label LabelStyle(string label, Font type, Color color)
        {
            var control = new Label { Text = label };
            SetLabel(control,type,color);
            return control;
        }

        private static void SetLabel(Label label, Font type, Color color)
        {
            label.Font = type; label.ForeColor = color; label.Dock = DockStyle.Fill;
            label.TextAlign = ContentAlignment.MiddleLeft;
        }

        private static void ButtonStyle(Button button, string caption, bool filled)
        {
            button.Text = caption; button.Dock = DockStyle.Fill; button.AutoSize = true;
            button.Padding = new Padding(6,0,6,0);
            button.FlatStyle = FlatStyle.Flat; button.Cursor = Cursors.Hand;
            button.ForeColor = filled ? Color.White : Ink;
            button.BackColor = filled ? Green : Paper;
            button.FlatAppearance.BorderColor = Green;
            button.Margin = new Padding(3,5,3,4);
        }

        private int CurrentPet() { return model.PetId == "hare" ? 1 : 0; }

        private void OnModelChanged()
        {
            if (resident != CurrentPet())
            {
                resident = CurrentPet();
                Text = "Night rounds · " + model.Name;
                Home();
            }
            else UpdateCount();
        }

        private void UpdateCount()
        {
            int found = 0;
            for (int pet = 0; pet < 2; pet++)
                for (int i = 0; i < 3; i++)
                    if ((model.FindMask(pet) & (1<<i)) != 0) found++;
            count.Text = found + " / 6 finds";
        }

        private void Home()
        {
            StopAudio();
            site = -1; outing = null; notes = false;
            field.Visible = false; map.Visible = true;
            map.BringToFront();
            map.SetSite(-1, resident, model.FindMask(resident));
            back.Visible = false; notebook.Visible = true;
            title.Text = "The woodland post office";
            passage.Text = "A postcard addressed to the moon waits on the sill. " +
                (resident == 0 ? "Yuzu follows the evening scents." : "Pip listens to the small hours.") +
                " Choose a light on the map, or press 1, 2, or 3.";
            ShowActions();
            UpdateCount();
        }

        private void Visit(int place)
        {
            if (place < 0 || place >= NightFind.Sites.Length) return;
            StopAudio();
            notes = false; field.Visible = false; map.Visible = true; map.BringToFront();
            site = place;
            map.SetSite(site, resident, model.FindMask(resident));
            back.Visible = true; notebook.Visible = true;
            if ((model.FindMask(resident) & (1<<site)) != 0)
            {
                outing = null;
                ShowEntry();
            }
            else
            {
                outing = new NightInvestigation(resident, site);
                ShowClue();
            }
        }

        private void ShowClue()
        {
            title.Text = NightFind.Sites[site] + (resident == 0 ? "   ·   Scent trail" : "   ·   Listening post");
            passage.Text = outing.Clue.Prompt;
            ShowActions();
        }

        private void ShowActions()
        {
            bool solving = !notes && outing != null && !outing.Complete;
            for (int i = 0; i < answers.Length; ++i)
            {
                answers[i].Visible = solving;
                if (solving) answers[i].Text = outing.Clue.Choices[i];
            }
            listen.Visible = solving && resident == 1;
            saveCard.Visible = notes || (site == 1 && !solving);
            saveCard.Enabled = model.PostcardChoice(0) >= 0 && model.PostcardChoice(1) >= 0;
            actions.Visible = solving;
            if (saveCard.Visible) saveCard.BringToFront();
        }

        private void Answer(int index)
        {
            if (outing == null || outing.Complete || notes) return;
            if (!outing.TryChoice(index))
            {
                passage.Text = outing.Clue.Hint;
                return;
            }
            StopAudio();
            if (!outing.Complete)
            {
                ShowClue();
                return;
            }
            model.RecordFind(resident, site, outing.Decision);
            map.SetSite(site, resident, model.FindMask(resident));
            ShowEntry();
        }

        private void ShowEntry()
        {
            NightFind found = NightFind.Cases[resident,site];
            title.Text = found.Title;
            passage.Text = site == 1 ? PostcardStatus() : found.Entry;
            ShowActions();
            UpdateCount();
            back.Focus();
        }

        private string PostcardStatus()
        {
            return NightFind.Postscript(model.PostcardChoice(0),model.PostcardChoice(1),
                (model.FindMask(0)&2) != 0, (model.FindMask(1)&2) != 0);
        }

        private void BuildNotebook()
        {
            field.Dock = DockStyle.Fill; field.BackColor = Color.FromArgb(238,232,212);
            field.Padding = new Padding(12); field.ColumnCount = 2; field.RowCount = 2; field.Margin = Padding.Empty;
            field.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,42));
            field.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,58));
            field.RowStyles.Add(new RowStyle(SizeType.Absolute,38));
            field.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            var book = LabelStyle("Field notes", reading, Ink);
            field.Controls.Add(book,0,0);
            SetLabel(folioTitle,reading,Green);
            field.Controls.Add(folioTitle,1,0);
            entries.Dock = DockStyle.Fill; entries.BackColor = Paper; entries.ForeColor = Ink;
            entries.AccessibleName = "Collected findings"; entries.Font = text;
            entries.BorderStyle = BorderStyle.FixedSingle; entries.IntegralHeight = false;
            entries.SelectedIndexChanged += delegate { if (!changingEntries) ReadEntry(); };
            field.Controls.Add(entries,0,1);
            SetLabel(entryText,reading,Ink); entryText.TextAlign = ContentAlignment.MiddleLeft; entryText.Padding = new Padding(9);
            field.Controls.Add(entryText,1,1);
        }

        private void ShowNotes()
        {
            StopAudio();
            notes = true; map.Visible = false; field.Visible = true; field.BringToFront();
            notebook.Visible = false; back.Visible = true;
            int selected = resident * 3 + Math.Max(0,site);
            changingEntries = true;
            entries.Items.Clear();
            for (int pet = 0; pet < 2; ++pet)
                for (int i = 0; i < 3; ++i)
                    entries.Items.Add((pet == 0 ? "Yuzu" : "Pip") + " · " +
                        ((model.FindMask(pet)&(1<<i)) != 0 ? NightFind.Cases[pet,i].Title : NightFind.Sites[i]));
            entries.SelectedIndex = selected;
            changingEntries = false;
            ReadEntry();
            title.Text = "Moon post";
            passage.Text = PostcardStatus();
            ShowActions(); UpdateCount(); entries.Focus();
        }

        private void ReadEntry()
        {
            int n = entries.SelectedIndex;
            if (n < 0) return;
            int pet = n/3, location = n%3;
            bool found = (model.FindMask(pet) & (1<<location)) != 0;
            folioTitle.Text = found ? NightFind.Cases[pet,location].Title : NightFind.Sites[location];
            entryText.Text = found ? NightFind.Cases[pet,location].Entry :
                (pet == 0 ? "A blank page for Yuzu. Follow a scent at " : "A blank page for Pip. Listen at ") +
                NightFind.Sites[location].ToLowerInvariant() + ".";
        }

        protected override bool ProcessCmdKey(ref Message message, Keys keys)
        {
            if (keys == Keys.Escape)
            {
                if (notes || site >= 0) Home(); else Close();
                return true;
            }
            int k = (int)keys;
            if (!notes && ((k >= (int)Keys.D1 && k <= (int)Keys.D3) || (k >= (int)Keys.NumPad1 && k <= (int)Keys.NumPad3)))
            {
                Visit(k >= (int)Keys.NumPad1 ? k-(int)Keys.NumPad1 : k-(int)Keys.D1); return true;
            }
            return base.ProcessCmdKey(ref message,keys);
        }

        private void StopAudio()
        {
            if (player != null) { player.Stop(); player.Dispose(); player = null; }
            if (audio != null) { audio.Dispose(); audio = null; }
        }

        private void HearClue()
        {
            if (notes || outing == null || outing.Complete || resident != 1) return;
            StopAudio();
            map.Listen();
            try
            {
                audio = NightCall(site);
                player = new SoundPlayer(audio);
                player.Load();
                player.Play();
            }
            catch (InvalidOperationException) { StopAudio(); }
            catch (IOException) { StopAudio(); }
            catch (System.ComponentModel.Win32Exception) { StopAudio(); }
            catch (TimeoutException) { StopAudio(); }
        }

        // A short, quiet field recording cue, synthesized locally. Every audible pattern is also written in the clue.
        internal static MemoryStream NightCall(int place)
        {
            double[][] tunes = { new double[]{620,620,930}, new double[]{330,990,330}, new double[]{240,820,460} };
            double[] tones = tunes[Math.Max(0,Math.Min(2,place))];
            const int rate = 22050, length = 30870;
            var stream = new MemoryStream(44 + 2*length);
            var writer = new BinaryWriter(stream);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); writer.Write(36+length*2);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); writer.Write(16); writer.Write((short)1);
            writer.Write((short)1); writer.Write(rate); writer.Write(rate*2); writer.Write((short)2); writer.Write((short)16);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("data")); writer.Write(length*2);
            for (int i = 0; i < length; i++)
            {
                double time = i/(double)rate, sample = 0;
                for (int n = 0; n < tones.Length; n++)
                {
                    double t = time - .12 - .38*n;
                    if (t < 0 || t >= .32) continue;
                    double decay = Math.Exp(-12*t)*Math.Min(1,t/.008)*Math.Min(1,(.32-t)/.03);
                    sample += Math.Sin(2*Math.PI*tones[n]*t)*decay*(place==1 && n==1 ? .07 : .14);
                }
                writer.Write((short)(sample*32767));
            }
            writer.Flush(); stream.Position = 0; return stream;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { model.Changed -= OnModelChanged; StopAudio(); }
            base.Dispose(disposing);
            if (disposing) { heading.Dispose(); reading.Dispose(); text.Dispose(); }
        }

        private sealed class NightMap : Panel
        {
            private readonly Func<string,Image> art;
            private readonly Bitmap panorama;
            private readonly Button[] pins = new Button[3];
            private readonly PointF[] stops = {new PointF(.22f,.44f), new PointF(.54f,.50f), new PointF(.82f,.62f)};
            private readonly Timer timer = new Timer();
            private readonly Stopwatch clock = Stopwatch.StartNew();
            private long movedAt, heardAt = -5000;
            private int place = -1, resident;
            private float from = .34f, target = .34f;
            internal event Action<int> Visit;

            internal NightMap(Func<string,Image> art, Font type)
            {
                this.art = art;
                Dock = DockStyle.Fill; DoubleBuffered = true; ResizeRedraw = true;
                BackColor = Ink;
                using (var stream = typeof(NightMap).Assembly.GetManifestResourceStream("observatory.jpg"))
                {
                    if (stream == null) throw new InvalidDataException("The observatory illustration is missing.");
                    using (var image = new Bitmap(stream)) panorama = new Bitmap(image);
                }
                for (int i = 0; i < pins.Length; i++)
                {
                    int here = i;
                    var pin = new Button { Font = type, Text = (i+1) + "  " + NightFind.Sites[i], ForeColor = Color.White,
                        BackColor = Color.FromArgb(31,54,64), Cursor = Cursors.Hand, FlatStyle = FlatStyle.Flat, AutoSize = true,
                        AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(6,1,6,1) };
                    pin.FlatAppearance.BorderColor = Color.FromArgb(231,204,153);
                    pin.Click += delegate { if (Visit != null) Visit(here); };
                    pins[i] = pin; Controls.Add(pin);
                }
                timer.Interval = 35;
                timer.Tick += delegate
                {
                    if (!Visible || (clock.ElapsedMilliseconds-movedAt > 800 && clock.ElapsedMilliseconds-heardAt > 1600))
                        timer.Stop();
                    Invalidate();
                };
            }

            internal void SetSite(int selected, int pet, int mask)
            {
                from = SpriteX();
                place = selected; resident = pet;
                target = selected < 0 ? .34f : stops[selected].X;
                movedAt = clock.ElapsedMilliseconds;
                for (int i = 0; i < pins.Length; i++)
                {
                    bool found = (mask & (1<<i)) != 0;
                    pins[i].BackColor = i == selected ? Color.FromArgb(127,75,38) : Color.FromArgb(31,54,64);
                    pins[i].FlatAppearance.BorderColor = found ? Color.FromArgb(142,226,194) : Color.FromArgb(231,204,153);
                    pins[i].AccessibleDescription = found ? "Field note collected" : "Explore this location";
                }
                timer.Start(); Invalidate();
            }

            internal void Listen()
            {
                heardAt = clock.ElapsedMilliseconds; timer.Start(); Invalidate();
            }

            private float SpriteX()
            {
                float t = Math.Min(1f,(clock.ElapsedMilliseconds-movedAt)/730f);
                return from + (target-from)*t*t*(3-2*t);
            }

            private RectangleF Scene()
            {
                float ratio = Math.Max(Width/(float)panorama.Width, Height/(float)panorama.Height);
                float w = panorama.Width*ratio, h = panorama.Height*ratio;
                return new RectangleF((Width-w)/2f, (Height-h)*.51f, w, h);
            }

            private PointF SiteAnchor(int i)
            {
                RectangleF scene = Scene();
                return new PointF(scene.X + stops[i].X*scene.Width, scene.Y + stops[i].Y*scene.Height);
            }

            protected override void OnLayout(LayoutEventArgs e)
            {
                base.OnLayout(e);
                if (Disposing || IsDisposed || panorama == null || Width < 2 || Height < 2) return;
                for (int i = 0; i < pins.Length; i++)
                {
                    Button pin = pins[i];
                    if (pin == null) continue;
                    PointF point = SiteAnchor(i);
                    Size size = pin.GetPreferredSize(Size.Empty);
                    int left = Math.Max(3,Math.Min(Width-size.Width-3,(int)point.X-size.Width/2));
                    int top = Math.Max(2,Math.Min(Height-size.Height-2,(int)point.Y + size.Height/2));
                    pin.SetBounds(left,top,size.Width,size.Height);
                }
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                if (panorama == null || Width < 2 || Height < 2) { base.OnPaintBackground(e); return; }
                Graphics g = e.Graphics;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(panorama, Scene());
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                if (panorama == null || Width < 2 || Height < 2) return;
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                long age = clock.ElapsedMilliseconds-movedAt;
                bool moving = age < 730 && Math.Abs(from-target) > .005f;
                RectangleF scene = Scene();
                float size = Math.Min(Height*.33f, Width*.15f);
                float x = scene.X + SpriteX()*scene.Width;
                float floor = Math.Min(Height-2,scene.Y+scene.Height*(.75f+(place==2?.09f:0)));
                var sprite = art(moving ? ((age/150)%2==0 ? "walk" : "walk2") : place==1 ? "read" : "idle");
                if (sprite != null)
                {
                    float y = floor-size-(moving?(float)(Math.Abs(Math.Sin(age/90.0))*size*.05):0);
                    var box = new RectangleF(x-size*.5f,y,size,size);
                    if (moving && from > target)
                        g.DrawImage(sprite,new PointF[] {new PointF(box.Right,box.Top),new PointF(box.Left,box.Top),new PointF(box.Right,box.Bottom)});
                    else g.DrawImage(sprite,box);
                }
                for (int i = 0; i < stops.Length; ++i)
                {
                    PointF p = SiteAnchor(i);
                    using (var halo = new SolidBrush(Color.FromArgb(85,255,206,113)))
                    using (var dot = new SolidBrush(Color.FromArgb(255,235,181)))
                    using (var stem = new Pen(Color.FromArgb(230,239,212,162),1.5f))
                    {
                        g.DrawLine(stem,p.X,p.Y,p.X,pins[i].Top+1);
                        g.FillEllipse(halo,p.X-8,p.Y-8,16,16);
                        g.FillEllipse(dot,p.X-3,p.Y-3,6,6);
                    }
                }
                if (place < 0) return;
                PointF at = SiteAnchor(place);
                long effectAge = Math.Min(age,clock.ElapsedMilliseconds-heardAt);
                if (effectAge < 0 || effectAge > 1500) return;
                float k = effectAge/1500f;
                if (resident == 1)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        float phase = k*1.35f-i*.17f;
                        if (phase <= 0 || phase >= 1) continue;
                        float r = 9+phase*38;
                        using (var ring = new Pen(Color.FromArgb((int)(210*(1-phase)),183,225,249),1.5f))
                            g.DrawEllipse(ring,at.X-r,at.Y-r*.65f,r*2,r*1.3f);
                    }
                }
                else
                {
                    for (int i = 0; i < 5; i++)
                    {
                        float t = (k+i*.14f)%1f;
                        using (var mote = new SolidBrush(Color.FromArgb((int)(Math.Sin(t*Math.PI)*180),255,212,118)))
                            g.FillEllipse(mote,at.X+t*38-18,at.Y-t*28+(float)Math.Sin(t*9)*5,4,4);
                    }
                }
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) timer.Dispose();
                base.Dispose(disposing);
                if (disposing && panorama != null) panorama.Dispose();
            }
        }
    }
}
