using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DeskPet
{
    internal static class MoonPostcard
    {
        private static readonly Color Ink = Color.FromArgb(38, 59, 64);
        private static readonly Color Red = Color.FromArgb(147, 63, 47);

        // An optional print for the player, created entirely from the bundled artwork.
        internal static void SaveCopy(IWin32Window owner, Companion model, string dispatch)
        {
            if (model.PostcardChoice(0) < 0 || model.PostcardChoice(1) < 0) return;
            using (var dialog = new SaveFileDialog {
                Title = "Keep a copy of the moon postcard",
                Filter = "PNG postcard (*.png)|*.png", DefaultExt = "png",
                FileName = "Postcard-to-the-Moon.png", AddExtension = true, OverwritePrompt = true })
            {
                if (dialog.ShowDialog(owner) != DialogResult.OK) return;
                string path = dialog.FileName;
                string temp = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)), "." + Guid.NewGuid().ToString("N") + ".png");
                try
                {
                    using (var scene = Load("observatory.jpg"))
                    using (var fox = Load("fox.idle.png"))
                    using (var pip = Load("hare.idle.png"))
                    using (var card = Render(scene, fox, pip, DateTime.Today, model.PostcardChoice(0), model.PostcardChoice(1), dispatch))
                        card.Save(temp, ImageFormat.Png);
                    if (File.Exists(path)) File.Replace(temp, path, null);
                    else File.Move(temp, path);
                }
                catch (Exception ex)
                {
                    if (!(ex is IOException || ex is UnauthorizedAccessException || ex is ExternalException)) throw;
                    MessageBox.Show(owner, "The postcard could not be saved. " + ex.Message, "Moon post", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                finally
                {
                    try { if (File.Exists(temp)) File.Delete(temp); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }

        private static Bitmap Load(string name)
        {
            using (var stream = typeof(MoonPostcard).Assembly.GetManifestResourceStream(name))
            {
                if (stream == null) throw new InvalidDataException("Missing postcard illustration: " + name);
                using (var original = Image.FromStream(stream)) return new Bitmap(original);
            }
        }

        internal static Bitmap Render(Image scene, Image fox, Image hare, DateTime date, int address, int signal, string dispatch)
        {
            // A 6 × 4 inch landscape card at print resolution. Fonts are expressed
            // in pixels so the physical DPI metadata does not change the layout.
            var card = new Bitmap(1800, 1200, PixelFormat.Format24bppRgb);
            card.SetResolution(300, 300);
            try
            {
                using (Graphics g = Graphics.FromImage(card))
                using (var rule = new Pen(Color.FromArgb(119, 124, 112), 2f))
                {
                    g.PageUnit = GraphicsUnit.Pixel;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    g.Clear(Color.FromArgb(247, 241, 220));
                    var imageBox = new Rectangle(36, 36, 1728, 665);
                    float cropHeight = scene.Width * imageBox.Height / (float)imageBox.Width;
                    float cropTop = Math.Max(0, Math.Min(scene.Height - cropHeight, scene.Height * .51f - cropHeight / 2));
                    g.DrawImage(scene, imageBox, 0, cropTop, scene.Width, cropHeight, GraphicsUnit.Pixel);
                    g.DrawRectangle(rule, imageBox);
                    // The animals sit on the path directly below the dispatch counter.
                    g.DrawImage(fox, new Rectangle(640, 495, 208, 208));
                    g.DrawImage(hare, new Rectangle(855, 508, 182, 182));
                    g.DrawLine(rule, 955, 750, 955, 1146);

                    Write(g, "OBSERVATORY NIGHT POST", "Segoe UI", 26, FontStyle.Bold, Red, 62, 740, 670, 45);
                    Write(g, "One last delivery", "Georgia", 68, FontStyle.Regular, Ink, 58, 798, 866, 95);
                    Write(g, dispatch, "Georgia", 36, FontStyle.Italic, Ink, 62, 910, 822, 154);
                    Write(g, "Yuzu & Pip", "Georgia", 35, FontStyle.Italic, Red, 62, 1094, 570, 60);

                    Stamp(g, signal, new Rectangle(1465, 733, 249, 159));
                    Write(g, date.ToString("dd MMM yyyy", CultureInfo.InvariantCulture).ToUpperInvariant(),
                        "Segoe UI", 25, FontStyle.Bold, Red, 997, 761, 450, 47);
                    Write(g, "To the Moon", "Georgia", 64, FontStyle.Italic, Ink, 990, 897, 735, 91);
                    g.DrawLine(rule, 1002, 995, 1710, 995);
                    Write(g, "Return to " + (address == 1 ? "the old oak" : "the observatory"),
                        "Georgia", 33, FontStyle.Regular, Ink, 998, 1018, 732, 60);
                    g.DrawLine(rule, 1002, 1084, 1710, 1084);
                    Write(g, signal == 1 ? "BY LANTERN LIGHT" : "BY THE BELL", "Segoe UI", 24, FontStyle.Bold,
                        Red, 999, 1104, 717, 47);
                }
                return card;
            }
            catch { card.Dispose(); throw; }
        }

        private static void Stamp(Graphics g, int signal, Rectangle bounds)
        {
            Color ground = signal == 1 ? Color.FromArgb(34, 86, 90) : Color.FromArgb(83, 68, 109);
            Color cream = Color.FromArgb(255, 232, 175);
            using (var brush = new SolidBrush(ground))
            using (var moon = new SolidBrush(cream))
            using (var outline = new Pen(cream, 3f))
            {
                g.FillRectangle(brush, bounds);
                g.DrawRectangle(outline, Rectangle.Inflate(bounds, -10, -10));
                int x = bounds.Left + 69, y = bounds.Top + 35;
                g.FillEllipse(moon, x, y, 81, 81);
                g.FillEllipse(brush, x+23, y-10, 78, 76);
                g.FillEllipse(moon, x+100, y+41, 5, 5);
                g.FillEllipse(moon, x+74, y+62, 3, 3);
            }
        }

        private static void Write(Graphics g, string value, string family, float size, FontStyle style, Color color,
            int x, int y, int width, int height)
        {
            using (var font = new Font(family, size, style, GraphicsUnit.Pixel))
            using (var brush = new SolidBrush(color))
            using (var format = new StringFormat { Trimming = StringTrimming.Word })
                g.DrawString(value ?? "", font, brush, new RectangleF(x, y, width, height), format);
        }
    }
}
