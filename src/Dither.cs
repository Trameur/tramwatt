using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Tramwatt {
  static class Ink {
    public static readonly Color Black = Color.FromArgb(11, 11, 12), Paper = Color.FromArgb(234, 230, 220);
    public static bool Dark = true;
    public static Color Bg { get { return Dark ? Black : Paper; } }
    public static Color Fg { get { return Dark ? Paper : Black; } }
    public static Color Dim { get { return Dark ? Color.FromArgb(147, 143, 133) : Color.FromArgb(92, 87, 78); } }
    public static Color Line { get { return Dark ? Color.FromArgb(52, 52, 59) : Color.FromArgb(179, 171, 153); } }
    public static Color Acid { get { return Dark ? Color.FromArgb(200, 255, 46) : Color.FromArgb(150, 200, 0); } }
    public static Color Hot { get { return Dark ? Color.FromArgb(255, 61, 110) : Color.FromArgb(230, 25, 85); } }
  }

  static class Dither {
    static readonly int[] Bayer = {
      0, 32, 8, 40, 2, 34, 10, 42, 48, 16, 56, 24, 50, 18, 58, 26,
      12, 44, 4, 36, 14, 46, 6, 38, 60, 28, 52, 20, 62, 30, 54, 22,
      3, 35, 11, 43, 1, 33, 9, 41, 51, 19, 59, 27, 49, 17, 57, 25,
      15, 47, 7, 39, 13, 45, 5, 37, 63, 31, 55, 23, 61, 29, 53, 21 };

    // density(x, y) goes from 0 (empty) to 1 (solid), x and y in cells
    public static void Fill(Graphics g, Rectangle r, int cell, Func<int, int, double> density, Func<int, Color> color) {
      int w = (r.Width + cell - 1) / cell, h = (r.Height + cell - 1) / cell;
      if (w < 1 || h < 1) return;
      var px = new int[w * h];
      for (int x = 0; x < w; x++) {
        int c = color(x).ToArgb();
        for (int y = 0; y < h; y++)
          if (density(x, y) > (Bayer[(y & 7) * 8 + (x & 7)] + 0.5) / 64) px[y * w + x] = c;
      }
      using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb)) {
        var d = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        Marshal.Copy(px, 0, d.Scan0, px.Length);
        bmp.UnlockBits(d);
        var st = g.Save();
        g.SetClip(r, CombineMode.Intersect);
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.DrawImage(bmp, new Rectangle(r.X, r.Y, w * cell, h * cell), 0, 0, w, h, GraphicsUnit.Pixel);
        g.Restore(st);
      }
    }
  }
}
