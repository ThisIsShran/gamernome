using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

// Original, locally drawn Gamernome logo: a metronome with a controller d-pad and buttons on its base.
// No downloaded assets. Coordinates are on a 256 x 256 grid.
static class IconBuild {
    static readonly Color Mint = Color.FromArgb(171, 215, 192);
    static readonly Color Dark = Color.FromArgb(28, 38, 45);
    static readonly Color Cream = Color.FromArgb(246, 237, 217);
    static readonly Color Coral = Color.FromArgb(238, 149, 115);

    static void Draw(Graphics g) {
        g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Color.Transparent);
        using (var mint = new SolidBrush(Mint)) g.FillPolygon(mint, new[] { new PointF(92, 10), new PointF(164, 10), new PointF(246, 246), new PointF(10, 246) });
        using (var dark = new SolidBrush(Dark)) {
            // Window, with the needle and the weight kept fully inside it.
            g.FillPolygon(dark, new[] { new PointF(106, 34), new PointF(150, 34), new PointF(178, 150), new PointF(78, 150) });
            // D-pad and buttons on the base.
            g.FillRectangle(dark, 54, 181, 12, 38);
            g.FillRectangle(dark, 41, 194, 38, 12);
            foreach (var c in new[] { new PointF(192, 182), new PointF(210, 200), new PointF(174, 200), new PointF(192, 218) })
                g.FillEllipse(dark, c.X - 7, c.Y - 7, 14, 14);
        }
        double angle = 16 * Math.PI / 180, height = 116, length = height * 0.74;
        float ux = (float)Math.Sin(angle), uy = (float)-Math.Cos(angle), px = -uy, py = ux;
        var baseP = new PointF(128, (float)(150 - height * 0.10));
        var tip = new PointF(baseP.X + ux * (float)length, baseP.Y + uy * (float)length);
        using (var needle = new Pen(Cream, (float)(height * 0.07))) g.DrawLine(needle, baseP, tip);
        float wx = baseP.X + (tip.X - baseP.X) * 0.62f, wy = baseP.Y + (tip.Y - baseP.Y) * 0.62f;
        float a = (float)(height * 0.085), b = (float)(height * 0.075);
        using (var weight = new SolidBrush(Coral))
            g.FillPolygon(weight, new[] {
                new PointF(wx + ux * a + px * b, wy + uy * a + py * b), new PointF(wx + ux * a - px * b, wy + uy * a - py * b),
                new PointF(wx - ux * a - px * b, wy - uy * a - py * b), new PointF(wx - ux * a + px * b, wy - uy * a + py * b) });
    }

    static void Main() {
        int[] sizes = { 16, 24, 32, 48, 64, 128, 256 }; var frames = new List<byte[]>();
        using (var source = new Bitmap(1024, 1024)) {
            using (var g = Graphics.FromImage(source)) { g.ScaleTransform(4, 4); Draw(g); }
            foreach (int size in sizes) {
                using (var frame = new Bitmap(size, size)) {
                    using (var g = Graphics.FromImage(frame)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(source, 0, 0, size, size); }
                    using (var data = new MemoryStream()) { frame.Save(data, ImageFormat.Png); frames.Add(data.ToArray()); }
                    if (size == 256) frame.Save("gamernome-icon.png", ImageFormat.Png);
                }
            }
        }
        using (var file = File.Create("Gamernome.ico")) using (var writer = new BinaryWriter(file)) {
            writer.Write((ushort)0); writer.Write((ushort)1); writer.Write((ushort)sizes.Length); int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++) { writer.Write((byte)(sizes[i] == 256 ? 0 : sizes[i])); writer.Write((byte)(sizes[i] == 256 ? 0 : sizes[i])); writer.Write((byte)0); writer.Write((byte)0); writer.Write((ushort)1); writer.Write((ushort)32); writer.Write(frames[i].Length); writer.Write(offset); offset += frames[i].Length; }
            foreach (var frame in frames) writer.Write(frame);
        }
    }
}
