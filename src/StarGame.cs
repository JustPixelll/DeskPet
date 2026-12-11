using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace DeskPet
{
    internal enum StarKind { Star, Sunstar, Cloud }

    internal sealed class FallingStar
    {
        internal StarKind Kind;
        internal float X, Y, Speed;
        internal double Spin;
    }

    // Coordinates stay in the same logical playfield when the window changes size.
    internal sealed class StarRound
    {
        internal const float Width = 620, Height = 490, CatchY = 397;
        internal const double Duration = 40;
        internal const float HalfBasket = 20;
        internal readonly List<FallingStar> Items = new List<FallingStar>();
        private readonly Random random;
        private double nextSpawn;
        private int lastSpawnedCloud = -5, spawned;
        internal float PlayerX { get; private set; }
        internal double Elapsed { get; private set; }
        internal int Score { get; private set; }
        internal int Caught { get; private set; }
        internal int Streak { get; private set; }
        internal int BestStreak { get; private set; }
        internal bool Finished { get { return Elapsed >= Duration; } }
        internal int Multiplier { get { return 1 + Math.Min(2, Streak / 4); } }

        // A visual effect belongs to the window; game rules and timing remain independent.
        internal event Action<float, float, StarKind, int> Catch;

        internal StarRound(Random randomSource)
        {
            random = randomSource;
            Reset();
        }

        internal void Reset()
        {
            PlayerX = Width / 2;
            Elapsed = 0;
            Score = Caught = Streak = BestStreak = spawned = 0;
            lastSpawnedCloud = -5;
            Items.Clear();
            nextSpawn = .12;
        }

        internal void Advance(double seconds, float desiredX)
        {
            if (Finished || seconds <= 0) return;
            seconds = Math.Min(seconds, Duration - Elapsed);
            // Small steps give the catcher the same reach at low and high frame rates.
            while (seconds > .0000001)
            {
                double step = Math.Min(.04, seconds);
                MoveFrame(step, desiredX);
                seconds -= step;
            }
            if (Duration - Elapsed < .000001) Elapsed = Duration;
        }

        private void MoveFrame(double dt, float desiredX)
        {
            Elapsed += dt;
            float limit = (float)(515 * dt);
            float destination = Math.Max(44, Math.Min(Width - 44, desiredX));
            float previousX = PlayerX;
            PlayerX += Math.Max(-limit, Math.Min(limit, destination - PlayerX));
            nextSpawn -= dt;
            if (nextSpawn <= 0 && Elapsed < Duration - 2.4)
            {
                Spawn();
                nextSpawn += (.92 - .19 * Elapsed / Duration) + random.NextDouble() * .23;
            }

            for (int i = Items.Count - 1; i >= 0; i--)
            {
                FallingStar item = Items[i];
                float previousY = item.Y;
                item.Y += (float)(item.Speed * dt);
                if (previousY < CatchY && item.Y >= CatchY)
                {
                    float t = (CatchY - previousY) / (item.Y - previousY);
                    float crossingX = previousX + (PlayerX - previousX) * t;
                    if (Math.Abs(item.X - crossingX) <= HalfBasket + 6)
                    {
                        Collect(item);
                        Items.RemoveAt(i);
                        continue;
                    }
                    if (item.Kind != StarKind.Cloud) Streak = 0;
                }
                if (item.Y > Height + 20) Items.RemoveAt(i);
            }
        }

        private void Spawn()
        {
            double roll = random.NextDouble();
            StarKind kind = StarKind.Star;
            if (Elapsed > 6 && roll < .18 && spawned - lastSpawnedCloud > 2)
            {
                kind = StarKind.Cloud;
                lastSpawnedCloud = spawned;
            }
            else if (roll > .82) kind = StarKind.Sunstar;
            spawned++;
            float x = 48 + (float)random.NextDouble() * (Width - 96);
            if (kind == StarKind.Cloud)
            {
                // Keep a raincloud away from nearby stars that arrive at the basket together.
                foreach (FallingStar existing in Items)
                    if (existing.Y < 175 && Math.Abs(existing.X - x) < 70)
                    {
                        x = existing.X < Width / 2 ? Math.Min(Width - 48, existing.X + 94)
                                                   : Math.Max(48, existing.X - 94);
                    }
            }
            float speed = (float)(119 + Elapsed * .67 + random.NextDouble() * 18);
            Items.Add(new FallingStar { Kind = kind, X = x, Y = 77, Speed = speed, Spin = random.NextDouble() * 6.28 });
        }

        private void Collect(FallingStar item)
        {
            int before = Score;
            if (item.Kind == StarKind.Cloud)
            {
                Streak = 0;
                Score = Math.Max(0, Score - 10);
            }
            else
            {
                ++Caught;
                ++Streak;
                BestStreak = Math.Max(BestStreak, Streak);
                Score += (item.Kind == StarKind.Sunstar ? 25 : 10) * Multiplier;
            }
            var listener = Catch;
            if (listener != null) listener(item.X, CatchY - 5, item.Kind, Score - before);
        }
    }

    internal sealed class StarGame : Form
    {
        private enum ScreenMode { Welcome, Playing, Paused, Results }
        private sealed class Spark
        {
            internal float X, Y;
            internal double Life;
            internal int Value;
            internal StarKind Kind;
        }

        private readonly Companion companion;
        private readonly Func<string, Image> art;
        private readonly StarRound round = new StarRound(new Random());
        private readonly List<Spark> sparks = new List<Spark>();
        private readonly Timer timer = new Timer();
        private readonly Stopwatch clock = new Stopwatch();
        private readonly Font heading = new Font("Segoe UI", 41, FontStyle.Bold, GraphicsUnit.Pixel);
        private readonly Font number = new Font("Segoe UI", 27, FontStyle.Bold, GraphicsUnit.Pixel);
        private readonly Font strong = new Font("Segoe UI", 16, FontStyle.Bold, GraphicsUnit.Pixel);
        private readonly Font normal = new Font("Segoe UI", 15, FontStyle.Regular, GraphicsUnit.Pixel);
        private readonly Font small = new Font("Segoe UI", 13, FontStyle.Regular, GraphicsUnit.Pixel);
        private readonly Font caption = new Font("Segoe UI", 11, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Color Ink = Color.FromArgb(21, 37, 61);
        private static readonly Color Paper = Color.FromArgb(250, 244, 224);
        private static readonly Color Mint = Color.FromArgb(143, 226, 205);
        private static readonly Color Muted = Color.FromArgb(181, 203, 210);
        private static readonly Color Gold = Color.FromArgb(255, 213, 123);
        private static readonly RectangleF Primary = new RectangleF(170, 333, 280, 45);
        private static readonly RectangleF PauseButton = new RectangleF(523, 17, 74, 36);
        private ScreenMode mode = ScreenMode.Welcome;
        private bool left, right, usingMouse, commandHeld, basketFacesLeft;
        private float mouseX = StarRound.Width / 2, keyTarget = StarRound.Width / 2;
        private PointF pointer = new PointF(-100, -100);
        private double lastUpdate, sceneryClock, catchGlow;
        private bool record;
        private readonly PointF[] stars = new PointF[48];

        internal StarGame(Companion model, Func<string, Image> art)
        {
            companion = model;
            this.art = art;
            RefreshResident();
            AccessibleDescription = "Enter to start a 40-second round. Move with the mouse or arrow keys.";
            companion.Changed += RefreshResident;
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(690, 565);
            MinimumSize = new Size(450, 435);
            BackColor = Ink;
            KeyPreview = true;
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw, true);
            var locations = new Random(73);
            for (int i = 0; i < stars.Length; ++i)
                stars[i] = new PointF((float)locations.NextDouble() * StarRound.Width, 70 + (float)locations.NextDouble() * 265);
            timer.Interval = 16;
            timer.Tick += Animate;
            round.Catch += OnCatch;
        }

        private void RefreshResident()
        {
            Text = "Starcatch  •  " + (mode == ScreenMode.Welcome ? "" : mode.ToString() + "  •  ") + companion.Name;
            AccessibleName = "Starcatch with " + companion.Name;
            Invalidate();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            clock.Start();
            lastUpdate = clock.Elapsed.TotalSeconds;
            timer.Start();
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (mode == ScreenMode.Playing) Pause();
            timer.Stop();
            commandHeld = false;
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            if (clock.IsRunning)
            {
                lastUpdate = clock.Elapsed.TotalSeconds;
                timer.Start();
            }
        }

        private void OnCatch(float x, float y, StarKind kind, int value)
        {
            sparks.Add(new Spark { X = x, Y = y, Life = .8, Kind = kind, Value = value });
            catchGlow = .3;
        }

        private void Animate(object sender, EventArgs e)
        {
            double now = clock.Elapsed.TotalSeconds;
            double dt = Math.Max(0, Math.Min(.15, now - lastUpdate));
            lastUpdate = now;
            sceneryClock += dt;
            if (mode == ScreenMode.Playing)
            {
                if (!usingMouse)
                    keyTarget = Math.Max(44, Math.Min(StarRound.Width - 44, keyTarget + ((right ? 1 : 0) - (left ? 1 : 0)) * (float)(465 * dt)));
                round.Advance(dt, usingMouse ? mouseX : keyTarget);
                for (int i = sparks.Count - 1; i >= 0; --i)
                {
                    sparks[i].Life -= dt;
                    if (sparks[i].Life <= 0) sparks.RemoveAt(i);
                }
                catchGlow = Math.Max(0, catchGlow - dt);
                if (round.Finished)
                {
                    ChangeMode(ScreenMode.Results);
                    record = round.Score > companion.BestScore;
                    companion.FinishGame(round.Score);
                }
            }
            Invalidate();
        }

        private void ChangeMode(ScreenMode next)
        {
            mode = next;
            RefreshResident();
            AccessibleDescription = next == ScreenMode.Playing ? "Move with the mouse or arrow keys. Press Space to pause."
                : next == ScreenMode.Paused ? "Paused. Enter resumes and Escape closes."
                : "Final score " + round.Score + ". Enter plays again and Escape closes.";
        }

        private void Pause()
        {
            left = right = usingMouse = false;
            keyTarget = round.PlayerX;
            ChangeMode(ScreenMode.Paused);
            Invalidate();
        }

        private void PrimaryAction()
        {
            if (mode == ScreenMode.Playing) return;
            if (mode != ScreenMode.Paused)
            {
                round.Reset();
                sparks.Clear();
                catchGlow = 0;
            }
            keyTarget = round.PlayerX;
            left = right = usingMouse = false;
            ChangeMode(ScreenMode.Playing);
            lastUpdate = clock.Elapsed.TotalSeconds;
            Invalidate();
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys k = keyData & Keys.KeyCode;
            return k == Keys.Left || k == Keys.Right || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            bool isLeft = e.KeyCode == Keys.Left || e.KeyCode == Keys.A;
            bool isRight = e.KeyCode == Keys.Right || e.KeyCode == Keys.D;
            if (isLeft || isRight)
            {
                if (mode == ScreenMode.Playing)
                {
                    if (usingMouse) keyTarget = round.PlayerX;
                    usingMouse = false;
                    if (isLeft) left = true;
                    if (isRight) right = true;
                }
            }
            else if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter || e.KeyCode == Keys.Escape || e.KeyCode == Keys.P)
            {
                if (!commandHeld)
                {
                    commandHeld = true;
                    if (mode == ScreenMode.Playing)
                    {
                        if (e.KeyCode == Keys.Escape || e.KeyCode == Keys.P || e.KeyCode == Keys.Space) Pause();
                    }
                    else if (e.KeyCode == Keys.Escape) Close();
                    else if (e.KeyCode != Keys.P || mode == ScreenMode.Paused) PrimaryAction();
                }
            }
            else return;
            e.Handled = true;
            e.SuppressKeyPress = true;
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.A) left = false;
            if (e.KeyCode == Keys.Right || e.KeyCode == Keys.D) right = false;
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter || e.KeyCode == Keys.Escape || e.KeyCode == Keys.P)
                commandHeld = false;
        }

        private float ScaleFactor { get { return Math.Max(.01f, Math.Min(ClientSize.Width / StarRound.Width, ClientSize.Height / StarRound.Height)); } }
        private PointF Offset
        {
            get { return new PointF((ClientSize.Width - StarRound.Width * ScaleFactor) / 2, (ClientSize.Height - StarRound.Height * ScaleFactor) / 2); }
        }
        private PointF ToField(Point position)
        {
            PointF o = Offset;
            float s = ScaleFactor;
            return new PointF((position.X - o.X) / s, (position.Y - o.Y) / s);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            pointer = ToField(e.Location);
            if (mode == ScreenMode.Playing && pointer.Y >= 60 && pointer.Y <= StarRound.Height && pointer.X >= 0 && pointer.X <= StarRound.Width)
            {
                usingMouse = true;
                mouseX = pointer.X;
            }
            Cursor = (mode == ScreenMode.Playing ? PauseButton : Primary).Contains(pointer) ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            pointer = new PointF(-100, -100);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            PointF point = ToField(e.Location);
            if (mode == ScreenMode.Playing && PauseButton.Contains(point)) Pause();
            else if (mode != ScreenMode.Playing && Primary.Contains(point)) PrimaryAction();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.Clear(Ink);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            GraphicsState saved = g.Save();
            PointF o = Offset;
            g.TranslateTransform(o.X, o.Y);
            g.ScaleTransform(ScaleFactor, ScaleFactor);
            g.SetClip(new RectangleF(0, 0, StarRound.Width, StarRound.Height));
            DrawSky(g);
            if (mode == ScreenMode.Playing) DrawField(g);
            else DrawCard(g);
            g.Restore(saved);
        }

        private static void TextAt(Graphics g, string text, Font font, Color color, float x, float y)
        {
            using (var b = new SolidBrush(color)) g.DrawString(text, font, b, x, y);
        }

        private static void Center(Graphics g, string text, Font font, Color color, float x, float y)
        {
            using (var b = new SolidBrush(color))
            using (var f = new StringFormat { Alignment = StringAlignment.Center })
                g.DrawString(text, font, b, x, y, f);
        }

        private static void Rounded(Graphics g, RectangleF r, float rad, Color fill, Color outline)
        {
            float d = rad * 2;
            using (var path = new GraphicsPath())
            {
                path.AddArc(r.Left, r.Top, d, d, 180, 90);
                path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
                path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
                path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90); path.CloseFigure();
                using (var b = new SolidBrush(fill)) g.FillPath(b, path);
                if (outline.A > 0) using (var pen = new Pen(outline, 1)) g.DrawPath(pen, path);
            }
        }

        private static void Star(Graphics g, float x, float y, float outer, float inner, int points, double angle, Color fill)
        {
            var vertices = new PointF[points * 2];
            for (int j = 0; j < vertices.Length; ++j)
            {
                double a = angle + j * Math.PI / points;
                float r = (j % 2 == 0 ? outer : inner);
                vertices[j] = new PointF(x + (float)Math.Cos(a) * r, y + (float)Math.Sin(a) * r);
            }
            using (var b = new SolidBrush(fill)) g.FillPolygon(b, vertices);
        }

        private void DrawSky(Graphics g)
        {
            var bounds = new Rectangle(0, 0, 620, 490);
            using (var gradient = new LinearGradientBrush(bounds, Color.FromArgb(27, 38, 65), Color.FromArgb(65, 103, 113), 90f))
                g.FillRectangle(gradient, bounds);
            // Slow twinkle, one crescent and distant roof silhouettes leave falling objects unmistakable.
            for (int i = 0; i < stars.Length; ++i)
            {
                PointF p = stars[i];
                int alpha = 54 + (int)(26 * (1 + Math.Sin(i * 2.3 + sceneryClock * .8)));
                using (var b = new SolidBrush(Color.FromArgb(alpha, Paper))) g.FillEllipse(b, p.X, p.Y, i % 4 == 0 ? 2.6f : 1.5f, i % 4 == 0 ? 2.6f : 1.5f);
            }
            using (var crescent = new GraphicsPath())
            {
                crescent.AddBezier(535, 86, 519, 115, 549, 137, 566, 111);
                crescent.AddBezier(566, 111, 547, 121, 531, 103, 535, 86);
                using (var fill = new SolidBrush(Color.FromArgb(173, 240, 216, 167))) g.FillPath(fill, crescent);
            }
            using (var ridge = new GraphicsPath())
            {
                ridge.AddLine(-8, 491, -8, 393);
                ridge.AddBezier(-8, 393, 68, 357, 91, 355, 160, 391);
                ridge.AddBezier(160, 391, 239, 428, 278, 306, 375, 357);
                ridge.AddBezier(375, 357, 464, 411, 510, 325, 628, 348);
                ridge.AddLine(628, 348, 628, 491); ridge.CloseFigure();
                using (var b = new SolidBrush(Color.FromArgb(54, 84, 100))) g.FillPath(b, ridge);
            }
            using (var skyline = new SolidBrush(Color.FromArgb(36, 61, 77)))
            using (var windows = new SolidBrush(Color.FromArgb(180, 235, 190, 132)))
            {
                for (int i = 0; i < 19; i++)
                {
                    int x = i * 36 - 12, roof = 406 + (i * 37 % 32);
                    g.FillRectangle(skyline, x, roof, 33, 490 - roof);
                    if (i % 3 != 1) g.FillPolygon(skyline, new[] { new Point(x - 2, roof + 1), new Point(x + 16, roof - 11), new Point(x + 35, roof + 1) });
                    for (int j = 0; j < 3; j++) if ((i + j) % 3 != 0) g.FillRectangle(windows, x + 5 + j * 9, roof + 9, 3, 5);
                }
            }
            using (var ledge = new SolidBrush(Color.FromArgb(26, 44, 60))) g.FillRectangle(ledge, 0, 451, 620, 39);
            using (var edge = new Pen(Color.FromArgb(116, 153, 154), 2)) g.DrawLine(edge, 0, 451, 620, 451);
        }

        private void DrawField(Graphics g)
        {
            bool hare = companion.PetId == "hare";
            float size = hare ? 119f : 145f;
            float basketX = hare ? .50f : .73f;
            float basketY = hare ? .75f : .62f;
            // Keep the rim on the same catch line for both residents. The smaller hare stands on a field case.
            if (round.PlayerX < 93) basketFacesLeft = true;
            if (round.PlayerX > StarRound.Width - 93) basketFacesLeft = false;
            float bob = (float)(Math.Sin(sceneryClock * 3.25) * 1.15);
            float top = StarRound.CatchY - size * basketY + bob;
            if (hare)
            {
                float caseTop = StarRound.CatchY + size * (.967f - basketY);
                Rounded(g, new RectangleF(round.PlayerX-33, caseTop, 66, 451-caseTop), 4,
                    Color.FromArgb(100, 64, 57), Color.FromArgb(55, 42, 48));
                using (var trim = new Pen(Color.FromArgb(210, 162, 101), 2))
                {
                    g.DrawLine(trim, round.PlayerX-32, caseTop+6, round.PlayerX+32, caseTop+6);
                    g.DrawLine(trim, round.PlayerX-22, caseTop+1, round.PlayerX-22, 450);
                    g.DrawLine(trim, round.PlayerX+22, caseTop+1, round.PlayerX+22, 450);
                }
            }
            float anchor = basketFacesLeft ? 1f-basketX : basketX;
            float leftEdge = round.PlayerX - size * anchor;
            var sprite = g.Save();
            if (basketFacesLeft)
            {
                g.TranslateTransform(leftEdge + size, top);
                g.ScaleTransform(-1, 1);
            }
            else g.TranslateTransform(leftEdge, top);
            DrawSprite(g, art("play"), new RectangleF(0, 0, size, size));
            g.Restore(sprite);
            if (catchGlow > 0)
                using (var flash = new Pen(Color.FromArgb((int)(210 * catchGlow / .3), Gold), 2))
                    g.DrawArc(flash, round.PlayerX - 17, StarRound.CatchY - 2 + bob, 34, 7, 0, 180);
            foreach (FallingStar item in round.Items)
                DrawDrop(g, item.Kind, item.X, item.Y, sceneryClock + item.Spin);
            foreach (Spark spark in sparks)
            {
                float age = (float)(.8 - spark.Life), y = spark.Y - 38 * age;
                Color tone = spark.Kind == StarKind.Cloud ? Color.FromArgb(195, 209, 240) : Gold;
                int a = Math.Min(255, (int)(spark.Life * 550));
                Center(g, spark.Value > 0 ? "+" + spark.Value : spark.Value == 0 ? "Rain!" : spark.Value.ToString(),
                    strong, Color.FromArgb(a, tone), spark.X, y - 25);
                if (spark.Kind != StarKind.Cloud)
                    for (int i = 0; i < 5; i++)
                    {
                        double theta = Math.PI + i * Math.PI / 4;
                        Star(g, spark.X + (float)Math.Cos(theta) * (12 + age * 45),
                            y + (float)Math.Sin(theta) * (10 + age * 44),
                            3 * (float)(spark.Life / .8), 1.1f, 4, theta, Color.FromArgb(a, Mint));
                    }
            }
            using (var hud = new SolidBrush(Color.FromArgb(241, 24, 39, 62))) g.FillRectangle(hud, 0, 0, 620, 65);
            TextAt(g, "SCORE", caption, Muted, 23, 8);
            TextAt(g, round.Score.ToString(), number, Paper, 21, 21);
            TextAt(g, "STREAK", caption, Muted, 135, 8);
            TextAt(g, round.Streak.ToString(), number, round.Streak >= 4 ? Gold : Paper, 133, 21);
            TextAt(g, "×" + round.Multiplier, strong, Mint, 178, 28);
            TextAt(g, "TIME", caption, Muted, 265, 8);
            int seconds = (int)Math.Ceiling(StarRound.Duration - round.Elapsed);
            TextAt(g, "0:" + seconds.ToString("00"), number, seconds <= 8 ? Gold : Paper, 263, 21);
            Rounded(g, PauseButton, 11, PauseButton.Contains(pointer) ? Color.FromArgb(68, 90, 110) : Color.FromArgb(45, 64, 86), Color.Transparent);
            Center(g, "Pause", strong, Paper, 560, 24);
            using (var timeLine = new SolidBrush(Mint)) g.FillRectangle(timeLine, 0, 63, (float)(620 * (1 - round.Elapsed / StarRound.Duration)), 2);
            Center(g, "Move the mouse or use  ←  →     •     Space to pause", small, Muted, 310, 460);
        }

        private static void DrawSprite(Graphics g, Image image, RectangleF rect)
        {
            if (image == null) return;
            float size = Math.Min(rect.Width / image.Width, rect.Height / image.Height);
            float w = image.Width * size, h = image.Height * size;
            g.DrawImage(image, rect.X + (rect.Width - w) / 2, rect.Bottom - h, w, h);
        }

        private static void DrawDrop(Graphics g, StarKind kind, float x, float y, double t)
        {
            if (kind == StarKind.Cloud)
            {
                using (var b = new SolidBrush(Color.FromArgb(143, 158, 194)))
                {
                    g.FillEllipse(b, x - 16, y - 5, 17, 13);
                    g.FillEllipse(b, x - 9, y - 13, 19, 20);
                    g.FillEllipse(b, x + 2, y - 6, 15, 14);
                    g.FillRectangle(b, x - 10, y, 21, 8);
                }
                using (var rain = new Pen(Color.FromArgb(158, 218, 241), 2))
                    for (int i = -1; i <= 1; ++i) g.DrawLine(rain, x + i * 8, y + 11, x + i * 8 - 3, y + 17);
                return;
            }
            bool special = kind == StarKind.Sunstar;
            Color color = special ? Color.FromArgb(255, 175, 102) : Gold;
            float radius = special ? 14 : 11;
            using (var halo = new SolidBrush(Color.FromArgb(special ? 50 : 30, color)))
                g.FillEllipse(halo, x - radius - 4, y - radius - 4, (radius + 4) * 2, (radius + 4) * 2);
            if (special)
                using (var ring = new Pen(Color.FromArgb(185, 255, 200, 125), 1.5f))
                    g.DrawEllipse(ring, x - 18, y - 18, 36, 36);
            Star(g, x, y, radius, radius * .48f, 5, -Math.PI / 2 + Math.Sin(t * 2) * .17, color);
            Star(g, x - 2, y - 3, 3.7f, 1.5f, 4, 0, Color.FromArgb(255, 248, 215));
        }

        private void DrawCard(Graphics g)
        {
            Rounded(g, new RectangleF(87, 47, 446, 381), 24, Color.FromArgb(244, 27, 42, 64), Color.FromArgb(101, 134, 151));
            Center(g, mode == ScreenMode.Results ? "ROUND COMPLETE" : "OBSERVATORY ROOFTOP", caption, Mint, 310, 66);
            string title = mode == ScreenMode.Welcome ? "Starcatch" : mode == ScreenMode.Paused ? "Taking a breather" : record ? "New best!" : "Starcatch";
            Center(g, title, heading, Paper, 310, 83);
            if (mode == ScreenMode.Welcome)
            {
                DrawSprite(g, art("wave"), new RectangleF(113, 143, 145, 172));
                TextAt(g, "Catch the falling stars.", strong, Paper, 258, 151);
                DrawDrop(g, StarKind.Star, 273, 202, 0);
                TextAt(g, "Star   +10", normal, Paper, 296, 190);
                DrawDrop(g, StarKind.Sunstar, 273, 240, 0);
                TextAt(g, "Sunstar   +25", normal, Paper, 296, 228);
                DrawDrop(g, StarKind.Cloud, 273, 279, 0);
                TextAt(g, "Rain   −10, breaks streak", small, Paper, 296, 266);
                Center(g, "Four in a row doubles your points. Eight triples them.", small, Muted, 310, 310);
            }
            else
            {
                DrawSprite(g, art(mode == ScreenMode.Results ? "cheer" : "wave"), new RectangleF(120, 139, 158, 175));
                TextAt(g, mode == ScreenMode.Paused ? "TIME LEFT" : "FINAL SCORE", caption, Mint, 290, 162);
                string stat = mode == ScreenMode.Paused ? ((int)Math.Ceiling(StarRound.Duration - round.Elapsed)).ToString() + " seconds" : round.Score.ToString();
                TextAt(g, stat, number, Paper, 287, 180);
                TextAt(g, mode == ScreenMode.Paused ? "Score  " + round.Score : "Stars caught  " + round.Caught, normal, Paper, 290, 234);
                TextAt(g, "Longest streak  " + round.BestStreak, normal, Paper, 290, 261);
                if (mode == ScreenMode.Results) Center(g, "Personal best  " + companion.BestScore, normal, Gold, 310, 304);
            }
            bool hot = Primary.Contains(pointer);
            Rounded(g, Primary, 13, hot ? Color.FromArgb(179, 243, 224) : Mint, Color.Transparent);
            Center(g, mode == ScreenMode.Paused ? "Resume" : mode == ScreenMode.Results ? "Play again" : "Play  •  40 seconds", strong, Ink, 310, 345);
            Center(g, mode == ScreenMode.Welcome ? "Mouse or arrow keys to move  •  Enter to start" : "Enter to continue  •  Esc to close", small, Muted, 310, 391);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                companion.Changed -= RefreshResident;
                timer.Stop();
                timer.Dispose();
                heading.Dispose(); number.Dispose(); strong.Dispose(); normal.Dispose(); small.Dispose(); caption.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
