using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DeskPet
{
    // One round takes place entirely in the pet's starting work area. No persisted
    // coordinates or preferences change while the companion is pursuing the light.
    internal sealed class FireflyRound
    {
        internal const int Limit = 25000;
        internal const int Goal = 3;
        internal readonly Rectangle Meadow;
        internal readonly Point Home;
        internal int Tags { get; private set; }
        internal Point Light { get; private set; }
        internal Point Position { get; private set; }
        internal bool Moving { get; private set; }
        internal bool Done { get; private set; }
        internal int Direction { get; private set; }
        private readonly long start;
        private readonly int side;
        private readonly bool hare;
        private double x, y;
        private Point lastTag, stillAnchor;
        private long stillSince, pauseUntil;
        private bool led;

        internal FireflyRound(Rectangle meadow, Point home, Point pointer, int side, bool hare, long now)
        {
            Meadow = meadow;
            Home = home;
            Position = home;
            this.side = side;
            this.hare = hare;
            x = home.X;
            y = home.Y;
            lastTag = stillAnchor = pointer;
            start = stillSince = now;
            Direction = pointer.X >= home.X + side / 2 ? 1 : -1;
            Light = LightNear(pointer, 0);
        }

        private Point LightNear(Point pointer, long age)
        {
            double orbit = age * .0045;
            // Keep the firefly just beyond the pointer tip, including near a screen edge.
            int offset = Math.Max(12, side / 9);
            int px = pointer.X + (pointer.X + offset < Meadow.Right ? offset : -offset);
            int py = pointer.Y + (pointer.Y - offset > Meadow.Top ? -offset : offset);
            px += (int)Math.Round(Math.Sin(orbit) * side * .024);
            py += (int)Math.Round(Math.Cos(orbit * 1.7) * side * .022);
            return new Point(Math.Max(Meadow.Left, Math.Min(Meadow.Right - 1, px)),
                Math.Max(Meadow.Top, Math.Min(Meadow.Bottom - 1, py)));
        }

        private static double Distance(Point a, Point b)
        {
            double dx = (double)a.X - b.X, dy = (double)a.Y - b.Y;
            return Math.Sqrt(dx * dx + dy * dy);
        }

        internal void Step(Point pointer, long now, long dt)
        {
            if (Done) return;
            long age = now - start;
            if (age >= Limit || !Meadow.Contains(pointer))
            {
                Done = true;
                Moving = false;
                return;
            }
            Light = LightNear(pointer, age);
            if (Distance(lastTag, pointer) >= Math.Max(13, side * .20)) led = true;
            if (Distance(stillAnchor, pointer) > Math.Max(3, side * .025))
            {
                stillAnchor = pointer;
                stillSince = now;
            }
            Moving = false;
            if (!led || now < pauseUntil) return;
            bool steady = now - stillSince >= 420;
            if (Light.X > x + side * .83) Direction = 1;
            else if (Light.X < x + side * .17) Direction = -1;
            // Walk frames lead with the muzzle, so a tag visually lands at the nose.
            var target = PetWindow.Constrain(new Point(
                Light.X - (int)(side * (Direction > 0 ? .82 : .18)),
                Light.Y - (int)(side * .46)), Meadow, new Size(side, side));
            double dx = target.X - x, dy = target.Y - y;
            double distance = Math.Sqrt(dx * dx + dy * dy);
            double beat = (age % 410) / 410.0;
            double jump = hare ? Math.Sin(Math.PI * beat) : 0;
            double speed = side * (steady ? 3.6 : 1.30) * (hare ? .35 + 1.00 * jump : 1);
            double travel = Math.Min(distance, Math.Max(0, Math.Min(120, dt)) * speed / 1000);
            if (distance > 0)
            {
                x += dx / distance * travel;
                y += dy / distance * travel;
            }
            Moving = distance >= Math.Max(4, side * .035);
            double lift = Moving ? jump * side * .09 : 0;
            Position = PetWindow.Constrain(new Point((int)Math.Round(x), (int)Math.Round(y - lift)),
                Meadow, new Size(side, side));
            if (steady && distance - travel <= Math.Max(7, side * .065))
            {
                Tags++;
                Moving = led = false;
                lastTag = stillAnchor = pointer;
                stillSince = now;
                pauseUntil = now + 660;
                Done = Tags == Goal;
            }
        }
    }

    internal sealed partial class PetWindow
    {
        private FireflyRound tag;
        private FireflyLight tagLight;
        private bool tagWasHidden;
        private const int ExtendedStyle = -20, TransparentStyle = 0x20;

        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
        private static extern int ReadStyle(IntPtr window, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)]
        private static extern int WriteStyle(IntPtr window, int index, int style);
        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int key);

        private bool TagActive { get { return tag != null; } }

        private void StartTag()
        {
            if (!started || disposed || TagActive) return;
            bool wasHidden = !Visible;
            if (wasHidden) Show();
            if (HasActivityWindow() || companion.FocusActive || companion.Sleeping || !AreaAt(origin).Contains(Cursor.Position))
            {
                string hint = companion.FocusActive ? "We can play after our focus session." :
                    companion.Sleeping ? "Wake me up for firefly tag." :
                    HasActivityWindow() ? "Close our activity window and we'll have room to chase." :
                    "Bring your pointer to my monitor to play firefly tag.";
                if (wasHidden)
                {
                    tray.ShowBalloonTip(3000, "Firefly tag", hint, ToolTipIcon.Info);
                    Hide();
                }
                else Speak(hint, 4200);
                return;
            }
            // WS_EX_TRANSPARENT on an alpha-layered window passes every mouse hit to
            // the window underneath, even when the pet is over the pointer.
            int style = ReadStyle(Handle, ExtendedStyle);
            if (style == 0 || WriteStyle(Handle, ExtendedStyle, style | TransparentStyle) == 0)
            {
                if (wasHidden) Hide();
                return;
            }
            tagWasHidden = wasHidden;
            tag = new FireflyRound(AreaAt(origin), origin, Cursor.Position, side, currentResident == "hare", clock.ElapsedMilliseconds);
            try
            {
                firstTapDue = reactionUntil = 0;
                PlanRest();
                tagLight = new FireflyLight(scale);
                tagLight.MoveTo(this, tag.Light, 0, tag.Meadow);
                Speak("Lead the light, then hold still. Three nose taps! Click or press Esc to finish early.", 5500);
                Render();
            }
            catch { StopTag(); throw; }
        }

        private void StopTag()
        {
            if (tag == null) return;
            Point home = tag.Home;
            tag = null;
            if (tagLight != null) { tagLight.Dispose(); tagLight = null; }
            if (IsHandleCreated)
            {
                int style = ReadStyle(Handle, ExtendedStyle);
                if (style != 0) WriteStyle(Handle, ExtendedStyle, style & ~TransparentStyle);
            }
            origin = Constrain(home, AreaAt(home), new Size(side, side));
            reactionUntil = 0;
            QuietBubble();
            PlanRest();
            if (tagWasHidden) Hide();
            tagWasHidden = false;
            if (started && !disposed) Render();
        }

        private bool TickTag(long now, long delta)
        {
            if (tag == null) return false;
            Point pointer = Cursor.Position;
            if (!Visible || menuOpen || HasActivityWindow() || held || companion.Sleeping || companion.FocusActive ||
                !tag.Meadow.Contains(pointer) || AreaAt(tag.Home) != tag.Meadow ||
                Control.MouseButtons != MouseButtons.None || (GetAsyncKeyState((int)Keys.Escape) & 0x8000) != 0)
            {
                StopTag();
                return true;
            }
            int previous = tag.Tags;
            tag.Step(pointer, now, delta);
            if (tag.Done)
            {
                int count = tag.Tags;
                StopTag();
                SetPose(count > 0 ? "cheer" : "wave", 1700);
                string words = count == FireflyRound.Goal ? "Three nose taps! Back to the willow, little light." :
                    count == 0 ? "There it goes, blinking all the way home." :
                    "We got " + count + (count == 1 ? " nose tap" : " nose taps") + " before it flew home!";
                Speak(words, 3900);
                Render();
                return true;
            }
            origin = tag.Position;
            if (tag.Moving && !walking) walkStarted = now;
            walking = tag.Moving;
            heading = tag.Direction;
            tagLight.MoveTo(this, tag.Light, now, tag.Meadow);
            if (tag.Tags > previous)
            {
                SetPose("cheer", 610);
                Speak(tag.Tags == 1 ? "One! Lead it somewhere new." : "Two! Where will the light land next?", 1600);
            }
            Render();
            return true;
        }
    }

    internal sealed class FireflyLight : Form
    {
        private readonly Bitmap[] frames = new Bitmap[6];
        private readonly LayerSurface surface;
        private int frame = -1;

        internal FireflyLight(float scale)
        {
            int side = Math.Max(32, (int)Math.Round(42 * scale));
            Size = new Size(side, side);
            Text = "DeskPet firefly";
            FormBorderStyle = FormBorderStyle.None;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            surface = new LayerSurface(new Size(side, side));
            try { for (int i = 0; i < frames.Length; i++) frames[i] = PaintFirefly(side, i); }
            catch { Dispose(); throw; }
        }

        private static Bitmap PaintFirefly(int size, int phase)
        {
            var image = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
            double pulse = .5 + .5 * Math.Sin(Math.PI * phase / 3.0);
            using (var g = Graphics.FromImage(image))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.ScaleTransform(size / 42f, size / 42f);
                g.TranslateTransform(21, 21);
                for (int i = 3; i >= 1; i--)
                {
                    float r = (float)(i * (4 + pulse));
                    using (var halo = new SolidBrush(Color.FromArgb(14 + (4-i)*5, 255, 195, 72)))
                        g.FillEllipse(halo, -r, -r, r*2, r*2);
                }
                using (var wing = new SolidBrush(Color.FromArgb(211, 210, 252, 227)))
                using (var ink = new SolidBrush(Color.FromArgb(62, 59, 52)))
                using (var light = new SolidBrush(Color.FromArgb(255, 219 + (int)(34*pulse), 119)))
                {
                    float lift = phase % 2 == 0 ? 1.5f : 0;
                    g.FillEllipse(wing, -6,-6-lift,6,5);
                    g.FillEllipse(wing, 0,-7-lift,6,5);
                    g.FillEllipse(ink, -2.6f,-4,5.2f,8);
                    g.FillEllipse(light,-2.8f,0,5.6f,6);
                }
            }
            return image;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var p = base.CreateParams;
                p.ExStyle |= Win32.WS_EX_LAYERED | Win32.WS_EX_NOACTIVATE | Win32.WS_EX_TOOLWINDOW | 0x20;
                return p;
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        internal void MoveTo(Form owner, Point light, long time, Rectangle work)
        {
            int i = (int)((time / 95) % frames.Length);
            var extent = frames[0].Size;
            Point pos = PetWindow.Constrain(new Point(light.X-extent.Width/2, light.Y-extent.Height/2), work, extent);
            if (frame != i)
            {
                surface.Draw(frames[i], new Rectangle(Point.Empty, extent), false, 0);
                frame = i;
            }
            surface.Present(Handle, pos);
            if (!Visible) { Show(owner); surface.Present(Handle, pos); }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0084) { m.Result = new IntPtr(-1); return; }
            if (m.Msg == 0x0021) { m.Result = new IntPtr(3); return; }
            base.WndProc(ref m);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (surface != null) surface.Dispose();
                foreach (var image in frames) if (image != null) image.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
