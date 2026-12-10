using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace DeskPet
{
    // One cached premultiplied BGRA DIB backs the transparent OS window.
    internal sealed class LayerSurface : IDisposable
    {
        private readonly Size extent;
        private IntPtr dc, dib, original;
        private Bitmap pixels;
        private Graphics painter;

        internal LayerSurface(Size dimensions)
        {
            extent = dimensions;
            try
            {
                dc = Win32.CreateCompatibleDC(IntPtr.Zero);
                if (dc == IntPtr.Zero) throw new System.ComponentModel.Win32Exception();
                var header = new Win32.BitmapInfo();
                header.size = (uint)Marshal.SizeOf(typeof(Win32.BitmapInfo));
                header.width = extent.Width;
                header.height = -extent.Height;
                header.planes = 1;
                header.bitsPerPixel = 32;
                IntPtr bits;
                dib = Win32.CreateDIBSection(dc, ref header, 0, out bits, IntPtr.Zero, 0);
                if (dib == IntPtr.Zero || bits == IntPtr.Zero) throw new System.ComponentModel.Win32Exception();
                original = Win32.SelectObject(dc, dib);
                if (original == IntPtr.Zero || original == new IntPtr(-1)) throw new System.ComponentModel.Win32Exception();
                pixels = new Bitmap(extent.Width, extent.Height, extent.Width * 4, PixelFormat.Format32bppPArgb, bits);
                painter = Graphics.FromImage(pixels);
                painter.CompositingMode = CompositingMode.SourceCopy;
                painter.InterpolationMode = InterpolationMode.HighQualityBicubic;
                painter.PixelOffsetMode = PixelOffsetMode.HighQuality;
            }
            catch { Dispose(); throw; }
        }

        internal void Draw(Bitmap frame, Rectangle target, bool flip, int tilt, int sparklePhase = -1)
        {
            painter.Clear(Color.Transparent);
            GraphicsState state = painter.Save();
            if (tilt != 0)
            {
                painter.TranslateTransform(target.Left + target.Width / 2f, target.Top + target.Height / 2f);
                painter.RotateTransform(tilt);
                painter.TranslateTransform(-target.Left - target.Width / 2f, -target.Top - target.Height / 2f);
            }
            if (flip)
            {
                // Three target points correspond to source upper-left, upper-right and lower-left.
                var points = new[] { new Point(target.Right, target.Top), new Point(target.Left, target.Top),
                    new Point(target.Right, target.Bottom) };
                painter.DrawImage(frame, points, new Rectangle(0, 0, frame.Width, frame.Height), GraphicsUnit.Pixel);
            }
            else painter.DrawImage(frame, target, 0, 0, frame.Width, frame.Height, GraphicsUnit.Pixel);
            painter.Restore(state);
            if (sparklePhase >= 0) DrawSparkles(sparklePhase / 14f);
            painter.Flush(FlushIntention.Sync);
        }

        private void DrawSparkles(float progress)
        {
            GraphicsState state = painter.Save();
            painter.CompositingMode = CompositingMode.SourceOver;
            painter.SmoothingMode = SmoothingMode.AntiAlias;
            int alpha = Math.Min(255, (int)(310 * Math.Sin(Math.PI * progress)));
            using (var gold = new SolidBrush(Color.FromArgb(alpha, 255, 195, 86)))
            using (var glow = new SolidBrush(Color.FromArgb(alpha, 255, 245, 204)))
            {
                for (int i = 0; i < 3; i++)
                {
                    float sign = i == 1 ? -1 : 1;
                    float x = extent.Width * (.5f + sign * (.20f + i * .025f + progress * .12f));
                    float y = extent.Height * (.42f - i * .10f - progress * .22f);
                    float r = extent.Width * (i == 0 ? .032f : .024f);
                    PointF[] star = {
                        new PointF(x, y - r), new PointF(x + r * .24f, y - r * .24f),
                        new PointF(x + r * .76f, y), new PointF(x + r * .24f, y + r * .24f),
                        new PointF(x, y + r), new PointF(x - r * .24f, y + r * .24f),
                        new PointF(x - r * .76f, y), new PointF(x - r * .24f, y - r * .24f)
                    };
                    painter.FillPolygon(gold, star);
                    painter.FillEllipse(glow, x - r * .16f, y - r * .16f, r * .32f, r * .32f);
                }
            }
            painter.Restore(state);
        }

        internal void Present(IntPtr handle, Point origin)
        {
            var size = extent;
            var source = Point.Empty;
            var blend = new Win32.Blend { opacity = 255, alphaFormat = 1 };
            if (!Win32.UpdateLayeredWindow(handle, IntPtr.Zero, ref origin, ref size, dc,
                ref source, 0, ref blend, 2)) throw new System.ComponentModel.Win32Exception();
        }

        public void Dispose()
        {
            if (painter != null) { painter.Dispose(); painter = null; }
            if (pixels != null) { pixels.Dispose(); pixels = null; }
            if (dc != IntPtr.Zero && original != IntPtr.Zero && original != new IntPtr(-1))
                Win32.SelectObject(dc, original);
            original = IntPtr.Zero;
            if (dib != IntPtr.Zero) { Win32.DeleteObject(dib); dib = IntPtr.Zero; }
            if (dc != IntPtr.Zero) { Win32.DeleteDC(dc); dc = IntPtr.Zero; }
        }
    }

    internal static class Win32
    {
        internal const int WS_EX_LAYERED = 0x80000, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
        internal const uint MF_POPUP = 0x10, MF_SEPARATOR = 0x800, TPM_RETURNCMD = 0x100, TPM_RIGHTBUTTON = 2;

        [StructLayout(LayoutKind.Sequential)]
        internal struct BitmapInfo
        {
            internal uint size;
            internal int width, height;
            internal ushort planes, bitsPerPixel;
            internal uint compression, imageSize;
            internal int horizontalResolution, verticalResolution;
            internal uint usedColors, importantColors;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        internal struct Blend { internal byte operation, flags, opacity, alphaFormat; }

        internal static void AddItem(IntPtr menu, int id, string label, bool check)
        {
            AppendMenuW(menu, check ? 8u : 0u, new IntPtr(id), label);
        }

        [DllImport("user32.dll")] internal static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] internal static extern IntPtr CreatePopupMenu();
        [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        internal static extern bool AppendMenuW(IntPtr m, uint f, IntPtr item, string label);
        [DllImport("user32.dll")] internal static extern uint TrackPopupMenuEx(IntPtr m, uint f, int x, int y, IntPtr owner, IntPtr p);
        [DllImport("user32.dll")] internal static extern bool DestroyMenu(IntPtr menu);
        [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll", ExactSpelling = true)] internal static extern bool PostMessageW(IntPtr window, uint message, IntPtr w, IntPtr l);
        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool UpdateLayeredWindow(IntPtr window, IntPtr destDc, ref Point destination,
            ref Size size, IntPtr srcDc, ref Point source, int colorKey, ref Blend blend, uint flags);
        [DllImport("gdi32.dll", SetLastError = true)] internal static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll", SetLastError = true)]
        internal static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfo info, uint usage, out IntPtr bits,
            IntPtr section, uint offset);
        [DllImport("gdi32.dll", SetLastError = true)] internal static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")] internal static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] internal static extern bool DeleteDC(IntPtr dc);
    }
}
