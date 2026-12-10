using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;

namespace DeskPet
{
    // A separate click-through layer lets speech extend past the character without covering desktop controls.
    internal sealed class SpeechBubble : Form
    {
        private readonly float scale;
        private readonly Font font;
        private string line = "";
        private Size extent;
        private int pad, tail, radius, lastTip;
        private bool lastAbove, ready;
        private LayerSurface surface;
        private Bitmap card;

        internal SpeechBubble(float dpiScale)
        {
            scale = dpiScale;
            font = new Font("Segoe UI", 14f * scale, FontStyle.Regular, GraphicsUnit.Pixel);
            FormBorderStyle = FormBorderStyle.None;
            AutoScaleMode = AutoScaleMode.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            AccessibleRole = AccessibleRole.ToolTip;
            Text = "DeskPet speech";
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams p = base.CreateParams;
                p.ExStyle |= Win32.WS_EX_LAYERED | Win32.WS_EX_NOACTIVATE | Win32.WS_EX_TOOLWINDOW | 0x20;
                return p;
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        internal void Say(Form owner, string message, Rectangle pet, Rectangle work)
        {
            string cleaned = message.Trim().Replace("\r", "").Replace("\n", " ");
            if (cleaned.Length > 186) cleaned = cleaned.Substring(0, 183).TrimEnd() + "…";
            if (cleaned.Length == 0) { Hide(); return; }
            line = cleaned;
            AccessibleName = line;
            pad = Math.Max(9, (int)Math.Round(13 * scale));
            tail = Math.Max(6, (int)Math.Round(8 * scale));
            radius = Math.Max(7, (int)Math.Round(12 * scale));
            int width = Math.Max(40, Math.Min((int)(243 * scale), work.Width - pad * 3 - 10));
            SizeF measured;
            using (var probe = new Bitmap(1, 1))
            using (Graphics graphics = Graphics.FromImage(probe))
            using (var format = new StringFormat())
            {
                graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                measured = graphics.MeasureString(line, font, width, format);
            }
            extent = new Size(Math.Max(2 * radius + tail * 2 + 8, (int)Math.Ceiling(measured.Width) + 2 * pad + 4),
                Math.Max(2 * radius + tail + 6, (int)Math.Ceiling(measured.Height) + 2 * pad + tail + 4));
            if (surface != null) surface.Dispose();
            surface = new LayerSurface(extent);
            ready = false;
            Size = extent;
            // Put the layer in position with its new pixels before it first becomes visible.
            if (!IsHandleCreated) { IntPtr handle = Handle; }
            Follow(pet, work);
            if (!Visible) Show(owner);
            // Show() can change location while assigning the owner.
            Follow(pet, work);
        }

        internal void Follow(Rectangle pet, Rectangle work)
        {
            if (surface == null) return;
            int center = pet.Left + pet.Width / 2;
            int head = pet.Top + (int)(pet.Height * .11);
            int feet = pet.Bottom - (int)(pet.Height * .10);
            bool above = head - extent.Height >= work.Top || work.Bottom - feet < head - work.Top;
            var anchor = PetWindow.Constrain(new Point(center - extent.Width / 2, above ? head - extent.Height : feet), work, extent);
            int tip = Math.Max(radius + tail + 4, Math.Min(center - anchor.X, extent.Width - radius - tail - 4));
            if (!ready || lastTip != tip || lastAbove != above)
            {
                PaintCard(above, tip);
                ready = true;
                lastTip = tip;
                lastAbove = above;
            }
            surface.Present(Handle, anchor);
        }

        private GraphicsPath CardOutline(RectangleF r, bool above, float tip)
        {
            float radiusPx = Math.Min(radius, Math.Min(r.Width, r.Height) / 2f - 1);
            float d = radiusPx * 2;
            var p = new GraphicsPath();
            p.StartFigure();
            p.AddArc(r.Left, r.Top, d, d, 180, 90);
            if (!above)
            {
                p.AddLine(tip - tail, r.Top, tip, r.Top - tail);
                p.AddLine(tip, r.Top - tail, tip + tail, r.Top);
            }
            p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            if (above)
            {
                p.AddLine(tip + tail, r.Bottom, tip, r.Bottom + tail);
                p.AddLine(tip, r.Bottom + tail, tip - tail, r.Bottom);
            }
            p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        private void PaintCard(bool above, int tip)
        {
            if (card != null) card.Dispose();
            card = new Bitmap(extent.Width, extent.Height, PixelFormat.Format32bppPArgb);
            float top = 1.5f + (above ? 0 : tail);
            RectangleF body = new RectangleF(1.5f, top, extent.Width - 4, extent.Height - tail - 5);
            using (Graphics g = Graphics.FromImage(card))
            using (GraphicsPath path = CardOutline(body, above, tip))
            using (var shade = new SolidBrush(Color.FromArgb(65, 50, 42, 42)))
            using (var paper = new SolidBrush(Color.FromArgb(255, 255, 250, 236)))
            using (var ink = new SolidBrush(Color.FromArgb(43, 62, 65)))
            using (var pen = new Pen(Color.FromArgb(82, 91, 87), Math.Max(1f, 1.2f * scale)))
            using (var layout = new StringFormat())
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.TranslateTransform(0, 1.8f);
                g.FillPath(shade, path);
                g.ResetTransform();
                g.FillPath(paper, path);
                g.DrawPath(pen, path);
                var content = new RectangleF(body.Left + pad, body.Top + pad - 1, body.Width - 2 * pad,
                    body.Height - 2 * pad + 2);
                layout.Alignment = StringAlignment.Center;
                layout.LineAlignment = StringAlignment.Center;
                layout.Trimming = StringTrimming.EllipsisWord;
                g.DrawString(line, font, ink, content, layout);
            }
            surface.Draw(card, new Rectangle(Point.Empty, extent), false, 0);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0084) { m.Result = new IntPtr(-1); return; } // HTTRANSPARENT
            if (m.Msg == 0x0021) { m.Result = new IntPtr(3); return; } // MA_NOACTIVATE
            base.WndProc(ref m);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (surface != null) { surface.Dispose(); surface = null; }
                if (card != null) { card.Dispose(); card = null; }
                font.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
