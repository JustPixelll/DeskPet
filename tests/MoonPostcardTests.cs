using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace DeskPet.Tests
{
    internal static class MoonPostcardTests
    {
        public static void Main()
        {
            string root = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "assets"));
            using (var scene = Image.FromFile(Path.Combine(root, "observatory.jpg")))
            using (var fox = Image.FromFile(Path.Combine(root, "fox", "idle.png")))
            using (var hare = Image.FromFile(Path.Combine(root, "hare", "idle.png")))
            using (var card = MoonPostcard.Render(scene, fox, hare, new DateTime(2026, 12, 11),
                0, 0, "With a clear bell note, the moon sail lifts. A reply is due at the observatory."))
            using (var second = MoonPostcard.Render(scene, fox, hare, new DateTime(2026, 12, 11),
                1, 1, "The lantern flashes twice. A reply is due at the old oak."))
            using (var data = new MemoryStream())
            {
                if (card.Size != new Size(1800,1200) || Math.Abs(card.VerticalResolution - 300) > 1)
                    throw new Exception("Postcard print dimensions are incorrect.");
                if (card.GetPixel(1468,736).ToArgb() == second.GetPixel(1468,736).ToArgb())
                    throw new Exception("Delivery choices should have distinct stamps.");
                card.Save(data, ImageFormat.Png);
                data.Position = 0;
                using (var decoded = Image.FromStream(data))
                    if (decoded.Size != card.Size) throw new Exception("Postcard PNG did not round-trip.");
            }
            Console.WriteLine("Moon postcard print size, route-specific stamp and PNG encoding passed.");
        }
    }
}
