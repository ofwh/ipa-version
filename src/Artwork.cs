using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;

namespace iPaVersion
{
    internal static class Artwork
    {
        // PNG favicons from https://apps.apple.com/assets/favicon/ (16 and 32 px).
        public static readonly Bitmap TabImage = ReadImage("app-store-16.png");
        public static readonly Icon Logo = CreateLogo();
        public static readonly Bitmap Settings = CreateSettings();
        public static readonly Bitmap Folder = CreateFolder();

        [DllImport("user32.dll")]
        static extern bool DestroyIcon(IntPtr icon);

        static Bitmap ReadImage(string resource)
        {
            using (Stream stream = typeof(Artwork).Assembly.GetManifestResourceStream(resource))
            using (var bitmap = new Bitmap(stream))
                return new Bitmap(bitmap);
        }

        static Icon CreateLogo()
        {
            using (var image = ReadImage("app-store.png"))
            {
                IntPtr handle = image.GetHicon();
                try { return (Icon)Icon.FromHandle(handle).Clone(); }
                finally { DestroyIcon(handle); }
            }
        }

        static Bitmap CreateSettings()
        {
            var image = new Bitmap(16,16);
            using (var g = Graphics.FromImage(image))
            using (var pen = new Pen(SystemColors.ControlText, 1.5f))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                for (int i = 0; i < 3; i++)
                {
                    int y = 3 + 5*i, x = i == 1 ? 10 : 5;
                    g.DrawLine(pen,1,y,14,y);
                    g.FillEllipse(SystemBrushes.Control,x-2,y-2,4,4);
                    g.DrawEllipse(pen,x-2,y-2,4,4);
                }
            }
            return image;
        }

        static Bitmap CreateFolder()
        {
            var image = new Bitmap(16,16);
            using (var g = Graphics.FromImage(image))
            {
                g.FillRectangle(Brushes.DarkGoldenrod,1,3,6,3);
                g.FillRectangle(Brushes.DarkGoldenrod,1,5,14,9);
                g.FillRectangle(Brushes.Goldenrod,1,7,14,7);
            }
            return image;
        }
    }
}
