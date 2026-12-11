using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DeskPet
{
    internal sealed class JournalForm : Form
    {
        private readonly Companion model;
        private readonly Func<string, Image> art;
        private readonly Action launchGame;
        private readonly List<Font> fonts = new List<Font>();
        private readonly Timer timer = new Timer();
        private readonly ToolTip tips = new ToolTip();
        private readonly Panel pages = new Panel();
        private readonly Control[] views = new Control[3];
        private readonly Button[] tabs = new Button[3];
        private Portrait portrait;
        private RichTextBox transcript;
        private TextBox message;
        private Label reply, focusRecord, heading;
        private Button foxButton, hareButton;
        private readonly Dictionary<string,string> conversations = new Dictionary<string,string>();
        private readonly Dictionary<string,string> drafts = new Dictionary<string,string>();
        private string currentResident;
        private ActionTile rest, game;
        private NumericUpDown minutes;
        private Button focusButton;
        private TableLayoutPanel durationControls;
        private FocusDial dial;
        private Font chatFont, nameFont;
        private DateTime showPoseUntil;
        private string reactionPose;
        private int currentTab = -1;

        private static bool Contrast { get { return SystemInformation.HighContrast; } }
        private static Color Ink { get { return Contrast ? SystemColors.WindowText : Color.FromArgb(34, 54, 53); } }
        private static Color Muted { get { return Contrast ? SystemColors.WindowText : Color.FromArgb(80, 99, 95); } }
        private static Color Paper { get { return Contrast ? SystemColors.Window : Color.FromArgb(250, 247, 239); } }
        private static Color Card { get { return Contrast ? SystemColors.Control : Color.FromArgb(255, 253, 247); } }
        private static Color Green { get { return Contrast ? SystemColors.Highlight : Color.FromArgb(27, 86, 80); } }
        private static Color OnGreen { get { return Contrast ? SystemColors.HighlightText : Color.White; } }
        private static Color Border { get { return Contrast ? SystemColors.WindowText : Color.FromArgb(195, 199, 183); } }
        private static Color Orange { get { return Contrast ? SystemColors.WindowText : Color.FromArgb(169, 72, 32); } }

        public JournalForm(Companion model, Func<string, Image> art, Action launchGame)
        {
            this.model = model;
            this.art = art;
            this.launchGame = launchGame;
            Text = model.Name + "’s journal";
            AccessibleName = Text;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(756, 482);
            MinimumSize = new Size(615, 425);
            BackColor = Paper;
            ForeColor = Ink;
            Font = MakeFont("Segoe UI", 9.5f, FontStyle.Regular);
            chatFont = MakeFont("Segoe UI", 10f, FontStyle.Regular);
            nameFont = MakeFont("Segoe UI", 9.3f, FontStyle.Bold);
            KeyPreview = true;
            ShowInTaskbar = true;

            var book = Grid(2, 1);
            book.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 31));
            book.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 69));
            book.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Controls.Add(book);
            portrait = new Portrait(this) { Dock = DockStyle.Fill, Margin = Padding.Empty };
            var residents = Grid(1, 2);
            residents.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            residents.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            residents.Controls.Add(portrait, 0, 0);
            var chooser = Grid(2, 1);
            chooser.BackColor = Green;
            chooser.Padding = new Padding(3, 0, 3, 5);
            chooser.AccessibleName = "Visiting pet";
            chooser.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            chooser.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            foxButton = ButtonFor("Yuzu · Fox", delegate { model.SwitchPet("fox"); });
            hareButton = ButtonFor("Pip · Hare", delegate { model.SwitchPet("hare"); });
            chooser.Controls.Add(foxButton, 0, 0);
            chooser.Controls.Add(hareButton, 1, 0);
            residents.Controls.Add(chooser, 0, 1);
            book.Controls.Add(residents, 0, 0);

            var right = Grid(1, 3);
            right.Padding = new Padding(18, 12, 18, 12);
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            book.Controls.Add(right, 1, 0);
            heading = LabelFor(Text, MakeFont("Georgia", 21f, FontStyle.Regular), Ink);
            right.Controls.Add(heading, 0, 0);

            var nav = Grid(3, 1);
            for (int i = 0; i < tabs.Length; i++)
            {
                int index = i;
                nav.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 3));
                tabs[i] = ButtonFor(new[] { "Together", "Talk", "Focus" }[i], delegate { ShowTab(index); });
                nav.Controls.Add(tabs[i], i, 0);
            }
            right.Controls.Add(nav, 0, 1);
            pages.Padding = new Padding(0, 10, 0, 0);
            pages.Dock = DockStyle.Fill;
            pages.Margin = Padding.Empty;
            right.Controls.Add(pages, 0, 2);
            views[0] = BuildCare();
            views[1] = BuildTalk();
            views[2] = BuildFocus();
            foreach (Control page in views) { page.Visible = false; pages.Controls.Add(page); }
            ShowTab(0);
            SyncModel();
            model.Changed += SyncModel;
            model.React += React;
            timer.Interval = 500;
            timer.Tick += delegate { SyncClockAndArt(); };
        }

        private Font MakeFont(string family, float size, FontStyle style)
        {
            var font = new Font(family, size, style, GraphicsUnit.Point);
            fonts.Add(font);
            return font;
        }

        private static TableLayoutPanel Grid(int cols, int rows)
        {
            return new TableLayoutPanel { ColumnCount = cols, RowCount = rows, Dock = DockStyle.Fill,
                Margin = Padding.Empty, Padding = Padding.Empty, BackColor = Color.Transparent,
                GrowStyle = TableLayoutPanelGrowStyle.FixedSize };
        }

        private static Label LabelFor(string text, Font font, Color color)
        {
            return new Label { Text = text, AutoSize = false, Dock = DockStyle.Fill, AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false, Margin = Padding.Empty,
                ForeColor = color, Font = font };
        }

        private Button ButtonFor(string text, Action onClick)
        {
            var button = new Button { Dock = DockStyle.Fill, Text = text, FlatStyle = FlatStyle.Flat,
                Margin = new Padding(2, 3, 2, 3), Cursor = Cursors.Hand, UseVisualStyleBackColor = false };
            StyleButton(button, false);
            button.Click += delegate { onClick(); };
            return button;
        }

        private static void StyleButton(Button button, bool active)
        {
            button.BackColor = active ? Green : Card;
            button.ForeColor = active ? OnGreen : Ink;
            button.FlatAppearance.BorderColor = active ? Green : Border;
            button.FlatAppearance.MouseOverBackColor = active ? Green : Contrast ? Card : Color.FromArgb(227, 236, 224);
            button.FlatAppearance.MouseDownBackColor = active ? Green : Contrast ? Card : Color.FromArgb(213, 227, 211);
        }

        private void ShowTab(int index)
        {
            if (index == currentTab) return;
            currentTab = index;
            for (int i = 0; i < views.Length; i++)
            {
                views[i].Visible = i == index;
                StyleButton(tabs[i], i == index);
            }
            views[index].BringToFront();
            if (index == 1 && Visible) message.Focus();
            SyncClockAndArt();
        }

        private Control BuildCare()
        {
            var care = Grid(2, 5);
            care.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            care.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            for (int i = 0; i < 4; i++) care.RowStyles.Add(new RowStyle(SizeType.Percent, 19));
            care.RowStyles.Add(new RowStyle(SizeType.Percent, 24));

            AddTile(care, 0, 0, "Head pat", "heart", delegate { model.Act("pet"); });
            AddTile(care, 1, 0, "Share a snack", "fruit", delegate { model.Act("snack"); });
            AddTile(care, 0, 1, "Make tea", "tea", delegate { model.Act("tea"); });
            AddTile(care, 1, 1, "Read together", "book", delegate { model.Act("read"); });
            rest = AddTile(care, 0, 2, "Take a nap", "moon", delegate { model.Act(model.Sleeping ? "wake" : "nap"); });
            game = AddTile(care, 1, 2, "Play Starcatch", "star", launchGame);

            AddTile(care, 0, 3, "Open star atlas", "atlas", delegate
            {
                using (var chart = new AtlasForm(model) { Icon = Icon }) chart.ShowDialog(this);
            });
            AddTile(care, 1, 3, "Night rounds", "lantern", delegate
            {
                using (var outing = new NightRoundsForm(model, art) { Icon = Icon }) outing.ShowDialog(this);
            });
            reply = LabelFor("", MakeFont("Georgia", 10.3f, FontStyle.Italic), Ink);
            reply.Margin = new Padding(3, 6, 3, 2);
            reply.Padding = new Padding(11, 3, 8, 3);
            reply.BackColor = Contrast ? Card : Color.FromArgb(242, 235, 215);
            reply.AccessibleName = "Latest note";
            care.Controls.Add(reply, 0, 4);
            care.SetColumnSpan(reply, 2);
            SetNote(model.MemoryPage);
            return care;
        }

        private ActionTile AddTile(TableLayoutPanel grid, int c, int r, string label, string glyph, Action action)
        {
            var tile = new ActionTile(label, glyph);
            tile.Click += delegate { action(); };
            grid.Controls.Add(tile, c, r);
            return tile;
        }

        private void SetNote(string text)
        {
            reply.Text = text ?? "";
            tips.SetToolTip(reply, reply.Text);
        }

        private Control BuildTalk()
        {
            var talk = Grid(1, 3);
            talk.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            talk.RowStyles.Add(new RowStyle(SizeType.Absolute, 39));
            talk.RowStyles.Add(new RowStyle(SizeType.Absolute, 43));
            var inset = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8, 6, 8, 6), BackColor = Card,
                Margin = new Padding(2), BorderStyle = BorderStyle.FixedSingle };
            transcript = new RichTextBox { ReadOnly = true, Dock = DockStyle.Fill, BorderStyle = BorderStyle.None,
                DetectUrls = false, BackColor = Card, ForeColor = Ink, Font = chatFont, AccessibleName = "Conversation",
                HideSelection = true, ScrollBars = RichTextBoxScrollBars.Vertical, WordWrap = true, TabStop = true };
            inset.Controls.Add(transcript);
            talk.Controls.Add(inset, 0, 0);

            var topics = Grid(3, 1);
            for (int i = 0; i < 3; i++) topics.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 3));
            topics.Controls.Add(ButtonFor("Story time", delegate { Speak("Tell me a story"); }), 0, 0);
            topics.Controls.Add(ButtonFor("My note", delegate { Speak("What do you remember?"); }), 1, 0);
            topics.Controls.Add(ButtonFor("Keepsake", delegate { AppendChat(model.Name, model.MemoryPage, false); }), 2, 0);
            talk.Controls.Add(topics, 0, 1);

            var entry = Grid(2, 1);
            entry.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            entry.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 75));
            message = new TextBox { Anchor = AnchorStyles.Left | AnchorStyles.Right, BorderStyle = BorderStyle.FixedSingle,
                Margin = new Padding(2, 0, 6, 0), Font = chatFont, MaxLength = 300, AccessibleName = "Message",
                ForeColor = Ink, BackColor = Card };
            var send = ButtonFor("Send", delegate { SendTyped(); });
            StyleButton(send, true);
            message.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; SendTyped(); }
            };
            entry.Controls.Add(message, 0, 0);
            entry.Controls.Add(send, 1, 0);
            talk.Controls.Add(entry, 0, 2);
            return talk;
        }

        private void SendTyped()
        {
            var text = message.Text.Trim();
            if (text.Length == 0) { message.Focus(); return; }
            message.Clear();
            Speak(text);
            message.Focus();
        }

        private void Speak(string input)
        {
            AppendChat(string.IsNullOrEmpty(model.PlayerName) ? "You" : model.PlayerName, input, true);
            AppendChat(model.Name, model.Talk(input), false);
        }

        private void AppendChat(string name, string text, bool user)
        {
            transcript.SelectionStart = transcript.TextLength;
            transcript.SelectionLength = 0;
            transcript.SelectionFont = nameFont;
            transcript.SelectionColor = user ? Orange : (Contrast ? Ink : Green);
            transcript.AppendText(name + Environment.NewLine);
            transcript.SelectionFont = chatFont;
            transcript.SelectionColor = Ink;
            transcript.AppendText((text ?? "") + Environment.NewLine + Environment.NewLine);
            transcript.SelectionStart = transcript.TextLength;
            transcript.ScrollToCaret();
        }

        private Control BuildFocus()
        {
            var focus = Grid(1, 4);
            focus.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            focus.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            focus.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
            focus.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

            dial = new FocusDial(this) { Dock = DockStyle.Fill, Margin = Padding.Empty };
            focus.Controls.Add(dial, 0, 0);
            focusRecord = LabelFor("", Font, Muted);
            focusRecord.TextAlign = ContentAlignment.MiddleCenter;
            focus.Controls.Add(focusRecord, 0, 1);
            durationControls = Grid(4, 1);
            foreach (int preset in new[] { 15, 25, 50 })
            {
                int value = preset;
                durationControls.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 21));
                durationControls.Controls.Add(ButtonFor(preset + " min", delegate { minutes.Value = value; }), durationControls.Controls.Count, 0);
            }
            durationControls.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 37));
            var custom = Grid(2, 1);
            custom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 66));
            custom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34));
            minutes = new NumericUpDown { Minimum = 1, Maximum = 120, Value = 25, AccessibleName = "Custom focus duration in minutes",
                Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(5, 0, 0, 0),
                Font = Font, ForeColor = Ink, BackColor = Card };
            minutes.ValueChanged += delegate { SyncClockAndArt(); };
            custom.Controls.Add(minutes, 0, 0);
            custom.Controls.Add(LabelFor(" min", Font, Muted), 1, 0);
            durationControls.Controls.Add(custom, 3, 0);
            focus.Controls.Add(durationControls, 0, 2);
            focusButton = ButtonFor("Start focus session", delegate
            {
                if (model.FocusActive) model.CancelFocus();
                else model.StartFocus((int)minutes.Value);
            });
            StyleButton(focusButton, true);
            focus.Controls.Add(focusButton, 0, 3);
            return focus;
        }

        private void React(string pose, string text)
        {
            if (IsDisposed) return;
            reactionPose = pose;
            showPoseUntil = DateTime.UtcNow.AddSeconds(4.5);
            SetNote(text);
            SyncClockAndArt();
        }

        private void SyncModel()
        {
            if (IsDisposed || rest == null || focusButton == null) return;
            if (currentResident != model.PetId) SyncResident();
            string restLabel = model.Sleeping ? "Wake up" : "Take a nap";
            if (rest.Text != restLabel) rest.Text = restLabel;
            string gameHint = model.GamesPlayed == 0 ? "Catch stars with " + model.Name : "Personal best: " + model.BestScore;
            if (tips.GetToolTip(game) != gameHint) tips.SetToolTip(game, gameHint);
            string record = string.Format("{0} {1} completed  ·  {2} min together", model.FocusSessions,
                model.FocusSessions == 1 ? "session" : "sessions", model.FocusMinutes);
            if (record != focusRecord.Text) focusRecord.Text = record;
            string action = model.FocusActive ? "Stop focus session" : "Start focus session";
            if (focusButton.Text != action) focusButton.Text = action;
            durationControls.Enabled = !model.FocusActive;
            SyncClockAndArt();
        }

        private void SyncResident()
        {
            if (currentResident != null)
            {
                conversations[currentResident] = transcript.Rtf;
                drafts[currentResident] = message.Text;
            }
            currentResident = model.PetId;
            Text = model.Name + "’s journal";
            AccessibleName = heading.Text = Text;
            reply.AccessibleName = model.Name + "’s latest note";
            message.AccessibleName = "Message to " + model.Name;
            StyleButton(foxButton, currentResident == "fox");
            StyleButton(hareButton, currentResident == "hare");
            foxButton.AccessibleDescription = currentResident == "fox" ? "Current resident" : "Invite Yuzu to your desktop";
            hareButton.AccessibleDescription = currentResident == "hare" ? "Current resident" : "Invite Pip to your desktop";
            showPoseUntil = DateTime.MinValue;
            reactionPose = null;
            SetNote(model.MemoryPage);
            string history;
            if (conversations.TryGetValue(currentResident, out history)) transcript.Rtf = history;
            else
            {
                transcript.Clear();
                AppendChat(model.Name, currentResident == "hare"
                    ? "The moths have gone quiet. A perfect time for a story. Did you bring one, or shall I start?"
                    : "Mind my tail! There's room on the windowsill. Want a story, or should I get the kettle?", false);
            }
            string draft;
            message.Text = drafts.TryGetValue(currentResident, out draft) ? draft : "";
            transcript.SelectionStart = transcript.TextLength;
            transcript.ScrollToCaret();
        }

        private void SyncClockAndArt()
        {
            if (IsDisposed) return;
            if (portrait != null)
            {
                string pose = DateTime.UtcNow < showPoseUntil && !string.IsNullOrEmpty(reactionPose)
                    ? reactionPose : model.Sleeping ? "sleep" : model.FocusActive ? "read" : "idle";
                portrait.SetState(art(pose) ?? art("idle"), model.Name, model.Mood, model.BondTitle,
                    model.BondProgress, model.Bond);
            }
            if (dial != null && minutes != null && currentTab == 2)
                dial.SetState(model.FocusActive ? model.FocusStatus : string.Format("{0}:00", minutes.Value),
                    model.FocusActive ? "Focusing together" : "Minutes to focus",
                    model.FocusActive && model.FocusLengthSeconds > 0 ? Math.Max(0, Math.Min(1, model.FocusRemainingSeconds / (double)model.FocusLengthSeconds)) : 1);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            var usable = Screen.FromControl(this).WorkingArea;
            if (Width > usable.Width || Height > usable.Height)
            {
                MinimumSize = new Size(Math.Min(MinimumSize.Width, usable.Width), Math.Min(MinimumSize.Height, usable.Height));
                Size = new Size(Math.Min(Width, usable.Width), Math.Min(Height, usable.Height));
            }
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (timer == null || IsDisposed) return;
            timer.Enabled = Visible;
            if (Visible) SyncModel();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (e.CloseReason != CloseReason.UserClosing || e.Cancel || Modal) return;
            // Keep the open conversation and draft available until the desktop app exits.
            e.Cancel = true;
            Hide();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape) { Close(); return true; }
            if (keyData == (Keys.Control | Keys.Tab)) { ShowTab((currentTab + 1) % 3); return true; }
            if (keyData == (Keys.Control | Keys.Shift | Keys.Tab)) { ShowTab((currentTab + 2) % 3); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                model.Changed -= SyncModel;
                model.React -= React;
                timer.Dispose();
                tips.Dispose();
            }
            base.Dispose(disposing);
            if (disposing) { foreach (Font font in fonts) font.Dispose(); fonts.Clear(); }
        }

        private sealed class Portrait : Control
        {
            private Image image;
            private string name, mood, bondTitle;
            private int progress, bond;
            private readonly Font nameType, detailType, bondType;
            internal Portrait(JournalForm form)
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                BackColor = Green;
                nameType = form.MakeFont("Georgia", 21f, FontStyle.Bold);
                detailType = form.MakeFont("Segoe UI", 9.5f, FontStyle.Regular);
                bondType = form.MakeFont("Segoe UI", 10f, FontStyle.Bold);
                AccessibleRole = AccessibleRole.Graphic;
            }

            internal void SetState(Image pose, string who, string feeling, string rank, int pct, int score)
            {
                if (image == pose && who == name && feeling == mood && rank == bondTitle && progress == pct && bond == score) return;
                image = pose; name = who; mood = feeling; bondTitle = rank; progress = pct; bond = score;
                AccessibleName = string.Format("{0}, {1}. {2}, {3} bond.", name, mood, bondTitle, bond);
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                if (Width < 1 || Height < 1) return;
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float scale = g.DpiX / 96f;
                int margin = Math.Max(10, (int)(15 * scale));
                int textH = TextRenderer.MeasureText("Hg", detailType).Height;
                int nameH = TextRenderer.MeasureText("Hg", nameType).Height;
                int footerH = 3 * textH + 3 * margin + (int)(3 * scale);
                int foot = Math.Max(nameH + textH + margin, Height - footerH);
                int artTop = margin;
                int artSpan = Math.Max(1, foot - nameH - textH - margin - artTop);
                int artSize = Math.Max(1, Math.Min(Width + margin, artSpan));
                var artBox = new Rectangle((Width-artSize)/2, artTop + (artSpan-artSize)/2, artSize, artSize);
                Color light = Contrast ? SystemColors.HighlightText : Color.FromArgb(250, 243, 218);
                Color mint = Contrast ? light : Color.FromArgb(192, 221, 204);
                Color gold = Contrast ? light : Color.FromArgb(255, 190, 108);
                if (!Contrast)
                {
                    using (var wash = new LinearGradientBrush(ClientRectangle, Color.FromArgb(22, 65, 66), Color.FromArgb(37, 94, 82), 90f))
                        g.FillRectangle(wash, ClientRectangle);
                    using (var line = new Pen(Color.FromArgb(74, 124, 112), Math.Max(1, scale)))
                    {
                        float ring = artSize * .78f, x = Width / 2f - ring/2f, y = artBox.Top + artSize * .09f;
                        g.DrawEllipse(line, x, y, ring, ring);
                        g.DrawArc(line, x + ring * .06f, y + ring * .06f, ring * .88f, ring * .88f, 199, 87);
                    }
                    using (var brush = new SolidBrush(gold))
                    {
                        float[,] dots = { { .15f,.23f }, { .82f,.16f }, { .88f,.52f }, { .10f,.60f } };
                        for (int i = 0; i < 4; i++)
                        {
                            float cx = Width * dots[i,0], cy = artBox.Top + artSize*dots[i,1], r = (i % 2 == 0 ? 2f : 3.2f)*scale;
                            g.FillPolygon(brush, new[] { new PointF(cx,cy-r*1.6f),new PointF(cx+r,cy), new PointF(cx,cy+r*1.6f),new PointF(cx-r,cy) });
                        }
                    }
                }
                if (image != null)
                {
                    float ratio = Math.Min(artBox.Width / (float)image.Width, artBox.Height / (float)image.Height);
                    int w = Math.Max(1, (int)Math.Round(image.Width * ratio)), h = Math.Max(1, (int)Math.Round(image.Height * ratio));
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(image, new Rectangle(artBox.X+(artBox.Width-w)/2,artBox.Y+(artBox.Height-h)/2,w,h));
                }
                DrawLine(g, name, nameType, margin, foot-nameH-textH-margin/2, Width-2*margin, nameH, light);
                DrawLine(g, mood, detailType, margin, foot-textH-margin/2, Width-2*margin, textH, mint);
                using (var pen = new Pen(Contrast ? light : Color.FromArgb(96, 141, 124))) g.DrawLine(pen, margin, foot+margin/2, Width-margin, foot+margin/2);
                int yText = foot + margin;
                DrawLine(g, "Friendship", detailType, margin, yText, Width-2*margin, textH, mint);
                DrawLine(g, bondTitle, bondType, margin, yText+textH, Width-2*margin, textH+2, light);
                int lineY = yText + 2*textH + margin/2, lineW = Math.Max(1, Width-2*margin), thickness = Math.Max(2, (int)(4*scale));
                using (var track = new SolidBrush(Contrast ? SystemColors.GrayText : Color.FromArgb(74, 122, 108)))
                    g.FillRectangle(track, margin, lineY, lineW, thickness);
                using (var bar = new SolidBrush(gold))
                    g.FillRectangle(bar, margin, lineY, lineW * Math.Min(100, Math.Max(0, progress))/100f, thickness);
                DrawLine(g, bond + " bond", detailType, margin, lineY+thickness+3, lineW, textH, mint);
            }
        }

        private sealed class FocusDial : Control
        {
            private readonly Font clockType, captionType;
            private string time, caption;
            private double fraction;
            internal FocusDial(JournalForm form)
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                BackColor = Paper;
                clockType = form.MakeFont("Georgia", 19f, FontStyle.Regular);
                captionType = form.MakeFont("Segoe UI", 9f, FontStyle.Regular);
                AccessibleRole = AccessibleRole.Clock;
            }
            internal void SetState(string value, string label, double part)
            {
                if (time == value && caption == label && fraction == part) return;
                time = value; caption = label; fraction = part;
                AccessibleName = label + " " + value;
                Invalidate();
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                if (Width < 1 || Height < 1) return;
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float scale = g.DpiX/96f;
                int captionH = TextRenderer.MeasureText("Hg",captionType).Height + 4;
                int diameter = Math.Min(Math.Min(Width, Height-captionH)-(int)(12*scale), (int)(145*scale));
                if (diameter < 40*scale)
                {
                    TextRenderer.DrawText(g, (caption ?? "") + "   " + time, captionType, ClientRectangle, Ink,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                    return;
                }
                var circle = new Rectangle((Width-diameter)/2,(Height-captionH-diameter)/2,diameter,diameter);
                using (var track = new Pen(Border, Math.Max(2f,4f*scale))) g.DrawEllipse(track,circle);
                using (var run = new Pen(Green,Math.Max(2f,4f*scale)))
                {
                    run.StartCap = LineCap.Round; run.EndCap = LineCap.Round;
                    float angle = (float)(fraction*360);
                    if (angle >= 359.9f) g.DrawEllipse(run,circle);
                    else if (angle > 0) g.DrawArc(run,circle,-90,angle);
                }
                TextRenderer.DrawText(g, time ?? "", clockType, circle, Ink, TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
                TextRenderer.DrawText(g, caption ?? "", captionType, new Rectangle(0,circle.Bottom+2,Width,captionH), Muted,
                    TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
            }
        }

        private static void DrawLine(Graphics g, string value, Font type, int x, int y, int w, int h, Color color)
        {
            if (w < 1 || h < 1) return;
            TextRenderer.DrawText(g,value ?? "",type,new Rectangle(x,y,w,h),color,
                TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix);
        }

        // The native button supplies keyboard activation, accessibility and dialog navigation.
        private sealed class ActionTile : Button
        {
            private readonly string glyph;
            private bool over, down;
            internal ActionTile(string title, string glyph)
            {
                this.glyph = glyph;
                Text = title;
                AccessibleRole = AccessibleRole.PushButton;
                FlatStyle = FlatStyle.Flat;
                FlatAppearance.BorderSize = 0;
                BackColor = Card;
                ForeColor = Ink;
                Dock = DockStyle.Fill;
                Margin = new Padding(3);
                Cursor = Cursors.Hand;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }
            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); over = true; Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); over = false; down = false; Invalidate(); }
            protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); down = e.Button == MouseButtons.Left; Invalidate(); }
            protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); down = false; Invalidate(); }
            protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
            protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float scale = g.DpiX/96f;
                bool highlighted = over || down;
                Color surface = !highlighted ? Card : Contrast ? SystemColors.Highlight
                    : down ? Color.FromArgb(224, 232, 214) : Color.FromArgb(239, 242, 229);
                Color ink = Contrast && highlighted ? SystemColors.HighlightText : Ink;
                Color accent = Contrast ? ink : glyph == "fruit" || glyph == "heart" || glyph == "star" ? Orange : Green;
                using (var fill = new SolidBrush(surface)) g.FillRectangle(fill, ClientRectangle);
                if (Width < 2 || Height < 2) return;
                using (var line = new Pen(over && !Contrast ? Green : Border)) g.DrawRectangle(line, 0, 0, Width-1, Height-1);
                int glyphSize = Math.Min((int)(24*scale), Math.Max(0,Height-8));
                int inset = Width < 175*scale ? (int)(8*scale) : (int)(14*scale);
                var state = g.Save();
                g.TranslateTransform(inset, (Height-glyphSize)/2f);
                g.ScaleTransform(glyphSize/24f, glyphSize/24f);
                DrawGlyph(g, glyph, accent);
                g.Restore(state);
                int textX = inset + glyphSize + (int)(8*scale);
                var box = new Rectangle(textX, 2, Math.Max(0,Width-textX-inset/2), Math.Max(0,Height-4));
                TextRenderer.DrawText(g,Text,Font,box,ink,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|
                    TextFormatFlags.WordBreak|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix);
                if (Focused && ShowFocusCues)
                    ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-3,-3),ink,surface);
            }
            private static void DrawGlyph(Graphics g, string icon, Color color)
            {
                using (var pen = new Pen(color,1.65f))
                {
                    pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round; pen.LineJoin = LineJoin.Round;
                    switch (icon)
                    {
                        case "heart":
                            using (var path = new GraphicsPath())
                            {
                                path.AddBezier(12,20,10,18,3,14,3,9);
                                path.AddBezier(3,9,3,3,9,3,12,8);
                                path.AddBezier(12,8,15,3,21,3,21,9);
                                path.AddBezier(21,9,21,14,14,19,12,20);
                                g.DrawPath(pen,path);
                            }
                            break;
                        case "fruit":
                            g.DrawEllipse(pen,4,8,16,13);
                            g.DrawBezier(pen,11,8,10,2,15,2,18,3);
                            g.DrawBezier(pen,18,3,16,7,14,8,11,8);
                            g.DrawArc(pen,7,10,6,6,180,90);
                            break;
                        case "tea":
                            g.DrawArc(pen,3,8,15,11,0,180); g.DrawLine(pen,3,13,3,10);
                            g.DrawLine(pen,3,10,18,10); g.DrawLine(pen,18,10,18,13);
                            g.DrawBezier(pen,18,11,24,8,24,17,17,16);
                            g.DrawLine(pen,3,21,20,21);
                            g.DrawBezier(pen,8,7,11,5,7,4,9,2);
                            g.DrawBezier(pen,13,7,16,5,12,4,14,2);
                            break;
                        case "book":
                            g.DrawBezier(pen,3,5,7,4,9,5,12,7); g.DrawBezier(pen,12,7,15,5,18,4,21,5);
                            g.DrawLines(pen,new[]{new Point(21,5),new Point(21,18)});
                            g.DrawBezier(pen,21,18,17,17,15,18,12,20); g.DrawBezier(pen,12,20,9,18,7,17,3,18);
                            g.DrawLine(pen,3,18,3,5); g.DrawLine(pen,12,7,12,20);
                            break;
                        case "moon":
                            g.DrawBezier(pen,15,3,4,1,1,16,10,20); g.DrawBezier(pen,10,20,14,22,19,19,21,16);
                            g.DrawBezier(pen,21,16,12,18,8,8,15,3);
                            break;
                        case "lantern":
                            g.DrawArc(pen,8,2,8,8,180,180);
                            g.DrawLines(pen, new[] { new Point(5,9), new Point(8,6), new Point(16,6), new Point(19,9), new Point(5,9) });
                            g.DrawLines(pen, new[] { new Point(6,10), new Point(7,20), new Point(17,20), new Point(18,10) });
                            g.DrawLine(pen,5,21,19,21);
                            g.DrawEllipse(pen,10,12,4,6);
                            break;
                        case "atlas":
                            var stars = new[] {new Point(3,15),new Point(8,6),new Point(15,9),new Point(19,5)};
                            g.DrawLines(pen,stars); g.DrawLine(pen,8,6,12,18);
                            foreach (Point p in stars) g.DrawEllipse(pen,p.X-1.5f,p.Y-1.5f,3,3);
                            g.DrawEllipse(pen,10.5f,16.5f,3,3);
                            break;
                        default:
                            var points = new PointF[10];
                            for (int i = 0; i < points.Length; i++)
                            {
                                double angle = -Math.PI/2 + i*Math.PI/5, r = i%2 == 0 ? 9.5 : 4;
                                points[i] = new PointF(12+(float)(r*Math.Cos(angle)),12+(float)(r*Math.Sin(angle)));
                            }
                            g.DrawPolygon(pen,points); break;
                    }
                }
            }
        }
    }
}
