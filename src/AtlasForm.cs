using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DeskPet
{
    internal sealed class StarChart
    {
        internal readonly string Name;
        internal readonly string Note;
        internal readonly PointF[] Stars;
        internal readonly int[] Route;

        private StarChart(string name, string note, float[] xy, params int[] route)
        {
            Name = name;
            Note = note;
            Stars = new PointF[xy.Length / 2];
            for (int i = 0; i < Stars.Length; i++)
                Stars[i] = new PointF(xy[i * 2], xy[i * 2 + 1]);
            Route = route;
        }

        // Coordinates use a fixed-aspect sky plate so every chart retains its shape.
        internal static readonly StarChart[] All =
        {
            new StarChart("The Teacup", "“That's my favourite mug. Someone even drew the little handle.”",
                new float[] { .19f,.32f, .31f,.76f, .62f,.76f, .73f,.32f, .86f,.36f, .80f,.58f }, 0,1,2,3,4,5),
            new StarChart("The Kite", "“Tie a wish to the tail and let the night wind take it.”",
                new float[] { .46f,.12f, .71f,.34f, .51f,.65f, .27f,.38f, .60f,.84f }, 0,1,2,3,0,2,4),
            new StarChart("The Sailboat", "“I wonder who taught a paper boat to sail that high.”",
                new float[] { .13f,.61f, .81f,.61f, .67f,.82f, .29f,.82f, .52f,.18f, .52f,.61f }, 0,1,2,3,0,4,5),
            new StarChart("The Little Fox", "“I think I knew that fox once. The scarf looks familiar.”",
                new float[] { .19f,.19f, .42f,.38f, .60f,.38f, .82f,.19f, .72f,.60f, .51f,.83f, .29f,.60f }, 0,1,2,3,4,5,6,0),
            new StarChart("The Lantern", "“A light for anyone still looking for the way home.”",
                new float[] { .49f,.12f, .68f,.35f, .62f,.72f, .49f,.88f, .36f,.72f, .30f,.35f }, 0,1,2,3,4,5,0,3),
            new StarChart("The Observatory", "“Look. That last star is right where our desk should be.”",
                new float[] { .16f,.66f, .33f,.32f, .50f,.15f, .69f,.32f, .84f,.66f, .73f,.84f, .27f,.84f }, 0,1,2,3,4,0,6,5,4)
        };
    }

    internal enum AtlasPhase { Watching, Tracing, Complete }

    internal sealed class AtlasRound
    {
        internal readonly StarChart Chart;
        // Index is the printed number minus one; value is the star at that number.
        internal readonly int[] Keys;
        internal AtlasPhase Phase { get; private set; }
        internal int Traced { get; private set; }
        internal int Visible { get; private set; }
        private int elapsed;
        internal const int Lead = 480, Step = 750, Hold = 1000;

        internal AtlasRound(StarChart chart, Random random)
        {
            Chart = chart;
            Keys = new int[chart.Stars.Length];
            for (int i = 0; i < Keys.Length; i++) Keys[i] = i;
            for (int i = Keys.Length - 1; i > 0; i--)
            {
                int j = random.Next(i + 1), item = Keys[i];
                Keys[i] = Keys[j];
                Keys[j] = item;
            }
            Replay();
        }

        internal void Replay()
        {
            Phase = AtlasPhase.Watching;
            elapsed = Traced = Visible = 0;
        }

        internal void Advance(int milliseconds)
        {
            if (Phase != AtlasPhase.Watching || milliseconds <= 0) return;
            elapsed += Math.Min(milliseconds, 60000);
            Visible = elapsed < Lead ? 0 : Math.Min(Chart.Route.Length, 1 + (elapsed - Lead) / Step);
            if (elapsed >= Lead + (Chart.Route.Length - 1) * Step + Hold)
                Phase = AtlasPhase.Tracing;
        }

        internal bool Pick(int star)
        {
            if (Phase != AtlasPhase.Tracing || star != Chart.Route[Traced]) return false;
            if (++Traced == Chart.Route.Length) Phase = AtlasPhase.Complete;
            return true;
        }
    }

    internal sealed class AtlasForm : Form
    {
        private readonly Companion model;
        private readonly Random random = new Random();
        private readonly ComboBox charts = new ComboBox();
        private readonly Label hint = new Label(), album = new Label();
        private readonly Button replay = new Button(), next = new Button();
        private readonly SkyPlate plate = new SkyPlate();
        private readonly Timer timer = new Timer();
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private long previous;
        private bool active;
        private AtlasRound round;
        private static readonly Color Ink = Color.FromArgb(29, 56, 61);
        private readonly Font headingFont = new Font("Georgia", 21, FontStyle.Bold);
        private readonly Font bodyFont = new Font("Segoe UI", 10);

        internal AtlasForm(Companion model)
        {
            this.model = model;
            UpdateWindowTitle();
            model.Changed += UpdateWindowTitle;
            AccessibleName = "Star atlas";
            Font = bodyFont;
            BackColor = Color.FromArgb(249, 246, 235);
            ForeColor = Ink;
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(592, 445);
            MinimumSize = new Size(440, 400);
            KeyPreview = true;
            ShowInTaskbar = false;

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(17, 10, 17, 12) };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 35));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 39));
            Controls.Add(layout);

            var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
            header.Controls.Add(new Label { Text = "Star atlas", Dock = DockStyle.Fill, Font = headingFont, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
            album.Dock = DockStyle.Fill;
            album.TextAlign = ContentAlignment.MiddleRight;
            header.Controls.Add(album, 1, 0);
            layout.Controls.Add(header, 0, 0);

            charts.DropDownStyle = ComboBoxStyle.DropDownList;
            charts.Dock = DockStyle.Fill;
            charts.AccessibleName = "Choose a constellation";
            foreach (StarChart chart in StarChart.All) charts.Items.Add(chart.Name);
            charts.SelectedIndexChanged += delegate { SelectChart(); };
            layout.Controls.Add(charts, 0, 1);

            plate.Dock = DockStyle.Fill;
            plate.Choose += Pick;
            layout.Controls.Add(plate, 0, 2);
            hint.Dock = DockStyle.Fill;
            hint.TextAlign = ContentAlignment.MiddleLeft;
            layout.Controls.Add(hint, 0, 3);

            var buttons = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty };
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            StyleButton(replay, "Watch again", false);
            StyleButton(next, "Next chart", true);
            replay.Click += delegate { Replay(); };
            next.Click += delegate { charts.SelectedIndex = (charts.SelectedIndex + 1) % StarChart.All.Length; };
            buttons.Controls.Add(replay, 0, 0);
            buttons.Controls.Add(next, 1, 0);
            layout.Controls.Add(buttons, 0, 4);

            int first = 0;
            while (first < StarChart.All.Length && (model.ChartMask & (1 << first)) != 0) first++;
            charts.SelectedIndex = first % StarChart.All.Length;
            Activated += delegate { active = true; previous = clock.ElapsedMilliseconds; };
            Deactivate += delegate { active = false; };
            Shown += delegate { plate.Focus(); };
            timer.Interval = 45;
            timer.Tick += OnTick;
            timer.Start();
        }

        private static void StyleButton(Button button, string text, bool dark)
        {
            button.Text = text;
            button.Dock = DockStyle.Fill;
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderColor = Ink;
            button.BackColor = dark ? Ink : Color.FromArgb(249, 246, 235);
            button.ForeColor = dark ? Color.White : Ink;
            button.Cursor = Cursors.Hand;
        }

        private void UpdateWindowTitle()
        {
            Text = "Star atlas · " + model.Name;
        }

        private void SelectChart()
        {
            round = new AtlasRound(StarChart.All[charts.SelectedIndex], random);
            Replay();
        }

        private void Replay()
        {
            round.Replay();
            plate.Round = round;
            plate.Mistake = -1;
            plate.Invalidate();
            hint.Text = "Watch the stars light up in order. Then trace the same path.";
            UpdateAlbum();
            previous = clock.ElapsedMilliseconds;
            if (Visible) plate.Focus();
        }

        private void UpdateAlbum()
        {
            int count = 0;
            for (int i = 0; i < StarChart.All.Length; i++)
                if ((model.ChartMask & (1 << i)) != 0) count++;
            album.Text = count + " / " + StarChart.All.Length + " charts recorded";
        }

        private void OnTick(object sender, EventArgs e)
        {
            long now = clock.ElapsedMilliseconds;
            int dt = (int)Math.Min(150, now - previous);
            previous = now;
            if (!active || round == null) return;
            var phase = round.Phase;
            int old = round.Visible;
            round.Advance(dt);
            if (phase != round.Phase) ExplainTrace();
            if (round.Visible != old || phase != round.Phase) plate.Invalidate();
            if (plate.Mistake >= 0 && now >= plate.ClearMistakeAt)
            {
                plate.Mistake = -1;
                plate.Invalidate();
            }
        }

        private void ExplainTrace()
        {
            hint.Text = "Your turn. Click a star or press its number.  " + round.Traced + " / " + round.Chart.Route.Length;
        }

        private void Pick(int star)
        {
            if (round.Phase != AtlasPhase.Tracing) return;
            if (!round.Pick(star))
            {
                plate.Mistake = star;
                plate.ClearMistakeAt = clock.ElapsedMilliseconds + 550;
                hint.Text = "That star comes later. Try another, or choose Watch again for a reminder.";
            }
            else if (round.Phase == AtlasPhase.Complete)
            {
                plate.Mistake = -1;
                model.ChartSolved(charts.SelectedIndex);
                hint.Text = round.Chart.Note;
                UpdateAlbum();
            }
            else { plate.Mistake = -1; ExplainTrace(); }
            plate.Invalidate();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape && !charts.DroppedDown) { Close(); return true; }
            if (!charts.DroppedDown && round != null)
            {
                int key = (int)keyData;
                int digit = key >= (int)Keys.NumPad1 && key <= (int)Keys.NumPad9
                    ? key - (int)Keys.NumPad1 : key - (int)Keys.D1;
                if (digit >= 0 && digit < round.Keys.Length)
                {
                    Pick(round.Keys[digit]); return true;
                }
                if (keyData == Keys.R) { Replay(); return true; }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { model.Changed -= UpdateWindowTitle; timer.Dispose(); }
            base.Dispose(disposing);
            if (disposing) { headingFont.Dispose(); bodyFont.Dispose(); }
        }

        private sealed class SkyPlate : Control
        {
            internal AtlasRound Round;
            internal int Mistake = -1;
            internal long ClearMistakeAt;
            internal event Action<int> Choose;
            private readonly Font number = new Font("Segoe UI", 10, FontStyle.Bold);
            private static readonly Color Gold = Color.FromArgb(255, 202, 112);
            private static readonly Color Sea = Color.FromArgb(132, 218, 210);

            internal SkyPlate()
            {
                DoubleBuffered = true;
                ResizeRedraw = true;
                TabStop = true;
                AccessibleName = "Constellation stars. Press number keys to trace the path.";
                Cursor = Cursors.Hand;
            }

            private PointF At(int i)
            {
                float width = Math.Min(Width - 36, (Height - 22) * 1.94f);
                width = Math.Max(10, width);
                float height = width / 1.94f;
                PointF p = Round.Chart.Stars[i];
                return new PointF((Width-width)/2 + p.X*width, (Height-height)/2 + p.Y*height);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                if (Width < 2 || Height < 2) return;
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var sky = new LinearGradientBrush(ClientRectangle, Color.FromArgb(23,32,55), Color.FromArgb(32,64,74), 31f))
                    g.FillRectangle(sky, ClientRectangle);
                using (var dots = new SolidBrush(Color.FromArgb(110, 174, 197, 200)))
                {
                    for (int i = 0; i < 53; i++)
                    {
                        float x = ((i*331+17)%997)/997f*Width, y = ((i*i*73+11)%701)/701f*Height;
                        float size = i%6 == 0 ? 2f : 1f;
                        g.FillEllipse(dots, x, y, size, size);
                    }
                }
                if (Round == null) return;
                int n = Round.Phase == AtlasPhase.Watching ? Round.Visible : Round.Traced;
                var route = Round.Chart.Route;
                using (var halo = new Pen(Color.FromArgb(40, Gold), 7f))
                using (var line = new Pen(Gold, 2f))
                    for (int i = 1; i < n; i++)
                    {
                        PointF a = At(route[i-1]), b = At(route[i]);
                        g.DrawLine(halo, a, b);
                        g.DrawLine(line, a, b);
                    }
                float r = Math.Max(9, Math.Min(14, Height/17f));
                for (int i = 0; i < Round.Keys.Length; i++)
                {
                    int star = Round.Keys[i];
                    PointF p = At(star);
                    bool latest = n > 0 && route[n-1] == star;
                    bool seen = Array.IndexOf(route, star, 0, n) >= 0;
                    Color c = star == Mistake ? Color.FromArgb(255, 154, 145) : seen ? Gold : Sea;
                    using (var glow = new SolidBrush(Color.FromArgb(latest ? 70 : 23, c)))
                        g.FillEllipse(glow, p.X-r-4,p.Y-r-4,2*r+8,2*r+8);
                    using (var fill = new SolidBrush(latest ? c : Color.FromArgb(32,50,68)))
                        g.FillEllipse(fill, p.X-r,p.Y-r,2*r,2*r);
                    using (var pen = new Pen(c, latest ? 2.4f : 1.3f))
                        g.DrawEllipse(pen, p.X-r,p.Y-r,2*r,2*r);
                    TextRenderer.DrawText(g, (i+1).ToString(), number,
                        Rectangle.Round(new RectangleF(p.X-r-2,p.Y-r-2,2*r+4,2*r+4)),
                        latest ? Color.FromArgb(32,43,59) : Color.White,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (Round == null || e.Button != MouseButtons.Left) return;
                Focus();
                float closest = (float)Math.Pow(Math.Max(15, Math.Min(21, Height/12f)), 2);
                int nearest = -1;
                for (int i = 0; i < Round.Chart.Stars.Length; i++)
                {
                    PointF p = At(i);
                    float dx = e.X-p.X, dy = e.Y-p.Y, d = dx*dx+dy*dy;
                    if (d < closest) { closest = d; nearest = i; }
                }
                if (nearest >= 0 && Choose != null) Choose(nearest);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) number.Dispose();
                base.Dispose(disposing);
            }
        }
    }
}
