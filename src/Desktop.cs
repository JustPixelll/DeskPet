using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace DeskPet
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            bool first;
            using (var instance = new Mutex(true, @"Local\DeskPet_Yuzu_17F82534", out first))
            {
                if (!first)
                {
                    MessageBox.Show("DeskPet is already open. Double-click its notification-area icon to call your companion over.",
                        "DeskPet", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                try
                {
                    Win32.SetProcessDPIAware();
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    using (var window = new PetWindow()) Application.Run(window);
                }
                catch (Exception error)
                {
                    MessageBox.Show("DeskPet couldn't start.\r\n\r\n" + error.Message,
                        "DeskPet", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }
    }

    internal sealed partial class PetWindow : Form
    {
        internal static readonly string[] Poses =
            { "idle", "blink", "wave", "walk", "walk2", "sleep", "snack", "tea", "read", "play", "carry", "cheer" };
        private static readonly int[] PetSizes = { 144, 200, 264 };
        private readonly Dictionary<string, Dictionary<string, Bitmap>> residents = new Dictionary<string, Dictionary<string, Bitmap>>();
        private readonly Dictionary<string, Icon> icons = new Dictionary<string, Icon>();
        private Dictionary<string, Bitmap> art;
        private string currentResident;
        private readonly Companion companion;
        private readonly Random random = new Random();
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        private readonly NotifyIcon tray = new NotifyIcon();
        private readonly ContextMenuStrip trayMenu = new ContextMenuStrip();
        private readonly float scale;
        private LayerSurface surface;
        private SpeechBubble bubble;
        private JournalForm journal;
        private StarGame game;
        // origin is always the top-left of the sprite window, including its transparent margins.
        private Point origin, grabOffset, pressPoint, firstTap, previousPointer;
        private bool held, dragged, doublePress, menuOpen, started, disposed, followCursor, walking;
        private bool cursorWasNear, acknowledgedCursor;
        private int sizeIndex, side, heading = 1, carryTilt;
        private long lastTick, nextModelTick, wanderAt, walkStarted, blinkAt, blinkUntil;
        private long firstTapDue, reactionStart, reactionUntil, bubbleUntil, cursorEntered, nextAttention;
        private string reactionPose;
        private double walkX, remainingWalk, followX, followY;
        private bool hasFollowPosition;
        private Bitmap drawnImage;
        private Rectangle drawnBox;
        private bool drawnFlipped;
        private int drawnTilt, drawnSparkles = -1;
        private int strokeDirection, strokeExtreme, strokeTurns;
        private long strokeStart, nextStroke;
        private Point drawnAt;

        internal PetWindow()
        {
            Text = "DeskPet";
            FormBorderStyle = FormBorderStyle.None;
            AutoScaleMode = AutoScaleMode.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            Cursor = Cursors.Hand;
            using (Graphics display = Graphics.FromHwnd(IntPtr.Zero)) scale = display.DpiX / 96f;
            companion = new Companion();
            foreach (string id in new[] { "fox", "hare" })
            {
                var poses = new Dictionary<string, Bitmap>();
                foreach (string pose in Poses) poses.Add(pose, LoadArt(id + "." + pose));
                residents.Add(id, poses);
                icons.Add(id, ResidentIcon(poses["idle"]));
            }
            currentResident = companion.PetId;
            art = residents[currentResident];
            sizeIndex = Math.Max(0, Math.Min(PetSizes.Length - 1, companion.SizeIndex));
            side = ScaledSide();
            Size = new Size(side, side);
            origin = InitialPosition();
            Location = origin;
            companion.React += OnReaction;
            companion.Changed += OnModelChanged;
            timer.Interval = 40;
            timer.Tick += Tick;
            tray.Icon = icons[currentResident];
            tray.Text = "DeskPet  •  " + companion.Name;
            trayMenu.Items.Add("Open journal…", null, delegate { ShowJournal(); });
            trayMenu.Items.Add("Play Starcatch…", null, delegate { LaunchGame(); });
            bool tagAtOpening = false;
            var firefly = trayMenu.Items.Add("Play firefly tag", null, delegate
            {
                if (tagAtOpening || TagActive) StopTag(); else StartTag();
            });
            var residentsMenu = new ToolStripMenuItem("Visiting pet");
            var fox = new ToolStripMenuItem("Yuzu · Fox", null, delegate { companion.SwitchPet("fox"); });
            var hare = new ToolStripMenuItem("Pip · Hare", null, delegate { companion.SwitchPet("hare"); });
            residentsMenu.DropDownItems.Add(fox);
            residentsMenu.DropDownItems.Add(hare);
            trayMenu.Items.Add(residentsMenu);
            trayMenu.Items.Add("Come here", null, delegate { RecallPet(); });
            ToolStripItem visibility = trayMenu.Items.Add("Hide companion", null, delegate { ToggleVisibility(); });
            trayMenu.Opening += delegate
            {
                tagAtOpening = TagActive;
                firefly.Text = tagAtOpening ? "End firefly tag" : "Play firefly tag";
                visibility.Text = Visible ? "Hide companion" : "Show companion";
                fox.Checked = currentResident == "fox";
                hare.Checked = currentResident == "hare";
            };
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("Quit DeskPet", null, delegate { Close(); });
            tray.ContextMenuStrip = trayMenu;
            tray.MouseDoubleClick += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) RecallPet();
            };
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr handle);

        private static Icon ResidentIcon(Image sprite)
        {
            using (var picture = new Bitmap(32, 32, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(picture))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(sprite, new Rectangle(0, 0, 32, 32));
                }
                IntPtr handle = picture.GetHicon();
                try
                {
                    using (var borrowed = Icon.FromHandle(handle)) return (Icon)borrowed.Clone();
                }
                finally { DestroyIcon(handle); }
            }
        }

        private static Bitmap LoadArt(string pose)
        {
            using (Stream stream = typeof(PetWindow).Assembly.GetManifestResourceStream(pose + ".png"))
            {
                if (stream == null) throw new InvalidDataException("Missing artwork: " + pose);
                using (var source = new Bitmap(stream))
                {
                    var bitmap = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppPArgb);
                    using (Graphics g = Graphics.FromImage(bitmap))
                    {
                        g.CompositingMode = CompositingMode.SourceCopy;
                        g.DrawImageUnscaled(source, 0, 0);
                    }
                    return bitmap;
                }
            }
        }

        private Image GetArt(string pose)
        {
            Bitmap found;
            return !string.IsNullOrEmpty(pose) && art.TryGetValue(pose, out found) ? found : art["idle"];
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams p = base.CreateParams;
                p.ClassStyle |= 8; // CS_DBLCLKS
                p.ExStyle |= Win32.WS_EX_LAYERED | Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_NOACTIVATE;
                return p;
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            surface = new LayerSurface(Size);
            bubble = new SpeechBubble(scale);
            started = true;
            tray.Visible = true;
            PlanRest();
            Render();
            if (!companion.Welcomed)
            {
                companion.Welcomed = true;
                Speak("I’m " + companion.Name + "! Double-click for our journal and the other observatory resident.", 9500);
                companion.Save();
            }
            lastTick = clock.ElapsedMilliseconds;
            timer.Start();
        }

        private int ScaledSide()
        {
            return Math.Max(96, Math.Min(768, (int)Math.Round(PetSizes[sizeIndex] * scale)));
        }

        private Point InitialPosition()
        {
            if (companion.DesktopX.HasValue && companion.DesktopY.HasValue)
            {
                Point p = new Point(companion.DesktopX.Value, companion.DesktopY.Value);
                return Constrain(p, AreaAt(p), new Size(side, side));
            }
            Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
            int margin = Math.Max(10, (int)(12 * scale));
            return Constrain(new Point(area.Right - side - margin, area.Bottom - side - margin), area, Size);
        }

        internal static Point Constrain(Point p, Rectangle area, Size extent)
        {
            return new Point(Math.Max(area.Left, Math.Min(p.X, area.Right - extent.Width)),
                Math.Max(area.Top, Math.Min(p.Y, area.Bottom - extent.Height)));
        }

        private Rectangle AreaAt(Point p)
        {
            return Screen.FromPoint(new Point(p.X + side / 2, p.Y + side / 2)).WorkingArea;
        }

        private void SavePosition()
        {
            companion.DesktopX = origin.X;
            companion.DesktopY = origin.Y;
            companion.Save();
        }

        private void PlanRest()
        {
            long now = clock.ElapsedMilliseconds;
            walking = false;
            hasFollowPosition = false;
            wanderAt = now + random.Next(15000, 38000);
            blinkAt = now + random.Next(2100, 4600);
            blinkUntil = 0;
        }

        private bool HasActivityWindow()
        {
            return (journal != null && journal.Visible && journal.WindowState != FormWindowState.Minimized)
                || (game != null && game.Visible && game.WindowState != FormWindowState.Minimized);
        }

        private void OnReaction(string pose, string message)
        {
            if (!started) return;
            StopTag();
            PlanRest();
            long duration = Math.Max(3000, Math.Min(8500, 1700 + (message ?? "").Length * 64));
            SetPose(pose, duration);
            if (Visible && !string.IsNullOrWhiteSpace(message)) Speak(message, duration);
            Render();
        }

        private void SetPose(string pose, long duration)
        {
            reactionPose = !string.IsNullOrEmpty(pose) && art.ContainsKey(pose) ? pose : "wave";
            reactionStart = clock.ElapsedMilliseconds;
            reactionUntil = reactionStart + duration;
        }

        private void Speak(string message, long duration)
        {
            if (bubble == null || !Visible) return;
            bubbleUntil = clock.ElapsedMilliseconds + duration;
            bubble.Say(this, message, new Rectangle(origin, new Size(side, side)), AreaAt(origin));
        }

        private void QuietBubble()
        {
            bubbleUntil = 0;
            if (bubble != null && bubble.Visible) bubble.Hide();
        }

        private void OnModelChanged()
        {
            if (!started) return;
            if (currentResident != companion.PetId)
            {
                StopTag();
                currentResident = companion.PetId;
                art = residents[currentResident];
                tray.Icon = icons[currentResident];
                tray.Text = "DeskPet  •  " + companion.Name;
                if (journal != null && !journal.IsDisposed) journal.Icon = icons[currentResident];
                if (game != null && !game.IsDisposed) game.Icon = icons[currentResident];
                held = dragged = doublePress = false;
                if (Capture) Capture = false;
                cursorWasNear = acknowledgedCursor = false;
                firstTapDue = reactionUntil = strokeStart = nextStroke = 0;
                reactionPose = null;
                drawnImage = null;
                QuietBubble();
                PlanRest();
            }
            int newIndex = Math.Max(0, Math.Min(PetSizes.Length - 1, companion.SizeIndex));
            if (newIndex != sizeIndex) ResizePet(newIndex);
            if (walking && ((!followCursor && !companion.Roaming) || companion.Sleeping || companion.FocusActive))
                PlanRest();
            Render();
        }

        private void Tick(object sender, EventArgs e)
        {
            long now = clock.ElapsedMilliseconds;
            long delta = Math.Min(100, Math.Max(0, now - lastTick));
            lastTick = now;
            if (now >= nextModelTick)
            {
                nextModelTick = now + 500;
                companion.Tick();
            }
            if (bubbleUntil != 0 && now >= bubbleUntil) QuietBubble();
            if (TickTag(now, delta)) return;
            if (!Visible || menuOpen) return;
            if (!held && firstTapDue != 0 && now >= firstTapDue)
            {
                firstTapDue = 0;
                companion.Act(companion.Sleeping ? "wake" : "pet");
            }
            if (now >= blinkAt)
            {
                blinkUntil = now + 135;
                blinkAt = now + random.Next(2300, 6000);
            }
            if (held)
            {
                if (dragged && carryTilt != 0) carryTilt -= Math.Sign(carryTilt);
                Render();
                return;
            }
            bool free = !companion.Sleeping && !companion.FocusActive && !HasActivityWindow() &&
                firstTapDue == 0 && now >= reactionUntil;
            if (free) MoveAndNotice(now, delta);
            else if (walking) PlanRest();
            Render();
        }

        private void MoveAndNotice(long now, long delta)
        {
            Point cursor = Cursor.Position;
            Rectangle near = new Rectangle(origin, new Size(side, side));
            near.Inflate(side / 7, side / 7);
            bool nearby = near.Contains(cursor);
            if (nearby != cursorWasNear)
            {
                cursorWasNear = nearby;
                cursorEntered = now;
                acknowledgedCursor = false;
            }
            if (NoticeHeadPat(cursor, now)) return;
            if (followCursor)
            {
                if (new Rectangle(origin, new Size(side, side)).Contains(cursor))
                {
                    walking = false;
                    hasFollowPosition = false;
                }
                else Follow(cursor, now, delta);
                return;
            }
            if (nearby)
            {
                if (walking) PlanRest();
                if (!acknowledgedCursor && now >= nextAttention && now - cursorEntered >= 680)
                {
                    SetPose("wave", 900);
                    nextAttention = now + 32000;
                    acknowledgedCursor = true;
                }
                return;
            }
            if (!walking && companion.Roaming && now >= wanderAt) StartWalk(now);
            if (walking) StepWalk(delta);
        }

        private bool NoticeHeadPat(Point cursor, long now)
        {
            // Three reversals across the head distinguish a stroke from a passing pointer.
            var head = new Rectangle(origin.X + side / 4, origin.Y + side / 7, side / 2, side * 9 / 20);
            if (now < nextStroke || !head.Contains(cursor))
            {
                strokeStart = 0;
                return false;
            }
            if (strokeStart == 0 || now - strokeStart > 2300)
            {
                strokeStart = now;
                strokeExtreme = cursor.X;
                strokeDirection = strokeTurns = 0;
                return false;
            }
            int difference = cursor.X - strokeExtreme;
            int threshold = Math.Max(5, side / 14);
            if (strokeDirection != 0 && Math.Sign(difference) == strokeDirection)
            {
                strokeExtreme = cursor.X;
                return false;
            }
            if (Math.Abs(difference) < threshold) return false;
            if (strokeDirection != 0) strokeTurns++;
            strokeDirection = Math.Sign(difference);
            strokeExtreme = cursor.X;
            if (strokeTurns < 3) return false;
            strokeStart = 0;
            nextStroke = now + 14000;
            companion.Act("pet");
            return true;
        }

        private void StartWalk(long now)
        {
            Rectangle area = AreaAt(origin);
            int left = origin.X - area.Left, right = area.Right - side - origin.X;
            heading = left < side / 2 ? 1 : right < side / 2 ? -1 : (random.Next(2) == 0 ? -1 : 1);
            remainingWalk = Math.Min((.65 + random.NextDouble() * 1.65) * side, heading > 0 ? right : left);
            if (remainingWalk < 2) { PlanRest(); return; }
            walkX = origin.X;
            walking = true;
            walkStarted = now;
        }

        private void StepWalk(long delta)
        {
            double step = Math.Min(remainingWalk, delta * side / 2600.0);
            walkX += heading * step;
            remainingWalk -= step;
            Point desired = new Point((int)Math.Round(walkX), origin.Y);
            origin = Constrain(desired, AreaAt(origin), new Size(side, side));
            if (remainingWalk < .1 || origin != desired) PlanRest();
        }

        private void Follow(Point cursor, long now, long delta)
        {
            // Leave enough space beside the pointer for clicks in the underlying app.
            Rectangle area = Screen.FromPoint(cursor).WorkingArea;
            int gap = Math.Max(18, side / 6);
            bool onRight = origin.X + side / 2 >= cursor.X;
            if (cursor.X + gap + side > area.Right) onRight = false;
            else if (cursor.X - gap - side < area.Left) onRight = true;
            Point target = Constrain(new Point(onRight ? cursor.X + gap : cursor.X - gap - side,
                cursor.Y - side / 2), area, new Size(side, side));
            if (!hasFollowPosition) { followX = origin.X; followY = origin.Y; hasFollowPosition = true; }
            double dx = target.X - followX, dy = target.Y - followY;
            double distance = Math.Sqrt(dx * dx + dy * dy);
            if (distance < Math.Max(8, side * .06)) { walking = false; return; }
            if (!walking) walkStarted = now;
            walking = true;
            if (Math.Abs(dx) > 2) heading = dx > 0 ? 1 : -1;
            double step = Math.Min(distance, delta * side / 1050.0);
            followX += dx * step / distance;
            followY += dy * step / distance;
            Point position = new Point((int)Math.Round(followX), (int)Math.Round(followY));
            origin = Constrain(position, AreaAt(position), new Size(side, side));
        }

        private static int Wave(long time, int period, double amplitude)
        {
            return (int)Math.Round((1 - Math.Cos(2 * Math.PI * (time % period) / period)) * .5 * amplitude);
        }

        private void Render()
        {
            if (!started || surface == null || !Visible) return;
            long now = clock.ElapsedMilliseconds;
            string pose = now < blinkUntil ? "blink" : "idle";
            bool flip = false;
            int lift = 0, tilt = 0, sparkles = -1;
            int squash = Wave(now, 3000, side * .013);
            if (held && dragged)
            {
                pose = "carry";
                tilt = carryTilt;
                lift = Wave(now, 650, side * .018);
            }
            else if (now < reactionUntil)
            {
                pose = reactionPose;
                if (pose == "cheer" || pose == "wave" || pose == "play")
                {
                    long age = now - reactionStart;
                    if (pose == "cheer" && age < 1120) sparkles = (int)(age / 80);
                    lift = (int)Math.Round(Math.Abs(Math.Sin(Math.PI * Math.Min(1, age / 920.0) * 2))
                        * Math.Max(0, 1 - age / 1200.0) * side * .06);
                }
            }
            else if (companion.Sleeping) { pose = "sleep"; squash = Wave(now, 4300, side * .017); }
            else if (companion.FocusActive) { pose = "read"; squash = Wave(now, 4100, side * .009); }
            else if (walking)
            {
                long age = now - walkStarted;
                pose = (age / 210) % 2 == 0 ? "walk" : "walk2";
                flip = heading < 0;
                lift = currentResident == "hare" ? Wave(age, 420, side * .067) : Wave(age, 210, side * .023);
            }
            if (held && !dragged) squash += (int)Math.Round(side * .022);
            int pad = Math.Max(3, (int)Math.Round(side * .054));
            int width = side - pad * 2, height = width - squash;
            var target = new Rectangle(pad, side - pad - height - lift, width, height);
            Bitmap frame = art[pose];
            bool changed = frame != drawnImage || flip != drawnFlipped || target != drawnBox || drawnTilt != tilt || drawnSparkles != sparkles;
            if (changed)
            {
                surface.Draw(frame, target, flip, tilt, sparkles);
                drawnImage = frame;
                drawnFlipped = flip;
                drawnBox = target;
                drawnTilt = tilt;
                drawnSparkles = sparkles;
            }
            if (changed || drawnAt != origin)
            {
                surface.Present(Handle, origin);
                if (bubble != null && bubble.Visible && drawnAt != origin)
                    bubble.Follow(new Rectangle(origin, new Size(side, side)), AreaAt(origin));
                drawnAt = origin;
            }
        }

        private void BeginPress(bool systemDouble)
        {
            StopTag();
            Point cursor = Cursor.Position;
            Size slop = SystemInformation.DoubleClickSize;
            doublePress = systemDouble || (firstTapDue != 0 && clock.ElapsedMilliseconds <= firstTapDue &&
                Math.Abs(cursor.X - firstTap.X) <= slop.Width / 2 && Math.Abs(cursor.Y - firstTap.Y) <= slop.Height / 2);
            if (firstTapDue != 0 && !doublePress) companion.Act(companion.Sleeping ? "wake" : "pet");
            firstTapDue = 0;
            held = true;
            dragged = false;
            pressPoint = cursor;
            previousPointer = cursor;
            grabOffset = new Point(cursor.X - origin.X, cursor.Y - origin.Y);
            PlanRest();
            Capture = true;
            Render();
        }

        private void MovePress()
        {
            Point p = Cursor.Position;
            Size slop = SystemInformation.DragSize;
            if (!dragged && Math.Abs(p.X - pressPoint.X) <= slop.Width / 2 &&
                Math.Abs(p.Y - pressPoint.Y) <= slop.Height / 2) return;
            if (!dragged)
            {
                dragged = true;
                followCursor = false;
                reactionUntil = 0;
                QuietBubble();
            }
            carryTilt = Math.Max(-8, Math.Min(8, (p.X - previousPointer.X) / 2));
            previousPointer = p;
            origin = Constrain(new Point(p.X - grabOffset.X, p.Y - grabOffset.Y), Screen.FromPoint(p).WorkingArea,
                new Size(side, side));
            Render();
        }

        private void EndPress()
        {
            if (!held) return;
            held = false;
            Capture = false;
            if (dragged)
            {
                dragged = false;
                PlanRest();
                SavePosition();
            }
            else if (doublePress) ShowJournal();
            else
            {
                firstTap = Cursor.Position;
                firstTapDue = clock.ElapsedMilliseconds + SystemInformation.DoubleClickTime;
            }
            doublePress = false;
            Render();
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!held || Capture) return;
            held = dragged = doublePress = false;
            PlanRest();
            Render();
        }

        private void ResizePet(int preset)
        {
            StopTag();
            Rectangle area = AreaAt(origin);
            int oldSize = side;
            sizeIndex = preset;
            side = ScaledSide();
            Size newSize = new Size(side, side);
            origin = Constrain(new Point(origin.X + (oldSize - side) / 2, origin.Y + oldSize - side), area, newSize);
            PlanRest();
            var next = new LayerSurface(newSize);
            surface.Dispose();
            surface = next;
            drawnImage = null;
            if (bubble != null && bubble.Visible) bubble.Follow(new Rectangle(origin, newSize), area);
        }

        private void RecallPet()
        {
            StopTag();
            Point p = Cursor.Position;
            origin = Constrain(new Point(p.X - side / 2, p.Y - side - (int)(12 * scale)),
                Screen.FromPoint(p).WorkingArea, new Size(side, side));
            PlanRest();
            followCursor = false;
            if (!Visible) Show();
            drawnImage = null;
            Render();
            SavePosition();
            if (!companion.Sleeping && !companion.FocusActive) companion.Act("greet");
        }

        private void ToggleVisibility()
        {
            StopTag();
            if (!Visible) { RecallPet(); return; }
            firstTapDue = reactionUntil = 0;
            followCursor = false;
            PlanRest();
            QuietBubble();
            Hide();
        }

        private void PlaceWindow(Form window)
        {
            Rectangle area = AreaAt(origin);
            int gap = (int)(10 * scale);
            int x = origin.X - window.Width - gap;
            if (x < area.Left) x = origin.X + side + gap;
            window.StartPosition = FormStartPosition.Manual;
            window.Location = Constrain(new Point(x, origin.Y + side - window.Height), area, window.Size);
        }

        private static void ActivateWindow(Form window)
        {
            if (window.WindowState == FormWindowState.Minimized) window.WindowState = FormWindowState.Normal;
            window.Show();
            window.BringToFront();
            window.Activate();
        }

        private void ShowJournal()
        {
            StopTag();
            QuietBubble();
            PlanRest();
            if (journal == null || journal.IsDisposed)
            {
                journal = new JournalForm(companion, GetArt, LaunchGame) { Icon = icons[currentResident] };
                PlaceWindow(journal);
            }
            ActivateWindow(journal);
        }

        private void LaunchGame()
        {
            StopTag();
            QuietBubble();
            PlanRest();
            if (game == null || game.IsDisposed)
            {
                game = new StarGame(companion, GetArt) { Icon = icons[currentResident] };
                PlaceWindow(game);
            }
            ActivateWindow(game);
        }

        private void ShowPetMenu()
        {
            if (menuOpen || !started) return;
            bool tagAtOpening = TagActive;
            StopTag();
            menuOpen = true;
            firstTapDue = 0;
            QuietBubble();
            IntPtr menu = Win32.CreatePopupMenu();
            IntPtr sizes = Win32.CreatePopupMenu();
            IntPtr species = Win32.CreatePopupMenu();
            uint command = 0;
            try
            {
                Win32.AddItem(menu, 1, "Open journal…", false);
                Win32.AddItem(menu, 2, "Play Starcatch…", false);
                Win32.AddItem(menu, 15, tagAtOpening ? "End firefly tag" : "Play firefly tag", false);
                Win32.AddItem(species, 13, "Yuzu · Fox", currentResident == "fox");
                Win32.AddItem(species, 14, "Pip · Hare", currentResident == "hare");
                Win32.AppendMenuW(menu, Win32.MF_POPUP, species, "Visiting pet");
                Win32.AppendMenuW(menu, Win32.MF_SEPARATOR, IntPtr.Zero, null);
                Win32.AddItem(menu, 3, "Share a snack", false);
                Win32.AddItem(menu, 4, "Have tea together", false);
                Win32.AddItem(menu, 5, companion.Sleeping ? "Wake up" : "Take a nap", false);
                Win32.AppendMenuW(menu, Win32.MF_SEPARATOR, IntPtr.Zero, null);
                Win32.AddItem(menu, 6, "Wander around", companion.Roaming);
                Win32.AddItem(menu, 7, "Follow my cursor", followCursor);
                string[] labels = { "Small", "Medium", "Large" };
                for (int i = 0; i < labels.Length; i++) Win32.AddItem(sizes, 10 + i, labels[i], sizeIndex == i);
                Win32.AppendMenuW(menu, Win32.MF_POPUP, sizes, "Size");
                Win32.AddItem(menu, 8, Visible ? "Hide companion" : "Show companion", false);
                Win32.AddItem(menu, 9, "Come here", false);
                Win32.AppendMenuW(menu, Win32.MF_SEPARATOR, IntPtr.Zero, null);
                Win32.AddItem(menu, 20, "Quit DeskPet", false);
                Point pos = Cursor.Position;
                Win32.SetForegroundWindow(Handle);
                command = Win32.TrackPopupMenuEx(menu, Win32.TPM_RETURNCMD | Win32.TPM_RIGHTBUTTON,
                    pos.X, pos.Y, Handle, IntPtr.Zero);
                Win32.PostMessageW(Handle, 0, IntPtr.Zero, IntPtr.Zero);
            }
            finally { Win32.DestroyMenu(menu); menuOpen = false; }

            switch (command)
            {
                case 1: ShowJournal(); break;
                case 2: LaunchGame(); break;
                case 3: companion.Act("snack"); break;
                case 4: companion.Act("tea"); break;
                case 5: companion.Act(companion.Sleeping ? "wake" : "nap"); break;
                case 6: followCursor = false; companion.Roaming = !companion.Roaming; PlanRest(); break;
                case 7: followCursor = !followCursor; PlanRest(); break;
                case 8: ToggleVisibility(); break;
                case 9: RecallPet(); break;
                case 10: case 11: case 12:
                    companion.SizeIndex = (int)command - 10;
                    SavePosition();
                    break;
                case 13: companion.SwitchPet("fox"); break;
                case 14: companion.SwitchPet("hare"); break;
                case 15: if (!tagAtOpening) StartTag(); break;
                case 20: Close(); return;
            }
            Render();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0021) { m.Result = new IntPtr(3); return; } // MA_NOACTIVATE
            if (started)
            {
                // WinForms' default button handler can transfer keyboard focus from another app.
                switch (m.Msg)
                {
                    case 0x0201: case 0x0203: BeginPress(m.Msg == 0x0203); return;
                    case 0x0200: if (held) { MovePress(); return; } break;
                    case 0x0202: EndPress(); return;
                    case 0x0204: return;
                    case 0x0205: ShowPetMenu(); return;
                }
            }
            base.WndProc(ref m);
            if ((m.Msg == 0x007e || m.Msg == 0x001a) && started)
            {
                StopTag();
                origin = Constrain(origin, AreaAt(origin), new Size(side, side));
                PlanRest();
                Render();
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (!e.Cancel && started) { StopTag(); SavePosition(); }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !disposed)
            {
                StopTag();
                disposed = true;
                started = false;
                timer.Dispose();
                if (companion != null)
                {
                    companion.React -= OnReaction;
                    companion.Changed -= OnModelChanged;
                }
                if (game != null) game.Dispose();
                if (journal != null) journal.Dispose();
                if (bubble != null) bubble.Dispose();
                tray.Visible = false;
                tray.Dispose();
                trayMenu.Dispose();
                foreach (Icon icon in icons.Values) icon.Dispose();
                if (surface != null) surface.Dispose();
                foreach (var poses in residents.Values)
                    foreach (Bitmap bitmap in poses.Values) bitmap.Dispose();
                residents.Clear();
            }
            base.Dispose(disposing);
        }
    }
}
